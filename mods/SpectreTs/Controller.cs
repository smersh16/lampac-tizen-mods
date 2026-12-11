using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Shared;
using Shared.Attributes;
using Shared.Models.Base;
using Shared.Models.Templates;
using Shared.PlaywrightCore;
using Shared.Services.RxEnumerate;
using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;

namespace Spectre;

public class SpectreController : BaseOnlineController<ModuleConf>
{
    public SpectreController() : base(ModInit.conf)
    {
        loadKitInitialization = (j, i, c) =>
        {
            if (j.ContainsKey("m4s"))
                i.m4s = c.m4s;
            return i;
        };
    }

    [HttpGet, Staticache(manually: true)]
    [Route("lite/spectre")]
    async public Task<ActionResult> Index(string orid, string imdb_id, long kinopoisk_id, string title, string original_title, byte serial, string original_language, short year, int t = -1, short s = -1, bool origsource = false, bool rjson = false, bool similar = false)
    {
        if (similar)
            return await RouteSpiderSearch(title, origsource, rjson);

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        var result = await search(orid, imdb_id, kinopoisk_id, title, serial, original_language, year);
        if (result.category_id == 0 || result.data == null)
            return OnError();

        JToken data = result.data;
        string tokenMovie = data["token_movie"] != null ? data.Value<string>("token_movie") : null;
        var frame = await iframe(tokenMovie);
        if (frame.all == null)
            return OnError();

        if (result.category_id is 1 or 3)
        {
            #region Фильм
            var videosToken = frame.all["theatrical"];

            if (videosToken == null || videosToken.Type != JTokenType.Object || !videosToken.HasValues)
                videosToken = frame.all["directors"];

            var videos = videosToken?.Type == JTokenType.Object
                ? videosToken.ToObject<Dictionary<string, Dictionary<string, JObject>>>()
                : new Dictionary<string, Dictionary<string, JObject>>();

            var mtpl = new MovieTpl(title, original_title, videos.Count);

            foreach (var i in videos)
            {
                var file = i.Value.First().Value;

                string translation = file.Value<string>("translation");
                string quality = file.Value<string>("quality");
                long id = file.Value<long>("id");

                var uhdToken = file["uhd"];

                bool uhd = init.m4s && (
                    uhdToken?.Type == JTokenType.Boolean && uhdToken.Value<bool>() ||
                    uhdToken?.Type == JTokenType.Integer && uhdToken.Value<int>() == 1
                );

                string link = $"{host}/lite/spectre/video?id_file={id}&token_movie={data.Value<string>("token_movie")}";
                mtpl.Append(
                    translation,
                    link,
                    "call",
                    accsArgs($"{link.Replace("/video", "/video.m3u8")}&play=true"),
                    voice_name: uhd ? "2160p" : quality,
                    quality: uhd ? "2160p" : ""
                );
            }

            return ContentTpl(mtpl);
            #endregion
        }
        else
        {
            #region Сериал
            string defaultargs = $"&orid={orid}&imdb_id={imdb_id}&kinopoisk_id={kinopoisk_id}&title={HttpUtility.UrlEncode(title)}&original_title={HttpUtility.UrlEncode(original_title)}&year={year}&original_language={original_language}";

            if (s == -1)
            {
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

                if (seasons.First().Key.StartsWith("t"))
                {
                    var tpl = new SeasonTpl(q);

                    var seasonNumbers = new HashSet<int>();

                    foreach (var translation in seasons)
                    {
                        var file = translation.Value["file"];
                        if (file == null)
                            continue;

                        foreach (var season in file.ToObject<Dictionary<string, object>>())
                        {
                            if (int.TryParse(season.Key, out int seasonNumber))
                                seasonNumbers.Add(seasonNumber);
                        }
                    }

                    if (!seasonNumbers.Any())
                        seasonNumbers.Add(frame.active.Value<int>("seasons"));

                    foreach (int i in seasonNumbers.OrderBy(i => i))
                    {
                        tpl.Append(
                            $"{i} сезон",
                            $"{host}/lite/spectre?rjson={rjson}&s={i}{defaultargs}",
                            i.ToString()
                        );
                    }

                    return ContentTpl(tpl);
                }
                else
                {
                    var tpl = new SeasonTpl(q, seasons.Count);

                    foreach (var season in seasons)
                    {
                        tpl.Append(
                            $"{season.Key} сезон",
                            $"{host}/lite/spectre?rjson={rjson}&s={season.Key}{defaultargs}",
                            season.Key
                        );
                    }

                    return ContentTpl(tpl);
                }
                #endregion
            }
            else
            {
                var vtpl = new VoiceTpl();
                var etpl = new EpisodeTpl();
                var voices = new HashSet<int>();

                string sArhc = s.ToString();

                if (frame.all[sArhc] is JArray)
                {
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
                                $"{host}/lite/spectre?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                            );
                        }
                    }
                    #endregion

                    foreach (var episode in frame.all[sArhc])
                    {
                        foreach (var voice in episode
                            .ToObject<Dictionary<string, JObject>>()
                            .Select(i => i.Value)
                            .OrderBy(e => e.Value<short>("episode")))
                        {
                            if (voice.Value<int>("id_translation") != t)
                                continue;

                            string translation = voice.Value<string>("translation");
                            short e = voice.Value<short>("episode");

                            string link = $"{host}/lite/spectre/video?id_file={voice.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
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
                            }
                        }
                    }
                }
                else if (frame.all.ToObject<Dictionary<string, object>>().First().Key.StartsWith("t"))
                {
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
                            $"{host}/lite/spectre?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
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

                            }
                            else if (season.Value is JObject sjob)
                            {
                                foreach (var episode in sjob
                                    .ToObject<Dictionary<string, JObject>>()
                                    .OrderBy(e => e.Value.Value<short>("episode")))
                                {
                                    if (episode.Value.Value<int>("id_translation") != t)
                                        continue;

                                    string translation = episode.Value.Value<string>("translation");
                                    short e = episode.Value.Value<short>("episode");

                                    string link = $"{host}/lite/spectre/video?id_file={episode.Value.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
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
                                    }                                }
                            }
                        }
                    }
                }
                else
                {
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
                                $"{host}/lite/spectre?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                            );
                        }
                    }
                    #endregion

                    foreach (var episode in frame.all[sArhc]
                        .ToObject<Dictionary<string, Dictionary<string, JObject>>>()
                        .OrderBy(e => int.TryParse(e.Key, out int _e) ? _e : 0))
                    {
                        foreach (var voice in episode.Value.Select(i => i.Value))
                        {
                            string translation = voice.Value<string>("translation");
                            if (voice.Value<int>("id_translation") != t)
                                continue;

                            string link = $"{host}/lite/spectre/video?id_file={voice.Value<long>("id")}&token_movie={data.Value<string>("token_movie")}";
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
                        }
                    }
                }

                etpl.Append(vtpl);

                return ContentTpl(etpl);
            }
            #endregion
        }
    }


    #region Video
    [HttpGet, Staticache(manually: true)]
    [Route("lite/spectre/video")]
    [Route("lite/spectre/video.m3u8")]
    async public Task<ActionResult> Video(long id_file, string token_movie, bool play)
    {
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        string streamId = !init.mux
            ? "muxoff"
            : Guid.NewGuid().ToString("N");

        if (init.debug)
            Console.WriteLine("streamId: " + streamId);

        var result = await goMovie($"{init.linkhost}/?token_movie={token_movie}&token={init.token}", id_file, streamId);

        if (init.debug)
        {
            int streamCount = result.streams?.data?.Count ?? 0;
            bool hasWatch = result.watch != null;
            bool hasWsUri = !string.IsNullOrEmpty(result.watch?.wsBaseUri);
            Console.WriteLine($"SpectreTs: goMovie result watch={hasWatch} wsUri={hasWsUri} streams={streamCount}");
        }

        if (result.streams?.data is not { Count: > 0 } || string.IsNullOrEmpty(result.watch?.wsBaseUri))
            return OnError();

        bool res = await Service.AddOrUpdate(streamId, result.watch, HttpContext.RequestAborted);
        if (!res)
        {
            if (init.debug)
                Console.WriteLine("SpectreTs: Service.AddOrUpdate returned false");
            return OnError();
        }

        var streams = result.streams;

        if (UseTs() && await TsRemux.IsAvailable(init.ffmpeg))
        {
            // ТВ обычно не декодируют >1080p (AV1) — режем по remux_maxq и ставим лучшее первым.
            // Ссылки качеств — это /proxy-ссылки модуля (с токенами Spectre), ремакс читает их как обычный клиент.
            var tsstreams = new StreamQualityTpl();

            foreach (var q in streams.data
                .Where(x => init.remux_maxq <= 0 || QualityHeight(x.quality) == 0 || QualityHeight(x.quality) <= init.remux_maxq)
                .OrderByDescending(x => QualityHeight(x.quality)))
            {
                string tsid = TsRemux.Register(q.link, null);
                tsstreams.Append(accsArgs($"{host}/lite/spectre/ts.m3u8?id={tsid}"), q.quality);
            }

            if (tsstreams.Any())
                streams = tsstreams;
        }

        var first = streams.Firts();

        if (play)
            return Redirect(first.link);

        return ContentTo(VideoTpl.ToJson(
            "play",
            first.link,
            "auto",
            streamquality: streams,
            vast: init.vast,
            httpContext: HttpContext
        ));
    }
    #endregion

    #region TS remux
    static int QualityHeight(string quality)
    {
        return int.TryParse(Regex.Match(quality ?? "", @"\d+").Value, out int h) ? h : 0;
    }

    bool UseTs()
    {
        if (!init.remux_ts)
            return false;

        if (string.IsNullOrEmpty(init.remux_ua))
            return true;

        string ua = Request.Headers["User-Agent"].ToString();
        return Regex.IsMatch(ua, init.remux_ua, RegexOptions.IgnoreCase);
    }

    [HttpGet]
    [Route("lite/spectre/ts.m3u8")]
    async public Task<ActionResult> TsPlaylist(string id)
    {
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        if (!TsRemux.TryGetStream(id, out string url, out var headers))
            return NotFound();

        var session = await TsRemux.Create(url, headers, null);
        if (session == null)
        {
            // ремакс невозможен/не нужен (поток уже TS, шифрование, ошибка загрузки) — отдаём как раньше
            return Redirect(url);
        }

        var sb = new StringBuilder();
        sb.Append("#EXTM3U\n#EXT-X-VERSION:3\n");
        sb.Append("#EXT-X-TARGETDURATION:").Append((int)Math.Ceiling(session.durations.Max())).Append('\n');
        sb.Append("#EXT-X-MEDIA-SEQUENCE:0\n#EXT-X-PLAYLIST-TYPE:VOD\n");

        for (int i = 0; i < session.segments.Length; i++)
        {
            sb.Append("#EXTINF:").Append(session.durations[i].ToString("0.000", CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append(host).Append("/lite/spectre/tsseg/").Append(session.id).Append('/').Append(i).Append(".ts\n");
        }

        sb.Append("#EXT-X-ENDLIST\n");

        return Content(sb.ToString(), "application/vnd.apple.mpegurl");
    }

    [HttpGet]
    [AllowAnonymous]
    [Route("lite/spectre/tsseg/{sid}/{index:int}.ts")]
    async public Task<ActionResult> TsSegment(string sid, int index)
    {
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        if (!TsRemux.TryGet(sid, out var session) || index < 0 || index >= session.segments.Length)
            return NotFound();

        byte[] data = await TsRemux.GetSegment(session, index, init.ffmpeg, HttpContext.RequestAborted);
        if (data == null)
            return StatusCode(502);

        return File(data, "video/MP2T", enableRangeProcessing: true);
    }
    #endregion

    #region SpiderSearch
    [HttpGet, Staticache(manually: true)]
    [Route("lite/spectre-search")]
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
                    $"{host}/lite/spectre?orid={j.Value<string>("token_movie")}",
                    PosterApi.Size(j.Value<string>("poster"))
                );
            }

            return stpl;
        });
    }
    #endregion


    #region search
    async ValueTask<(bool refresh_proxy, int category_id, JToken data)> search(string token_movie, string imdb_id, long kinopoisk_id, string title, byte serial, string original_language, short year)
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

                root = await httpHydra.Get<JObject>($"{init.apihost}/?token={init.token}&name={HttpUtility.UrlEncode(title)}&list={(serial == 1 ? "serial" : "movie")}", safety: true);
                if (root == null)
                    return (true, 0, null);

                if (root.ContainsKey("data"))
                {
                    foreach (var item in root["data"])
                    {
                        if (item.Value<string>("name")?.ToLowerAndTrim() == stitle)
                        {
                            short y = item.Value<short>("year");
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
                root = await httpHydra.Get<JObject>($"{init.apihost}/?token={init.token}&kp={kinopoisk_id}&imdb={imdb_id}&token_movie={token_movie}", safety: true);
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

    #region iframe
    async Task<(JToken all, JToken active)> iframe(string token_movie)
    {
        if (string.IsNullOrEmpty(token_movie))
            return default;

        string memKey = $"mirage:iframe:{token_movie}";
        if (!hybridCache.TryGetValue(memKey, out (JToken all, JToken active) cache))
        {
            string json = null;

            string uri = $"{init.linkhost}/?token_movie={token_movie}&token={init.token}";

            await httpHydra.GetSpan(uri, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7"),
                ("referer", "https://kinogo-go.tv/"),
                ("sec-fetch-dest", "iframe"),
                ("sec-fetch-mode", "navigate"),
                ("sec-fetch-site", "cross-site"),
                ("upgrade-insecure-requests", "1")
            ),
            spanAction: html =>
            {
                json = Rx.Match(html, "fileList = JSON.parse\\('([^\n\r]+)'\\);");
            });

            if (string.IsNullOrEmpty(json))
                return default;

            try
            {
                var root = JsonConvert.DeserializeObject<JObject>(json);
                if (root == null || !root.ContainsKey("all"))
                    return default;

                cache = (root["all"], root["active"]);

                hybridCache.Set(memKey, cache, cacheTime(40));
            }
            catch { return default; }
        }

        return cache;
    }
    #endregion

    static string SafeDiagnosticException(Exception ex)
    {
        if (ex == null)
            return "unknown";

        string message = Regex.Replace(ex.Message ?? "", @"https?://[^\s""']+", "[URL]");
        message = Regex.Replace(message, @"(?i)\b(token_movie|token|pnk|pnr|sid)=?[^&\s,;]*", "$1=[REDACTED]");
        return $"{ex.GetType().Name}: {message}";
    }

    static string SafeDiagnosticPath(string url)
    {
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri parsed))
            return "[unknown]";

        var segments = parsed.AbsolutePath.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            // HLS token paths can contain very long opaque credentials.
            if (segments[i].Length > 80)
                segments[i] = "[redacted]";
        }

        return string.Join("/", segments);
    }

    static string SafeDiagnosticHost(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsed))
            return "[unknown]";

        return $"{parsed.Scheme}://{parsed.Host}";
    }

    static bool IsHlsPlaylistUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri parsed)
            && parsed.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
    }

    static string SafeDiagnosticWsPayload(string payload)
    {
        if (string.IsNullOrEmpty(payload))
            return "empty";

        try
        {
            var token = JToken.Parse(payload);
            if (token is JObject obj)
            {
                string fields = string.Join(", ", obj.Properties()
                    .Take(24)
                    .Select(p => $"{p.Name}:{p.Value?.Type}"));

                string markers = string.Join(", ", obj.Properties()
                    .Where(p => new[] { "type", "event", "action", "cmd", "status" }
                        .Contains(p.Name, StringComparer.OrdinalIgnoreCase))
                    .Select(p =>
                    {
                        if (p.Value?.Type == JTokenType.String)
                        {
                            string value = p.Value.Value<string>();
                            return $"{p.Name}={(Regex.IsMatch(value ?? "", @"^[A-Za-z0-9_.:-]{1,32}$") ? value : "string(" + (value?.Length ?? 0) + ")")}";
                        }

                        if (p.Value?.Type is JTokenType.Integer or JTokenType.Float or JTokenType.Boolean)
                            return $"{p.Name}={p.Value}";

                        return $"{p.Name}:{p.Value?.Type}";
                    }));

                return $"json chars={payload.Length} fields=[{fields}] markers=[{markers}]";
            }

            return $"json type={token.Type} chars={payload.Length}";
        }
        catch
        {
            return $"non-json chars={payload.Length}";
        }
    }

    static string SafeDiagnosticHtmlSummary(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return "empty";

        string title = Regex.Match(html, @"(?is)<title[^>]*>(.*?)</title>").Groups[1].Value;
        title = HttpUtility.HtmlDecode(Regex.Replace(title, @"<[^>]+>", " "));
        title = Regex.Replace(title, @"\s+", " ").Trim();

        string text = Regex.Replace(html, @"(?is)<(script|style|noscript)\b[^>]*>.*?</\1>", " ");
        text = Regex.Replace(text, @"<[^>]+>", " ");
        text = HttpUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        text = Regex.Replace(text, @"https?://[^\s""'<>]+", "[URL]");
        text = Regex.Replace(text, @"[A-Za-z0-9_=-]{100,}", "[long-value-redacted]");

        if (title.Length > 120)
            title = title.Substring(0, 120);
        if (text.Length > 360)
            text = text.Substring(0, 360);

        return $"title=[{title}] text=[{text}] chars={html.Length}";
    }

    static string SafeDiagnosticHeaderHost(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "absent";

        if (Uri.TryCreate(value, UriKind.Absolute, out Uri parsed))
            return $"{parsed.Scheme}://{parsed.Host}";

        return "present-unparsed";
    }

    static string SafeDiagnosticUri(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "empty";

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri parsed))
            return $"unparsed length={value.Length}";

        var segments = parsed.AbsolutePath.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            // Opaque CDN credentials are often embedded in path segments.
            if (segments[i].Length > 24)
                segments[i] = "[redacted]";
        }

        string path = string.Join("/", segments);
        string queryKeys = string.Join(",", parsed.Query.TrimStart('?')
            .Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=')[0])
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Take(12));

        return $"{parsed.Scheme}://{parsed.Host}{path} queryKeys=[{queryKeys}]";
    }

    static string SafeDiagnosticErrorPayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return "empty";

        string Redact(string value)
        {
            value = Regex.Replace(value ?? "", @"https?://[^\s""'<>]+", "[URL]");
            value = Regex.Replace(value, @"(?i)\b(token_movie|token|pnk|pnr|sid)=?[^&\s,;""']*", "$1=[REDACTED]");
            value = Regex.Replace(value, @"[A-Za-z0-9_=-]{100,}", "[long-value-redacted]");
            value = Regex.Replace(value, @"\s+", " ").Trim();
            return value.Length > 160 ? value.Substring(0, 160) : value;
        }

        string normalizedPayload = payload;
        string formKeys = "none";

        // The player sends /errors as application/x-www-form-urlencoded:
        // token=...&payload=<url-encoded JSON>. Decode only the payload field;
        // never log the form's token value.
        if (!payload.TrimStart().StartsWith("{", StringComparison.Ordinal)
            && !payload.TrimStart().StartsWith("[", StringComparison.Ordinal))
        {
            try
            {
                var form = HttpUtility.ParseQueryString(payload);
                formKeys = string.Join(",", form.AllKeys
                    .Where(key => !string.IsNullOrWhiteSpace(key))
                    .Select(key => Regex.Replace(key, @"[^A-Za-z0-9_.-]", "_"))
                    .Take(20));

                string embeddedPayload = form["payload"];
                if (!string.IsNullOrWhiteSpace(embeddedPayload))
                    normalizedPayload = embeddedPayload;
            }
            catch
            {
                // Keep the original payload for the safe fallback below.
            }
        }

        try
        {
            var token = JToken.Parse(normalizedPayload);
            if (token is JObject obj)
            {
                string fields = string.Join(", ", obj.DescendantsAndSelf()
                    .OfType<JProperty>()
                    .Take(48)
                    .Select(p => $"{p.Path}:{p.Value?.Type}"));

                var markerNames = new[]
                {
                    "type", "event", "action", "code", "status", "error",
                    "message", "reason", "description", "name", "category",
                    "httpstatus", "errorcode", "errormessage", "details",
                    "url", "manifesturl", "responseurl", "errorname",
                    "errorstack", "httptext", "mediaerrormessage"
                };

                string markers = string.Join(", ", obj.DescendantsAndSelf()
                    .OfType<JProperty>()
                    .Where(p => markerNames.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
                    .Take(24)
                    .Select(p =>
                    {
                        if (string.Equals(p.Name, "token", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(p.Name, "token_movie", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(p.Name, "sid", StringComparison.OrdinalIgnoreCase))
                            return $"{p.Path}=[REDACTED]";

                        if (p.Value?.Type == JTokenType.String)
                        {
                            string value = p.Value.Value<string>();
                            if (p.Name.IndexOf("url", StringComparison.OrdinalIgnoreCase) >= 0)
                                return $"{p.Path}=[{SafeDiagnosticUri(value)}]";

                            return $"{p.Path}=[{Redact(value)}]";
                        }

                        if (p.Value?.Type is JTokenType.Integer or JTokenType.Float or JTokenType.Boolean)
                            return $"{p.Path}={p.Value}";

                        return $"{p.Path}:{p.Value?.Type}";
                    }));

                return $"formKeys=[{formKeys}] json chars={normalizedPayload.Length} fields=[{fields}] markers=[{markers}]";
            }

            return $"formKeys=[{formKeys}] json type={token.Type} chars={normalizedPayload.Length}";
        }
        catch
        {
            return $"formKeys=[{formKeys}] non-json chars={normalizedPayload.Length} preview=[{Redact(normalizedPayload)}]";
        }
    }

    static string SafeDiagnosticPlaylistSummary(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "empty";

        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToArray();

        var tags = lines
            .Where(line => line.StartsWith("#", StringComparison.Ordinal))
            .Select(line => line.Split(':')[0])
            .Distinct()
            .Take(12);

        var uris = lines
            .Where(line => !line.StartsWith("#", StringComparison.Ordinal))
            .Take(3)
            .Select(line =>
            {
                if (Uri.TryCreate(line, UriKind.Absolute, out Uri absolute))
                    return $"absolute host={absolute.Host} ext={System.IO.Path.GetExtension(absolute.AbsolutePath)}";

                return $"relative ext={System.IO.Path.GetExtension(line.Split('?')[0])}";
            });

        int uriCount = lines.Count(line => !line.StartsWith("#", StringComparison.Ordinal));
        return $"chars={text.Length} tags=[{string.Join(",", tags)}] uriCount={uriCount} uriShapes=[{string.Join("; ", uris)}] map={text.Contains("#EXT-X-MAP", StringComparison.Ordinal)} key={text.Contains("#EXT-X-KEY", StringComparison.Ordinal)} streamInf={text.Contains("#EXT-X-STREAM-INF", StringComparison.Ordinal)} extinf={text.Contains("#EXTINF", StringComparison.Ordinal)}";
    }

    static string SafeDiagnosticHlsValue(JToken value)
    {
        if (value == null)
            return "null";

        if (value.Type != JTokenType.String)
            return $"type={value.Type}";

        string link = value.Value<string>()?.Trim();
        if (string.IsNullOrEmpty(link))
            return "empty";

        string[] alternatives = link.Split(new[] { " or " }, StringSplitOptions.RemoveEmptyEntries);
        var descriptions = alternatives.Select((part, index) =>
        {
            part = part.Trim();
            if (Uri.TryCreate(part, UriKind.Absolute, out Uri absolute))
                return $"{index}:absolute scheme={absolute.Scheme} host={absolute.Host} extension={System.IO.Path.GetExtension(absolute.AbsolutePath)} hasQuery={!string.IsNullOrEmpty(absolute.Query)} length={part.Length}";

            if (Uri.TryCreate(part, UriKind.Relative, out _))
                return $"{index}:relative startsWithSlash={part.StartsWith("/")} hasQuery={part.Contains("?")} length={part.Length}";

            return $"{index}:unparsed length={part.Length}";
        });

        return $"alternatives={alternatives.Length} [{string.Join("; ", descriptions)}]";
    }

    #region goMovie
    async Task<(WatchMux watch, StreamQualityTpl streams)> goMovie(string uri, long id_file, string streamId)
    {
        bool moviesResponseSeen = false;
        bool hlsProbeForwarded = false;
        bool hlsProbeFinished = false;
        bool moviesResponseProcessed = false;
        bool waitForHlsProbe = false;
        string[] diagnosticHlsAlternatives = Array.Empty<string>();
        var diagnosticHlsAlternativesReady = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        string diagnosticPrimaryHlsUrl = null;
        var diagnosticBrowserAlternativeUrls = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            if (init.debug)
                Console.WriteLine($"SpectreTs: goMovie started id_file={id_file}");

            var watch = new WatchMux() { streamId = streamId, proxy = proxy };

            var streamquality = new StreamQualityTpl();

            using (var browser = new PlaywrightBrowser())
            {
                var page = await browser.NewPageAsync(init.plugin, proxy: proxy_data).ConfigureAwait(false);
                if (page == null)
                {
                    if (init.debug)
                        Console.WriteLine("SpectreTs: Playwright NewPageAsync returned null");
                    return default;
                }

                if (init.debug)
                    Console.WriteLine("SpectreTs: Playwright page created");

                void CompleteHlsProbeIfReady()
                {
                    if (waitForHlsProbe && moviesResponseProcessed && hlsProbeFinished && !browser.IsCompleted)
                        browser.SetPageResult(null);
                }

                if (init.debug)
                {
                    page.Request += (_, request) =>
                    {
                        Console.WriteLine($"SpectreTs: page request {request.Method} {SafeDiagnosticPath(request.Url)}");

                        if (request.Method == "POST"
                            && Uri.TryCreate(request.Url, UriKind.Absolute, out Uri requestUri)
                            && requestUri.AbsolutePath.EndsWith("/errors", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                Console.WriteLine($"SpectreTs: player error POST payload=[{SafeDiagnosticErrorPayload(request.PostData)}]");
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("SpectreTs: player error POST payload read failed: " + SafeDiagnosticException(ex));
                            }
                        }
                    };

                    page.RequestFinished += async (_, request) =>
                    {
                        try
                        {
                            var response = await request.ResponseAsync().ConfigureAwait(false);
                            Console.WriteLine($"SpectreTs: page requestfinished {request.Method} {SafeDiagnosticPath(request.Url)} status={response?.Status.ToString() ?? "no-response"}");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("SpectreTs: page requestfinished response lookup exception: " + SafeDiagnosticException(ex));
                        }
                    };

                    page.RequestFailed += (_, request) =>
                    {
                        Console.WriteLine($"SpectreTs: page requestfailed {request.Method} {SafeDiagnosticPath(request.Url)} failure={request.Failure ?? "unknown"}");

                        if (hlsProbeForwarded && IsHlsPlaylistUrl(request.Url))
                        {
                            if (string.Equals(request.Url, diagnosticPrimaryHlsUrl, StringComparison.Ordinal))
                            {
                                hlsProbeFinished = true;
                                Console.WriteLine($"SpectreTs: primary HLS browser request failed failure={request.Failure ?? "unknown"}");
                                CompleteHlsProbeIfReady();
                            }
                            else if (diagnosticBrowserAlternativeUrls.Contains(request.Url))
                            {
                                Console.WriteLine($"SpectreTs: alternative HLS browser fetch failed host={SafeDiagnosticHost(request.Url)} failure={request.Failure ?? "unknown"}");
                            }
                        }
                    };

                    page.WebSocket += (_, ws) =>
                    {
                        Console.WriteLine($"SpectreTs: page websocket opened endpoint={SafeDiagnosticHost(ws.Url)} path={SafeDiagnosticPath(ws.Url)}");

                        int sentFrames = 0;
                        int receivedFrames = 0;

                        ws.FrameSent += (_, frame) =>
                        {
                            sentFrames++;
                            if (sentFrames <= 12)
                                Console.WriteLine($"SpectreTs: websocket frame sent #{sentFrames} {SafeDiagnosticWsPayload(frame.Text)}");
                            else if (sentFrames == 13)
                                Console.WriteLine("SpectreTs: websocket sent frame logging limit reached");
                        };

                        ws.FrameReceived += (_, frame) =>
                        {
                            receivedFrames++;
                            if (receivedFrames <= 12)
                                Console.WriteLine($"SpectreTs: websocket frame received #{receivedFrames} {SafeDiagnosticWsPayload(frame.Text)}");
                            else if (receivedFrames == 13)
                                Console.WriteLine("SpectreTs: websocket received frame logging limit reached");
                        };

                        ws.SocketError += (_, error) =>
                        {
                            string safeError = Regex.Replace(error ?? "unknown", @"https?://[^\s""']+", "[URL]");
                            if (safeError.Length > 160)
                                safeError = safeError.Substring(0, 160);
                            Console.WriteLine($"SpectreTs: websocket socket error={safeError}");
                        };

                        ws.Close += (_, _) =>
                        {
                            Console.WriteLine($"SpectreTs: page websocket closed sentFrames={sentFrames} receivedFrames={receivedFrames}");
                        };
                    };
                }

                page.Response += async (_, resp) =>
                {
                    try
                    {
                        if (init.debug)
                            Console.WriteLine($"SpectreTs: page response {resp.Request.Method} {SafeDiagnosticPath(resp.Url)} status={resp.Status}");

                        if (init.debug && resp.Request.ResourceType == "script")
                        {
                            try
                            {
                                string scriptText = await resp.TextAsync().ConfigureAwait(false);
                                string[] markers = {
                                    "WebSocket", "config_update", "playback_start", "edge_hash",
                                    "Accepts-Controls", "Authorizations", "hlsSource", "audioId",
                                    "master.m3u8", "XMLHttpRequest"
                                };
                                string found = string.Join(",", markers.Where(marker =>
                                    scriptText.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0));
                                bool hasWsUrl = Regex.IsMatch(scriptText, @"wss?://", RegexOptions.IgnoreCase);
                                Console.WriteLine($"SpectreTs: page script probe path={SafeDiagnosticPath(resp.Url)} chars={scriptText.Length} markers=[{found}] websocketUrlLiteral={hasWsUrl}");
                            }
                            catch (Exception scriptEx)
                            {
                                Console.WriteLine("SpectreTs: page script probe failed: " + SafeDiagnosticException(scriptEx));
                            }
                        }

                        if (init.debug
                            && resp.Request.Method == "POST"
                            && Uri.TryCreate(resp.Url, UriKind.Absolute, out Uri responseUri)
                            && responseUri.AbsolutePath.EndsWith("/errors", StringComparison.OrdinalIgnoreCase))
                        {
                            string errorContentType = resp.Headers.TryGetValue("content-type", out string errorType)
                                ? errorType.Split(';')[0]
                                : "unknown";
                            string errorBody = null;
                            try
                            {
                                errorBody = await resp.TextAsync().ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("SpectreTs: player error response body read failed: " + SafeDiagnosticException(ex));
                            }

                            Console.WriteLine($"SpectreTs: player error response status={resp.Status} contentType={errorContentType} payload=[{SafeDiagnosticErrorPayload(errorBody)}]");
                            return;
                        }

                        bool isPrimaryHlsProbe = string.Equals(resp.Url, diagnosticPrimaryHlsUrl, StringComparison.Ordinal);
                        bool isBrowserAlternativeProbe = diagnosticBrowserAlternativeUrls.Contains(resp.Url);

                        if (init.debug && IsHlsPlaylistUrl(resp.Url) && (isPrimaryHlsProbe || isBrowserAlternativeProbe))
                        {
                            string contentType = resp.Headers.TryGetValue("content-type", out string contentTypeValue)
                                ? contentTypeValue.Split(';')[0]
                                : "unknown";

                            var requestHeaders = resp.Request.Headers;
                            string originHost = requestHeaders.TryGetValue("origin", out string originValue)
                                ? SafeDiagnosticHeaderHost(originValue)
                                : "absent";
                            string refererHost = requestHeaders.TryGetValue("referer", out string refererValue)
                                ? SafeDiagnosticHeaderHost(refererValue)
                                : "absent";
                            string requestShape = $"resourceType={resp.Request.ResourceType} origin={originHost} referer={refererHost} userAgentPresent={requestHeaders.ContainsKey("user-agent")} cookiePresent={requestHeaders.ContainsKey("cookie")} authorizationPresent={requestHeaders.ContainsKey("authorization")} authorizationsPresent={requestHeaders.ContainsKey("authorizations")} acceptsControlsPresent={requestHeaders.ContainsKey("accepts-controls")}";

                            string[] responseHeaderNames = { "server", "via", "www-authenticate", "cf-cache-status", "cf-ray", "x-cache", "x-served-by", "x-request-id" };
                            string responseHeaderSummary = string.Join(", ", responseHeaderNames
                                .Where(name => resp.Headers.ContainsKey(name))
                                .Select(name =>
                                {
                                    string value = resp.Headers[name];
                                    if (name == "cf-ray" || name == "x-request-id")
                                        return $"{name}=present";
                                    return $"{name}={(value.Length > 100 ? value.Substring(0, 100) : value)}";
                                }));

                            string playlistText = null;
                            try
                            {
                                playlistText = await resp.TextAsync().ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("SpectreTs: HLS browser probe body read failed: " + SafeDiagnosticException(ex));
                            }

                            string bodySummary = resp.Status >= 400
                                ? SafeDiagnosticHtmlSummary(playlistText)
                                : SafeDiagnosticPlaylistSummary(playlistText);

                            string probeKind = isPrimaryHlsProbe ? "primary" : "alternative";
                            Console.WriteLine($"SpectreTs: HLS browser {probeKind} response request=[{requestShape}] status={resp.Status} contentType={contentType} headers=[{responseHeaderSummary}] summary=[{bodySummary}]");

                            // A browser-side fetch from this same page uses the browser network
                            // stack, CORS processing and browser-generated Origin/Referer headers.
                            // This is intentionally a diagnostic probe; player playback is unchanged.
                            if (isPrimaryHlsProbe && resp.Status >= 400)
                            {
                                if (!diagnosticHlsAlternativesReady.Task.IsCompleted)
                                    await Task.WhenAny(diagnosticHlsAlternativesReady.Task, Task.Delay(3000)).ConfigureAwait(false);

                                var alternatives = diagnosticHlsAlternativesReady.Task.IsCompleted
                                    ? diagnosticHlsAlternativesReady.Task.Result
                                    : Array.Empty<string>();

                                var browserAlternatives = alternatives.Skip(1).ToArray();
                                foreach (string alternative in browserAlternatives)
                                    diagnosticBrowserAlternativeUrls.Add(alternative);

                                if (browserAlternatives.Length == 0)
                                {
                                    Console.WriteLine("SpectreTs: browser alternative probes skipped; no additional URLs were parsed");
                                }
                                else
                                {
                                    Console.WriteLine($"SpectreTs: starting same-page browser fetch probes count={browserAlternatives.Length}");

                                    try
                                    {
                                        IFrame playerFrame = null;
                                        if (requestHeaders.TryGetValue("origin", out string playerOrigin)
                                            && Uri.TryCreate(playerOrigin, UriKind.Absolute, out Uri playerOriginUri))
                                        {
                                            playerFrame = page.Frames.FirstOrDefault(frame =>
                                                Uri.TryCreate(frame.Url, UriKind.Absolute, out Uri frameUri)
                                                && string.Equals(frameUri.Host, playerOriginUri.Host, StringComparison.OrdinalIgnoreCase));
                                        }

                                        if (playerFrame == null)
                                        {
                                            Console.WriteLine($"SpectreTs: same-origin player frame not found expectedOrigin={SafeDiagnosticHeaderHost(playerOrigin ?? "")} availableFrameHosts=[{string.Join(", ", page.Frames.Select(frame => SafeDiagnosticHost(frame.Url)))}]");
                                        }
                                        else
                                        {
                                            Console.WriteLine($"SpectreTs: same-origin player frame selected host={SafeDiagnosticHost(playerFrame.Url)}");

                                            string[] fetchResults = await playerFrame.EvaluateAsync<string[]>(
                                                "async (urls) => { const out = []; for (const url of urls) { try { const r = await fetch(url, { method: 'GET', cache: 'no-store' }); let body = ''; try { body = await r.text(); } catch (_) {} out.push('status=' + r.status + ' contentType=' + (r.headers.get('content-type') || 'unknown') + ' chars=' + body.length + ' m3u8=' + body.trimStart().startsWith('#EXTM3U')); } catch (e) { out.push('fetch-error=' + String(e).slice(0, 120)); } } return out; }",
                                                browserAlternatives).ConfigureAwait(false);

                                            for (int i = 0; i < fetchResults.Length; i++)
                                                Console.WriteLine($"SpectreTs: same-origin browser fetch index={i + 1} host={SafeDiagnosticHost(browserAlternatives[i])} result=[{fetchResults[i]}]");
                                        }
                                    }
                                    catch (Exception fetchEx)
                                    {
                                        Console.WriteLine("SpectreTs: same-origin browser fetch evaluation failed: " + SafeDiagnosticException(fetchEx));
                                    }
                                }
                            }

                            if (isPrimaryHlsProbe)
                            {
                                hlsProbeFinished = true;
                                CompleteHlsProbeIfReady();
                            }

                            return;
                        }

                        if (browser.IsCompleted || resp.Request.Method != "POST" || !resp.Url.Contains("/movies/"))
                            return;

                        moviesResponseSeen = true;

                        if (init.debug)
                            Console.WriteLine($"SpectreTs: POST /movies/ response status={resp.Status}");

                        if (resp.Status != 200)
                        {
                            if (init.debug)
                                Console.WriteLine($"SpectreTs: /movies/ rejected with HTTP {resp.Status}");
                            diagnosticHlsAlternativesReady.TrySetResult(Array.Empty<string>());
                            browser.SetPageResult(null);
                            return;
                        }

                        string json = await resp.TextAsync().ConfigureAwait(false);
                        if (init.debug)
                            Console.WriteLine($"SpectreTs: /movies/ body received length={json?.Length ?? 0}");

                        var jo = JsonConvert.DeserializeObject<JObject>(json);
                        if (jo == null)
                        {
                            if (init.debug)
                                Console.WriteLine("SpectreTs: /movies/ JSON deserialized to null");
                            diagnosticHlsAlternativesReady.TrySetResult(Array.Empty<string>());
                            browser.SetPageResult(null);
                            return;
                        }

                        if (init.debug)
                        {
                            var defaultItem = jo["hlsSource"]?.Children<JObject>()
                                .FirstOrDefault(x => (bool?)x["default"] == true)
                                ?? jo["hlsSource"]?.Children<JObject>().FirstOrDefault();

                            var quality = defaultItem?["quality"] as JObject;
                            JToken qualityValue = quality?["1080"]
                                ?? quality?.Properties().FirstOrDefault()?.Value;

                            string rawAlternatives = qualityValue?.Type == JTokenType.String
                                ? qualityValue.Value<string>()
                                : null;

                            diagnosticHlsAlternatives = (rawAlternatives ?? "")
                                .Split(new[] { " or " }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(x => x.Trim())
                                .Where(x => Uri.TryCreate(x, UriKind.Absolute, out Uri parsed)
                                    && parsed.Scheme == Uri.UriSchemeHttps
                                    && (parsed.Host.EndsWith(".userplay.live", StringComparison.OrdinalIgnoreCase)
                                        || parsed.Host.EndsWith(".play-revers.live", StringComparison.OrdinalIgnoreCase)
                                        || parsed.Host.EndsWith(".reserve-stream.com", StringComparison.OrdinalIgnoreCase)))
                                .Take(3)
                                .ToArray();

                            diagnosticBrowserAlternativeUrls.Clear();
                            foreach (string alternative in diagnosticHlsAlternatives.Skip(1))
                                diagnosticBrowserAlternativeUrls.Add(alternative);

                            diagnosticHlsAlternativesReady.TrySetResult(diagnosticHlsAlternatives);
                            Console.WriteLine($"SpectreTs: HLS alternatives prepared count={diagnosticHlsAlternatives.Length} hosts=[{string.Join(", ", diagnosticHlsAlternatives.Select(SafeDiagnosticHost))}]");
                        }

                        if (init.debug)
                        {
                            string topLevelShape = string.Join(", ", jo.Properties()
                                .Select(p => $"{p.Name}:{p.Value?.Type}"));
                            var nestedSessionFields = jo.Descendants()
                                .OfType<JProperty>()
                                .Where(p => string.Equals(p.Name, "pnr", StringComparison.OrdinalIgnoreCase)
                                    || string.Equals(p.Name, "pnk", StringComparison.OrdinalIgnoreCase))
                                .Select(p => p.Path)
                                .Distinct()
                                .ToArray();

                            var firstHlsItem = jo["hlsSource"]?.Children<JObject>().FirstOrDefault();
                            string firstHlsShape = firstHlsItem == null
                                ? "none"
                                : string.Join(", ", firstHlsItem.Properties()
                                    .Select(p => $"{p.Name}:{p.Value?.Type}"));

                            string qualityShape = firstHlsItem?["quality"] is JObject diagnosticQuality
                                ? string.Join(", ", diagnosticQuality.Properties()
                                    .Select(p => $"{p.Name}:{p.Value?.Type}"))
                                : "none";

                            string completeJsonShape = string.Join(", ", jo.DescendantsAndSelf()
                                .OfType<JProperty>()
                                .Take(100)
                                .Select(p => $"{p.Path}:{p.Value?.Type}"));

                            var diagnosticHlsItems = jo["hlsSource"]?.Children<JObject>().ToArray() ?? Array.Empty<JObject>();
                            Console.WriteLine($"SpectreTs: /movies/ top-level JSON fields=[{topLevelShape}]");
                            Console.WriteLine($"SpectreTs: /movies/ nested pnr/pnk paths=[{string.Join(", ", nestedSessionFields)}]");
                            Console.WriteLine($"SpectreTs: /movies/ first hlsSource item fields=[{firstHlsShape}]");
                            Console.WriteLine($"SpectreTs: /movies/ first hlsSource quality keys/types=[{qualityShape}]");
                            Console.WriteLine($"SpectreTs: /movies/ complete JSON shape=[{completeJsonShape}]");
                            Console.WriteLine($"SpectreTs: /movies/ hlsSource item count={diagnosticHlsItems.Length}");

                            for (int i = 0; i < diagnosticHlsItems.Length; i++)
                            {
                                var item = diagnosticHlsItems[i];
                                string label = item["label"]?.ToString() ?? "[none]";
                                bool isDefault = (bool?)item["default"] == true;
                                bool audioIdPresent = !string.IsNullOrEmpty(item["audioId"]?.ToString());
                                string links = item["quality"] is JObject itemQuality
                                    ? string.Join(", ", itemQuality.Properties()
                                        .Select(p => $"{p.Name}:[{SafeDiagnosticHlsValue(p.Value)}]"))
                                    : "none";

                                Console.WriteLine($"SpectreTs: /movies/ hlsSource[{i}] label={label} default={isDefault} audioIdPresent={audioIdPresent} quality=[{links}]");
                            }
                        }

                        string pnr = jo?.Value<string>("pnr");
                        string pnk = jo?.Value<string>("pnk");

                        int hlsSourceCount = jo["hlsSource"]?.Children<JObject>().Count() ?? 0;

                        if (init.debug)
                            Console.WriteLine($"SpectreTs: /movies/ fields pnr={(!string.IsNullOrEmpty(pnr))} pnk={(!string.IsNullOrEmpty(pnk))} hlsSourceItems={hlsSourceCount}");

                        if (!string.IsNullOrEmpty(pnr) && !string.IsNullOrEmpty(pnk))
                        {
                            string defaultOrigin = init.linkhost.TrimEnd('/');
                            watch.requestOrigin = resp.Request.Headers.TryGetValue("origin", out string reqOrigin) && !string.IsNullOrEmpty(reqOrigin)
                                ? reqOrigin
                                : defaultOrigin;
                            watch.requestReferer = resp.Request.Headers.TryGetValue("referer", out string reqReferer) && !string.IsNullOrEmpty(reqReferer)
                                ? reqReferer
                                : defaultOrigin + "/";

                            watch.wsBaseUri = $"{pnr}?sid={Uri.EscapeDataString(pnk)}&v=2.1";
                            watch.pnw_sec = jo.Value<int?>("pnw") ?? 0;
                            watch.pnc = jo["pnc"] is JArray pncArr
                                ? pncArr.Values<string>().Where(x => !string.IsNullOrEmpty(x)).ToArray()
                                : null;

                            var selectedItem =
                                jo["hlsSource"]?
                                    .Children<JObject>()
                                    .FirstOrDefault(x => (bool?)x["default"] == true)
                                ??
                                jo["hlsSource"]?
                                    .FirstOrDefault() as JObject;

                            if (selectedItem != null)
                            {
                                string audioId = selectedItem["audioId"]?.ToString();
                                if (!string.IsNullOrEmpty(audioId))
                                    watch.track_id = audioId;

                                if (selectedItem["quality"] is JObject qualityObj)
                                {
                                    foreach (var q in qualityObj.Children<JProperty>()
                                        .OrderByDescending(p => int.TryParse(p.Name, out int n) ? n : 0))
                                    {
                                        if (!init.m4s && (q.Name == "2160" || q.Name == "1440"))
                                            continue;

                                        string link = (string)q.Value;
                                        if (string.IsNullOrWhiteSpace(link))
                                            continue;

                                        if (string.IsNullOrEmpty(watch.resolution))
                                            watch.resolution = q.Name;

                                        link = link
                                            .Split(new[] { " or " }, StringSplitOptions.RemoveEmptyEntries)
                                            .FirstOrDefault()
                                            .Trim();

                                        var streamData = new StreamData()
                                        {
                                            id = streamId,
                                            resolution = q.Name
                                        };

                                        streamquality.Append(HostStreamProxy(link, userdata: streamData), $"{q.Name}p");
                                    }
                                }
                            }
                            else if (init.debug)
                            {
                                Console.WriteLine("SpectreTs: no usable hlsSource item selected");
                            }
                        }
                        else if (init.debug)
                        {
                            Console.WriteLine("SpectreTs: /movies/ response is missing pnr or pnk");
                        }

                        if (init.debug)
                        {
                            Console.WriteLine($"SpectreTs: parsed stream qualities={streamquality.data?.Count ?? 0}");
                            Console.WriteLine($"SpectreTs: request headers originPresent={!string.IsNullOrEmpty(watch.requestOrigin)} refererPresent={!string.IsNullOrEmpty(watch.requestReferer)}");
                            Console.WriteLine($"SpectreTs: resolution={watch.resolution} track_id={watch.track_id} pnw={watch.pnw_sec} pncCount={watch.pnc?.Length ?? 0}");
                        }

                        moviesResponseProcessed = true;
                        waitForHlsProbe = init.debug
                            && hlsProbeForwarded
                            && (string.IsNullOrEmpty(pnr) || string.IsNullOrEmpty(pnk));

                        if (!browser.IsCompleted)
                        {
                            if (!waitForHlsProbe || hlsProbeFinished)
                                browser.SetPageResult(null);
                            else if (init.debug)
                                Console.WriteLine("SpectreTs: waiting for first HLS probe response before closing Playwright page");
                        }

                        CompleteHlsProbeIfReady();
                    }
                    catch (Exception ex)
                    {
                        if (init.debug)
                            Console.WriteLine("SpectreTs: /movies/ response handler exception: " + SafeDiagnosticException(ex));
                        if (!browser.IsCompleted)
                            browser.SetPageResult(null);
                    }
                };

                await page.RouteAsync("**/*", async route =>
                {
                    try
                    {
                        if (route.Request.Url.Contains("kinogo-go.tv"))
                        {
                            await route.FulfillAsync(new RouteFulfillOptions
                            {
                                Body = PlaywrightBase.IframeHtml(uri)
                            });
                        }
                        else if (route.Request.Method == "POST" && route.Request.Url.Contains("/movies/"))
                        {
                            string newUrl = Regex.Replace(route.Request.Url, "/[0-9]+$", $"/{id_file}");
                            if (newUrl != route.Request.Url)
                                await route.ContinueAsync(new RouteContinueOptions { Url = newUrl }).ConfigureAwait(false);
                            else
                                await route.ContinueAsync().ConfigureAwait(false);
                        }
                        else
                        {
                            if (init.debug
                                && !browser.IsCompleted
                                && diagnosticBrowserAlternativeUrls.Contains(route.Request.Url))
                            {
                                Console.WriteLine($"SpectreTs: route allowing exact browser alternative probe host={SafeDiagnosticHost(route.Request.Url)}");
                                await route.ContinueAsync().ConfigureAwait(false);
                                return;
                            }

                            if (init.debug
                                && !browser.IsCompleted
                                && !hlsProbeForwarded
                                && route.Request.Method == "GET"
                                && IsHlsPlaylistUrl(route.Request.Url))
                            {
                                hlsProbeForwarded = true;
                                diagnosticPrimaryHlsUrl = route.Request.Url;
                                Console.WriteLine($"SpectreTs: HLS probe allowing first playlist request host={SafeDiagnosticHost(route.Request.Url)}");
                                await route.ContinueAsync().ConfigureAwait(false);
                                return;
                            }

                            string abortReason = null;
                            if (browser.IsCompleted)
                                abortReason = "browser-completed";
                            else if (route.Request.Url.Contains("/stat"))
                                abortReason = "stat";
                            else if (route.Request.Url.Contains("/lists.php"))
                                abortReason = "lists";
                            else if (route.Request.Url.Contains(".m3u8"))
                                abortReason = "hls-playlist";
                            else if (route.Request.Url.EndsWith(".cekh8i"))
                                abortReason = "cekh8i";
                            else if (route.Request.Url.EndsWith(".css"))
                                abortReason = "css";
                            else if (route.Request.Url.EndsWith(".svg"))
                                abortReason = "svg";
                            else if (route.Request.Url.EndsWith("blank.mp4"))
                                abortReason = "blank-video";

                            if (!string.IsNullOrEmpty(abortReason))
                            {
                                if (init.debug)
                                    Console.WriteLine($"SpectreTs: route aborted method={route.Request.Method} path={SafeDiagnosticPath(route.Request.Url)} reason={abortReason}");
                                await route.AbortAsync();
                                return;
                            }

                            if (await PlaywrightBase.AbortOrCache(page, route))
                                return;

                            await route.ContinueAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                        if (init.debug)
                            Console.WriteLine("SpectreTs: Playwright route handler exception: " + SafeDiagnosticException(ex));
                    }
                });

                PlaywrightBase.GotoAsync(page, "https://kinogo-go.tv/");

                await browser.WaitPageResult(15);

                if (init.debug && !moviesResponseSeen)
                    Console.WriteLine("SpectreTs: no POST /movies/ response observed before page wait completed");

                if (init.debug && !hlsProbeForwarded)
                    Console.WriteLine("SpectreTs: no HLS playlist request was allowed during the diagnostic probe");

                if (init.debug && waitForHlsProbe && !hlsProbeFinished)
                    Console.WriteLine("SpectreTs: HLS probe did not finish before Playwright wait timeout");

                if (init.debug && streamquality.data?.Count is not > 0)
                    Console.WriteLine("SpectreTs: no stream qualities extracted from /movies/ response");
            }

            return (watch, streamquality);
        }
        catch (Exception ex)
        {
            if (init.debug)
                Console.WriteLine("SpectreTs: goMovie exception: " + SafeDiagnosticException(ex));
            return default;
        }
    }
    #endregion
}