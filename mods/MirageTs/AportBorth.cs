using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Mirage;

/// <summary>
/// Перенос на C# алгоритма второй части заголовка Borth из app.56333d54.js (функции gE, gg, gz).
/// Borth = g0 + "|" + gz(gg(gE(seed, f), f), f), где g0 - SHA-256 отпечаток среды (64 hex),
/// seed - 88 символов из &lt;meta name="viewporti"&gt; страницы iframe (далее - заголовок borth предыдущего ответа /bnsi/movies/*).
/// Проверено на HAR: совпадение с реальным заголовком при f=false. Значения не логировать.
/// </summary>
public static class AportBorth
{
    public static string Build(string g0, string seed, bool flag = false)
        => g0 + "|" + Permute(seed, flag);

    public static string Permute(string seed, bool flag = false)
        => Gz(Gg(Ge(seed, flag), flag), flag);

    public static string ExtractSeed(string html)
    {
        if (string.IsNullOrEmpty(html)) return null;
        var m = Regex.Match(html, "<meta\\s+name=\"viewporti\"\\s+content=\"([^\"]+)\"", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    static int BitLength(int i)
    {
        int n = 0;
        while (i > 0) { n++; i >>= 1; }
        return n;
    }

    static int Ctz(int i, int b)
    {
        if (i == 0) return b;
        int n = 0;
        while ((i & 1) == 0) { n++; i >>= 1; }
        return n;
    }

    static int CeilLog2(int n)
    {
        int b = 0;
        while ((1 << b) < n) b++;
        return b;
    }

    static string Rotate(string r, bool flag, bool left)
    {
        if (!flag || r.Length <= 1) return r;
        return left ? r.Substring(1) + r[0] : r.Substring(r.Length - 1) + r.Substring(0, r.Length - 1);
    }

    static string Ge(string s, bool f)
    {
        int n = s.Length;
        if (n <= 1) return s;
        int b = CeilLog2(n);
        var d = new int[b + 1];
        for (int i = 0; i < n; i++) d[BitLength(i)]++;
        var parts = new string[b + 1];
        int p = 0;
        for (int k = b; k >= 0; k--) { parts[k] = s.Substring(p, d[k]); p += d[k]; }
        var q = new int[b + 1];
        var sb = new StringBuilder(n);
        for (int i = 0; i < n; i++) { int k = BitLength(i); sb.Append(parts[k][q[k]++]); }
        return Rotate(sb.ToString(), f, left: true);
    }

    static string Gg(string s, bool f)
    {
        int n = s.Length;
        if (n <= 1) return s;
        int b = CeilLog2(n);
        var d = new int[b + 1];
        for (int i = 0; i < n; i++) d[Ctz(i, b)]++;
        var parts = new string[b + 1];
        int p = 0;
        for (int k = 0; k <= b; k++) { parts[k] = s.Substring(p, d[k]); p += d[k]; }
        var q = new int[b + 1];
        var sb = new StringBuilder(n);
        for (int i = 0; i < n; i++) { int k = Ctz(i, b); sb.Append(parts[k][q[k]++]); }
        return Rotate(sb.ToString(), f, left: false);
    }

    static bool IsPrime(int x)
    {
        if (x < 2) return false;
        for (int i = 2; (long)i * i <= x; i++)
            if (x % i == 0) return false;
        return true;
    }

    static string Gz(string s, bool f)
    {
        int n = s.Length;
        if (n <= 1) return s;
        int p = Math.Max(2, n + 1);
        while (!IsPrime(p)) p++;
        var seen = new bool[n];
        var order = new List<int>(n);
        int e = 0;
        while (order.Count < n)
        {
            e = (e + 2) % p;
            if (e < n && !seen[e]) { order.Add(e); seen[e] = true; }
        }
        var arr = new char[n];
        for (int i = 0; i < n; i++) arr[order[i]] = s[i];
        return Rotate(new string(arr), f, left: true);
    }
}
