using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Lander.src.Modules.Communication.Implementation;

/// <summary>
/// Content checks for files sent in chat, before they are stored. Checking the extension and the first
/// bytes is not enough: a real PDF can carry a script, a command to start a program or an embedded file,
/// and the security test showed such a PDF (and the EICAR anti-virus test file) were accepted.
/// </summary>
public static partial class ChatFileSafety
{
    /// <summary>
    /// The EICAR test string every anti-virus product detects. A file carrying it is either a test or
    /// a sign that someone is probing the upload, so it is refused.
    /// </summary>
    private static readonly byte[] Eicar =
        Encoding.ASCII.GetBytes(@"EICAR-STANDARD-ANTIVIRUS-TEST-FILE");

    /// <summary>
    /// PDF keys that run code, start programs or smuggle files: JavaScript, launch actions, embedded
    /// files, Flash/RichMedia and XFA forms (which can script). Links (/URI) stay allowed, as normal
    /// documents have them; the file is downloaded, not opened inside the site.
    /// </summary>
    private static readonly string[] ActivePdfKeys =
        ["/JavaScript", "/JS", "/Launch", "/EmbeddedFile", "/EmbeddedFiles", "/RichMedia", "/XFA", "/ImportData", "/SubmitForm"];

    /// <summary>Inflating streams is capped, so a small PDF cannot expand into gigabytes (a zip bomb).</summary>
    private const int MaxInflatedBytes = 32 * 1024 * 1024;

    public static bool ContainsEicar(ReadOnlySpan<byte> content) => content.IndexOf(Eicar) >= 0;

    public static bool PdfHasActiveContent(byte[] pdf)
    {
        if (HasActiveKey(Latin1(pdf))) return true;

        // Keys can also hide inside compressed object streams, so every Flate stream is opened and read too.
        var budget = MaxInflatedBytes;
        foreach (var stream in FlateStreams(pdf))
        {
            var inflated = TryInflate(stream, ref budget);
            if (inflated is null) continue;
            if (HasActiveKey(Latin1(inflated))) return true;
            if (budget <= 0) return true; // over the cap: treat as hostile rather than skip the rest
        }
        return false;
    }

    private static bool HasActiveKey(string text)
    {
        // PDF names may write any character as #xx ("/J#61vaScript" is "/JavaScript"): decode first.
        var normalized = HexInName().Replace(text, m => ((char)Convert.ToByte(m.Groups[1].Value, 16)).ToString());
        foreach (var key in ActivePdfKeys)
        {
            var at = 0;
            while ((at = normalized.IndexOf(key, at, StringComparison.Ordinal)) >= 0)
            {
                // "/JS" must not match "/JSON..." etc.: the name has to end after the key.
                var end = at + key.Length;
                if (end >= normalized.Length || !IsNameChar(normalized[end])) return true;
                at = end;
            }
        }
        return false;
    }

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

    private static IEnumerable<ReadOnlyMemory<byte>> FlateStreams(byte[] pdf)
    {
        var text = Latin1(pdf);
        var at = 0;
        while ((at = text.IndexOf("stream", at, StringComparison.Ordinal)) >= 0)
        {
            // "endstream" also contains "stream": only a real start counts.
            if (at >= 3 && text.AsSpan(at - 3, 3).SequenceEqual("end")) { at += 6; continue; }
            var start = at + 6;
            if (start < text.Length && text[start] == '\r') start++;
            if (start < text.Length && text[start] == '\n') start++;
            var end = text.IndexOf("endstream", start, StringComparison.Ordinal);
            if (end < 0) yield break;
            yield return pdf.AsMemory(start, end - start);
            at = end + 9;
        }
    }

    private static byte[]? TryInflate(ReadOnlyMemory<byte> data, ref int budget)
    {
        try
        {
            using var input = new MemoryStream(data.ToArray());
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = zlib.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
                budget -= read;
                if (budget <= 0) break;
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return null; // not Flate (images, fonts in other filters): nothing to read
        }
    }

    private static string Latin1(byte[] bytes) => Encoding.Latin1.GetString(bytes);

    [GeneratedRegex("#([0-9A-Fa-f]{2})")]
    private static partial Regex HexInName();
}
