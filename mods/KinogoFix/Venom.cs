using Shared.Models;
using Shared.Models.Base;
using Shared.Models.Templates;
using Shared.PlaywrightCore;
using Shared.Services.HTTP;
using Shared.Services.RxEnumerate;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;

namespace Kinogo;

// Плеер Venom (/embed/movie/{id}): прямые ссылки hls/dash без шифрования.
// Разбор по образцу Modules/OnlineRUS/Collaps/Services/Invoke.cs
public partial class KinogoController
{
    static bool IsVenom(string embedUrl)
        => Uri.TryCreate(embedUrl, UriKind.Absolute, out var uri) && uri.AbsolutePath.StartsWith("/embed/movie/");

    async Task<CacheResult<VenomEmbed>> GetVenom(string href, string embedUrl)
    {
    reset_venom:

        var cache = await InvokeCacheResult<VenomEmbed>(ipkey($"kinogo:venom:{embedUrl}"), 20, async e =>
        {
            VenomEmbed result = null;
            var headers = httpHeaders(init, HeadersModel.Init("referer", $"{init.host}/{href}"));

            if (rch?.enable == true)
            {
                await rch.GetSpan(init.cors(embedUrl), html =>
                {
                    result = ParseVenom(html);
                }, headers);
            }
            else
            {
                await httpHydra.GetSpan(embedUrl, html =>
                {
                    result = ParseVenom(html);
                }, addheaders: HeadersModel.Init("referer", $"{init.host}/{href}"));

                if (result == null)
                {
                    await PlaywrightHttp.GetSpan(init.plugin, init.cors(embedUrl), html =>
                    {
                        result = ParseVenom(html);
                    }, headers: headers, proxy_data);
                }
            }

            Console.WriteLine($"Kinogo venom: url={embedUrl} movie={result?.movie != null} seasons={result?.serial?.Length ?? 0}");

            if (result == null)
                return e.Fail("venom", refresh_proxy: true);

            return e.Success(result);
        });

        if (IsRhubFallback(cache))
            goto reset_venom;

        return cache;
    }

    static VenomEmbed ParseVenom(ReadOnlySpan<char> content)
    {
        Console.WriteLine($"Kinogo venom: html={content.Length} makePlayer={content.Contains("makePlayer({", StringComparison.Ordinal)} seasons={content.Contains("seasons:", StringComparison.Ordinal)} hls={content.Contains("hls:", StringComparison.Ordinal)}");

        try
        {
            if (content.Contains("seasons:", StringComparison.Ordinal))
            {
                var seasons = JsonSerializer.Deserialize<VenomSeason[]>(Rx.Slice(content, "seasons:", "\n"), new JsonSerializerOptions
                {
                    AllowTrailingCommas = true
                });

                if (seasons == null || seasons.Length == 0)
                    return null;

                return new VenomEmbed() { serial = seasons.OrderBy(i => i.season).ToArray() };
            }

            var rx = Rx.Split("makePlayer\\(\\{", content);
            if (1 > rx.Count)
                return null;

            var movie = new VenomMovie()
            {
                hls = Rx.Match(rx[1].Span, "hls: +\"(https?://[^\"]+\\.m3u[^\"]+)\""),
                dash = Rx.Match(rx[1].Span, "dash: +\"(https?://[^\"]+\\.mp[^\"]+)\""),
                dasha = Rx.Match(rx[1].Span, "dasha: +\"(https?://[^\"]+\\.mp[^\"]+)\""),
                voicename = Rx.Match(rx[1].Span, "audio: +\\{\"names\":\\[([^\\]]+)\\]")?.Replace("\"", "").Replace(",", ", ")
            };

            if (string.IsNullOrEmpty(movie.hls) && string.IsNullOrEmpty(movie.dash) && string.IsNullOrEmpty(movie.dasha))
                return null;

            var cc = Rx.Slice(rx[1].Span, "cc:", "\n");
            if (cc.Contains("{", StringComparison.Ordinal))
            {
                movie.cc = JsonSerializer.Deserialize<VenomCc[]>(cc, new JsonSerializerOptions
                {
                    AllowTrailingCommas = true
                });
            }

            return new VenomEmbed() { movie = movie };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Kinogo venom: {ex.Message}");
            return null;
        }
    }

    ITplResult BuildVenom(VenomEmbed md, string embedUrl, string title, string original_title, short year, short s, bool rjson, string href)
    {
        string origin = new Uri(embedUrl).GetLeftPart(UriPartial.Authority);
        var headers = HeadersModel.Init(("referer", $"{origin}/"), ("origin", origin));

        string StreamLink(string url) => HostStreamProxy(url.Replace("\\u0026", "&"), headers: headers);

        // ТВ: H.264 hls (до 720p). Остальным dash (VP9, до 1080p). dasha (AV1) только если нет другого
        bool tv = Regex.IsMatch(Request.Headers["User-Agent"].ToString(), "Tizen|SMART-TV|SmartTV", RegexOptions.IgnoreCase);
        string Pick(string hls, string dash, string dasha)
            => tv ? (hls ?? dash ?? dasha) : (dash ?? hls ?? dasha);

        SubtitleTpl Subtitles(VenomCc[] cc)
        {
            var tpl = new SubtitleTpl();
            foreach (var c in cc ?? Array.Empty<VenomCc>())
            {
                if (c.url != null && c.name != null)
                    tpl.Append(c.name, StreamLink(c.url));
            }
            return tpl;
        }

        if (md.movie != null)
        {
            var mtpl = new MovieTpl(title, original_title);
            string link = StreamLink(Pick(md.movie.hls, md.movie.dash, md.movie.dasha));

            mtpl.Append(
                string.IsNullOrEmpty(md.movie.voicename) ? "По умолчанию" : md.movie.voicename,
                link,
                subtitles: Subtitles(md.movie.cc),
                voice_name: md.movie.voicename,
                headers: link.Contains("/proxy/") ? null : headers,
                vast: init.vast
            );

            return mtpl;
        }

        if (s == -1)
        {
            var tpl = new SeasonTpl(md.serial.Length);

            foreach (var season in md.serial)
            {
                tpl.Append(
                    $"{season.season} сезон",
                    $"{host}/lite/kinogo?rjson={rjson}&title={HttpUtility.UrlEncode(title)}&original_title={HttpUtility.UrlEncode(original_title)}&year={year}&href={HttpUtility.UrlEncode(href)}&s={season.season}",
                    season.season.ToString()
                );
            }

            return tpl;
        }

        var episodes = md.serial.FirstOrDefault(i => i.season == s)?.episodes;
        if (episodes == null)
            return new EpisodeTpl();

        var etpl = new EpisodeTpl(episodes.Length);

        foreach (var episode in episodes)
        {
            string stream = Pick(episode.hls, episode.dash, episode.dasha);
            if (string.IsNullOrEmpty(stream) || string.IsNullOrEmpty(episode.episode))
                continue;

            string link = StreamLink(stream);

            etpl.Append(
                $"{episode.episode} серия",
                title ?? original_title,
                s,
                episode.episode,
                link,
                subtitles: Subtitles(episode.cc),
                voice_name: episode.audio?.names == null ? null : string.Join(", ", episode.audio.names),
                headers: link.Contains("/proxy/") ? null : headers,
                vast: init.vast
            );
        }

        return etpl;
    }
}

public class VenomEmbed
{
    public VenomMovie movie { get; set; }

    public VenomSeason[] serial { get; set; }
}

public class VenomMovie
{
    public string hls { get; set; }

    public string dash { get; set; }

    public string dasha { get; set; }

    public string voicename { get; set; }

    public VenomCc[] cc { get; set; }
}

public class VenomSeason
{
    public int season { get; set; }

    public VenomEpisode[] episodes { get; set; }
}

public class VenomEpisode
{
    public string episode { get; set; }

    public string hls { get; set; }

    public string dash { get; set; }

    public string dasha { get; set; }

    public VenomCc[] cc { get; set; }

    public VenomAudio audio { get; set; }
}

public class VenomAudio
{
    public string[] names { get; set; }
}

public class VenomCc
{
    public string url { get; set; }

    public string name { get; set; }
}
