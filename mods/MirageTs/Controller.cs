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
using Shared.Services.RxEnumerate;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace Mirage;

public class MirageController : BaseOnlineController<ModuleConf>
{
    static IPage page;
    static Timer timer;
    static (string hls, long id_file, string token_movie, int lastseek, DateTime lastreq) curenthsl = new();
    static object locker = new();

    void Diag(string stage, string message)
    {
        if (init?.debug != true) return;
        Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][{HttpContext?.TraceIdentifier}][{stage}] {message}");
    }

    void DiagException(string stage, Exception ex)
    {
        if (init?.debug != true || ex == null) return;
        string message = Regex.Replace(ex.Message ?? string.Empty, @"https?://[^\s""'<>]+", m => SafeEndpoint(m.Value));
        Diag(stage, $"exception={ex.GetType().Name}; message={message}");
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

    // качество (2160 или нет), с которым открыт текущий плеер; hls текущего плеера в режиме fMP4; имя init-сегмента
    static bool curentUhd;
    static bool tsFmp4;
    static string tsInit;

    static MirageController()
    {
        Directory.CreateDirectory("cache/mirage");
        CoreInit.conf.WAF.limit_map.Insert(0, new WafLimitRootMap("^/lite/mirage/(trans|ts)/", new WafLimitMap { limit = 1000, second = 1 }));

        timer = new Timer(_ =>
        {
            if (page != null && DateTime.Now.AddMinutes(-5) > curenthsl.lastreq)
            {
                try
                {
                    page.CloseAsync();
                    page = null;
                    curenthsl = default;

                    MirageResourceCache.Clear();
                }
                catch { }
            }
        }, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));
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
        if (similar)
            return await RouteSpiderSearch(title, origsource, rjson);

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        Diag("index", $"start; kp={kinopoisk_id}; imdb_present={!string.IsNullOrEmpty(imdb_id)}; year={year}; serial={serial}");
        var result = await search(orid, imdb_id, kinopoisk_id, title, serial, original_language, year);
        Diag("index", $"search result; category={result.category_id}; data_present={result.data != null}; refresh_proxy={result.refresh_proxy}");
        if (result.category_id == 0 || result.data == null)
            return OnError();

        JToken data = result.data;
        string tokenMovie = data["token_movie"] != null ? data.Value<string>("token_movie") : null;
        Diag("index", $"movie metadata received; token_movie_present={!string.IsNullOrEmpty(tokenMovie)}");
        var frame = await iframe(tokenMovie);
        Diag("index", $"iframe result; success={frame.all != null}; active_present={frame.active != null}");
        if (frame.all == null)
            return OnError();

        if (result.category_id is 1 or 3)
        {
            #region Фильм
            var videos = frame.all["theatrical"].ToObject<Dictionary<string, Dictionary<string, JObject>>>();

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

                    return ContentTpl(tpl);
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
                                $"{host}/lite/mirage?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                            );
                        }
                    }
                    #endregion

                    foreach (var episode in frame.all[sArhc])
                    {
                        foreach (var voice in episode.ToObject<Dictionary<string, JObject>>().Select(i => i.Value))
                        {
                            if (voice.Value<int>("id_translation") != t)
                                continue;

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

                            }
                            else if (season.Value is JObject sjob)
                            {
                                foreach (var episode in sjob.ToObject<Dictionary<string, JObject>>())
                                {
                                    if (episode.Value.Value<int>("id_translation") != t)
                                        continue;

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
                                    }
                                }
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
                                $"{host}/lite/mirage?rjson={rjson}&s={s}&t={id_translation}{defaultargs}"
                            );
                        }
                    }
                    #endregion

                    foreach (var episode in frame.all[sArhc].ToObject<Dictionary<string, Dictionary<string, JObject>>>())
                    {
                        foreach (var voice in episode.Value.Select(i => i.Value))
                        {
                            string translation = voice.Value<string>("translation");
                            if (voice.Value<int>("id_translation") != t)
                                continue;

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
    [Route("lite/mirage/video")]
    [Route("lite/mirage/video.m3u8")]
    async public Task<ActionResult> Video(long id_file, string token_movie, bool play, string ts = null)
    {
        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        Diag("video", $"start; id_file={id_file}; play={play}; ts_override={ts ?? "default"}");
        bool useTs = UseTs(ts) && await MirageRemux.IsAvailable(init.ffmpeg);
        Diag("video", $"profile; remux_ts={useTs}; uhd={init.m4s && !(useTs && init.remux_maxq > 0 && init.remux_maxq < 2160)}; remux_maxq={init.remux_maxq}");

        // для ТВ с ремаксом просим у плеера не выше 1080p (2160p — AV1, ТВ его не декодирует)
        bool uhd = init.m4s && !(useTs && init.remux_maxq > 0 && init.remux_maxq < 2160);

        if (init.debug)
        {
            string clientUa = Request.Headers["User-Agent"].ToString();
            Console.WriteLine($"Mirage video: remux_ts={useTs} uhd={uhd} UA={clientUa}");
        }

        string hls = null;

        if (curenthsl.id_file == id_file && curenthsl.token_movie == token_movie && curentUhd == uhd)
        {
            hls = curenthsl.hls;
            Diag("video", "reusing cached player session");
        }
        else
        {
            Diag("video", "starting Playwright player");
            hls = await goMovie($"{init.linkhost}/?token_movie={token_movie}&token={init.token}", id_file, uhd);
            if (hls == null) { Diag("video", "failed: player did not capture HLS"); return OnError(); }
            Diag("video", "player returned HLS");

            curenthsl = (hls, id_file, token_movie, 0, DateTime.Now);
            curentUhd = uhd;
        }

        if (useTs)
            hls = hls.Replace("/lite/mirage/trans/", "/lite/mirage/ts/");

        if (play)
            return Redirect(hls);

        return ContentTo(VideoTpl.ToJson(
            "play",
            hls,
            "auto",
            vast: init.vast,
            httpContext: HttpContext
        ));
    }

    #region cache helpers
    /// <summary>Ждёт появления ресурса, захваченного Playwright, при необходимости перематывая плеер.</summary>
    async Task<string> WaitCacheFile(string resourceId)
    {
        curenthsl.lastreq = DateTime.Now;
        var sw = Stopwatch.StartNew();
        if (!MirageResourceCache.TryGet(resourceId, out var resource))
        {
            Diag("cache-wait", $"resource={resourceId}; result=unknown_resource_id; elapsed_ms={sw.ElapsedMilliseconds}");
            return null;
        }

        string path = resource.CachePath;
        string name = Path.GetFileName(new Uri(resource.Url).AbsolutePath);
        int.TryParse(Regex.Match(name, "seg-([0-9]+)").Groups[1].Value, out int indexSeg);
        bool initialHit = System.IO.File.Exists(path);
        Diag("cache-wait", $"resource={resourceId}; result={(initialHit ? "cache_hit" : "cache_miss")}; type={resource.ContentType}; extension={resource.Extension}; segment_index={indexSeg}");
        var timeout = TimeSpan.FromSeconds(20);
        int seekAttempts = 0;
        while (!System.IO.File.Exists(path) && sw.Elapsed < timeout)
        {
            if (indexSeg > 0)
            {
                int seek = (indexSeg * 6) - 10;
                bool shouldSeek = seek > 90 && curenthsl.lastseek != seek && page != null;
                if (shouldSeek)
                {
                    curenthsl.lastseek = seek;
                    seekAttempts++;
                    Diag("cache-seek", $"resource={resourceId}; decision=request; segment_index={indexSeg}; seek_seconds={seek}; attempt={seekAttempts}");
                    try
                    {
                        await page.EvaluateAsync(@"() =>
                            document.getElementById('player').contentWindow.postMessage(
                              JSON.stringify({ api: ""seek"", value: " + seek + @" }),
                              ""*""
                            );");
                        Diag("cache-seek", $"resource={resourceId}; result=sent; seek_seconds={seek}");
                    }
                    catch (Exception ex) { DiagException("cache-seek", ex); }
                }
                else if (seek > 90)
                    Diag("cache-seek", $"resource={resourceId}; decision=skipped; segment_index={indexSeg}; seek_seconds={seek}; already_requested={curenthsl.lastseek == seek}; page_available={page != null}");
                await Task.Delay(4_000);
            }
            else await Task.Delay(1_000);
        }
        bool exists = System.IO.File.Exists(path);
        long bytes = exists ? new FileInfo(path).Length : 0;
        Diag("cache-wait", $"resource={resourceId}; result={(exists ? "available" : "timeout")}; elapsed_ms={sw.ElapsedMilliseconds}; bytes={bytes}; seek_attempts={seekAttempts}");
        return exists ? path : null;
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

    [HttpGet]
    [AllowAnonymous]
    [Route("lite/mirage/trans/{resourceId}")]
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
        string path = await WaitCacheFile(resourceId);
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
        Diag("local-trans", $"result=200; kind=media; resource={resourceId}; content_type={ResourceContentType(resource)}; bytes={data.Length}; range_requested={Request.Headers.ContainsKey("Range")}; elapsed_ms={requestTimer.ElapsedMilliseconds}");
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

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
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

        string path = await WaitCacheFile(resourceId);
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
            string initPath = await WaitCacheFile(initResource.Id);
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
    async Task<(JToken all, JToken active)> iframe(string token_movie)
    {
        if (string.IsNullOrEmpty(token_movie))
            return default;

        string memKey = $"mirage:iframe:{token_movie}";
        Diag("iframe", $"start; token_movie_present={!string.IsNullOrEmpty(token_movie)}");
        if (!hybridCache.TryGetValue(memKey, out (JToken all, JToken active) cache))
        {
            string json = null;
            string uri = $"{init.linkhost}/?token_movie={token_movie}&token={init.token}";
            var requestStarted = Stopwatch.StartNew();
            Diag("iframe", $"request endpoint={SafeEndpoint(uri)}");

            await httpHydra.GetSpan(uri, safety: true, addheaders: HeadersModel.Init(
                ("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7"),
                ("referer", "https://kinogo-fun.tv/"),
                ("sec-fetch-dest", "iframe"),
                ("sec-fetch-mode", "navigate"),
                ("sec-fetch-site", "cross-site"),
                ("upgrade-insecure-requests", "1")
            ),
            spanAction: html =>
            {
                json = Rx.Match(html, "fileList = JSON.parse\\('([^\n\r]+)'\\);");
            });

            Diag("iframe", $"response; elapsed_ms={requestStarted.ElapsedMilliseconds}; fileList_found={!string.IsNullOrEmpty(json)}");
            if (string.IsNullOrEmpty(json)) { Diag("iframe", "fileList not found"); return default; }

            try
            {
                var root = JsonConvert.DeserializeObject<JObject>(json);
                if (root == null || !root.ContainsKey("all"))
                    return default;

                cache = (root["all"], root["active"]);

                hybridCache.Set(memKey, cache, cacheTime(40));
                Diag("iframe", $"parsed; all_type={cache.all?.Type}; active_present={cache.active != null}");
            }
            catch { return default; }
        }

        else Diag("iframe", "cache hit");
        return cache;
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
        if (!init.debug || id <= 0)
            return NotFound();

        if (await IsRequestBlocked(rch: false))
            return badInitMsg;

        var responses = new List<JObject>();
        IPage probePage = null;

        try
        {
            Diag("datavex-probe", $"start; embed_id={id}");
            var browser = new PlaywrightBrowser();
            probePage = await browser.NewPageAsync(init.plugin, proxy: proxy_data, keepopen: false).ConfigureAwait(false);
            Diag("datavex-probe", $"page_created={probePage != null}");
            if (probePage == null)
                return StatusCode(503);

            probePage.Response += (sender, response) =>
            {
                try
                {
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

                    Diag("datavex-probe", $"response; host={uri.Host}; media={mediaLike}; status={response.Status}; content_type={contentType}");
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
                catch { }
            };

            PlaywrightBase.GotoAsync(probePage, $"https://api.datavex.ws/embed/movie/{id}");
            Diag("datavex-probe", "collecting network responses for 15 seconds");
            await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);

            JArray result;
            lock (responses)
                result = new JArray(responses);

            Diag("datavex-probe", $"completed; media_responses={result.Count}");
            return Content(new JObject
            {
                ["embed_id"] = id,
                ["media_responses"] = result,
                ["note"] = "Диагностика фиксирует только метаданные ответов; URL и токены не сохраняются."
            }.ToString(Formatting.None), "application/json");
        }
        catch (Exception ex)
        {
            DiagException("datavex-probe", ex);
            return StatusCode(502);
        }
        finally
        {
            if (probePage != null)
            {
                try { await probePage.CloseAsync().ConfigureAwait(false); } catch { }
            }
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
    async Task<string> goMovie(string uri, long id_file, bool uhd)
    {
        var movieStarted = Stopwatch.StartNew();
        Diag("player", $"start; id_file={id_file}; uhd={uhd}; endpoint={SafeEndpoint(uri)}");
        try
        {
            var browser = new PlaywrightBrowser();

            if (page != null)
                await page.CloseAsync();

            MirageResourceCache.Clear();

            page = await browser.NewPageAsync(init.plugin, proxy: proxy_data, keepopen: false).ConfigureAwait(false);
            if (page == null) { Diag("player", "page creation failed"); return default; }
            Diag("player", "page created");

            await page.RouteAsync("**/*", async route =>
            {
                try
                {
                    if (init.debug && (route.Request.Url.Contains("datavex") || route.Request.Url.Contains("kinogo-fun") || route.Request.Url.Contains("/movies/")))
                        Diag("route", $"{route.Request.Method} {SafeEndpoint(route.Request.Url)} resource={route.Request.ResourceType}");

                    if (route.Request.Url.Contains("kinogo-fun.tv"))
                    {
                        await route.FulfillAsync(new RouteFulfillOptions
                        {
                            Body = PlaywrightBase.IframeHtml(uri + "&autoplay")
                        });
                    }
                    else if (route.Request.Url.Contains("/?token_movie="))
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

                        var injected = @"
                                <script>
                                (function() {
                                    localStorage.setItem('allplay', '{""captionParam"":{""fontSize"":""100%"",""colorText"":""Белый"",""colorBackground"":""Черный"",""opacityText"":""100%"",""opacityBackground"":""75%"",""styleText"":""Без контура"",""weightText"":""Обычный текст""},""quality"":" + (uhd ? "2160" : "1080") + @",""volume"":0.5,""muted"":true,""label"":""(Russian) Forced"",""captions"":false}');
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
                            await route.AbortAsync();
                            return;
                        }

                        await route.ContinueAsync();
                    }
                }
                catch (Exception ex) { DiagException("route", ex); }
            });

            TaskCompletionSource<bool> tcsPageResponse = new();
            string masterResourceId = null;

            page.Response += async (sender, response) =>
            {
                if (response.Request.Method != "GET")
                    return;

                try
                {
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

                    if (!mediaLike && !opaqueCandidate)
                        return;

                    if (response.Status < 200 || response.Status >= 300)
                    {
                        Diag("network-response", $"GET {SafeEndpoint(response.Url)}; result=http_error; status={response.Status}; resource={response.Request.ResourceType}; content_type={contentType}");
                        return;
                    }

                    if (init.debug)
                        Diag("network", $"GET {SafeEndpoint(response.Url)}; status={response.Status}; resource={response.Request.ResourceType}; content_type={contentType}");

                    byte[] body = await response.BodyAsync().ConfigureAwait(false);
                    if (!mediaLike)
                    {
                        if (!LooksLikeMediaPayload(body, out bool sniffedPlaylist, out string detectedType))
                            return;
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

                    var resource = MirageResourceCache.Register(response.Url, contentType);
                    if (resource == null)
                        return;

                    if (playlist)
                    {
                        lock (locker)
                            if (masterResourceId == null)
                                masterResourceId = resource.Id;
                    }

                    MirageResourceCache.Save(resource, body);
                    Diag("network-cache", $"saved; resource={resource.Id}; type={contentType}; bytes={body.Length}");

                    if (segment && !tcsPageResponse.Task.IsCompleted)
                    {
                        tcsPageResponse.TrySetResult(true);
                        Diag("player-pause", $"request; reason=first_media_segment; resource={resource.Id}; bytes={body.Length}");
                        try
                        {
                            await page.EvaluateAsync(@"() =>
                                document.getElementById('player').contentWindow.postMessage(
                                  JSON.stringify({ api: ""pause"" }),
                                  ""*""
                                );").ConfigureAwait(false);
                            Diag("player-pause", $"result=sent; resource={resource.Id}");
                        }
                        catch (Exception ex) { DiagException("player-pause", ex); }
                    }
                }
                catch (Exception ex)
                {
                    DiagException("network-cache", ex);
                }
            };

            PlaywrightBase.GotoAsync(page, "https://kinogo-fun.tv/");

            if (await tcsPageResponse.Task.WaitAsync(TimeSpan.FromSeconds(15)))
            {
                Diag("player", $"first media response captured; elapsed_ms={movieStarted.ElapsedMilliseconds}");
                if (string.IsNullOrEmpty(masterResourceId))
                    return default;
                return $"{host}/lite/mirage/trans/{masterResourceId}";
            }
            else
            {
                await page.CloseAsync();
                return default;
            }
        }
        catch (Exception ex)
        {
            DiagException("player", ex);
            if (page != null) await page.CloseAsync();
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
