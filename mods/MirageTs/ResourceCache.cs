using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Mirage;

/// <summary>
/// In-memory identity map for upstream media resources. The complete upstream URI,
/// including its query string, is used only as an in-memory key and is never logged.
/// </summary>
internal static class MirageResourceCache
{
    internal sealed class Resource
    {
        public string Id { get; }
        public string Url { get; }
        public string ContentType { get; set; }
        public string Extension { get; }

        internal Resource(string id, string url, string contentType)
        {
            Id = id;
            Url = url;
            ContentType = contentType ?? string.Empty;
            try { Extension = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant(); }
            catch { Extension = string.Empty; }
        }

        public string CachePath => Path.Combine("cache", "mirage", Id + ".bin");
    }

    static readonly ConcurrentDictionary<string, Resource> resources = new(StringComparer.Ordinal);
    static readonly object writeLock = new();

    static string ResourceId(string identity)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", string.Empty).ToLowerInvariant();
    }

    static bool TryGetIdentity(string url, out string identity, out string id)
    {
        identity = null;
        id = null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return false;

        var builder = new UriBuilder(uri) { Fragment = string.Empty };
        identity = builder.Uri.AbsoluteUri;
        id = ResourceId(identity);
        return true;
    }

    public static Resource Register(string url, string contentType = null)
    {
        if (!TryGetIdentity(url, out string identity, out string id))
            return null;

        var resource = resources.GetOrAdd(id, _ => new Resource(id, identity, contentType));
        if (!string.IsNullOrWhiteSpace(contentType))
            resource.ContentType = contentType;
        return resource;
    }

    public static bool TryGetByUrl(string url, out Resource resource)
    {
        resource = null;
        return TryGetIdentity(url, out _, out string id) &&
            resources.TryGetValue(id, out resource);
    }

    public static bool TryGet(string id, out Resource resource)
    {
        resource = null;
        return !string.IsNullOrWhiteSpace(id) &&
            id.Length == 64 &&
            resources.TryGetValue(id, out resource);
    }

    public static bool IsCached(Resource resource) =>
        resource != null && File.Exists(resource.CachePath);

    public static void Save(Resource resource, byte[] data)
    {
        if (resource == null || data == null)
            return;

        lock (writeLock)
        {
            Directory.CreateDirectory(Path.Combine("cache", "mirage"));
            string temp = resource.CachePath + ".tmp";
            File.WriteAllBytes(temp, data);
            if (File.Exists(resource.CachePath))
                File.Delete(resource.CachePath);
            File.Move(temp, resource.CachePath);
        }
    }

    public static void Clear()
    {
        resources.Clear();
        try
        {
            Directory.CreateDirectory(Path.Combine("cache", "mirage"));
            foreach (string file in Directory.GetFiles(Path.Combine("cache", "mirage")))
                File.Delete(file);
        }
        catch { }
    }
}
