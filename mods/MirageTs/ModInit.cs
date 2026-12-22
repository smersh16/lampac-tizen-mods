using Microsoft.AspNetCore.Http;
using System;
using System.Linq;
using System.Threading.Tasks;
using Shared.Models.Base;
using Shared.Models.Events;
using Shared.Models.Module;
using Shared.Models.Module.Interfaces;
using Shared.PlaywrightCore;
using Shared.Services;
using System.Collections.Generic;

namespace Mirage;

public class ModInit : IModuleLoaded, IModuleOnline
{
    public static string modpath;
    public static ModuleConf conf;

    static bool MiddlewareDiagnostic(bool first, EventMiddleware e)
    {
        if (conf?.debug != true)
            return true;

        var context = e.httpContext;
        string path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/lite/mirage/video", StringComparison.OrdinalIgnoreCase))
            return true;

        string traceId = context.TraceIdentifier;
        var response = context.Response;
        var requestInfo = context.Features.Get<RequestModel>();
        string queryKeys = string.Join(",", context.Request.Query.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
        string endpoint = context.GetEndpoint()?.DisplayName ?? "none";
        string stage = first ? "first-module" : "second-module";

        Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][{traceId}][pipeline] stage={stage}; method={context.Request.Method}; path={path}; query_keys={queryKeys}; endpoint={endpoint}; local_ip={requestInfo?.IsLocalIp}; local_request={requestInfo?.IsLocalRequest}; anonymous={requestInfo?.IsAnonymousRequest}; user_present={requestInfo?.user != null}");

        if (first)
        {
            response.OnCompleted(() =>
            {
                try
                {
                    Console.WriteLine($"[Mirage][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}][{traceId}][pipeline] response; status={response.StatusCode}; content_type={response.ContentType ?? "unset"}; content_length={response.ContentLength?.ToString() ?? "unknown"}");
                }
                catch { }
                return Task.CompletedTask;
            });
        }

        return true;
    }

    public List<ModuleOnlineItem> Invoke(HttpContext httpContext, RequestModel requestInfo, string host, OnlineEventsModel args)
    {
        if (Chromium.Status == PlaywrightStatus.disabled)
            return null;

        return new List<ModuleOnlineItem>()
        {
            new(conf)
        };
    }

    public void Loaded(InitspaceModel baseconf)
    {
        modpath = baseconf.path;
        updateConf();
        EventListener.UpdateInitFile += updateConf;
        EventListener.Middleware -= MiddlewareDiagnostic;
        EventListener.Middleware += MiddlewareDiagnostic;
        EventListener.OnlineApiQuality += onlineApiQuality;
    }

    public void Dispose()
    {
        EventListener.UpdateInitFile -= updateConf;
        EventListener.Middleware -= MiddlewareDiagnostic;
        EventListener.OnlineApiQuality -= onlineApiQuality;
    }

    void updateConf()
    {
        conf = ModuleInvoke.Init("Mirage", new ModuleConf("Mirage", "https://api.apbugall.org", "https://aport-as.allarknow.online", "22c8122334d050de1bfc97bd08aa5e", "", true, true)
        {
            enable = false,
            displayindex = 510,
            streamproxy = true,
            httpversion = 2,
            headers = Http.defaultFullHeaders
        });
    }

    string onlineApiQuality(EventOnlineApiQuality e)
    {
        return e.balanser == "mirage" ? " ~ 2160p" : null;
    }
}
