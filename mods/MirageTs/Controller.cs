using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Shared;
using Shared.Attributes;
using Shared.Models.AppConf;
using Shared.Models.Base;
using Shared.Models.Templates;
using Shared.PlaywrightCore;
using Shared.Services;
using Shared.Services.RxEnumerate;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace Mirage;

public class MirageController : BaseOnlineController<ModuleConf>
{
    static IPage page;
    static PlaywrightBrowser playerBrowser;
    static Timer timer;
    static readonly SemaphoreSlim playerLifecycleLock = new(1, 1);
    static (string hls, long id_file, string token_movie, int lastseek, DateTime lastreq) curenthsl = new();
    static object locker = new();
    static readonly object seekLocker = new();
    static DateTime lastSeekAt;
    static readonly ConcurrentDictionary<string, Dictionary<string, string>> resourceFallbackHeaders = new();
    static readonly ConcurrentDictionary<string, Dictionary<string, string>> resourceFallbackSessionHeaders = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, Lazy<Task<bool>>> resourceFallbackTasks = new();

    // CDN блокирует сессию (403, x-vd=session_blocked), если запасные загрузки идут чаще ~1 раза в секунду
    // (в логе только два интервала 0,85 с подряд предшествовали блокировке). Держим интервал между прямыми загрузками.
    static readonly object fallbackRateLock = new();
    static DateTime fallbackNextAllowed = DateTime.MinValue;
    const int FallbackMinIntervalMs = 1300;
    static readonly ConcurrentDictionary<string, int> resourceSeekPositions = new();
    static readonly byte[] diagnosticFingerprintKey = CreateDiagnosticFingerprintKey();

    static byte[] CreateDiagnosticFingerprintKey()
    {
        byte[] key = new byte[32];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
        return key;
    }

    static string SafeSecretValueSummary(string name, string value)
    {
        if (string.IsNullOrEmpty(value)) return $"{name}=missing";
        using var hmac = new HMACSHA256(diagnosticFingerprintKey);
        string fingerprint = BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(value)))
            .Replace("-", string.Empty).Substring(0, 16).ToLowerInvariant();
        return $"{name}=present; length={value.Length}; fp={fingerprint}";
    }

    static string SafeQuerySecretSummary(string url)
    {
        try
        {
            var query = HttpUtility.ParseQueryString(new Uri(url).Query);
            string[] names = { "token", "token_movie", "sid", "pnk", "pnr", "pnw", "pnc", "refToken", "loadId" };
            return string.Join("; ", names.Where(n => query[n] != null).Select(n => SafeSecretValueSummary(n, query[n])));
        }
        catch { return "query_secret_summary=unavailable"; }
    }

    static void CollectSecretProperties(JToken root, List<string> summaries)
    {
        if (root is not JContainer container) return;
        foreach (var property in container.DescendantsAndSelf().OfType<JProperty>())
        {
            if (!Regex.IsMatch(property.Name, @"^(token|token_movie|sid|pnk|pnr|pnw|pnc|borth|refToken|loadId|authorization|authorizations|accepts-controls)$", RegexOptions.IgnoreCase)) continue;
            if (property.Value.Type == JTokenType.String || property.Value.Type == JTokenType.Integer)
                summaries.Add(SafeSecretValueSummary(property.Name, property.Value.ToString()));
        }
    }

    static string SafePostSecretSummary(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "post_secrets=empty";
        var summaries = new List<string>();
        try { CollectSecretProperties(JToken.Parse(body), summaries); }
        catch
        {
            try
            {
                var fields = HttpUtility.ParseQueryString(body);
                foreach (string name in fields.AllKeys.Where(n => !string.IsNullOrEmpty(n) && Regex.IsMatch(n, @"^(token|token_movie|sid|pnk|pnr|pnw|pnc|borth|refToken|loadId|authorization|authorizations|accepts-controls)$", RegexOptions.IgnoreCase)))
                    summaries.Add(SafeSecretValueSummary(name, fields[name]));
                if (!string.IsNullOrWhiteSpace(fields["payload"]))
                {
                    try { CollectSecretProperties(JToken.Parse(fields["payload"]), summaries); }
                    catch { summaries.Add("payload_json=parse_failed"); }
                }
            }
            catch { }
        }
        return summaries.Count > 0 ? string.Join("; ", summaries) : "post_secrets=none_detected";
    }

    static string SafeAuthHeaderSummary(IReadOnlyDictionary<string, string> headers)
    {
        if (headers == null) return "auth_headers=unavailable";
        string[] names = { "authorization", "authorizations", "accepts-controls", "cookie", "borth" };
        var summaries = new List<string>();
        foreach (string name in names)
        {
            var header = headers.FirstOrDefault(h => h.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(header.Value)) summaries.Add(SafeSecretValueSummary(name, header.Value));
        }
        return summaries.Count > 0 ? string.Join("; ", summaries) : "auth_headers=none_present";
    }

    static string SafeTextSecretSummary(string text)
    {
        if (string.IsNullOrEmpty(text)) return "text_secrets=empty";
        var matches = Regex.Matches(text, @"(?i)['""]?(token_movie|token|sid|pnk|pnr|pnw|pnc|borth|refToken|loadId)['""]?\s*[:=]\s*([^&\s,;<>]+)");
        var summaries = matches.Cast<Match>().Take(24).Select(m => SafeSecretValueSummary(m.Groups[1].Value, Uri.UnescapeDataString(m.Groups[2].Value.Trim('"', '\''))));
        return string.Join("; ", summaries);
    }

    string CaptureTraceId()
    {
        try { return HttpContext?.TraceIdentifier ?? "-"; }
        catch { return "detached"; }
    }

    void Diag(string stage, string message, string traceId = null)
    {
        try
        {
            if (init?.debug != true) return;
            string id = string.IsNullOrEmpty(traceId) ? CaptureTraceId() : traceId;
            Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][{id}][{stage}] {message}");
        }
        catch { }
    }

    void DiagException(string stage, Exception ex, string traceId = null)
    {
        try
        {
            if (init?.debug != true || ex == null) return;
            Diag(stage, $"exception={ex.GetType().Name}; message={SafeDiagnosticText(ex.Message)}", traceId);
        }
        catch { }
    }

    static string SafeDiagnosticText(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        value = Regex.Replace(value, @"https?://[^\s""'<>]+", m => SafeEndpoint(m.Value));
        value = Regex.Replace(value, @"(?i)\b(token_movie|token|sid|borth|pnk|pnr|pnw|pnc|loadId|refToken|authorization|cookie)\b\s*[:=]\s*[^&\s,;""']+", "$1=[redacted]");
        value = Regex.Replace(value, @"(?<![A-Za-z0-9])[A-Za-z0-9_-]{36,}(?![A-Za-z0-9])", "[opaque-redacted]");
        return value.Length > 240 ? value.Substring(0, 240) : value;
    }

    static string SafePostFieldNames(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "empty";

        try
        {
            JToken body = JToken.Parse(value);
            if (body is JObject obj)
                return string.Join(",", obj.Properties().Select(p => Regex.Replace(p.Name, @"[^A-Za-z0-9_-]", string.Empty)).Where(n => n.Length > 0).Take(32));
            return $"json_{body.Type.ToString().ToLowerInvariant()}";
        }
        catch { }

        // Form-urlencoded bodies may contain credentials and signed values.
        // Parse them only to obtain decoded field names; never read or log values.
        if (value.IndexOf('=') < 0) return "non_json_body";

        try
        {
            var fields = HttpUtility.ParseQueryString(value);
            var names = fields.AllKeys
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => Regex.Replace(name, @"[^A-Za-z0-9_-]", string.Empty))
                .Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(32)
                .ToArray();

            return names.Length > 0
                ? $"form_urlencoded:{string.Join(",", names)}"
                : "form_urlencoded_empty";
        }
        catch { return "non_json_body"; }
    }

    static string JsonShape(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "empty";
        try
        {
            JToken root = JToken.Parse(value);
            string keys = root is JObject obj ? string.Join(",", obj.Properties().Select(p => p.Name).Take(24)) : root.Type.ToString();
            IEnumerable<JProperty> properties = root is JContainer container
                ? container.DescendantsAndSelf().OfType<JProperty>()
                : Enumerable.Empty<JProperty>();
            bool tokenPresent = properties.Any(p => p.Name.Equals("token_movie", StringComparison.OrdinalIgnoreCase) || p.Name.Equals("token", StringComparison.OrdinalIgnoreCase));
            properties = root is JContainer container2
                ? container2.DescendantsAndSelf().OfType<JProperty>()
                : Enumerable.Empty<JProperty>();
            bool hlsPresent = properties.Any(p => p.Name.IndexOf("hls", StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf("playlist", StringComparison.OrdinalIgnoreCase) >= 0);
            JObject rootObject = root as JObject;
            bool pnrPresent = !string.IsNullOrWhiteSpace(rootObject?.Value<string>("pnr"));
            bool pnkPresent = !string.IsNullOrWhiteSpace(rootObject?.Value<string>("pnk"));
            bool pnwPresent = rootObject?["pnw"] != null;
            int pncCount = (rootObject?["pnc"] as JArray)?.Count ?? 0;
            return $"json=true; root={root.Type}; keys={keys}; token_fields_present={tokenPresent}; hls_fields_present={hlsPresent}; pnr_present={pnrPresent}; pnk_present={pnkPresent}; pnw_present={pnwPresent}; pnc_count={pncCount}";
        }
        catch { return $"json=false; chars={value.Length}"; }
    }

    ActionResult ContentTplDiagnostic(ITplResult tpl, string stage)
    {
        Diag(stage, $"template; type={tpl?.GetType().Name ?? "null"}; empty={tpl?.IsEmpty}; rjson_query={Request.Query.ContainsKey("rjson")}; accept_json={Request.Headers["Accept"].ToString().Contains("json", StringComparison.OrdinalIgnoreCase)}");
        var result = ContentTpl(tpl);
        Diag(stage, $"response; action={result?.GetType().Name ?? "null"}; status={Response.StatusCode}; content_type={Response.ContentType ?? "unset"}");
        return result;
    }

    static bool IsAllPlayControlSocket(string value)
    {
        try
        {
            var uri = new Uri(value);
            string path = uri.AbsolutePath.TrimEnd('/');
            if (!path.Equals("/ws", StringComparison.OrdinalIgnoreCase)) return false;
            var query = HttpUtility.ParseQueryString(uri.Query);
            return !string.IsNullOrEmpty(query["sid"]) && query["v"] == "2.1" && !string.IsNullOrEmpty(query["t"]);
        }
        catch { return false; }
    }

    static string SafeWebSocketEndpoint(string value)
    {
        try
        {
            var uri = new Uri(value);
            return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}";
        }
        catch { return "[websocket-endpoint-redacted]"; }
    }

    static string SafeAllPlayFrameSummary(IWebSocketFrame frame)
    {
        try
        {
            string payload = frame?.Text;
            if (!string.IsNullOrEmpty(payload))
            {
                try
                {
                    var json = JObject.Parse(payload);
                    string type = Regex.Replace(json.Value<string>("type") ?? "none", @"[^A-Za-z0-9_-]", string.Empty);
                    if (type.Length > 40) type = type.Substring(0, 40);
                    string keys = string.Join(",", json.Properties().Select(p => Regex.Replace(p.Name, @"[^A-Za-z0-9_-]", string.Empty)).Where(k => k.Length > 0).Take(20));
                    if (type == "config_update" && json["edge_hash"]?.Type == JTokenType.String)
                    {
                        latestEdgeHash = json.Value<string>("edge_hash");
                        latestEdgeHashAt = DateTime.Now;
                    }
                    var ttlToken = json["ttl"];
                    var prioToken = json["edge_priority"];
                    string edgePriority = prioToken != null && (prioToken.Type == JTokenType.Integer || prioToken.Type == JTokenType.Float) ? prioToken.ToString() : "missing";
                    if (type == "config_update") latestEdgePriority = edgePriority;
                    string ttl = ttlToken != null && (ttlToken.Type == JTokenType.Integer || ttlToken.Type == JTokenType.Float) ? ttlToken.ToString() : "missing";
                    return $"format=json; type={type}; keys={keys}; edge_hash_present={json["edge_hash"] != null}; playlist_hash_present={json["playlist_hash"] != null}; ttl_seconds={ttl}; edge_priority={edgePriority}; chars={payload.Length}";
                }
                catch { return $"format=text; chars={payload.Length}"; }
            }
            return $"format=binary; bytes={frame?.Binary?.Length ?? 0}";
        }
        catch { return "format=unavailable"; }
    }

    static bool IsUserplayHlsResource(string value)
    {
        try
        {
            var uri = new Uri(value);
            string extension = Path.GetExtension(uri.AbsolutePath);
            return uri.Host.EndsWith(".userplay.live", StringComparison.OrdinalIgnoreCase) &&
                new[] { ".m3u8", ".m4s", ".mp4" }.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    static bool IsAllPlayEvents(string value)
    {
        try
        {
            var uri = new Uri(value);
            return uri.Host.EndsWith(".allarknow.online", StringComparison.OrdinalIgnoreCase) &&
                uri.AbsolutePath.TrimEnd('/').Equals("/events", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    static string SafeAllPlayEventsSummary(string postData)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(postData)) return "body=empty";
            string payload = HttpUtility.ParseQueryString(postData)["payload"];
            if (string.IsNullOrWhiteSpace(payload)) return $"payload_present=false; body_chars={postData.Length}";
            var root = JObject.Parse(payload);
            var events = root["events"] as JArray;
            if (events == null) return $"events_present=false; payload_chars={payload.Length}";
            var summaries = events.Take(20).Select(item =>
            {
                string type = Regex.Replace(item.Value<string>("event_type") ?? "unknown", @"[^A-Za-z0-9_-]", string.Empty);
                if (type.Length > 40) type = type.Substring(0, 40);
                string since = item["since"]?.ToString(Formatting.None) ?? "na";
                string currentTime = item["currentTime"]?.ToString(Formatting.None) ?? "na";
                string paused = item["paused"]?.ToString(Formatting.None) ?? "na";
                string pauseDuration = item["pauseDurationMs"]?.ToString(Formatting.None) ?? "na";
                return $"{type}(since_ms={since},time={currentTime},paused={paused},pause_ms={pauseDuration})";
            });
            return $"events_count={events.Count}; events=[{string.Join(";", summaries)}]";
        }
        catch { return $"payload_parse_failed; body_chars={postData?.Length ?? 0}"; }
    }

    // Активность самого браузерного плеера (запросы, WebSocket) не считается использованием: простой считается только по запросам клиента.
    static void TouchPlayerSession(IPage sessionPage)
    {
        try
        {
            if (sessionPage == null || !ReferenceEquals(page, sessionPage)) return;
            lock (locker)
                if (ReferenceEquals(page, sessionPage)) curenthsl.lastreq = DateTime.Now;
        }
        catch { }
    }

    static bool IsDatavexPing(string value)
    {
        try
        {
            var uri = new Uri(value);
            return uri.Host.Equals("api.datavex.ws", StringComparison.OrdinalIgnoreCase) &&
                uri.AbsolutePath.TrimEnd('/').Equals("/ping", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    static string SafeHeaderAuthority(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "missing";
        try
        {
            var uri = new Uri(value);
            return $"{uri.Scheme}://{uri.Authority}";
        }
        catch { return "invalid"; }
    }

    static string SafeEndpoint(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        try
        {
            var uri = new Uri(value);
            string extension = Path.GetExtension(uri.AbsolutePath);
            return $"{uri.Scheme}://{uri.Host}/[path-redacted]{extension}";
        }
        catch { return "[endpoint-redacted]"; }
    }

    static string SafeDataFieldSummary(JToken data)
    {
        if (data is not JObject obj)
            return $"data_type={data?.Type.ToString() ?? "null"}";

        string fields = string.Join(",", obj.Properties().Take(48).Select(p =>
            $"{Regex.Replace(p.Name, @"[^A-Za-z0-9_-]", string.Empty)}:{p.Value.Type.ToString().ToLowerInvariant()}"));

        string candidates = string.Join(",", obj.Properties()
            .Where(p => Regex.IsMatch(p.Name, @"url|link|iframe|slug|page|href|source", RegexOptions.IgnoreCase))
            .Take(24)
            .Select(p =>
            {
                string name = Regex.Replace(p.Name, @"[^A-Za-z0-9_-]", string.Empty);
                if (p.Value.Type != JTokenType.String)
                    return $"{name}:{p.Value.Type.ToString().ToLowerInvariant()}";
                string value = p.Value.Value<string>();
                bool present = !string.IsNullOrWhiteSpace(value);
                bool urlLike = present && Regex.IsMatch(value, @"^(https?:)?//|\.html(?:$|[?#])|^/", RegexOptions.IgnoreCase);
                return $"{name}:{(present ? (urlLike ? "url_like" : "string") : "empty")}";
            }));

        return $"data_fields={fields}; url_field_candidates={candidates}";
    }

    static bool TryNormalizeKinogoPageUrl(string value, out string normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return false;

        bool kinogoHost = uri.Host.Equals("kinogo-fun.tv", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".kinogo-fun.tv", StringComparison.OrdinalIgnoreCase);
        if (!kinogoHost || !Path.GetExtension(uri.AbsolutePath).Equals(".html", StringComparison.OrdinalIgnoreCase))
            return false;

        var builder = new UriBuilder(uri)
        {
            Scheme = Uri.UriSchemeHttps,
            Port = -1,
            Fragment = string.Empty
        };
        normalized = builder.Uri.AbsoluteUri;
        return true;
    }

    // Страница Kinogo содержит три панели .tabs-block__content (d-none): Datavex, Aport, трейлер.
    // Aport лежит в <iframe data-src=...> и грузится только после переключения вкладки «Плеер № 2» (как у пользователя).
    // Порядок действий: 1) настоящий клик по вкладке Aport (он же загружает iframe; повторный reload iframe убивает плеер);
    // 2) если iframe так и не получил src - ставим src = data-src; 3) после захвата мастер-плейлиста ждём ~1 с и кликаем
    // по плееру: Aport с autoStartLoad=false без пользовательского жеста не загружает уровни и сегменты.
    // Опрос идёт всё окно ожидания; если страница перезагрузилась, шаги повторяются.
    async Task TriggerLazyPlayerIframeAsync(IPage lazyPage, string traceId, Func<bool> captured, Func<bool> masterReady)
    {
        string lastState = "none";
        bool tabClicked = false, wasLoaded = false;
        int tabAttempt = -1, masterSeenAttempt = -1, lastPlayClickAttempt = -1, playClicks = 0, tabRetries = 0, tabReclicks = 0;
        try
        {
            // шаг опроса 250 мс (было 500): окно ожидания прежнее, 80 * 250 = 20 с
            for (int attempt = 0; attempt < 80; attempt++)
            {
                await Task.Delay(250).ConfigureAwait(false);
                if (lazyPage.IsClosed || captured()) return;

                string state;
                try
                {
                    state = await lazyPage.EvaluateAsync<string>(@"() => {
                        const frames = Array.from(document.querySelectorAll('iframe'));
                        const aport = frames.find(f => /allarknow\.online/i.test(f.getAttribute('src') || f.getAttribute('data-src') || ''));
                        if (!aport) return 'no_aport:' + frames.length;
                        if (aport.getAttribute('src')) return 'loaded';
                        return aport.getAttribute('data-src') ? 'pending' : 'no_data_src';
                    }").ConfigureAwait(false);
                }
                catch (Exception evalEx) when (!lazyPage.IsClosed)
                {
                    // Контекст страницы мог быть уничтожен перезагрузкой - повторим на следующей итерации.
                    state = "eval_error";
                    if (lastState != state)
                        DiagException("player-iframe", evalEx, traceId);
                }

                if (state != lastState)
                    Diag("player-iframe", $"attempt={attempt}; state={state}", traceId);
                lastState = state;

                if (state == "loaded")
                    wasLoaded = true;
                else if (state == "pending")
                {
                    if (wasLoaded)
                    {
                        // Страница Kinogo перезагрузилась: iframe снова «ленивый», начинаем сначала.
                        wasLoaded = false; tabClicked = false; playClicks = 0; masterSeenAttempt = -1; tabRetries = 0; tabReclicks = 0;
                    }

                    if (!tabClicked)
                    {
                        tabClicked = true;
                        tabAttempt = attempt;
                        await ClickAportTabAsync(lazyPage, traceId).ConfigureAwait(false);
                    }
                    else if (attempt - tabAttempt >= 4 && tabReclicks < 2)
                    {
                        // Через секунду iframe всё ещё без src: первый клик, вероятно, пришёл раньше скриптов страницы. Кликаем ещё раз
                        // (iframe ещё не загружен, так что повторный reload плеера не страшен).
                        tabAttempt = attempt;
                        tabReclicks++;
                        Diag("player-iframe", $"tab_reclick; n={tabReclicks}", traceId);
                        await ClickAportTabAsync(lazyPage, traceId).ConfigureAwait(false);
                    }
                    else if (attempt - tabAttempt >= 4)
                    {
                        // Вкладка не загрузила iframe - запасной путь.
                        tabAttempt = attempt;
                        try
                        {
                            await lazyPage.EvaluateAsync(@"() => {
                                const aport = Array.from(document.querySelectorAll('iframe'))
                                    .find(f => /allarknow\.online/i.test(f.getAttribute('data-src') || ''));
                                if (aport && !aport.getAttribute('src')) aport.setAttribute('src', aport.getAttribute('data-src'));
                            }").ConfigureAwait(false);
                            Diag("player-iframe", "src_forced; reason=tab_did_not_load", traceId);
                        }
                        catch (Exception forceEx) { DiagException("player-iframe", forceEx, traceId); }
                    }
                }

                if (state == "loaded" && masterReady())
                {
                    if (masterSeenAttempt < 0) masterSeenAttempt = attempt;
                    bool due = playClicks == 0
                        ? attempt - masterSeenAttempt >= 2   // ~0,5 с после мастер-плейлиста (было 1 с)
                        : attempt - lastPlayClickAttempt >= 8; // повторный клик через 2 с (было 4 с, раньше 8 с); при playing клик пропускается
                    if (due && playClicks < 2)
                    {
                        playClicks++;
                        lastPlayClickAttempt = attempt;
                        bool notVisible = await ClickAportPlayerAsync(lazyPage, playClicks, traceId).ConfigureAwait(false);
                        if (notVisible && tabRetries < 3)
                        {
                            // iframe загружен, но вкладка не показана: повторяем клик по вкладке и пробуем клик по плееру заново.
                            tabRetries++;
                            playClicks--;
                            masterSeenAttempt = attempt;
                            Diag("player-iframe", $"tab_retry; n={tabRetries}", traceId);
                            await ClickAportTabAsync(lazyPage, traceId).ConfigureAwait(false);
                        }
                    }
                }
            }

            Diag("player-iframe", $"poll finished; last_state={lastState}; tab_clicked={tabClicked}; play_clicks={playClicks}", traceId);
        }
        catch (Exception ex)
        {
            DiagException("player-iframe", ex, traceId);
        }
    }

    async Task ClickAportTabAsync(IPage tabPage, string traceId)
    {
        try
        {
            int paneIndex = await tabPage.EvaluateAsync<int>(@"() => {
                const panes = Array.from(document.querySelectorAll('.tabs-block__content'));
                return panes.findIndex(p => p.querySelector('iframe[src*=""allarknow.online""], iframe[data-src*=""allarknow.online""]'));
            }").ConfigureAwait(false);

            if (paneIndex < 0)
            {
                Diag("player-iframe", "tab_click_skipped; reason=pane_not_found", traceId);
                return;
            }

            await tabPage.Locator(".tabs-block__select span").Nth(paneIndex)
                .ClickAsync(new LocatorClickOptions { Timeout = 2000 }).ConfigureAwait(false);
            Diag("player-iframe", $"tab_click; pane_index={paneIndex}", traceId);
        }
        catch (Exception ex)
        {
            DiagException("player-iframe-tab", ex, traceId);
        }
    }

    // true, если iframe плеера не виден (вкладка не переключилась) - тогда вызывающий повторяет клик по вкладке.
    async Task<bool> ClickAportPlayerAsync(IPage clickPage, int clickNumber, string traceId)
    {
        try
        {
            // Если видео уже играет (первый клик сработал, ждём рекламный таймаут плеера), повторный клик поставил бы паузу.
            string videoState = "frame_missing";
            try
            {
                var aportFrame = clickPage.Frames.FirstOrDefault(f => (f.Url ?? string.Empty).IndexOf("allarknow.online", StringComparison.OrdinalIgnoreCase) >= 0);
                if (aportFrame != null)
                    videoState = await aportFrame.EvaluateAsync<string>("() => { const v = document.querySelector('video'); return v ? (v.paused ? 'paused' : 'playing') : 'no_video'; }").ConfigureAwait(false);
            }
            catch { videoState = "eval_error"; }

            if (videoState == "playing")
            {
                Diag("player-iframe", $"play_click_skipped; n={clickNumber}; reason=already_playing", traceId);
                return false;
            }

            var frameEl = clickPage.Locator("iframe[src*='allarknow.online']").First;
            try { await frameEl.EvaluateAsync("e => e.scrollIntoView({ block: 'center' })").ConfigureAwait(false); } catch { }

            var box = await frameEl.BoundingBoxAsync(new LocatorBoundingBoxOptions { Timeout = 2000 }).ConfigureAwait(false);
            if (box == null || box.Width < 50 || box.Height < 50)
            {
                Diag("player-iframe", $"play_click_skipped; n={clickNumber}; reason=iframe_not_visible; box={(box == null ? "null" : $"{box.Width:0}x{box.Height:0}")}", traceId);
                return true;
            }

            float clickX = box.X + box.Width / 2;
            float clickY = box.Y + box.Height / 2;
            await clickPage.Mouse.ClickAsync(clickX, clickY).ConfigureAwait(false);
            Diag("player-iframe", $"play_click_sent; n={clickNumber}; video_state={videoState}; box={box.Width:0}x{box.Height:0}; at={clickX:0},{clickY:0}", traceId);
            return false;
        }
        catch (Exception ex)
        {
            DiagException("player-iframe-click", ex, traceId);
            return false;
        }
    }

    // Плеер Aport на странице Kinogo лежит в iframe без id="player" (панель вкладки), поэтому ищем его по хосту.
    // Aport слушает window.postMessage с JSON {"api": "..."}; раньше сообщение уходило в несуществующий #player.
    static Task PostToAportPlayerAsync(IPage targetPage, string jsonMessage)
        => targetPage.EvaluateAsync(@"(msg) => {
            const f = document.querySelector('iframe[src*=""allarknow.online""]');
            if (!f || !f.contentWindow) throw new Error('aport iframe not found');
            f.contentWindow.postMessage(msg, '*');
        }", jsonMessage);

    static string AddM3u8Suffix(string url)
    {
        if (string.IsNullOrEmpty(url) || url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
            return url;
        int q = url.IndexOf('?');
        return q < 0 ? url + ".m3u8" : url.Substring(0, q) + ".m3u8" + url.Substring(q);
    }

    static string NormalizeTitleForMatch(string value)
        => new string((value ?? string.Empty).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    // Поиск страницы фильма на kinogo-fun.tv по названию и году (та же страница выдачи, что использует KinogoFix).
    async Task<string> FindKinogoPageByTitle(string title, int year)
    {
        if (string.IsNullOrWhiteSpace(title) || year <= 0)
            return null;

        string memKey = $"mirage:kinogo-search:{title}:{year}";
        if (hybridCache.TryGetValue(memKey, out string cachedPage))
            return string.IsNullOrEmpty(cachedPage) ? null : cachedPage;

        string html = null;
        string searchUrl = $"https://kinogo-fun.tv/search/{Uri.EscapeDataString(title)}";
        try
        {
            await httpHydra.GetSpan(searchUrl, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8"),
                ("referer", "https://kinogo-fun.tv/")
            ),
            spanAction: page => { html = page.ToString(); });
        }
        catch (Exception ex)
        {
            DiagException("kinogo-search", ex);
        }

        var cards = string.IsNullOrEmpty(html)
            ? new List<Match>()
            : Regex.Matches(html, "<article class=\"card d-flex\">(.*?)</article>", RegexOptions.Singleline).Cast<Match>().ToList();
        Diag("kinogo-search", $"response; html_present={!string.IsNullOrEmpty(html)}; html_chars={html?.Length ?? 0}; cards={cards.Count}");

        string link = null;
        int bestMatch = 0;
        string wanted = NormalizeTitleForMatch(title);
        foreach (var card in cards)
        {
            string row = card.Groups[1].Value;
            string href = Regex.Match(row, "<a href=\"(https?://[^/\"]+/[^\"#]+\\.html)\"").Groups[1].Value;
            string name = Regex.Match(row, "<h2[^>]*><a[^>]*>([^<]+)</a>").Groups[1].Value;
            string rowYear = Regex.Match(row, "Год выпуска:</span>\\s*([0-9]{4})").Groups[1].Value;
            if (string.IsNullOrEmpty(href) || string.IsNullOrEmpty(name) || rowYear != year.ToString())
                continue;

            name = HttpUtility.HtmlDecode(name);
            string cleanName = Regex.Replace(name, @"\s*\((?:\d{4}|\d+(?:\s*-\s*\d+)?\s+сезон(?:а|ы|ов)?)\)\s*$", "", RegexOptions.IgnoreCase);
            string normalizedName = NormalizeTitleForMatch(cleanName);
            int match = normalizedName == wanted ? 2 : (normalizedName.Contains(wanted) || wanted.Contains(normalizedName)) ? 1 : 0;
            if (match > bestMatch && TryNormalizeKinogoPageUrl(href, out string normalized))
            {
                bestMatch = match;
                link = normalized;
            }
        }

        hybridCache.Set(memKey, link ?? string.Empty, cacheTime(link != null ? 240 : 2));
        return link;
    }

    static string FindKinogoPageUrl(JToken root)
    {
        if (root is not JContainer container) return null;

        foreach (var value in container.DescendantsAndSelf().OfType<JValue>())
        {
            if (value.Type == JTokenType.String &&
                TryNormalizeKinogoPageUrl(value.Value<string>(), out string absolute))
                return absolute;
        }

        foreach (var property in container.DescendantsAndSelf().OfType<JProperty>())
        {
            if (property.Value.Type != JTokenType.String ||
                !Regex.IsMatch(property.Name, @"url|link|page|slug|href", RegexOptions.IgnoreCase))
                continue;

            string value = property.Value.Value<string>()?.Trim();
            if (string.IsNullOrEmpty(value)) continue;

            try
            {
                string candidate = value.StartsWith("//", StringComparison.Ordinal)
                    ? "https:" + value
                    : value.StartsWith("/", StringComparison.Ordinal) || !Uri.IsWellFormedUriString(value, UriKind.Absolute)
                        ? new Uri(new Uri("https://kinogo-fun.tv/"), value).AbsoluteUri
                        : value;

                if (TryNormalizeKinogoPageUrl(candidate, out string normalized))
                    return normalized;
            }
            catch { }
        }

        return null;
    }

    // качество (2160 или нет), с которым открыт текущий плеер; hls текущего плеера в режиме fMP4; имя init-сегмента
    static int curentQuality;
    static DateTime sessionStartedAt = DateTime.MinValue;
    // Диагностика: последний edge_hash из WS config_update (только в памяти, в лог не пишется) и время его получения.
    static string latestEdgeHash;
    static DateTime latestEdgeHashAt = DateTime.MinValue;
    static string latestEdgePriority = "na";
    static string lastCdnDomain;

    // Диагностика Borth (эксперимент без браузера): первая часть заголовка (SHA-256 отпечаток среды, 64 hex),
    // захваченная из реального запроса браузера. Значение не логируется.
    static string lastBorthG0;
    static DateTime lastBorthG0At;
    // «Следование» за клиентом: браузерный плеер Aport — основной источник сегментов, Mirage лишь перематывает его к позиции клиента.
    const int FollowFarSegments = 4;          // расхождение (в сегментах) между запросом клиента и последним сегментом браузера, после которого перематываем браузер
    const int FollowSeekCooldownMs = 3000;    // не чаще одной «следящей» перемотки за это время
    static readonly ConcurrentDictionary<int, (string path, string tail)> browserSegments = new(); // номер сегмента -> файл кэша браузера (с любого CDN) и хвост имени (-f1-v1-a1), чтобы не перепутать дорожки
    static int lastBrowserSegIndex = -1;
    static int followTargetIndex = -1000;
    static DateTime followSeekAt = DateTime.MinValue;
    static bool followPending;
    // Простой клиента: через IdlePauseSeconds без запросов плеер Aport ставится на паузу (не качает сегменты), на первый запрос клиента возобновляется кликом.
    // Полное закрытие сессии: по сигналу /lite/mirage/stop (выход из плеера в Lampa) или через IdleCloseMinutes без запросов.
    const int IdlePauseSeconds = 60;
    const int IdleCloseMinutes = 30;       // страховка: обычно сессию закрывает /lite/mirage/stop при выходе из плеера в Lampa
    static bool playerIdlePaused;
    // Пауза плеера Aport после первого сегмента отключена: с паузой при свежем edge_hash CDN всё равно блокирует сессию (session_blocked, ~6 мин, лог 20); без паузы блокировок нет.
    const bool PauseAportAfterFirstSegment = false;
    static bool tsFmp4;
    static string tsInit;

    static MirageController()
    {
        Directory.CreateDirectory("cache/mirage");
        CoreInit.conf.WAF.limit_map.Insert(0, new WafLimitRootMap("^/lite/mirage/(trans|ts)/", new WafLimitMap { limit = 1000, second = 1 }));

        timer = new Timer(_ => _ = CleanupIdlePlayerAsync(), null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
    }

    /// <summary>Закрывает сессию плеера и чистит кэш. Вызывать только под playerLifecycleLock.</summary>
    static async Task CloseSessionLockedAsync()
    {
        var idlePage = page;
        var idleBrowser = playerBrowser;
        page = null;
        playerBrowser = null;
        lock (locker) curenthsl = default;
        curentQuality = 0;
        lock (seekLocker) lastSeekAt = DateTime.MinValue;
        MirageResourceCache.Clear();
        resourceFallbackHeaders.Clear();
        resourceFallbackSessionHeaders.Clear();
        resourceFallbackTasks.Clear();
        resourceSeekPositions.Clear();

        try { if (idlePage != null) await idlePage.CloseAsync().ConfigureAwait(false); } catch { }
        try { idleBrowser?.Dispose(); } catch { }
    }

    static async Task CleanupIdlePlayerAsync()
    {
        try
        {
            await playerLifecycleLock.WaitAsync().ConfigureAwait(false);
            try
            {
                bool idle, idlePause = false;
                IPage pausePage = null;
                lock (locker)
                {
                    idle = page != null && DateTime.Now.AddMinutes(-IdleCloseMinutes) > curenthsl.lastreq;
                    if (!idle && page != null && !playerIdlePaused && DateTime.Now.AddSeconds(-IdlePauseSeconds) > curenthsl.lastreq)
                    {
                        playerIdlePaused = true;
                        idlePause = true;
                        pausePage = page;
                    }
                }
                if (idlePause)
                {
                    try
                    {
                        await PostToAportPlayerAsync(pausePage, "{\"api\":\"pause\"}").ConfigureAwait(false);
                        Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][timer][idle] pause sent; after_s={IdlePauseSeconds}");
                    }
                    catch (Exception ex) { Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][timer][idle] pause failed: {ex.GetType().Name}"); }
                }
                if (!idle) return;
                playerIdlePaused = false;

                await CloseSessionLockedAsync().ConfigureAwait(false);
            }
            finally { playerLifecycleLock.Release(); }
        }
        catch { }
    }

    public MirageController() : base(ModInit.conf)
    {
        loadKitInitialization = (j, i, c) =>
        {
            if (j.ContainsKey("m4s"))
                i.m4s = c.m4s;
            return i;
        };
    }

    [HttpGet, Staticache(manually: true)]
    [Route("lite/mirage")]
    async public Task<ActionResult> Index(string orid, string imdb_id, long kinopoisk_id, string title, string original_title, byte serial, string original_language, short year, int t = -1, short s = -1, bool origsource = false, bool rjson = false, bool similar = false)
    {
        var indexTimer = Stopwatch.StartNew();
        string indexStage = "request";
        Diag("index-request", $"start; method={Request.Method}; path={Request.Path}; query_keys={string.Join(",", Request.Query.Keys.OrderBy(k => k))}; serial={serial}; season={s}; translation={t}; rjson_arg={rjson}; similar={similar}; orid_present={!string.IsNullOrEmpty(orid)}; imdb_present={!string.IsNullOrEmpty(imdb_id)}; title_present={!string.IsNullOrEmpty(title)}");
        try
        {    
            if (similar)
            {
                Diag("index-request", "branch=similar-search");
                return await RouteSpiderSearch(title, origsource, rjson);
            }
    
            bool blocked = await IsRequestBlocked(rch: false);
            Diag("index-request", $"blocked={blocked}");
            if (blocked) return badInitMsg;
    
            indexStage = "search";
            Diag("index", $"start; kp={kinopoisk_id}; imdb_present={!string.IsNullOrEmpty(imdb_id)}; year={year}; serial={serial}; season={s}; translation={t}");
            var indexTimerStage = Stopwatch.StartNew();
            var result = await search(orid, imdb_id, kinopoisk_id, title, serial, original_language, year);
            Diag("index", $"search result; category={result.category_id}; data_present={result.data != null}; refresh_proxy={result.refresh_proxy}; elapsed_ms={indexTimerStage.ElapsedMilliseconds}");
            if (result.category_id == 0 || result.data == null)
            {
                Diag("index", $"failed; reason=search_result_empty; category={result.category_id}; data_present={result.data != null}");
                return OnError();
            }
    
            JToken data = result.data;
            string tokenMovie = data["token_movie"] != null ? data.Value<string>("token_movie") : null;
            string sourcePageUrl = FindKinogoPageUrl(data);
            if (string.IsNullOrEmpty(sourcePageUrl))
            {
                // В metadata API нет ссылки на страницу Kinogo (например, "Декстер: Воскрешение") — ищем её поиском по названию.
                sourcePageUrl = await FindKinogoPageByTitle(title, year);
                Diag("index", $"kinogo title search; page_found={!string.IsNullOrEmpty(sourcePageUrl)}");
            }
            if (!string.IsNullOrEmpty(tokenMovie) && !string.IsNullOrEmpty(sourcePageUrl))
                hybridCache.Set($"mirage:source-page:{tokenMovie}", sourcePageUrl, cacheTime(40));
            Diag("index", $"movie metadata received; token_movie_present={!string.IsNullOrEmpty(tokenMovie)}; source_page_present={!string.IsNullOrEmpty(sourcePageUrl)}; source_page_endpoint={SafeEndpoint(sourcePageUrl)}; {SafeSecretValueSummary("token_movie", tokenMovie)}; {SafePostSecretSummary(data.ToString(Formatting.None))}; {SafeDataFieldSummary(data)}");
            indexStage = "iframe";
            var iframeTimer = Stopwatch.StartNew();
            var frame = await iframe(sourcePageUrl);
            string allKeys = frame.all is JObject allObject ? string.Join(",", allObject.Properties().Select(p => p.Name).Take(32)) : "not-object";
            Diag("index", $"iframe result; success={frame.all != null}; active_present={frame.active != null}; all_type={frame.all?.Type.ToString() ?? "null"}; all_keys={allKeys}; elapsed_ms={iframeTimer.ElapsedMilliseconds}");
            if (frame.all == null)
            {
                Diag("index", "failed; reason=iframe_all_missing");
                return OnError();
            }
    
            if (result.category_id is 1 or 3)
            {
                #region Фильм
                indexStage = "movie-template";
                var videos = frame.all["theatrical"].ToObject<Dictionary<string, Dictionary<string, JObject>>>();
                Diag("movie-list", $"source=theatrical; source_count={videos.Count}");
                var mtpl = new MovieTpl(title, original_title, videos.Count);
    
                foreach (var i in videos)
                {
                    var file = i.Value.First().Value;
    
                    string translation = file.Value<string>("translation");
                    string quality = file.Value<string>("quality");
                    long id = file.Value<long>("id");
                    bool uhd = init.m4s ? file.Value<bool>("uhd") : false;
    
                    string link = $"{host}/lite/mirage/video?id_file={id}&token_movie={data.Value<string>("token_movie")}";
                    mtpl.Append(
                        translation,
                        link,
                        "call",
                        accsArgs($"{link.Replace("/video", "/video.m3u8")}&play=true"),
                        voice_name: uhd ? "2160p" : quality,
                        quality: uhd ? "2160p" : ""
                    );
                }
    
                return ContentTplDiagnostic(mtpl, "movie-list");
                #endregion
            }
            else
            {
                #region Сериал
                string defaultargs = $"&orid={orid}&imdb_id={imdb_id}&kinopoisk_id={kinopoisk_id}&title={HttpUtility.UrlEncode(title)}&original_title={HttpUtility.UrlEncode(original_title)}&year={year}&original_language={original_language}";
    
                if (s == -1)
                {
                    indexStage = "season-template";
                    Diag("season-list", $"start; all_type={frame.all.Type}; all_keys={allKeys}");
                    #region Сезоны
                    string q = null;
    
                    try
                    {
                        if (init.m4s)
                            q = frame.active.Value<bool>("uhd") == true ? "2160p" : null;
                    }
                    catch { }
    
                    Dictionary<string, JToken> seasons;
                    if (frame.all["seasons"] != null)
                        seasons = frame.all["seasons"].ToObject<Dictionary<string, JToken>>();
                    else
                        seasons = frame.all.ToObject<Dictionary<string, JToken>>();
    
                    if (seasons.Count == 0)
                    {
                        Diag("season-list", "failed; reason=season_collection_empty");
                                            }
                    Diag("season-list", $"source_count={seasons.Count}; source_keys={string.Join(",", seasons.Keys.Take(32))}");
                    if (seasons.First().Key.StartsWith("t"))
                    {
                        var tpl = new SeasonTpl(q);
    
                        var seasonNumbers = new HashSet<short>();
    
                        foreach (var translation in seasons)
                        {
                            var file = translation.Value["file"];
                            if (file == null)
                                continue;
    
                            foreach (var season in file.ToObject<Dictionary<string, object>>())
                            {
                                if (short.TryParse(season.Key, out short seasonNumber))
                                    seasonNumbers.Add(seasonNumber);
                            }
                        }
    
                        if (!seasonNumbers.Any())
                            seasonNumbers.Add(frame.active.Value<short>("seasons"));
    
                        foreach (short i in seasonNumbers.OrderBy(i => i))
                        {
                            tpl.Append(
                                $"{i} сезон",
                                $"{host}/lite/mirage?rjson={rjson}&s={i}{defaultargs}",
                                i.ToString()
                            );
                        }
    
                        Diag("season-list", $"result=translation-tree; season_count={seasonNumbers.Count}; seasons={string.Join(",", seasonNumbers.OrderBy(x => x))}");
                        return ContentTplDiagnostic(tpl, "season-list");
                    }
                    else
                    {
                        var tpl = new SeasonTpl(q, seasons.Count);
    
                        foreach (var season in seasons)
                        {
                            tpl.Append(
                                $"{season.Key} сезон",
                                $"{host}/lite/mirage?rjson={rjson}&s={season.Key}{defaultargs}",
                                season.Key
                            );
                        }
    
                        return ContentTplDiagnostic(tpl, "season-list");
                    }
                    #endregion
                }
                else
                {
                    indexStage = "episode-template";
                    var vtpl = new VoiceTpl();
                    var etpl = new EpisodeTpl();
                    var voices = new HashSet<int>();
                    string episodeBranch = "unknown";
                    int episodeRecords = 0, episodeMatches = 0, episodeAppended = 0, episodeSkipped = 0;
                    string sArhc = s.ToString();
                    JToken selectedSeason = frame.all[sArhc];
                    Diag("episode-list", $"start; season={s}; translation_requested={t}; season_present={selectedSeason != null}; season_type={selectedSeason?.Type.ToString() ?? "missing"}; all_type={frame.all.Type}; all_keys={allKeys}");
                    if (selectedSeason == null)
                    {
                        Diag("episode-list", $"failed; reason=season_key_missing; season={s}");
                                            }
    
                    if (selectedSeason is JArray)
                    {
                        episodeBranch = "season-array";
                        #region Перевод
                        foreach (var episode in frame.all[sArhc])
                        {
                            foreach (var voice in episode.ToObject<Dictionary<string, JObject>>().Select(i => i.Value))
                            {
                                int id_translation = voice.Value<int>("id_translation");
                                if (voices.Contains(id_translation))
                                    continue;
    
                                voices.Add(id_translation);
    
                                if (t == -1)
                                    t = id_translation;
    
                                vtpl.Append(
                                    voice.Value<string>("translation"),
                                    t == id_translation,
                                    $"{host}/lite/mirage?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                                );
                            }
                        }
                        #endregion
    
                        foreach (var episode in frame.all[sArhc])
                        {
                            episodeRecords++;
                            foreach (var voice in episode.ToObject<Dictionary<string, JObject>>().Select(i => i.Value))
                            {
                                if (voice.Value<int>("id_translation") != t)
                                    continue;
                                episodeMatches++;
    
                                string translation = voice.Value<string>("translation");
                                short e = voice.Value<short>("episode");
    
                                string link = $"{host}/lite/mirage/video?id_file={voice.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
                                string streamlink = accsArgs($"{link.Replace("/video", "/video.m3u8")}&play=true");
    
                                if (e > 0)
                                {
                                    etpl.Append(
                                        $"{e} серия",
                                        title ?? original_title,
                                        s,
                                        e,
                                        link,
                                        "call",
                                        voice_name: translation,
                                        streamlink: streamlink
                                    );
                                    episodeAppended++;
                                }
                                else episodeSkipped++;
                            }
                        }
                    }
                    else if (frame.all.ToObject<Dictionary<string, object>>().First().Key.StartsWith("t"))
                    {
                        episodeBranch = "translation-tree";
                        #region Перевод
                        foreach (var node in frame.all)
                        {
                            if (!node.First["file"].ToObject<Dictionary<string, object>>().ContainsKey(sArhc))
                                continue;
    
                            var voice = node.First["file"].First.First.First.First;
                            int id_translation = voice.Value<int>("id_translation");
                            if (voices.Contains(id_translation))
                                continue;
    
                            voices.Add(id_translation);
    
                            if (t == -1)
                                t = id_translation;
    
                            vtpl.Append(
                                voice.Value<string>("translation"),
                                t == id_translation,
                                $"{host}/lite/mirage?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                            );
                        }
                        #endregion
    
                        foreach (var node in frame.all)
                        {
                            foreach (var season in node.First["file"].ToObject<Dictionary<string, object>>())
                            {
                                if (season.Key != sArhc)
                                    continue;
    
                                if (season.Value is JArray sjar)
                                {
                                    episodeBranch = "translation-tree-array-season";
                                    Diag("episode-list", $"unsupported_shape=translation-season-array; season={s}; item_count={sjar.Count}");
                                }
                                else if (season.Value is JObject sjob)
                                {
                                    foreach (var episode in sjob.ToObject<Dictionary<string, JObject>>())
                                    {
                                        episodeRecords++;
                                        if (episode.Value.Value<int>("id_translation") != t)
                                            continue;
                                        episodeMatches++;
    
                                        string translation = episode.Value.Value<string>("translation");
                                        short e = episode.Value.Value<short>("episode");
    
                                        string link = $"{host}/lite/mirage/video?id_file={episode.Value.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
                                        string streamlink = accsArgs($"{link.Replace("/video", "/video.m3u8")}&play=true");
    
                                        if (e > 0)
                                        {
                                            etpl.Append(
                                                $"{e} серия",
                                                title ?? original_title,
                                                s,
                                                e,
                                                link,
                                                "call",
                                                voice_name: translation,
                                                streamlink: streamlink
                                            );
                                            episodeAppended++;
                                        }
                                        else episodeSkipped++;
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        episodeBranch = "season-object";
                        #region Перевод
                        foreach (var episode in frame.all[sArhc].ToObject<Dictionary<string, Dictionary<string, JObject>>>())
                        {
                            foreach (var voice in episode.Value.Select(i => i.Value))
                            {
                                int id_translation = voice.Value<int>("id_translation");
                                if (voices.Contains(id_translation))
                                    continue;
    
                                voices.Add(id_translation);
    
                                if (t == -1)
                                    t = id_translation;
    
                                vtpl.Append(
                                    voice.Value<string>("translation"),
                                    t == id_translation,
                                    $"{host}/lite/mirage?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                                );
                            }
                        }
                        #endregion
    
                        foreach (var episode in frame.all[sArhc].ToObject<Dictionary<string, Dictionary<string, JObject>>>())
                        {
                            foreach (var voice in episode.Value.Select(i => i.Value))
                            {
                                episodeRecords++;
                                string translation = voice.Value<string>("translation");
                                if (voice.Value<int>("id_translation") != t)
                                    continue;
                                episodeMatches++;
    
                                string link = $"{host}/lite/mirage/video?id_file={voice.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
                                string streamlink = accsArgs($"{link.Replace("/video", "/video.m3u8")}&play=true");
    
                                etpl.Append(
                                    $"{episode.Key} серия",
                                    title ?? original_title,
                                    s,
                                    episode.Key,
                                    link,
                                    "call",
                                    voice_name: translation,
                                    streamlink: streamlink
                                );
                                episodeAppended++;
                            }
                        }
                    }
    
                    etpl.Append(vtpl);
                    var firstEpisode = etpl.data?.FirstOrDefault();
                    Diag("episode-list", $"built; branch={episodeBranch}; season={s}; voices={voices.Count}; selected_translation={t}; records={episodeRecords}; matches={episodeMatches}; appended={episodeAppended}; skipped_invalid_episode={episodeSkipped}; template_count={etpl.Length}; empty={etpl.IsEmpty}; first_method={firstEpisode?.method ?? "none"}; first_url={SafeEndpoint(firstEpisode?.url)}; first_stream={SafeEndpoint(firstEpisode?.stream)}");
                    return ContentTplDiagnostic(etpl, "episode-list");
                }
                #endregion
            }
        
        }
        catch (Exception ex)
        {
            DiagException("index-exception", ex);
            Diag("index", $"failed; stage={indexStage}; elapsed_ms={indexTimer.ElapsedMilliseconds}");
            throw;
        }
    }



    #region Video
    [HttpGet, Staticache(manually: true)]
    [Route("lite/mirage/video")]
    [Route("lite/mirage/video.m3u8")]
    async public Task<ActionResult> Video(long id_file, string token_movie, bool play, int q = 0, string ts = null, string movie_route_test = null)
    {
        string traceId = CaptureTraceId();
        string movieRouteTest = (movie_route_test ?? string.Empty).Trim().ToUpperInvariant();
        if (movieRouteTest.Length > 0 && !new[] { "A", "B", "C" }.Contains(movieRouteTest))
            return BadRequest("movie_route_test must be A, B or C");
        if (movieRouteTest.Length > 0 && init?.debug != true)
            return BadRequest("movie_route_test requires Mirage debug=true");
        Diag("video-request", $"start; method={Request.Method}; path={Request.Path}; query_keys={string.Join(",", Request.Query.Keys.OrderBy(k => k))}; id_file={id_file}; token_movie_present={!string.IsNullOrEmpty(token_movie)}; {SafeSecretValueSummary("token_movie", token_movie)}; play={play}; q={q}; ts_override={ts ?? "default"}; movie_route_test={(movieRouteTest.Length > 0 ? movieRouteTest : "disabled")}");
        bool blocked = await IsRequestBlocked(rch: false);
        Diag("video-request", $"blocked={blocked}");
        if (blocked) return badInitMsg;

        Diag("video", $"start; id_file={id_file}; play={play}; ts_override={ts ?? "default"}");
        bool useTs = UseTs(ts) && await MirageRemux.IsAvailable(init.ffmpeg);
        Diag("video", $"profile; remux_ts={useTs}; uhd={init.m4s && !(useTs && init.remux_maxq > 0 && init.remux_maxq < 2160)}; remux_maxq={init.remux_maxq}");

        // для ТВ с ремаксом просим у плеера не выше 1080p (2160p — AV1, ТВ его не декодирует)
        bool uhd = init.m4s && !(useTs && init.remux_maxq > 0 && init.remux_maxq < 2160);

        // Качества, которые Aport кладёт в hlsSource: 2160/1440 (AV1) предлагаем только там, где разрешён uhd.
        int[] qualities = uhd ? new[] { 2160, 1440, 1080, 720, 480, 360 } : new[] { 1080, 720, 480, 360 };
        // без параметра q поведение прежнее: 2160 при uhd, иначе 1080
        int quality = q > 0 && qualities.Contains(q) ? q : (uhd ? 2160 : 1080);

        if (init.debug)
        {
            string clientUa = Request.Headers["User-Agent"].ToString();
            Console.WriteLine($"Mirage video: remux_ts={useTs} uhd={uhd} UA={clientUa}");
        }

        string hls = null;
        await playerLifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (movieRouteTest.Length == 0 && curenthsl.id_file == id_file && curenthsl.token_movie == token_movie && curentQuality == quality && page != null)
            {
                hls = curenthsl.hls;
                lock (locker) curenthsl.lastreq = DateTime.Now;
                Diag("video", "reusing cached player session");
            }
            else
            {
                Diag("video", "starting Playwright player");
                if (!hybridCache.TryGetValue($"mirage:source-page:{token_movie}", out string sourcePageUrl) ||
                    !TryNormalizeKinogoPageUrl(sourcePageUrl, out sourcePageUrl))
                {
                    Diag("video", "failed: Kinogo source page URL is missing from metadata cache");
                    return OnError();
                }
                lastCdnDomain = null;
                browserSegments.Clear(); lastBrowserSegIndex = -1; followTargetIndex = -1000; followSeekAt = DateTime.MinValue; followPending = false; playerIdlePaused = false;
                latestEdgeHash = null; // edge_hash принадлежит конкретной WS-сессии: старый для новой сессии не подходит
                latestEdgeHashAt = DateTime.MinValue;
                hls = await goMovie(sourcePageUrl, id_file, quality, traceId, movieRouteTest);
                if (hls == null) { Diag("video", "failed: player did not capture HLS"); return OnError(); }
                Diag("video", "player returned HLS");

                lock (locker)
                    curenthsl = (hls, id_file, token_movie, 0, DateTime.Now);
                curentQuality = quality;
                sessionStartedAt = DateTime.Now;
            }
        }
        finally { playerLifecycleLock.Release(); }

        if (useTs)
            hls = hls.Replace("/lite/mirage/trans/", "/lite/mirage/ts/");

        if (play)
            return Redirect(hls);

        // Lampa выбирает hls.js только если в ссылке есть ".m3u8"; без суффикса встроенный плеер идёт через нативный <video src>,
        // который ломается на перемотке (консоль Lampa: "no supported source was found"). Суффикс маршрутом обрабатывается как тот же ресурс.
        string playUrl = AddM3u8Suffix(hls);

        // Меню качества Lampa: текущее качество играет сразу (сессия уже запущена), остальные - ссылки с q=..., которые запускают плеер заново.
        // Lampa сама выбирает пункт по настройке "Качество по умолчанию" (Настройки -> Плеер).
        var streamquality = new StreamQualityTpl(qualities.Length);
        foreach (int qv in qualities)
        {
            string qlink = qv == quality
                ? playUrl
                : accsArgs($"{host}/lite/mirage/video.m3u8?id_file={id_file}&token_movie={token_movie}&q={qv}&play=true");
            streamquality.Append(qlink, $"{qv}p");
        }

        return ContentTo(VideoTpl.ToJson(
            "play",
            playUrl,
            "auto",
            streamquality: streamquality,
            vast: init.vast,
            httpContext: HttpContext
        ));
    }

    #region cache helpers
    static string ResourceAuthority(string resourceUrl)
    {
        try { return new Uri(resourceUrl).GetLeftPart(UriPartial.Authority); }
        catch { return null; }
    }

    static int RememberResourceRequestHeaders(string resourceId, string resourceUrl, IReadOnlyDictionary<string, string> source)
    {
        if (string.IsNullOrEmpty(resourceId) || source == null)
            return 0;

        var safe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string[] allowed = { "accept", "accept-language", "authorization", "authorizations", "accepts-controls", "cache-control", "pragma", "priority", "origin", "referer", "sec-ch-ua", "sec-ch-ua-mobile", "sec-ch-ua-platform", "sec-fetch-dest", "sec-fetch-mode", "sec-fetch-site", "sec-fetch-user", "user-agent" };
        foreach (string name in allowed)
        {
            string value = source.FirstOrDefault(h => h.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
            if (!string.IsNullOrWhiteSpace(value))
                safe[name] = value;
        }

        if (safe.Count > 0)
        {
            resourceFallbackHeaders.AddOrUpdate(resourceId, safe, (_, current) =>
            {
                var merged = new Dictionary<string, string>(current, StringComparer.OrdinalIgnoreCase);
                foreach (var header in safe)
                    merged[header.Key] = header.Value;
                return merged;
            });
        }

        var session = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Сегменты, которые плеер ещё не запрашивал, получают заголовки только из сессии:
        // передаём все разрешённые, включая user-agent, чтобы fallback совпадал с запросом плеера.
        foreach (var header in safe)
            session[header.Key] = header.Value;

        string authority = ResourceAuthority(resourceUrl);
        if (session.Count > 0 && !string.IsNullOrEmpty(authority))
        {
            resourceFallbackSessionHeaders.AddOrUpdate(authority, session, (_, current) =>
            {
                var merged = new Dictionary<string, string>(current, StringComparer.OrdinalIgnoreCase);
                foreach (var header in session)
                    merged[header.Key] = header.Value;
                return merged;
            });
        }

        return safe.Count;
    }

    static bool TryGetFallbackHeaders(MirageResourceCache.Resource resource, out Dictionary<string, string> headers, out string source)
    {
        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> remembered = null;
        bool resourceHeaders = resource != null && resourceFallbackHeaders.TryGetValue(resource.Id, out remembered);
        if (resourceHeaders)
            foreach (var header in remembered)
                headers[header.Key] = header.Value;

        string authority = ResourceAuthority(resource?.Url);
        Dictionary<string, string> session = null;
        bool sessionHeaders = !string.IsNullOrEmpty(authority) && resourceFallbackSessionHeaders.TryGetValue(authority, out session);
        if (sessionHeaders)
            foreach (var header in session)
                if (!headers.ContainsKey(header.Key))
                    headers[header.Key] = header.Value;

        source = resourceHeaders && sessionHeaders ? "resource+session" :
            resourceHeaders ? "resource" : sessionHeaders ? "session" : "none";
        return headers.Count > 0;
    }

    static bool HasFallbackContext(MirageResourceCache.Resource resource)
    {
        TryGetFallbackHeaders(resource, out var headers, out _);
        bool hasOrigin = headers.ContainsKey("origin");
        if (resource?.Extension == ".m4s")
            return hasOrigin && headers.ContainsKey("referer");
        if (IsPlaylist(resource) || resource?.Extension == ".mp4")
            return hasOrigin;
        return headers.Count > 0;
    }

    static bool TryReserveSeek(int seek, out bool retry)
    {
        lock (locker)
        {
            retry = curenthsl.lastseek == seek;
            lock (seekLocker)
            {
                if (retry && DateTime.UtcNow - lastSeekAt < TimeSpan.FromSeconds(8))
                    return false;

                curenthsl.lastseek = seek;
                lastSeekAt = DateTime.UtcNow;
                return true;
            }
        }
    }

    /// <summary>
    /// Ждёт своей очереди на прямую загрузку (не чаще раза в FallbackMinIntervalMs). Слот занимается только в момент старта,
    /// поэтому запрос, который клиент уже отменил (перемотка на ТВ шлёт серию запросов подряд), слот не расходует.
    /// false - клиент отключился, загружать не нужно.
    /// </summary>
    async Task<bool> WaitFallbackSlotAsync(string resourceId, string traceId, CancellationToken ct)
    {
        // Загрузка этого ресурса уже идёт - новый запрос просто присоединится к ней.
        if (resourceFallbackTasks.ContainsKey(resourceId))
            return !ct.IsCancellationRequested;

        bool logged = false;
        while (true)
        {
            if (ct.IsCancellationRequested)
                return false;

            TimeSpan wait;
            lock (fallbackRateLock)
            {
                var now = DateTime.UtcNow;
                if (fallbackNextAllowed <= now)
                {
                    fallbackNextAllowed = now.AddMilliseconds(FallbackMinIntervalMs);
                    return true;
                }
                wait = fallbackNextAllowed - now;
            }

            if (!logged)
            {
                logged = true;
                Diag("cache-fallback", $"throttle; resource={resourceId}; wait_ms={(int)wait.TotalMilliseconds}", traceId);
            }

            try { await Task.Delay(wait, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return false; }
        }
    }

    async Task<bool> TryDownloadResource(MirageResourceCache.Resource resource, string reason, string traceId, IPage sourcePage)
    {
        if (resource == null)
            return false;
        if (System.IO.File.Exists(resource.CachePath))
            return true;

        var attempt = resourceFallbackTasks.GetOrAdd(
            resource.Id,
            _ => new Lazy<Task<bool>>(
                () => DownloadResourceFallback(resource, reason, traceId, sourcePage),
                LazyThreadSafetyMode.ExecutionAndPublication));

        bool success = await attempt.Value.ConfigureAwait(false);
        if (!success)
        {
            // Remove only this completed failed task. A later request may have fresher
            // browser headers and must be allowed to retry the upstream GET.
            ((ICollection<KeyValuePair<string, Lazy<Task<bool>>>>)resourceFallbackTasks)
                .Remove(new KeyValuePair<string, Lazy<Task<bool>>>(resource.Id, attempt));
        }
        return success;
    }

    async Task<bool> DownloadResourceFallback(MirageResourceCache.Resource resource, string reason, string traceId, IPage sourcePage)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            if (System.IO.File.Exists(resource.CachePath))
                return true;

            if (sourcePage == null || !ReferenceEquals(page, sourcePage))
            {
                Diag("cache-fallback", $"failed; resource={resource.Id}; reason={(sourcePage == null ? "page_unavailable" : "stale_player_session")}; trigger={reason}", traceId);
                return false;
            }
            var currentPage = sourcePage;
            if (currentPage == null)
            {
                Diag("cache-fallback", $"failed; resource={resource.Id}; reason=page_unavailable; trigger={reason}", traceId);
                return false;
            }

            TryGetFallbackHeaders(resource, out var headers, out string headerSource);
            // Для сегментов Aport ждёт в Accepts-Controls самый свежий edge_hash из WS config_update (в HAR и в логах совпадает 100%);
            // захваченное значение устаревает, если браузер не запрашивает новые сегменты. Для .m3u8 (значение из pnc) ничего не меняем.
            string edgeOverride = "skipped";
            try
            {
                string edge = latestEdgeHash;
                bool isManifest = resource.Url != null && Regex.IsMatch(resource.Url.Split('?')[0], @"\.m3u8$", RegexOptions.IgnoreCase);
                if (isManifest) edgeOverride = "manifest";
                else if (string.IsNullOrEmpty(edge)) edgeOverride = "no_edge_hash";
                else if ((DateTime.Now - latestEdgeHashAt).TotalSeconds > 180) edgeOverride = "edge_hash_too_old";
                else
                {
                    bool same = headers.TryGetValue("accepts-controls", out var oldAc) && string.Equals(oldAc, edge, StringComparison.Ordinal);
                    headers["accepts-controls"] = edge;
                    edgeOverride = same ? "same" : "replaced";
                }
            }
            catch { edgeOverride = "error"; }
            Diag("cache-fallback", $"start; resource={resource.Id}; trigger={reason}; header_source={headerSource}; edge_override={edgeOverride}; forwarded_headers={string.Join(",", headers.Keys)}", traceId);
            var response = await currentPage.Context.APIRequest.GetAsync(
                resource.Url,
                new APIRequestContextOptions
                {
                    Headers = headers,
                    Timeout = 10000
                }).ConfigureAwait(false);

            try
            {
                if (response.Status != 200)
                {
                    string xvd = response.Headers.TryGetValue("x-vd", out var xv) ? xv : "none";
                    Diag("cache-fallback", $"failed; resource={resource.Id}; result=http_status; status={response.Status}; x_vd={xvd}; session_age_s={(sessionStartedAt == DateTime.MinValue ? -1 : (int)(DateTime.Now - sessionStartedAt).TotalSeconds)}; elapsed_ms={sw.ElapsedMilliseconds}", traceId);
                    if (response.Status == 403 && (string.Equals(xvd, "session_blocked", StringComparison.OrdinalIgnoreCase) || string.Equals(xvd, "stream_token_invalid", StringComparison.OrdinalIgnoreCase)))
                    {
                        // Сессия заблокирована на стороне CDN: следующий /video не должен переиспользовать её, а создаёт новую.
                        curentQuality = 0;
                        Diag("player-session", $"invalidated; reason={xvd}", traceId);
                    }
                    return false;
                }

                byte[] body = await response.BodyAsync().ConfigureAwait(false);
                if (body == null || body.Length < 8)
                {
                    Diag("cache-fallback", $"failed; resource={resource.Id}; result=empty_or_short_body; bytes={body?.Length ?? 0}; elapsed_ms={sw.ElapsedMilliseconds}", traceId);
                    return false;
                }

                string responseType = response.Headers.TryGetValue("content-type", out var ct) ? ct : string.Empty;
                bool valid;
                if (IsPlaylist(resource))
                    valid = Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 16)).StartsWith("#EXTM3U", StringComparison.Ordinal);
                else if (resource.Extension == ".ts" || resource.Extension == ".m4s" ||
                    (resource.ContentType ?? string.Empty).Contains("video/mp2t", StringComparison.OrdinalIgnoreCase) ||
                    (resource.ContentType ?? string.Empty).Contains("video/iso.segment", StringComparison.OrdinalIgnoreCase))
                    valid = LooksLikeMediaPayload(body, out _, out _);
                else
                    valid = !responseType.Contains("text/html", StringComparison.OrdinalIgnoreCase);

                if (valid && !IsPlaylist(resource) &&
                    LooksLikeMediaPayload(body, out bool detectedPlaylist, out string detectedType))
                {
                    if (detectedPlaylist || detectedType == "video/iso.segment" || detectedType == "video/MP2T")
                        resource.ContentType = detectedType;
                }

                if (!valid)
                {
                    Diag("cache-fallback", $"failed; resource={resource.Id}; result=body_validation_failed; content_type={responseType}; bytes={body.Length}; elapsed_ms={sw.ElapsedMilliseconds}", traceId);
                    return false;
                }

                if (string.IsNullOrWhiteSpace(resource.ContentType) && !string.IsNullOrWhiteSpace(responseType))
                    resource.ContentType = responseType;

                MirageResourceCache.Save(resource, body);
                Diag("cache-fallback", $"success; resource={resource.Id}; status={response.Status}; bytes={body.Length}; elapsed_ms={sw.ElapsedMilliseconds}", traceId);
                return true;
            }
            finally
            {
                try { await response.DisposeAsync().ConfigureAwait(false); }
                catch { }
            }
        }
        catch (Exception ex)
        {
            DiagException("cache-fallback", ex, traceId);
            Diag("cache-fallback", $"failed; resource={resource.Id}; result=exception; elapsed_ms={sw.ElapsedMilliseconds}", traceId);
            return false;
        }
    }

    /// <summary>Ждёт появления ресурса, захваченного Playwright, при необходимости перематывая плеер.</summary>
    async Task<string> WaitCacheFile(string resourceId, CancellationToken ct = default)
    {
        lock (locker) curenthsl.lastreq = DateTime.Now;
        bool resumeFromIdle;
        lock (locker) { resumeFromIdle = playerIdlePaused; playerIdlePaused = false; }
        if (resumeFromIdle && page != null)
        {
            try
            {
                bool notVisible = await ClickAportPlayerAsync(page, 0, CaptureTraceId()).ConfigureAwait(false);
                Diag("idle-resume", $"click_done; iframe_not_visible={notVisible}");
            }
            catch (Exception ex) { DiagException("idle-resume", ex); }
        }
        var sw = Stopwatch.StartNew();
        IPage resourcePage = page;
        if (!MirageResourceCache.TryGet(resourceId, out var resource))
        {
            Diag("cache-wait", $"resource={resourceId}; result=unknown_resource_id; elapsed_ms={sw.ElapsedMilliseconds}");
            return null;
        }
        if (!ReferenceEquals(page, resourcePage))
        {
            Diag("cache-wait", $"resource={resourceId}; result=stale_player_session; elapsed_ms={sw.ElapsedMilliseconds}");
            return null;
        }
        string path = resource.CachePath;
        string name = Path.GetFileName(new Uri(resource.Url).AbsolutePath);
        int.TryParse(Regex.Match(name, "seg-([0-9]+)").Groups[1].Value, out int indexSeg);
        bool initialHit = System.IO.File.Exists(path);
        Diag("cache-wait", $"resource={resourceId}; result={(initialHit ? "cache_hit" : "cache_miss")}; type={resource.ContentType}; extension={resource.Extension}; segment_index={indexSeg}");
        // Тот же сегмент (по номеру), уже скачанный браузером с другого CDN или по другому адресу, - берём его, а не качаем заново.
        if (!initialHit && TryGetBrowserSegment(resource, indexSeg, out var browserPath))
        {
            Diag("cache-wait", $"resource={resourceId}; result=available_by_index; segment_index={indexSeg}; elapsed_ms={sw.ElapsedMilliseconds}");
            return browserPath;
        }
        // Следование: если клиент просит место далеко от того, что качает браузер, перематываем браузер туда (он дальше качает вперёд сам).
        if (!initialHit && indexSeg > 0 && string.Equals(resource.Extension, ".m4s", StringComparison.OrdinalIgnoreCase) &&
            resourceSeekPositions.TryGetValue(resourceId, out int followSeek) && followSeek > 0 && resourcePage != null)
        {
            int browserIdx = lastBrowserSegIndex;
            bool far = browserIdx < 0 || Math.Abs(indexSeg - browserIdx) > FollowFarSegments;
            bool alreadyHeaded, cooldown;
            lock (seekLocker)
            {
                alreadyHeaded = DateTime.UtcNow - followSeekAt < TimeSpan.FromSeconds(20) && Math.Abs(indexSeg - followTargetIndex) <= 8;
                cooldown = DateTime.UtcNow - followSeekAt < TimeSpan.FromMilliseconds(FollowSeekCooldownMs);
                if (far && !alreadyHeaded && !cooldown)
                {
                    followSeekAt = DateTime.UtcNow;
                    followTargetIndex = indexSeg;
                    followPending = true;
                }
                else far = false;
            }
            if (far)
            {
                Diag("follow-seek", $"request; resource={resourceId}; client_index={indexSeg}; browser_index={browserIdx}; seek_seconds={followSeek}");
                try
                {
                    await PostToAportPlayerAsync(resourcePage, "{\"api\":\"seek\",\"value\":" + followSeek + "}");
                    Diag("follow-seek", $"sent; resource={resourceId}; seek_seconds={followSeek}");
                }
                catch (Exception ex) { DiagException("follow-seek", ex); }
            }
        }
        var timeout = TimeSpan.FromSeconds(20);
        int seekAttempts = 0;
        bool fallbackAttempted = false;
        bool fallbackStartedWithoutHeaders = false;
        bool fallbackRetriedWithHeaders = false;
        while (!System.IO.File.Exists(path) && sw.Elapsed < timeout)
        {
            // Браузер мог скачать этот номер уже после начала ожидания (например, после перемотки или смены CDN).
            if (TryGetBrowserSegment(resource, indexSeg, out var lateBrowserPath))
            {
                Diag("cache-wait", $"resource={resourceId}; result=available_by_index; segment_index={indexSeg}; elapsed_ms={sw.ElapsedMilliseconds}; late=true");
                return lateBrowserPath;
            }
            if (ct.IsCancellationRequested)
            {
                Diag("cache-wait", $"resource={resourceId}; result=client_aborted; elapsed_ms={sw.ElapsedMilliseconds}");
                return null;
            }
            if (!ReferenceEquals(page, resourcePage))
            {
                Diag("cache-wait", $"resource={resourceId}; result=stale_player_session; elapsed_ms={sw.ElapsedMilliseconds}");
                return null;
            }
            if (!fallbackAttempted)
            {
                fallbackAttempted = true;
                // даём браузеру 300 мс самому положить сегмент в кэш, потом качаем напрямую (было 1 с)
                if (sw.Elapsed < TimeSpan.FromMilliseconds(300))
                    await Task.Delay(TimeSpan.FromMilliseconds(300) - sw.Elapsed).ConfigureAwait(false);

                fallbackStartedWithoutHeaders = !HasFallbackContext(resource);
                if (!await WaitFallbackSlotAsync(resourceId, CaptureTraceId(), ct).ConfigureAwait(false))
                {
                    Diag("cache-wait", $"resource={resourceId}; result=client_aborted; elapsed_ms={sw.ElapsedMilliseconds}");
                    return null;
                }
                if (await TryDownloadResource(resource, "cache_miss", CaptureTraceId(), resourcePage).ConfigureAwait(false))
                    break;
            }

            // The first fallback can race the browser's upstream request. If that
            // request later supplies its headers, retry once within this same wait.
            if (fallbackStartedWithoutHeaders && !fallbackRetriedWithHeaders &&
                HasFallbackContext(resource))
            {
                fallbackRetriedWithHeaders = true;
                Diag("cache-fallback", $"retry; resource={resourceId}; trigger=headers_became_available");
                if (!await WaitFallbackSlotAsync(resourceId, CaptureTraceId(), ct).ConfigureAwait(false))
                {
                    Diag("cache-wait", $"resource={resourceId}; result=client_aborted; elapsed_ms={sw.ElapsedMilliseconds}");
                    return null;
                }
                if (await TryDownloadResource(resource, "headers_became_available", CaptureTraceId(), resourcePage).ConfigureAwait(false))
                    break;
            }

            if (resourceSeekPositions.TryGetValue(resourceId, out int seek))
            {
                bool retrySeek = false;
                bool shouldSeek = seek > 0 && resourcePage != null && ReferenceEquals(page, resourcePage) && TryReserveSeek(seek, out retrySeek);
                if (shouldSeek)
                {
                    seekAttempts++;
                    Diag("cache-seek", $"resource={resourceId}; decision=request; segment_index={indexSeg}; seek_seconds={seek}; timing_source=extinf; retry={retrySeek}; attempt={seekAttempts}");
                    try
                    {
                        await PostToAportPlayerAsync(resourcePage, "{\"api\":\"seek\",\"value\":" + seek + "}");
                        Diag("cache-seek", $"resource={resourceId}; result=sent; seek_seconds={seek}");
                    }
                    catch (Exception ex) { DiagException("cache-seek", ex); }
                }
                else if (seek > 0)
                    Diag("cache-seek", $"resource={resourceId}; decision=skipped; segment_index={indexSeg}; seek_seconds={seek}; timing_source=extinf; retry_cooldown_active={curenthsl.lastseek == seek}; page_available={page != null}");
                await Task.Delay(seek > 0 ? 4_000 : 250);
            }
            else
            {
                Diag("cache-seek", $"resource={resourceId}; decision=skipped; reason=playlist_timing_unavailable; segment_index={indexSeg}");
                await Task.Delay(250);
            }
        }
        bool exists = System.IO.File.Exists(path);
        long bytes = exists ? new FileInfo(path).Length : 0;
        Diag("cache-wait", $"resource={resourceId}; result={(exists ? "available" : "timeout")}; elapsed_ms={sw.ElapsedMilliseconds}; bytes={bytes}; seek_attempts={seekAttempts}");
        return exists ? path : null;
    }

    static string SegmentTail(string url)
    {
        try { return Regex.Replace(Path.GetFileNameWithoutExtension(new Uri(url).AbsolutePath), @"^seg-[0-9]+", string.Empty); }
        catch { return string.Empty; }
    }

    /// <summary>Тот же сегмент (по номеру и хвосту имени), уже скачанный браузером, в том числе с другого CDN.</summary>
    static bool TryGetBrowserSegment(MirageResourceCache.Resource resource, int indexSeg, out string path)
    {
        path = null;
        if (indexSeg <= 0 || !string.Equals(resource.Extension, ".m4s", StringComparison.OrdinalIgnoreCase)) return false;
        if (!browserSegments.TryGetValue(indexSeg, out var entry) || !System.IO.File.Exists(entry.path)) return false;
        if (!string.Equals(entry.tail, SegmentTail(resource.Url), StringComparison.Ordinal)) return false;
        path = entry.path;
        return true;
    }

    /// <summary>Файл мог быть ещё открыт на запись Playwright — повторяем чтение.</summary>
    async static Task<byte[]> ReadBytesRetry(string path)
    {
        for (int i = 0; i < 40; i++)
        {
            try
            {
                return await System.IO.File.ReadAllBytesAsync(path).ConfigureAwait(false);
            }
            catch (IOException)
            {
                await Task.Delay(250).ConfigureAwait(false);
            }
        }

        return null;
    }
    #endregion

    /// <summary>Клиентский плагин Lampa: сообщает серверу о выходе из плеера, чтобы закрыть сессию сразу.</summary>
    [HttpGet]
    [AllowAnonymous]
    [Route("mirage.js")]
    [Route("mirage/js/{token}")]
    public ActionResult MirageJs(string token)
    {
        string plugin = FileCache.ReadAllText($"{ModInit.modpath}/plugin.js", "mirage.js")
            .Replace("{localhost}", host);

        return ContentTo(plugin, "application/javascript; charset=utf-8");
    }

    /// <summary>Вызывается плагином при закрытии плеера в Lampa (не при паузе): закрывает браузерную сессию.</summary>
    [HttpGet]
    [HttpPost]
    [AllowAnonymous]
    [Route("lite/mirage/stop")]
    async public Task<ActionResult> Stop()
    {
        // Если сейчас создаётся новая сессия (например, автопереход на следующую серию: destroy старого плеера и /video нового идут почти одновременно),
        // сигнал выхода относится к старой сессии и не должен закрыть новую.
        if (!await playerLifecycleLock.WaitAsync(0).ConfigureAwait(false))
        {
            Diag("stop", "skipped; reason=session_start_in_progress");
            return ContentTo("{\"ok\":true,\"skipped\":true}");
        }

        bool closed = false;
        try
        {
            if (page != null && (sessionStartedAt == DateTime.MinValue || DateTime.Now - sessionStartedAt > TimeSpan.FromSeconds(3)))
            {
                await CloseSessionLockedAsync().ConfigureAwait(false);
                closed = true;
            }
        }
        finally { playerLifecycleLock.Release(); }

        Diag("stop", $"client_exit; session_closed={closed}");
        return ContentTo("{\"ok\":true}");
    }

    [HttpGet]
    [AllowAnonymous]
    [Route("lite/mirage/trans/{resourceId}")]
    [Route("lite/mirage/trans/{resourceId}.m3u8")]
    async public Task<ActionResult> Trans(string resourceId)
    {
        var requestTimer = Stopwatch.StartNew();
        Diag("local-trans", $"request; resource={resourceId}");
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;
        if (!MirageResourceCache.TryGet(resourceId, out var resource))
        {
            Diag("local-trans", $"result=404; reason=unknown_resource_id; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return NotFound();
        }
        string path = await WaitCacheFile(resourceId, HttpContext.RequestAborted);
        if (path == null)
        {
            Diag("local-trans", $"result=404; reason=cache_file_unavailable; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return NotFound();
        }
        byte[] data = await ReadBytesRetry(path);
        if (data == null)
        {
            Diag("local-trans", $"result=502; reason=cache_read_failed; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return StatusCode(502);
        }
        if (IsPlaylist(resource))
        {
            Diag("local-trans", $"result=200; kind=playlist; resource={resourceId}; bytes={data.Length}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return Content(RewritePlaylist(Encoding.UTF8.GetString(data), resource.Url, false), "application/vnd.apple.mpegurl");
        }
        Diag("local-trans", $"result=200; kind=media; resource={resourceId}; content_type={ResourceContentType(resource)}; bytes={data.Length}; range_requested={Request.Headers.ContainsKey("Range")}; range='{Request.Headers["Range"]}'; elapsed_ms={requestTimer.ElapsedMilliseconds}");
        return File(data, ResourceContentType(resource), enableRangeProcessing: true);
    }
    
    #endregion

    #region TS remux
    bool UseTs(string ts)
    {
        if (string.Equals(ts, "false", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(ts, "true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!init.remux_ts)
            return false;
        if (string.IsNullOrEmpty(init.remux_ua))
            return true;
        return Regex.IsMatch(Request.Headers["User-Agent"].ToString(), init.remux_ua, RegexOptions.IgnoreCase);
    }

    static int HeightOf(string inf)
    {
        var m = Regex.Match(inf, @"RESOLUTION=\d+x(\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    static bool IsPlaylist(MirageResourceCache.Resource resource)
    {
        string type = resource?.ContentType ?? string.Empty;
        return resource?.Extension == ".m3u8" ||
            type.Contains("mpegurl", StringComparison.OrdinalIgnoreCase);
    }

    static string ResourceContentType(MirageResourceCache.Resource resource)
    {
        string type = resource?.ContentType?.Split(';')[0].Trim();
        if (!string.IsNullOrEmpty(type) && type != "application/octet-stream")
            return type;
        return resource?.Extension switch
        {
            ".m3u8" or ".m3u" => "application/vnd.apple.mpegurl",
            ".m4s" => "video/iso.segment",
            ".mp4" => "video/mp4",
            ".ts" => "video/MP2T",
            ".aac" => "audio/aac",
            ".mp3" => "audio/mpeg",
            _ => "application/octet-stream"
        };
    }

    string LocalResourceUri(string reference, string baseUrl, bool tsMode)
    {
        if (string.IsNullOrWhiteSpace(reference) ||
            reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            reference.StartsWith("skd:", StringComparison.OrdinalIgnoreCase))
            return reference;
        try
        {
            var absolute = new Uri(new Uri(baseUrl), reference);
            var resource = MirageResourceCache.Register(absolute.AbsoluteUri);
            if (resource == null)
                return reference;
            return tsMode
                ? $"{host}/lite/mirage/ts/{resource.Id}"
                : $"{host}/lite/mirage/trans/{resource.Id}";
        }
        catch { return reference; }
    }

    /// <summary>Master playlist: фильтрует доступные варианты и сохраняет идентичность upstream URI.</summary>
    string FilterMaster(string text, string playlistUrl, bool tsMode)
    {
        var header = new List<string>();
        var variants = new List<(string inf, MirageResourceCache.Resource resource)>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith("#EXT-X-I-FRAME"))
                continue;
            if (line.StartsWith("#EXT-X-STREAM-INF"))
            {
                string uri = null;
                while (++i < lines.Length)
                {
                    string next = lines[i].TrimEnd('\r');
                    if (next.Length > 0 && next[0] != '#')
                    {
                        uri = next;
                        break;
                    }
                }
                if (uri != null)
                {
                    try
                    {
                        var absolute = new Uri(new Uri(playlistUrl), uri);
                        var resource = MirageResourceCache.Register(absolute.AbsoluteUri);
                        if (resource != null)
                            variants.Add((line, resource));
                    }
                    catch { }
                }
                continue;
            }
            header.Add(Regex.Replace(line, @"(?i)(URI="")([^""]+)("")",
                m => m.Groups[1].Value + LocalResourceUri(m.Groups[2].Value, playlistUrl, tsMode) + m.Groups[3].Value));
        }

        var keep = variants.Where(v => MirageResourceCache.IsCached(v.resource)).ToList();
        if (keep.Count == 0 && init.remux_maxq > 0)
            keep = variants.Where(v => HeightOf(v.inf) is var h && (h == 0 || h <= init.remux_maxq)).ToList();
        if (keep.Count == 0)
            keep = variants;

        var sb = new StringBuilder();
        foreach (string h in header)
            sb.Append(h).Append('\n');
        foreach (var v in keep)
        {
            string local = tsMode
                ? $"{host}/lite/mirage/ts/{v.resource.Id}"
                : $"{host}/lite/mirage/trans/{v.resource.Id}";
            sb.Append(v.inf).Append('\n').Append(local).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Переписывает URI строк и URI-атрибуты HLS на локальные resource IDs.</summary>
    string RewritePlaylist(string text, string playlistUrl, bool tsMode)
    {
        if (text.Contains("#EXT-X-STREAM-INF", StringComparison.Ordinal))
            return FilterMaster(text, playlistUrl, tsMode);

        var map = Regex.Match(text, @"#EXT-X-MAP:[^\n]*URI=""([^""]+)""");
        bool canRemux = tsMode && map.Success &&
            !text.Contains("#EXT-X-BYTERANGE", StringComparison.Ordinal) &&
            !Regex.IsMatch(text, "#EXT-X-KEY:(?!METHOD=NONE)");

        tsFmp4 = canRemux;
        tsInit = null;
        // Unsupported fMP4 cases (encryption/byte ranges) must remain on the byte-preserving route.
        bool routeThroughTs = tsMode && (!map.Success || canRemux);
        var sb = new StringBuilder();
        var mediaSequenceMatch = Regex.Match(text, @"(?m)^#EXT-X-MEDIA-SEQUENCE:(\d+)");
        bool isVod = Regex.IsMatch(text, @"(?m)^#EXT-X-PLAYLIST-TYPE:VOD\s*$");
        bool hasByteRanges = text.Contains("#EXT-X-BYTERANGE", StringComparison.Ordinal);
        bool timingOriginKnown = isVod || !mediaSequenceMatch.Success ||
            (long.TryParse(mediaSequenceMatch.Groups[1].Value, out long mediaSequence) && mediaSequence == 0);
        bool canMapSeekTiming = timingOriginKnown && !hasByteRanges;
        bool timingValid = canMapSeekTiming;
        double elapsedSeconds = 0;
        double? pendingDuration = null;

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');

            if (line.StartsWith("#EXTINF:", StringComparison.Ordinal))
            {
                string durationText = line.Substring(8);
                int comma = durationText.IndexOf(',');
                if (comma >= 0)
                    durationText = durationText.Substring(0, comma);

                bool validDuration = double.TryParse(
                    durationText,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out double duration) && duration > 0;
                pendingDuration = validDuration ? duration : (double?)null;
                if (!validDuration)
                    timingValid = false;
            }
            if (canRemux && line.StartsWith("#EXT-X-MAP"))
            {
                var mm = Regex.Match(line, @"URI=""([^""]+)""");
                if (mm.Success)
                {
                    string local = LocalResourceUri(mm.Groups[1].Value, playlistUrl, true);
                    tsInit = local.Substring(local.LastIndexOf('/') + 1);
                }
                continue;
            }
            if (line.StartsWith("#EXT-X-VERSION") && canRemux)
            {
                sb.Append("#EXT-X-VERSION:3\n");
                continue;
            }
            if (line.StartsWith("#"))
            {
                line = Regex.Replace(line, @"(?i)(URI="")([^""]+)("")",
                    m => m.Groups[1].Value + LocalResourceUri(m.Groups[2].Value, playlistUrl, routeThroughTs) + m.Groups[3].Value);
            }
            else if (line.Length > 0)
            {
                string local = LocalResourceUri(line, playlistUrl, routeThroughTs);
                if (pendingDuration.HasValue)
                {
                    var resourceMatch = Regex.Match(local, @"/lite/mirage/(?:ts|trans)/([^/?#]+)$");
                    if (resourceMatch.Success && timingValid)
                    {
                        double prerollSeconds = Math.Min(4.0, pendingDuration.Value);
                        int seek = Math.Max(0, (int)Math.Floor(elapsedSeconds - prerollSeconds));
                        resourceSeekPositions[resourceMatch.Groups[1].Value] = seek;
                    }
                    else if (resourceMatch.Success)
                        resourceSeekPositions.TryRemove(resourceMatch.Groups[1].Value, out _);

                    elapsedSeconds += pendingDuration.Value;
                    pendingDuration = null;
                }
                else
                {
                    timingValid = false;
                    var resourceMatch = Regex.Match(local, @"/lite/mirage/(?:ts|trans)/([^/?#]+)$");
                    if (resourceMatch.Success)
                        resourceSeekPositions.TryRemove(resourceMatch.Groups[1].Value, out _);
                }

                if (canRemux)
                {
                    string id = local.Substring(local.LastIndexOf('/') + 1);
                    line = $"{host}/lite/mirage/ts/{id}";
                }
                else
                    line = local;
            }
            sb.Append(line).Append('\n');
        }
        return sb.ToString();
    }

    [HttpGet]
    [AllowAnonymous]
    [Route("lite/mirage/ts/{resourceId}")]
    [Route("lite/mirage/ts/{resourceId}.m3u8")]
    async public Task<ActionResult> TsTrans(string resourceId)
    {
        var requestTimer = Stopwatch.StartNew();
        Diag("local-ts", $"request; resource={resourceId}");
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;
        if (!MirageResourceCache.TryGet(resourceId, out var resource))
        {
            Diag("local-ts", $"result=404; reason=unknown_resource_id; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return NotFound();
        }

        string path = await WaitCacheFile(resourceId, HttpContext.RequestAborted);
        if (path == null)
        {
            Diag("local-ts", $"result=404; reason=cache_file_unavailable; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return NotFound();
        }
        byte[] data = await ReadBytesRetry(path);
        if (data == null)
        {
            Diag("local-ts", $"result=502; reason=cache_read_failed; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return StatusCode(502);
        }

        if (IsPlaylist(resource))
        {
            Diag("local-ts", $"result=200; kind=playlist; resource={resourceId}; bytes={data.Length}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return Content(RewritePlaylist(Encoding.UTF8.GetString(data), resource.Url, true), "application/vnd.apple.mpegurl");
        }

        bool isFmp4Segment = resource.Extension == ".m4s" ||
            (resource.ContentType ?? string.Empty).Contains("video/iso.segment", StringComparison.OrdinalIgnoreCase);
        if (tsFmp4 && isFmp4Segment)
        {
            if (string.IsNullOrEmpty(tsInit) || !MirageResourceCache.TryGet(tsInit, out var initResource))
            {
                Diag("local-ts", $"result=404; reason=init_resource_missing; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
                return NotFound();
            }
            string initPath = await WaitCacheFile(initResource.Id, HttpContext.RequestAborted);
            if (initPath == null)
            {
                Diag("local-ts", $"result=404; reason=init_segment_unavailable; resource={resourceId}; init_resource={initResource.Id}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
                return NotFound();
            }
            byte[] initData = await ReadBytesRetry(initPath);
            if (initData == null)
            {
                Diag("local-ts", $"result=502; reason=init_segment_read_failed; resource={resourceId}; init_resource={initResource.Id}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
                return StatusCode(502);
            }
            byte[] ts = await MirageRemux.Remux(init.ffmpeg, initData, data, HttpContext.RequestAborted);
            if (ts == null)
            {
                Diag("local-ts", $"result=502; reason=remux_failed; resource={resourceId}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
                return StatusCode(502);
            }
            Diag("local-ts", $"result=200; kind=remuxed_ts; resource={resourceId}; input_bytes={data.Length}; output_bytes={ts.Length}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
            return File(ts, "video/MP2T", enableRangeProcessing: true);
        }
        Diag("local-ts", $"result=200; kind=media; resource={resourceId}; content_type={ResourceContentType(resource)}; bytes={data.Length}; range_requested={Request.Headers.ContainsKey("Range")}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
        return File(data, ResourceContentType(resource), enableRangeProcessing: true);
    }
    #endregion


    #region iframe
    static bool TryExtractAportIframeUrl(string html, string sourcePageUrl, out string iframeUrl)
    {
        iframeUrl = null;
        if (string.IsNullOrWhiteSpace(html) || string.IsNullOrWhiteSpace(sourcePageUrl))
            return false;

        foreach (Match frame in Regex.Matches(html, @"<iframe\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            Match attribute = Regex.Match(frame.Value, @"\b(?:data-src|src)\s*=\s*(['""])(.*?)\1", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!attribute.Success)
                continue;

            string value = HttpUtility.HtmlDecode(attribute.Groups[2].Value)?.Trim();
            if (string.IsNullOrWhiteSpace(value))
                continue;

            try
            {
                if (!Uri.TryCreate(new Uri(sourcePageUrl), value, out var candidate))
                    continue;

                if (!candidate.Host.StartsWith("aport-", StringComparison.OrdinalIgnoreCase) ||
                    !candidate.Host.EndsWith(".allarknow.online", StringComparison.OrdinalIgnoreCase))
                    continue;

                var query = HttpUtility.ParseQueryString(candidate.Query);
                if (string.IsNullOrWhiteSpace(query["token_movie"]) || string.IsNullOrWhiteSpace(query["token"]))
                    continue;

                iframeUrl = candidate.AbsoluteUri;
                return true;
            }
            catch { }
        }

        return false;
    }

    async Task<(JToken all, JToken active)> iframe(string sourcePageUrl)
    {
        if (!TryNormalizeKinogoPageUrl(sourcePageUrl, out sourcePageUrl))
            return default;

        string memKey = $"mirage:iframe-page:{sourcePageUrl}";
        Diag("iframe", $"start; source_page={SafeEndpoint(sourcePageUrl)}");
        if (!hybridCache.TryGetValue(memKey, out (JToken all, JToken active) cache))
        {
            string kinogoHtml = null;
            string aportUrl = null;
            var pageRequestStarted = Stopwatch.StartNew();

            await httpHydra.GetSpan(sourcePageUrl, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8"),
                ("referer", "https://kinogo-fun.tv/"),
                ("sec-fetch-dest", "document"),
                ("sec-fetch-mode", "navigate"),
                ("sec-fetch-site", "same-origin"),
                ("upgrade-insecure-requests", "1")
            ),
            spanAction: html =>
            {
                kinogoHtml = html.ToString();
                TryExtractAportIframeUrl(kinogoHtml, sourcePageUrl, out aportUrl);
            });

            Diag("iframe", $"kinogo response; elapsed_ms={pageRequestStarted.ElapsedMilliseconds}; html_present={!string.IsNullOrEmpty(kinogoHtml)}; aport_iframe_present={!string.IsNullOrEmpty(aportUrl)}; aport_endpoint={SafeEndpoint(aportUrl)}");
            if (string.IsNullOrEmpty(aportUrl))
                return default;

            string json = null;
            var iframeRequestStarted = Stopwatch.StartNew();
            await httpHydra.GetSpan(aportUrl, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8"),
                ("referer", sourcePageUrl),
                ("sec-fetch-dest", "iframe"),
                ("sec-fetch-mode", "navigate"),
                ("sec-fetch-site", "cross-site"),
                ("upgrade-insecure-requests", "1")
            ),
            spanAction: html =>
            {
                json = Rx.Match(html, "fileList = JSON.parse\\('([^\\n\\r]+)'\\);").ToString();
            });

            Diag("iframe", $"aport response; elapsed_ms={iframeRequestStarted.ElapsedMilliseconds}; fileList_found={!string.IsNullOrEmpty(json)}");
            if (string.IsNullOrEmpty(json))
                return default;

            try
            {
                var root = JsonConvert.DeserializeObject<JObject>(json);
                if (root == null || !root.ContainsKey("all"))
                {
                    // Раньше этот выход был «тихим»: в логе после "aport response" ничего не оставалось.
                    Diag("iframe", $"parsed; all_missing; root_null={root == null}; json_chars={json.Length}; root_keys={(root == null ? "-" : string.Join(",", root.Properties().Select(p => p.Name)))}");
                    return default;
                }

                cache = (root["all"], root["active"]);
                hybridCache.Set(memKey, cache, cacheTime(40));
                Diag("iframe", $"parsed; all_type={cache.all?.Type}; active_present={cache.active != null}");
            }
            catch (Exception ex)
            {
                DiagException("iframe-parse", ex);
                return default;
            }
        }
        else
            Diag("iframe", "cache hit");

        return cache;
    }
    #endregion

    #region Borth probe
    static readonly System.Net.Http.HttpClient borthProbeClient = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>
    /// Эксперимент: можно ли получить MovieConfig (POST /bnsi/movies/{id}) без Playwright.
    /// Берёт HTML iframe обычным HTTP, считает Borth (захваченный g0 + перестановка seed) и шлёт POST.
    /// Логирует только статус, длины и наличие полей. Нужно, чтобы браузерная сессия хотя бы раз
    /// запускалась (чтобы был захвачен g0). Только при Mirage.debug.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [Route("lite/mirage/borth/probe")]
    async public Task<ActionResult> BorthProbe(string token_movie, long id_file, bool flag = false)
    {
        string traceId = CaptureTraceId();
        if (!init.debug || string.IsNullOrEmpty(token_movie) || id_file <= 0)
            return NotFound();

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        void P(string msg) => Diag("borth-probe", msg, traceId);
        var steps = new List<string>();
        void Step(string msg) { steps.Add(msg); P(msg); }

        try
        {
            string g0 = lastBorthG0;
            Step($"g0_present={!string.IsNullOrEmpty(g0)}; g0_age_s={(g0 == null ? -1 : (int)(DateTime.UtcNow - lastBorthG0At).TotalSeconds)}");
            if (string.IsNullOrEmpty(g0))
                return Json(new { ok = false, reason = "no_g0_captured_yet", hint = "start any episode once so the browser sends Borth", steps });

            if (!hybridCache.TryGetValue($"mirage:source-page:{token_movie}", out string sourcePageUrl) ||
                !TryNormalizeKinogoPageUrl(sourcePageUrl, out sourcePageUrl))
                return Json(new { ok = false, reason = "source_page_unknown", steps });

            string kinogoHtml = null, aportUrl = null;
            await httpHydra.GetSpan(sourcePageUrl, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8"),
                ("referer", "https://kinogo-fun.tv/")),
                spanAction: html => { kinogoHtml = html.ToString(); TryExtractAportIframeUrl(kinogoHtml, sourcePageUrl, out aportUrl); });
            Step($"kinogo_html={!string.IsNullOrEmpty(kinogoHtml)}; aport_url={!string.IsNullOrEmpty(aportUrl)}");
            if (string.IsNullOrEmpty(aportUrl))
                return Json(new { ok = false, reason = "aport_url_missing", steps });

            string aportHtml = null;
            await httpHydra.GetSpan(aportUrl, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8"),
                ("referer", sourcePageUrl),
                ("sec-fetch-dest", "iframe"),
                ("sec-fetch-mode", "navigate"),
                ("sec-fetch-site", "cross-site")),
                spanAction: html => { aportHtml = html.ToString(); });

            string seed = AportBorth.ExtractSeed(aportHtml);
            string refToken = Regex.Match(aportHtml ?? "", @"refToken:\s*'([^']+)'").Groups[1].Value;
            string loadId = Regex.Match(aportHtml ?? "", @"loadId:\s*'([^']+)'").Groups[1].Value;
            string token = HttpUtility.ParseQueryString(new Uri(aportUrl).Query)["token"];
            Step($"aport_html={!string.IsNullOrEmpty(aportHtml)}; seed_len={seed?.Length ?? 0}; refToken_len={refToken.Length}; loadId_len={loadId.Length}; token_len={token?.Length ?? 0}");
            if (string.IsNullOrEmpty(seed) || string.IsNullOrEmpty(refToken) || string.IsNullOrEmpty(loadId) || string.IsNullOrEmpty(token))
                return Json(new { ok = false, reason = "iframe_fields_missing", steps });

            var origin = new Uri(aportUrl).GetLeftPart(UriPartial.Authority);
            string mode = Regex.IsMatch(aportHtml, @"type['""]?\s*:\s*['""]serial['""]") ? "serials" : "movies";
            const string ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

            string currentSeed = seed;
            var results = new List<object>();
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                string borth = AportBorth.Build(g0, currentSeed, flag);
                using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, $"{origin}/bnsi/{mode}/{id_file}");
                req.Headers.TryAddWithoutValidation("accept", "*/*");
                req.Headers.TryAddWithoutValidation("accept-language", "ru-RU,ru;q=0.9,en-US;q=0.8,en;q=0.7");
                req.Headers.TryAddWithoutValidation("borth", borth);
                req.Headers.TryAddWithoutValidation("origin", origin);
                req.Headers.TryAddWithoutValidation("referer", aportUrl);
                req.Headers.TryAddWithoutValidation("user-agent", ua);
                req.Headers.TryAddWithoutValidation("x-requested-with", "XMLHttpRequest");
                req.Content = new System.Net.Http.FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["token"] = token,
                    ["av1"] = "true",
                    ["autoplay"] = "0",
                    ["_ref"] = refToken,
                    ["lid"] = loadId,
                    ["audio"] = "",
                    ["subtitle"] = ""
                });

                var sw = Stopwatch.StartNew();
                using var resp = await borthProbeClient.SendAsync(req).ConfigureAwait(false);
                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                string nextSeed = resp.Headers.TryGetValues("borth", out var bv) ? string.Join("", bv) : null;
                bool hasHls = false; int pncCount = -1; string keys = "-";
                try
                {
                    var root = JObject.Parse(body);
                    keys = string.Join(",", root.Properties().Select(x => x.Name));
                    hasHls = root["hlsSource"] != null;
                    pncCount = (root["pnc"] as JArray)?.Count ?? -1;
                }
                catch { }
                Step($"attempt={attempt}; mode={mode}; status={(int)resp.StatusCode}; elapsed_ms={sw.ElapsedMilliseconds}; body_chars={body.Length}; json_keys={keys}; hlsSource={hasHls}; pnc_count={pncCount}; resp_borth_len={nextSeed?.Length ?? 0}");
                results.Add(new { attempt, status = (int)resp.StatusCode, body_chars = body.Length, hlsSource = hasHls, pnc_count = pncCount, resp_borth_len = nextSeed?.Length ?? 0 });

                if (!resp.IsSuccessStatusCode || string.IsNullOrEmpty(nextSeed))
                    break;
                currentSeed = nextSeed;
            }

            return Json(new { ok = true, flag, results, steps });
        }
        catch (Exception ex)
        {
            DiagException("borth-probe", ex, traceId);
            return Json(new { ok = false, reason = "exception", type = ex.GetType().Name, steps });
        }
    }
    #endregion

    #region Datavex probe
    /// <summary>
    /// Диагностическая проверка живого Datavex embed. Доступна только при включённом Mirage.debug.
    /// Возвращает метаданные ответов без подписанных URL и query-параметров.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [Route("lite/mirage/datavex/probe")]
    async public Task<ActionResult> DatavexProbe(long id)
    {
        string traceId = CaptureTraceId();
        if (!init.debug || id <= 0)
            return NotFound();

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        void ProbeDiag(string stage, string message) => Diag(stage, message, traceId);
        void ProbeDiagException(string stage, Exception ex) => DiagException(stage, ex, traceId);

        var responses = new List<JObject>();
        var pingEvents = new List<JObject>();
        var pingRequests = new ConcurrentDictionary<IRequest, long>();
        var probeTimer = Stopwatch.StartNew();
        IPage probePage = null;
        PlaywrightBrowser browser = null;

        try
        {
            ProbeDiag("datavex-probe", $"start; embed_id={id}");
            browser = new PlaywrightBrowser();
            probePage = await browser.NewPageAsync(init.plugin, proxy: proxy_data, keepopen: false).ConfigureAwait(false);
            ProbeDiag("datavex-probe", $"page_created={probePage != null}");
            if (probePage == null)
                return StatusCode(503);

            probePage.Request += (_, request) =>
            {
                try
                {
                    if (!IsDatavexPing(request.Url)) return;
                    pingRequests[request] = Stopwatch.GetTimestamp();
                    lock (pingEvents)
                        pingEvents.Add(new JObject { ["event"] = "request", ["method"] = request.Method, ["at_ms"] = probeTimer.ElapsedMilliseconds });
                    ProbeDiag("datavex-ping", $"request; method={request.Method}; at_ms={probeTimer.ElapsedMilliseconds}");
                }
                catch (Exception ex) { ProbeDiagException("datavex-ping", ex); }
            };
            probePage.RequestFailed += (_, request) =>
            {
                try
                {
                    if (!IsDatavexPing(request.Url)) return;
                    pingRequests.TryRemove(request, out long ignoredPingTimestamp);
                    lock (pingEvents)
                        pingEvents.Add(new JObject { ["event"] = "failed", ["method"] = request.Method, ["failure"] = SafeDiagnosticText(request.Failure), ["at_ms"] = probeTimer.ElapsedMilliseconds });
                    ProbeDiag("datavex-ping", $"failed; method={request.Method}; failure={SafeDiagnosticText(request.Failure)}");
                }
                catch (Exception ex) { ProbeDiagException("datavex-ping", ex); }
            };
            probePage.Response += (sender, response) =>
            {
                try
                {
                    if (IsDatavexPing(response.Url))
                    {
                        pingRequests.TryRemove(response.Request, out long started);
                        long duration = started > 0 ? (long)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency) : -1;
                        string pingType = response.Headers.TryGetValue("content-type", out var pingCt) ? pingCt : string.Empty;
                        lock (pingEvents)
                            pingEvents.Add(new JObject { ["event"] = "response", ["method"] = response.Request.Method, ["status"] = response.Status, ["duration_ms"] = duration, ["content_type"] = pingType, ["at_ms"] = probeTimer.ElapsedMilliseconds });
                        ProbeDiag("datavex-ping", $"response; method={response.Request.Method}; status={response.Status}; duration_ms={duration}; content_type={pingType}");
                        return;
                    }
                    var uri = new Uri(response.Url);
                    string contentType = response.Headers.TryGetValue("content-type", out var ct) ? ct : string.Empty;
                    string path = uri.AbsolutePath.ToLowerInvariant();
                    bool mediaLike =
                        path.EndsWith(".m3u8") ||
                        path.EndsWith(".mpd") ||
                        path.EndsWith(".m4s") ||
                        path.EndsWith(".ts") ||
                        path.EndsWith(".mp4") ||
                        contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) ||
                        contentType.Contains("dash+xml", StringComparison.OrdinalIgnoreCase) ||
                        contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ||
                        contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase);

                    ProbeDiag("datavex-probe", $"response; host={uri.Host}; media={mediaLike}; status={response.Status}; content_type={contentType}");
                    if (mediaLike)
                    {
                        lock (responses)
                        {
                            responses.Add(new JObject
                            {
                                ["host"] = uri.Host,
                                ["path_type"] = path.EndsWith(".m3u8") ? "hls" :
                                    path.EndsWith(".mpd") ? "dash" :
                                    path.EndsWith(".m4s") ? "m4s" :
                                    path.EndsWith(".ts") ? "ts" :
                                    path.EndsWith(".mp4") ? "mp4" :
                                    contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) ? "hls-content-type" :
                                    contentType.Contains("dash+xml", StringComparison.OrdinalIgnoreCase) ? "dash-content-type" : "media-content-type",
                                ["content_type"] = contentType,
                                ["status"] = response.Status
                            });
                        }
                    }
                }
                catch (Exception ex) { ProbeDiagException("datavex-probe-response", ex); }
            };

            PlaywrightBase.GotoAsync(probePage, $"https://api.datavex.ws/embed/movie/{id}");
            ProbeDiag("datavex-probe", "collecting network responses for 15 seconds");
            await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);

            JArray result;
            lock (responses)
                result = new JArray(responses);

            JArray pingResult;
            lock (pingEvents) pingResult = new JArray(pingEvents);
            ProbeDiag("datavex-probe", $"completed; media_responses={result.Count}; ping_events={pingResult.Count}");
            return Content(new JObject
            {
                ["embed_id"] = id,
                ["media_responses"] = result,
                ["ping_events"] = pingResult,
                ["note"] = "Диагностика фиксирует только метаданные ответов; URL и токены не сохраняются."
            }.ToString(Formatting.None), "application/json");
        }
        catch (Exception ex)
        {
            ProbeDiagException("datavex-probe", ex);
            return StatusCode(502);
        }
        finally
        {
            if (probePage != null)
            {
                try { await probePage.CloseAsync().ConfigureAwait(false); } catch { }
            }
            try { browser?.Dispose(); } catch { }
        }
    }
    #endregion

    static bool LooksLikeMediaPayload(byte[] data, out bool playlist, out string detectedType)
    {
        playlist = false;
        detectedType = null;
        if (data == null || data.Length < 8)
            return false;

        int textLength = Math.Min(data.Length, 16);
        string prefix = Encoding.UTF8.GetString(data, 0, textLength);
        if (prefix.StartsWith("#EXTM3U", StringComparison.Ordinal))
        {
            playlist = true;
            detectedType = "application/vnd.apple.mpegurl";
            return true;
        }

        // MPEG-TS uses 188-byte packets beginning with the sync byte 0x47.
        if (data[0] == 0x47 ||
            (data.Length > 188 && data[188] == 0x47) ||
            (data.Length > 376 && data[376] == 0x47))
        {
            detectedType = "video/MP2T";
            return true;
        }

        // ISO-BMFF initialization and media fragments.
        string box = Encoding.ASCII.GetString(data, 4, 4);
        if (box == "styp" || box == "moof" || box == "mdat" || box == "sidx")
        {
            detectedType = "video/iso.segment";
            return true;
        }
        if (box == "ftyp" || box == "moov")
        {
            detectedType = "video/mp4";
            return true;
        }
        return false;
    }

    #region goMovie
    async Task<string> goMovie(string sourcePageUrl, long id_file, int quality, string traceId, string movieRouteTest)
    {
        void PlayerDiag(string stage, string message) => Diag(stage, message, traceId);
        void PlayerDiagException(string stage, Exception ex) => DiagException(stage, ex, traceId);

        var movieStarted = Stopwatch.StartNew();
        PlaywrightBrowser browser = null;
        IPage sessionPage = null;
        PlayerDiag("player", $"start; id_file={id_file}; quality={quality}; movie_route_test={(movieRouteTest.Length > 0 ? movieRouteTest : "disabled")}; source_page={SafeEndpoint(sourcePageUrl)}");
        try
        {
            // Replacing the Playwright page invalidates every resource ID from the previous
            // session. Do not leave its HLS URL eligible for reuse if the new player fails.
            lock (locker) curenthsl = default;
            curentQuality = 0;
            PlayerDiag("player-session", "invalidated; reason=replacement");

            var previousPage = page;
            var previousBrowser = playerBrowser;
            page = null;
            playerBrowser = null;
            if (previousPage != null)
            {
                try { await previousPage.CloseAsync().ConfigureAwait(false); }
                catch (Exception closeEx) { PlayerDiagException("player-close", closeEx); }
            }
            try { previousBrowser?.Dispose(); }
            catch (Exception disposeEx) { PlayerDiagException("player-dispose", disposeEx); }

            browser = new PlaywrightBrowser();

            MirageResourceCache.Clear();
            resourceFallbackHeaders.Clear();
            resourceFallbackSessionHeaders.Clear();
            resourceFallbackTasks.Clear();
            resourceSeekPositions.Clear();
            lock (seekLocker) lastSeekAt = DateTime.MinValue;

            sessionPage = await browser.NewPageAsync(init.plugin, proxy: proxy_data, keepopen: false).ConfigureAwait(false);
            page = sessionPage;
            if (sessionPage == null)
            {
                browser.Dispose();
                browser = null;
                PlayerDiag("player", "page creation failed");
                return default;
            }
            playerBrowser = browser;
            PlayerDiag("player", "page created");
            if (init.debug)
            {
                try
                {
                    string fingerprint = await sessionPage.EvaluateAsync<string>(@"() => {
                        const data = navigator.userAgentData;
                        return JSON.stringify({
                            userAgent: navigator.userAgent,
                            platform: navigator.platform,
                            uaPlatform: data ? data.platform : null,
                            uaMobile: data ? data.mobile : null,
                            uaBrands: data ? data.brands.map(x => x.brand + '/' + x.version) : [],
                            language: navigator.language,
                            screenWidth: screen.width,
                            screenHeight: screen.height,
                            windowWidth: window.innerWidth,
                            windowHeight: window.innerHeight,
                            devicePixelRatio: window.devicePixelRatio
                        });
                    }").ConfigureAwait(false);
                    PlayerDiag("browser-fingerprint", fingerprint);
                }
                catch (Exception fingerprintEx) { PlayerDiagException("browser-fingerprint", fingerprintEx); }
            }
            int requestEvents = 0, requestFailures = 0, mediaResponses = 0, capturedResources = 0, moviePostResponses = 0;
            var pingRequests = new ConcurrentDictionary<IRequest, long>();

            sessionPage.Request += (_, request) =>
            {
                try
                {
                    if (!ReferenceEquals(page, sessionPage)) return;
                    if (IsAllPlayEvents(request.Url) && request.Method == "POST")
                        PlayerDiag("allplay-events", $"request; {SafeAllPlayEventsSummary(request.PostData)}; {SafePostSecretSummary(request.PostData)}; {SafeQuerySecretSummary(request.Url)}");
                    if (IsDatavexPing(request.Url))
                    {
                        pingRequests[request] = Stopwatch.GetTimestamp();
                        PlayerDiag("datavex-ping", $"request; method={request.Method}; endpoint=api.datavex.ws/ping; at={DateTimeOffset.UtcNow:O}");
                    }
                    if (request.Method == "GET" &&
                        MirageResourceCache.TryGetByUrl(request.Url, out var registeredResource))
                    {
                        int headerCount = RememberResourceRequestHeaders(registeredResource.Id, registeredResource.Url, request.Headers);
                        try
                        {
                            string host = new Uri(request.Url).Host;
                            string[] parts = host.Split('.');
                            string domain = parts.Length >= 2 ? string.Join(".", parts.Skip(parts.Length - 2)) : host;
                            if (!string.Equals(domain, lastCdnDomain, StringComparison.OrdinalIgnoreCase))
                            {
                                PlayerDiag("cdn-host", $"changed; from={lastCdnDomain ?? "none"}; to={domain}; edge_priority={latestEdgePriority}; session_age_s={(sessionStartedAt == DateTime.MinValue ? -1 : (int)(DateTime.Now - sessionStartedAt).TotalSeconds)}");
                                lastCdnDomain = domain;
                            }
                        }
                        catch { }
                        try
                        {
                            string edge = latestEdgeHash;
                            string ac = request.Headers.FirstOrDefault(h => string.Equals(h.Key, "accepts-controls", StringComparison.OrdinalIgnoreCase)).Value;
                            string cmp = string.IsNullOrEmpty(edge) || string.IsNullOrEmpty(ac) ? "na" : (string.Equals(edge, ac, StringComparison.Ordinal) ? "true" : "false");
                            string lens = $"edge_len={edge?.Length ?? 0}; ac_len={ac?.Length ?? 0}";
                            PlayerDiag("edge-hash-check", $"resource={registeredResource.Id}; matches={cmp}; {lens}; edge_age_s={(latestEdgeHashAt == DateTime.MinValue ? -1 : (int)(DateTime.Now - latestEdgeHashAt).TotalSeconds)}");
                        }
                        catch { }
                        PlayerDiag("network-request-headers",
                            $"resource={registeredResource.Id}; captured={headerCount > 0}; header_count={headerCount}; header_names={string.Join(",", request.Headers.Keys.Where(k => new[] { "accept", "accept-language", "authorization", "authorizations", "accepts-controls", "origin", "referer", "sec-ch-ua", "sec-ch-ua-mobile", "sec-ch-ua-platform", "sec-fetch-dest", "sec-fetch-mode", "sec-fetch-site", "user-agent" }.Contains(k, StringComparer.OrdinalIgnoreCase)))}");
                    }

                    bool relevant = (request.Method == "POST" && request.Url.Contains("/movies/")) ||
                        request.Url.Contains("token_movie=") ||
                        request.Url.StartsWith("ws", StringComparison.OrdinalIgnoreCase) ||
                        request.ResourceType == "document" || request.ResourceType == "media" ||
                        request.ResourceType == "xhr" || request.ResourceType == "fetch";
                    if (!relevant) return;
                    Interlocked.Increment(ref requestEvents);
                    PlayerDiag("network-request", $"method={request.Method}; endpoint={SafeEndpoint(request.Url)}; resource={request.ResourceType}; post_data_present={request.PostData != null}; {SafeQuerySecretSummary(request.Url)}; {SafePostSecretSummary(request.PostData)}; {SafeAuthHeaderSummary(request.Headers)}");
                }
                catch (Exception ex) { PlayerDiagException("network-request", ex); }
            };

            sessionPage.RequestFailed += (_, request) =>
            {
                try
                {
                    if (!ReferenceEquals(page, sessionPage)) return;
                    if (IsDatavexPing(request.Url))
                    {
                        pingRequests.TryRemove(request, out long ignoredPingTimestamp);
                        PlayerDiag("datavex-ping", $"failed; method={request.Method}; failure={SafeDiagnosticText(request.Failure)}; at={DateTimeOffset.UtcNow:O}");
                    }
                    bool relevant = (request.Method == "POST" && request.Url.Contains("/movies/")) ||
                        request.Url.Contains("token_movie=") ||
                        request.Url.StartsWith("ws", StringComparison.OrdinalIgnoreCase) ||
                        request.ResourceType == "document" || request.ResourceType == "media" ||
                        request.ResourceType == "xhr" || request.ResourceType == "fetch";
                    if (!relevant) return;
                    Interlocked.Increment(ref requestFailures);
                    PlayerDiag("network-failed", $"method={request.Method}; endpoint={SafeEndpoint(request.Url)}; resource={request.ResourceType}; failure={SafeDiagnosticText(request.Failure)}");
                }
                catch (Exception ex) { PlayerDiagException("network-failed", ex); }
            };

            sessionPage.PageError += (_, error) =>
            {
                try { PlayerDiag("player-page-error", SafeDiagnosticText(error)); }
                catch (Exception ex) { PlayerDiagException("player-page-error", ex); }
            };
            sessionPage.Console += (_, message) =>
            {
                try
                {
                    if (message.Type == "error" || message.Type == "warning")
                        PlayerDiag("player-console", $"type={message.Type}; message={SafeDiagnosticText(message.Text)}");
                }
                catch (Exception ex) { PlayerDiagException("player-console", ex); }
            };
            sessionPage.FrameNavigated += (_, frame) =>
            {
                try
                {
                    if (frame == sessionPage.MainFrame)
                        PlayerDiag("player-navigation", $"main_frame={SafeEndpoint(frame.Url)}");
                }
                catch (Exception ex) { PlayerDiagException("player-navigation", ex); }
            };
            sessionPage.WebSocket += (_, socket) =>
            {
                try
                {
                    bool controlChannel = IsAllPlayControlSocket(socket.Url);
                    PlayerDiag("player-websocket", $"opened; endpoint={SafeWebSocketEndpoint(socket.Url)}; allplay_control_candidate={controlChannel}");
                    if (!controlChannel) return;

                    socket.FrameSent += (_, frame) =>
                    {
                        try { PlayerDiag("player-websocket-frame", $"direction=sent; {SafeAllPlayFrameSummary(frame)}"); }
                        catch (Exception ex) { PlayerDiagException("player-websocket-frame", ex); }
                    };
                    socket.FrameReceived += (_, frame) =>
                    {
                        try { PlayerDiag("player-websocket-frame", $"direction=received; {SafeAllPlayFrameSummary(frame)}"); }
                        catch (Exception ex) { PlayerDiagException("player-websocket-frame", ex); }
                    };
                    socket.SocketError += (_, error) =>
                    {
                        try { PlayerDiag("player-websocket", $"socket_error={SafeDiagnosticText(error)}"); }
                        catch (Exception ex) { PlayerDiagException("player-websocket", ex); }
                    };
                    socket.Close += (_, closed) =>
                    {
                        try { PlayerDiag("player-websocket", $"closed; endpoint={SafeWebSocketEndpoint(closed.Url)}"); }
                        catch (Exception ex) { PlayerDiagException("player-websocket", ex); }
                    };
                }
                catch (Exception ex) { PlayerDiagException("player-websocket", ex); }
            };

            await sessionPage.RouteAsync("**/*", async route =>
            {
                try
                {
                    if (!ReferenceEquals(page, sessionPage))
                    {
                        await route.AbortAsync().ConfigureAwait(false);
                        return;
                    }
                    if (init.debug && (route.Request.Url.Contains("datavex") || route.Request.Url.Contains("kinogo-fun") || route.Request.Url.Contains("/movies/")))
                        PlayerDiag("route", $"{route.Request.Method} {SafeEndpoint(route.Request.Url)} resource={route.Request.ResourceType}");

                    if (route.Request.Url.Contains("/?token_movie="))
                    {
                        var fetchHeaders = route.Request.Headers;
                        fetchHeaders.TryAdd("accept-encoding", "gzip, deflate, br, zstd");
                        fetchHeaders.TryAdd("cache-control", "no-cache");
                        fetchHeaders.TryAdd("pragma", "no-cache");
                        fetchHeaders.TryAdd("sec-fetch-dest", "iframe");
                        fetchHeaders.TryAdd("sec-fetch-mode", "navigate");
                        fetchHeaders.TryAdd("sec-fetch-site", "cross-site");
                        fetchHeaders.TryAdd("sec-fetch-storage-access", "active");

                        var fetchResponse = await route.FetchAsync(new RouteFetchOptions
                        {
                            Url = route.Request.Url,
                            Method = "GET",
                            Headers = fetchHeaders,
                        }).ConfigureAwait(false);

                        string body = await fetchResponse.TextAsync().ConfigureAwait(false);
                        string iframeContentType = fetchResponse.Headers.TryGetValue("content-type", out var iframeCt) ? iframeCt : string.Empty;
                        PlayerDiag("route-iframe", $"response; status={fetchResponse.Status}; content_type={iframeContentType}; body_chars={body.Length}; player_marker={body.Contains("player", StringComparison.OrdinalIgnoreCase)}; {SafeQuerySecretSummary(route.Request.Url)}; {SafeTextSecretSummary(body)}");

                        var injected = @"
                                <script>
                                (function() {
                                    localStorage.setItem('allplay', '{""captionParam"":{""fontSize"":""100%"",""colorText"":""Белый"",""colorBackground"":""Черный"",""opacityText"":""100%"",""opacityBackground"":""75%"",""styleText"":""Без контура"",""weightText"":""Обычный текст""},""quality"":" + quality + @",""volume"":0.5,""muted"":true,""label"":""(Russian) Forced"",""captions"":false}');
                                })();
                                </script>";

                        await route.FulfillAsync(new RouteFulfillOptions
                        {
                            Status = fetchResponse.Status,
                            Body = injected + body,
                            Headers = fetchResponse.Headers
                        }).ConfigureAwait(false);
                    }
                    else if (route.Request.Method == "POST" && route.Request.Url.Contains("/movies/"))
                    {
                        string newUrl = Regex.Replace(route.Request.Url, "/[0-9]+$", $"/{id_file}");
                        string sourcePathId = "unknown", targetPathId = "unknown";
                        try { sourcePathId = Regex.Match(new Uri(route.Request.Url).AbsolutePath, @"/([0-9]+)$").Groups[1].Value; } catch { }
                        try { targetPathId = Regex.Match(new Uri(newUrl).AbsolutePath, @"/([0-9]+)$").Groups[1].Value; } catch { }
                        var originalHeaders = route.Request.Headers;
                        bool borthPresent = originalHeaders.TryGetValue("borth", out var borthValue);
                        if (borthPresent && borthValue != null)
                        {
                            int borthSep = borthValue.IndexOf('|');
                            if (borthSep == 64 && Regex.IsMatch(borthValue.Substring(0, 64), "^[0-9a-f]{64}$"))
                            {
                                lastBorthG0 = borthValue.Substring(0, 64);
                                lastBorthG0At = DateTime.UtcNow;
                            }
                        }
                        string routeMode = movieRouteTest.Length > 0 ? movieRouteTest : "normal";
                        string transport = routeMode == "C" ? "fetch" : "browser_continue";
                        string postFields = SafePostFieldNames(route.Request.PostData);
                        PlayerDiag("route-movie", $"test_mode={routeMode}; transport={transport}; source_path_id={sourcePathId}; target_path_id={targetPathId}; rewrite_applied={!string.Equals(route.Request.Url, newUrl, StringComparison.Ordinal)}; id_file={id_file}; post_data_present={route.Request.PostData != null}; post_fields={postFields}; {SafePostSecretSummary(route.Request.PostData)}; borth_present={borthPresent}; borth_length={(borthPresent ? borthValue.Length : 0)}; {SafeSecretValueSummary("borth", borthPresent ? borthValue : null)}");

                        if (routeMode == "A")
                        {
                            await route.ContinueAsync().ConfigureAwait(false);
                            return;
                        }
                        if (routeMode == "B" || routeMode == "normal")
                        {
                            await route.ContinueAsync(new RouteContinueOptions { Url = newUrl }).ConfigureAwait(false);
                            return;
                        }

                        var fetchHeaders = route.Request.Headers;
                        fetchHeaders.TryAdd("accept-encoding", "gzip, deflate, br, zstd");
                        fetchHeaders.TryAdd("cache-control", "no-cache");
                        fetchHeaders.TryAdd("dnt", "1");
                        fetchHeaders.TryAdd("pragma", "no-cache");
                        fetchHeaders.TryAdd("priority", "u=1, i");
                        fetchHeaders.TryAdd("sec-fetch-dest", "empty");
                        fetchHeaders.TryAdd("sec-fetch-mode", "cors");
                        fetchHeaders.TryAdd("sec-fetch-site", "same-origin");
                        fetchHeaders.TryAdd("sec-fetch-storage-access", "active");

                        var fetchResponse = await route.FetchAsync(new RouteFetchOptions
                        {
                            Url = newUrl,
                            Method = "POST",
                            Headers = fetchHeaders,
                            PostData = route.Request.PostDataBuffer
                        }).ConfigureAwait(false);

                        string json = await fetchResponse.TextAsync().ConfigureAwait(false);
                        string movieContentType = fetchResponse.Headers.TryGetValue("content-type", out var movieCt) ? movieCt : string.Empty;
                        PlayerDiag("route-movie", $"response; status={fetchResponse.Status}; content_type={movieContentType}; body_chars={json.Length}; {JsonShape(json)}; {SafePostSecretSummary(json)}");

                        await route.FulfillAsync(new RouteFulfillOptions
                        {
                            Status = fetchResponse.Status,
                            Body = json,
                            Headers = fetchResponse.Headers
                        }).ConfigureAwait(false);
                    }
                    else
                    {
                        if (route.Request.Url.Contains("/stat") || route.Request.Url.Contains("/lists.php"))
                        {
                            PlayerDiag("route", $"aborted; reason=excluded_endpoint; endpoint={SafeEndpoint(route.Request.Url)}");
                            await route.AbortAsync();
                            return;
                        }

                        await route.ContinueAsync();
                    }
                }
                catch (Exception ex) { PlayerDiagException("route", ex); }
            });

            TaskCompletionSource<bool> tcsPageResponse = new();
            string masterResourceId = null;

            sessionPage.Response += async (sender, response) =>
            {
                try
                {
                    if (!ReferenceEquals(page, sessionPage)) return;
                    if (response.Request.Method == "OPTIONS" && IsUserplayHlsResource(response.Url))
                    {
                        var preflightRequest = response.Request.Headers;
                        var preflightResponse = response.Headers;
                        string requestedHeaders = preflightRequest.TryGetValue("access-control-request-headers", out var requested) ? requested : "missing";
                        string requestedMethod = preflightRequest.TryGetValue("access-control-request-method", out var requestedVerb) ? requestedVerb : "missing";
                        string allowOrigin = preflightResponse.TryGetValue("access-control-allow-origin", out var allowedOrigin) ? allowedOrigin : "missing";
                        string allowMethods = preflightResponse.TryGetValue("access-control-allow-methods", out var allowedMethods) ? allowedMethods : "missing";
                        string allowHeaders = preflightResponse.TryGetValue("access-control-allow-headers", out var allowedHeaders) ? allowedHeaders : "missing";
                        string maxAge = preflightResponse.TryGetValue("access-control-max-age", out var age) ? age : "missing";
                        PlayerDiag("network-preflight", $"status={response.Status}; requested_method={requestedMethod}; requested_headers={requestedHeaders}; allow_origin={allowOrigin}; allow_methods={allowMethods}; allow_headers={allowHeaders}; max_age={maxAge}");
                        return;
                    }
                    if (IsAllPlayEvents(response.Url) && response.Request.Method == "POST")
                    {
                        string eventsType = response.Headers.TryGetValue("content-type", out var eventsCt) ? eventsCt : string.Empty;
                        PlayerDiag("allplay-events", $"response; status={response.Status}; content_type={eventsType}; at={DateTimeOffset.UtcNow:O}");
                        return;
                    }
                    if (IsDatavexPing(response.Url))
                    {
                        pingRequests.TryRemove(response.Request, out long pingStarted);
                        long pingDuration = pingStarted > 0 ? (long)((Stopwatch.GetTimestamp() - pingStarted) * 1000.0 / Stopwatch.Frequency) : -1;
                        string pingType = response.Headers.TryGetValue("content-type", out var pingCt) ? pingCt : string.Empty;
                        PlayerDiag("datavex-ping", $"response; method={response.Request.Method}; status={response.Status}; duration_ms={pingDuration}; content_type={pingType}; at={DateTimeOffset.UtcNow:O}");
                        return;
                    }
                    if (response.Request.Method == "POST" && response.Url.Contains("/movies/"))
                    {
                        Interlocked.Increment(ref moviePostResponses);
                        string movieBody = await response.TextAsync().ConfigureAwait(false);
                        string movieResponseType = response.Headers.TryGetValue("content-type", out var movieCt) ? movieCt : string.Empty;
                        var movieRequestHeaders = response.Request.Headers;
                        var movieResponseHeaders = response.Headers;
                        bool movieBorthPresent = movieRequestHeaders.TryGetValue("borth", out var movieBorth);
                        string movieResponseHeaderNames = string.Join(",", movieResponseHeaders.Keys
                            .Where(k => k.Equals("borth", StringComparison.OrdinalIgnoreCase) || k.Equals("pn", StringComparison.OrdinalIgnoreCase) ||
                                k.StartsWith("pn-", StringComparison.OrdinalIgnoreCase))
                            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
                        PlayerDiag("network-movie-response", $"test_mode={(movieRouteTest.Length > 0 ? movieRouteTest : "normal")}; status={response.Status}; content_type={movieResponseType}; body_chars={movieBody.Length}; {SafePostSecretSummary(movieBody)}; request_borth_present={movieBorthPresent}; request_borth_length={(movieBorthPresent ? movieBorth.Length : 0)}; response_header_names={movieResponseHeaderNames}; {JsonShape(movieBody)}");
                        return;
                    }
                    if (response.Request.Method == "GET" && response.Url.Contains("token_movie="))
                    {
                        string iframeBody = await response.TextAsync().ConfigureAwait(false);
                        string iframeResponseType = response.Headers.TryGetValue("content-type", out var iframeCt) ? iframeCt : string.Empty;
                        PlayerDiag("network-iframe-response", $"status={response.Status}; content_type={iframeResponseType}; body_chars={iframeBody.Length}; player_marker={iframeBody.Contains("player", StringComparison.OrdinalIgnoreCase)}");
                        return;
                    }
                    if (response.Request.Method != "GET") return;

                    string contentType = response.Headers.TryGetValue("content-type", out var ct) ? ct : string.Empty;
                    string path = new Uri(response.Url).AbsolutePath.ToLowerInvariant();
                    bool playlist = path.EndsWith(".m3u8") ||
                        contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase);
                    bool segment =
                        path.EndsWith(".ts") || path.EndsWith(".m4s") ||
                        contentType.Contains("video/mp2t", StringComparison.OrdinalIgnoreCase) ||
                        contentType.Contains("video/iso.segment", StringComparison.OrdinalIgnoreCase);
                    bool mediaLike = playlist || segment ||
                        path.EndsWith(".mp4") || path.EndsWith(".mpd") ||
                        contentType.Contains("dash+xml", StringComparison.OrdinalIgnoreCase) ||
                        contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ||
                        contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase);
                    bool opaqueCandidate = Path.GetExtension(path).Length == 0 &&
                        (string.IsNullOrEmpty(contentType) ||
                         contentType.Contains("octet-stream", StringComparison.OrdinalIgnoreCase) ||
                         contentType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)) &&
                        (response.Request.ResourceType == "xhr" ||
                         response.Request.ResourceType == "fetch" ||
                         response.Request.ResourceType == "media");

                    if (!mediaLike && !opaqueCandidate) return;
                    Interlocked.Increment(ref mediaResponses);

                    if (response.Status < 200 || response.Status >= 300)
                    {
                        PlayerDiag("network-response", $"GET {SafeEndpoint(response.Url)}; result=http_error; status={response.Status}; resource={response.Request.ResourceType}; content_type={contentType}");
                        if (init.debug)
                        {
                            // Диагностика 403: кто отвечает (server/cf-ray) и что именно видит CDN в запросе плеера.
                            try
                            {
                                var errRespHeaders = await response.AllHeadersAsync().ConfigureAwait(false);
                                string respInfo = string.Join(", ", new[] { "server", "cf-ray", "cf-mitigated", "via", "x-cache", "x-vd", "content-length" }
                                    .Where(n => errRespHeaders.ContainsKey(n)).Select(n => $"{n}={errRespHeaders[n]}"));
                                var errReqHeaders = await response.Request.AllHeadersAsync().ConfigureAwait(false);
                                string reqInfo = string.Join(" | ", new[] { "user-agent", "sec-ch-ua", "sec-ch-ua-platform", "sec-ch-ua-mobile", "sec-fetch-site", "sec-fetch-mode", "sec-fetch-dest", "accept-language" }
                                    .Where(n => errReqHeaders.ContainsKey(n)).Select(n => $"{n}={errReqHeaders[n]}"));
                                string originAuthority = errReqHeaders.TryGetValue("origin", out var originValue) ? SafeHeaderAuthority(originValue) : "missing";
                                string refererAuthority = errReqHeaders.TryGetValue("referer", out var refererValue) ? SafeHeaderAuthority(refererValue) : "missing";
                                bool authorizationPresent = errReqHeaders.ContainsKey("authorization");
                                bool cookiePresent = errReqHeaders.ContainsKey("cookie");
                                bool acceptsControlsPresent = errReqHeaders.ContainsKey("accepts-controls");
                                bool authorizationsPresent = errReqHeaders.ContainsKey("authorizations");
                                string errHead = string.Empty;
                                try
                                {
                                    string errRaw = await response.TextAsync().ConfigureAwait(false);
                                    errHead = SafeDiagnosticText((errRaw ?? string.Empty).Replace('\r', ' ').Replace('\n', ' '));
                                    if (errHead.Length > 200) errHead = errHead.Substring(0, 200);
                                }
                                catch { }
                                string authSummary = string.Join("; ", new[] { "authorization", "authorizations", "accepts-controls", "cookie" }.Where(n => errReqHeaders.ContainsKey(n)).Select(n => SafeSecretValueSummary(n, errReqHeaders[n])));
                                PlayerDiag("network-response-403", $"response_headers=[{respInfo}]; request_headers=[{reqInfo}]; origin={originAuthority}; referer={refererAuthority}; authorization_present={authorizationPresent}; cookie_present={cookiePresent}; accepts_controls_present={acceptsControlsPresent}; authorizations_present={authorizationsPresent}; auth_fingerprints=[{authSummary}]; {SafeQuerySecretSummary(response.Url)}; body_head={errHead}");
                            }
                            catch (Exception diagEx) { PlayerDiagException("network-response-403", diagEx); }
                        }
                        return;
                    }

                    var resource = mediaLike ? MirageResourceCache.Register(response.Url, contentType) : null;
                    if (resource != null)
                    {
                        int headerCount = RememberResourceRequestHeaders(resource.Id, resource.Url, response.Request.Headers);
                        PlayerDiag("network-response-headers",
                            $"resource={resource.Id}; captured={headerCount > 0}; header_count={headerCount}; header_names={string.Join(",", response.Request.Headers.Keys.Where(k => new[] { "accept", "accept-language", "authorization", "authorizations", "accepts-controls", "origin", "referer", "sec-ch-ua", "sec-ch-ua-mobile", "sec-ch-ua-platform", "sec-fetch-dest", "sec-fetch-mode", "sec-fetch-site", "user-agent" }.Contains(k, StringComparer.OrdinalIgnoreCase)))}");
                    }

                    if (init.debug)
                        PlayerDiag("network", $"GET {SafeEndpoint(response.Url)}; status={response.Status}; resource={response.Request.ResourceType}; content_type={contentType}");

                    byte[] body;
                    try
                    {
                        body = await response.BodyAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        PlayerDiagException("network-cache-body", ex);
                        if (resource != null && (playlist || segment || mediaLike) &&
                            await TryDownloadResource(resource, "body_read_failed", traceId, sessionPage).ConfigureAwait(false))
                        {
                            Interlocked.Increment(ref capturedResources);
                            if (!playlist && IsPlaylist(resource))
                                playlist = true;
                            if (!segment && ((resource.ContentType ?? string.Empty).Contains("video/mp2t", StringComparison.OrdinalIgnoreCase) ||
                                (resource.ContentType ?? string.Empty).Contains("video/iso.segment", StringComparison.OrdinalIgnoreCase)))
                                segment = true;
                            PlayerDiag("network-cache", $"saved_by_fallback; resource={resource.Id}; type={resource.ContentType}; bytes={new FileInfo(resource.CachePath).Length}");
                            if (playlist)
                            {
                                lock (locker)
                                    if (masterResourceId == null)
                                        masterResourceId = resource.Id;
                            }
                            if (segment && !tcsPageResponse.Task.IsCompleted)
                            {
                                tcsPageResponse.TrySetResult(true);
                                PlayerDiag("player-pause", $"request; reason=first_media_segment; resource={resource.Id}; source=fallback");
                                if (!PauseAportAfterFirstSegment) PlayerDiag("player-pause", $"skipped; resource={resource.Id}");
                                else try
                                {
                                    await PostToAportPlayerAsync(sessionPage, "{\"api\":\"pause\"}").ConfigureAwait(false);
                                    PlayerDiag("player-pause", $"result=sent; resource={resource.Id}");
                                }
                                catch (Exception pauseEx) { PlayerDiagException("player-pause", pauseEx); }
                            }
                        }
                        return;
                    }
                    if (!mediaLike)
                    {
                        if (!LooksLikeMediaPayload(body, out bool sniffedPlaylist, out string detectedType))
                        {
                            PlayerDiag("network-candidate", $"ignored; reason=body_not_media; endpoint={SafeEndpoint(response.Url)}; status={response.Status}; resource={response.Request.ResourceType}; content_type={contentType}; bytes={body.Length}");
                            return;
                        }
                        playlist = sniffedPlaylist;
                        segment = !sniffedPlaylist && detectedType != "video/mp4";
                        contentType = detectedType;
                    }
                    else if (!segment && Path.GetExtension(path).Length == 0 &&
                        contentType.StartsWith("video/mp4", StringComparison.OrdinalIgnoreCase) &&
                        LooksLikeMediaPayload(body, out _, out string opaqueType) &&
                        opaqueType == "video/iso.segment")
                    {
                        // A fragment can be served as video/mp4 even when its opaque URL has no suffix.
                        segment = true;
                        contentType = opaqueType;
                    }

                    if (resource == null)
                    {
                        PlayerDiag("network-cache", $"ignored; reason=resource_registration_failed; endpoint={SafeEndpoint(response.Url)}; content_type={contentType}; bytes={body.Length}");
                        return;
                    }
                    if (!string.IsNullOrWhiteSpace(contentType))
                        resource.ContentType = contentType;

                    if (playlist)
                    {
                        lock (locker)
                            if (masterResourceId == null)
                                masterResourceId = resource.Id;
                    }

                    MirageResourceCache.Save(resource, body);
                    Interlocked.Increment(ref capturedResources);
                    if (segment && string.Equals(resource.Extension, ".m4s", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(Regex.Match(Path.GetFileName(new Uri(resource.Url).AbsolutePath), "seg-([0-9]+)").Groups[1].Value, out int browserIdx) && browserIdx > 0)
                    {
                        if (ReferenceEquals(page, sessionPage)) // сессию могли заменить, пока читалось тело ответа
                        {
                            browserSegments[browserIdx] = (resource.CachePath, SegmentTail(resource.Url));
                            lastBrowserSegIndex = browserIdx;
                            if (followPending && Math.Abs(browserIdx - followTargetIndex) <= 3)
                            {
                                followPending = false;
                                PlayerDiag("follow-seek", $"effect; target_index={followTargetIndex}; browser_index={browserIdx}; elapsed_ms={(int)(DateTime.UtcNow - followSeekAt).TotalMilliseconds}");
                            }
                        }
                    }
                    PlayerDiag("network-cache", $"saved; resource={resource.Id}; type={contentType}; playlist={playlist}; segment={segment}; bytes={body.Length}");

                    if (segment && !tcsPageResponse.Task.IsCompleted)
                    {
                        tcsPageResponse.TrySetResult(true);
                        PlayerDiag("player-pause", $"request; reason=first_media_segment; resource={resource.Id}; bytes={body.Length}");
                        if (!PauseAportAfterFirstSegment) PlayerDiag("player-pause", $"skipped; resource={resource.Id}");
                        else try
                        {
                            await PostToAportPlayerAsync(sessionPage, "{\"api\":\"pause\"}").ConfigureAwait(false);
                            PlayerDiag("player-pause", $"result=sent; resource={resource.Id}");
                        }
                        catch (Exception ex) { PlayerDiagException("player-pause", ex); }
                    }
                }
                catch (Exception ex)
                {
                    PlayerDiagException("network-cache", ex);
                }
            };

            PlayerDiag("player-navigation", $"goto_requested; endpoint={SafeEndpoint(sourcePageUrl)}");
            PlaywrightBase.GotoAsync(sessionPage, sourcePageUrl);
            _ = TriggerLazyPlayerIframeAsync(sessionPage, traceId, () => tcsPageResponse.Task.IsCompleted, () => masterResourceId != null);

            try { await tcsPageResponse.Task.WaitAsync(TimeSpan.FromSeconds(22)); }
            catch (TimeoutException)
            {
                PlayerDiag("player", $"timeout; elapsed_ms={movieStarted.ElapsedMilliseconds}; master_present={!string.IsNullOrEmpty(masterResourceId)}; requests={requestEvents}; request_failures={requestFailures}; media_responses={mediaResponses}; captured_resources={capturedResources}; movie_post_responses={moviePostResponses}; page_url={SafeEndpoint(sessionPage?.Url)}");
                var failedPage = sessionPage;
                if (ReferenceEquals(page, failedPage)) page = null;
                if (ReferenceEquals(playerBrowser, browser)) playerBrowser = null;
                if (failedPage != null)
                {
                    try { await failedPage.CloseAsync().ConfigureAwait(false); }
                    catch (Exception closeEx) { PlayerDiagException("player-close", closeEx); }
                }
                try { browser?.Dispose(); } catch (Exception disposeEx) { PlayerDiagException("player-dispose", disposeEx); }
                browser = null;
                lock (locker) curenthsl = default;
                curentQuality = 0;
                MirageResourceCache.Clear();
                resourceFallbackHeaders.Clear();
                resourceFallbackSessionHeaders.Clear();
                resourceFallbackTasks.Clear();
                resourceSeekPositions.Clear();
                PlayerDiag("player-session", "invalidated; reason=initial_capture_timeout");
                return default;
            }

            PlayerDiag("player", $"first media response captured; elapsed_ms={movieStarted.ElapsedMilliseconds}; master_present={!string.IsNullOrEmpty(masterResourceId)}; requests={requestEvents}; request_failures={requestFailures}; media_responses={mediaResponses}; captured_resources={capturedResources}; movie_post_responses={moviePostResponses}");
            if (string.IsNullOrEmpty(masterResourceId))
            {
                PlayerDiag("player", "failed; first_segment_seen=true; playlist_not_captured");
                var incompletePage = sessionPage;
                if (ReferenceEquals(page, incompletePage)) page = null;
                if (ReferenceEquals(playerBrowser, browser)) playerBrowser = null;
                try { if (incompletePage != null) await incompletePage.CloseAsync().ConfigureAwait(false); } catch { }
                try { browser?.Dispose(); } catch { }
                browser = null;
                curentQuality = 0;
                MirageResourceCache.Clear();
                resourceFallbackHeaders.Clear();
                resourceFallbackSessionHeaders.Clear();
                resourceFallbackTasks.Clear();
                resourceSeekPositions.Clear();
                return default;
            }
            return $"{host}/lite/mirage/trans/{masterResourceId}";
        }
        catch (Exception ex)
        {
            PlayerDiagException("player", ex);
            var failedPage = sessionPage;
            if (ReferenceEquals(page, failedPage)) page = null;
            if (ReferenceEquals(playerBrowser, browser)) playerBrowser = null;
            if (failedPage != null)
            {
                try { await failedPage.CloseAsync().ConfigureAwait(false); }
                catch (Exception closeEx) { PlayerDiagException("player-close", closeEx); }
            }
            try { browser?.Dispose(); } catch (Exception disposeEx) { PlayerDiagException("player-dispose", disposeEx); }
            browser = null;
            lock (locker) curenthsl = default;
            curentQuality = 0;
            MirageResourceCache.Clear();
            resourceFallbackHeaders.Clear();
            resourceFallbackSessionHeaders.Clear();
            resourceFallbackTasks.Clear();
            resourceSeekPositions.Clear();
            PlayerDiag("player-session", "invalidated; reason=initialization_exception");
            return default;
        }
    }
    #endregion


    #region SpiderSearch
    [HttpGet, Staticache(manually: true)]
    [Route("lite/mirage-search")]
    async public Task<ActionResult> RouteSpiderSearch(string title, bool origsource = false, bool rjson = false)
    {
        if (string.IsNullOrWhiteSpace(title))
            return OnError();

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        var cache = await InvokeCacheResult<JArray>($"mirage:search:{title}", 40, async e =>
        {
            var root = await httpHydra.Get<JObject>($"{init.apihost}/?token={init.token}&name={HttpUtility.UrlEncode(title)}&list", safety: true);
            if (root == null || !root.ContainsKey("data"))
                return e.Fail("data");

            return e.Success(root["data"].ToObject<JArray>());
        });

        return ContentTpl(cache, () =>
        {
            var stpl = new SimilarTpl(cache.Value.Count);

            foreach (var j in cache.Value)
            {
                stpl.Append(
                    j.Value<string>("name") ?? j.Value<string>("original_name"),
                    j.Value<int>("year").ToString(),
                    string.Empty,
                    $"{host}/lite/mirage?orid={j.Value<string>("token_movie")}",
                    PosterApi.Size(j.Value<string>("poster"))
                );
            }

            return stpl;
        });
    }
    #endregion

    #region search
    async ValueTask<(bool refresh_proxy, int category_id, JToken data)> search(string token_movie, string imdb_id, long kinopoisk_id, string title, int serial, string original_language, int year)
    {
        string memKey = $"mirage:view:{kinopoisk_id}:{imdb_id}";
        if (0 >= kinopoisk_id && string.IsNullOrEmpty(imdb_id))
            memKey = $"mirage:viewsearch:{title}:{serial}:{original_language}:{year}";

        if (!string.IsNullOrEmpty(token_movie))
            memKey = $"mirage:view:{token_movie}";

        JObject root;

        if (!hybridCache.TryGetValue(memKey, out (int category_id, JToken data) res))
        {
            string stitle = title.ToLowerAndTrim();

            if (memKey.Contains(":viewsearch:"))
            {
                if (string.IsNullOrWhiteSpace(title) || year == 0)
                    return default;

                string apiUri = $"{init.apihost}/?token={init.token}&name={HttpUtility.UrlEncode(title)}&list={(serial == 1 ? "serial" : "movie")}";
                Diag("search-api", SafeSecretValueSummary("init_token", init.token));
                var apiTimer = Stopwatch.StartNew();
                Diag("search-api", $"request; endpoint={SafeEndpoint(apiUri)}");
                root = await httpHydra.Get<JObject>(apiUri, safety: true);
                Diag("search-api", $"response; success={root != null}; elapsed_ms={apiTimer.ElapsedMilliseconds}; items={root?["data"]?.Count() ?? 0}");
                if (root == null)
                    return (true, 0, null);

                if (root.ContainsKey("data"))
                {
                    foreach (var item in root["data"])
                    {
                        if (item.Value<string>("name")?.ToLowerAndTrim() == stitle)
                        {
                            int y = item.Value<int>("year");
                            if (y > 0 && (y == year || y == (year - 1) || y == (year + 1)))
                            {
                                if (original_language == "ru" && item.Value<string>("country")?.ToLowerAndTrim() != "россия")
                                    continue;

                                res.data = item;
                                res.category_id = item.Value<int>("category_id");
                                break;
                            }
                        }
                    }
                }
            }
            else
            {
                string apiUri = $"{init.apihost}/?token={init.token}&kp={kinopoisk_id}&imdb={imdb_id}&token_movie={token_movie}";
                Diag("search-api", $"{SafeSecretValueSummary("init_token", init.token)}; {SafeSecretValueSummary("input_token_movie", token_movie)}");
                var apiTimer = Stopwatch.StartNew();
                Diag("search-api", $"request; endpoint={SafeEndpoint(apiUri)}");
                root = await httpHydra.Get<JObject>(apiUri, safety: true);
                Diag("search-api", $"response; success={root != null}; elapsed_ms={apiTimer.ElapsedMilliseconds}; data_present={root?["data"] != null}");
                if (root == null)
                    return (true, 0, null);

                if (root.ContainsKey("data"))
                {
                    res.data = root.GetValue("data");
                    res.category_id = res.data.Value<int>("category");
                }
            }

            if (res.data != null || (root.ContainsKey("error_info") && root.Value<string>("error_info") == "not movie"))
                hybridCache.Set(memKey, res, cacheTime(res.category_id is 1 or 3 ? 120 : 40));
            else
                hybridCache.Set(memKey, res, cacheTime(2));
        }

        return (false, res.category_id, res.data);
    }
    #endregion
}
