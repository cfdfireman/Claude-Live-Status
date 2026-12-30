using System.Text;
using System.Text.Json;

namespace LiveStatus;

/// <summary>
/// Takes credentials out of what a program prints, as it comes: also where one is split over two parts, and in the common other forms (Base64, hex,
/// for web addresses, for JSON, UTF-16). Whoever wants to get one out on purpose can still find a form that is not known here.
/// </summary>
public sealed class Redactor
{
    public const int Shortest = 8;
    static readonly byte[] Instead = Encoding.UTF8.GetBytes("[hidden]");
    readonly byte[][] _all;
    readonly bool[] _first = new bool[256];
    byte[] _held = [];

    public Redactor(IEnumerable<string> secrets)
    {
        _all = [.. secrets.SelectMany(Forms).Where(f => f.Length >= 6).DistinctBy(Convert.ToHexString).OrderByDescending(f => f.Length)];
        foreach (var f in _all) _first[f[0]] = true;
    }

    static IEnumerable<byte[]> Forms(string secret)
    {
        // Of a key over several lines, each line for itself: programs print them with other line ends.
        var parts = secret.Split('\n').Select(l => l.Trim()).Where(l => l.Length >= Shortest).Append(secret).Distinct().ToArray();
        foreach (var s in parts)
        {
            var (utf8, wide) = (Encoding.UTF8.GetBytes(s), Encoding.Unicode.GetBytes(s));
            yield return utf8;
            yield return wide;
            foreach (var raw in new[] { utf8, wide })
                for (var before = 0; before < 3; before++)
                {
                    // Where it stands within something longer, the letters at both ends also depend on what is beside it.
                    var whole = Convert.ToBase64String([.. new byte[before], .. raw]);
                    var (from, to) = ((before * 8 + 5) / 6, (before + raw.Length) * 8 / 6);
                    if (to <= from) continue;
                    yield return Encoding.ASCII.GetBytes(whole[from..to]);
                    yield return Encoding.ASCII.GetBytes(whole[from..to].Replace('+', '-').Replace('/', '_'));
                }
            yield return Encoding.ASCII.GetBytes(Convert.ToHexString(utf8));
            yield return Encoding.ASCII.GetBytes(Convert.ToHexString(utf8).ToLowerInvariant());
            yield return Encoding.UTF8.GetBytes(Uri.EscapeDataString(s));
            yield return Encoding.UTF8.GetBytes(JsonEncodedText.Encode(s).ToString());
            yield return Encoding.UTF8.GetBytes(s.Replace("\\", "\\\\").Replace("\"", "\\\""));
        }
    }

    /// <summary>What can go out now. An end that may be the beginning of a credential waits for what comes next.</summary>
    public byte[] Feed(ReadOnlySpan<byte> more) => Go([.. _held, .. more], false);
    public byte[] End() => Go(_held, true);

    byte[] Go(byte[] all, bool isEnd)
    {
        using var good = new MemoryStream(all.Length);
        var (at, sent) = (0, 0);
        while (at < all.Length)
        {
            if (!_first[all[at]]) { at++; continue; }
            var rest = all.AsSpan(at);
            byte[]? found = null;
            var waits = false;
            foreach (var f in _all)
                if (rest.Length >= f.Length) { if (rest.StartsWith(f)) { found = f; break; } }
                else if (!isEnd && f.AsSpan(0, rest.Length).SequenceEqual(rest)) { waits = true; break; }
            if (waits) break;
            if (found is null) { at++; continue; }
            good.Write(all, sent, at - sent);
            good.Write(Instead);
            sent = at += found.Length;
        }
        good.Write(all, sent, at - sent);
        _held = all[at..];
        return good.ToArray();
    }
}
