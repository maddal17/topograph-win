using System.IO.Compression;
using System.Text;

namespace Topograph.Core;

public static class PlantUmlTranscoder
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-_";

    public sealed record EncodedPayload(string Encoded, int LeadingTrimmedLines, string NormalizedSource);

    public static EncodedPayload PrepareAndEncode(string source)
    {
        var normalizedNewlines = (source ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n");

        var lines = normalizedNewlines.Split('\n');
        int? firstStartIndex = null;
        for (int idx = 0; idx < lines.Length; idx++)
        {
            var trimmed = lines[idx].Trim();
            if (trimmed.StartsWith("@start", StringComparison.OrdinalIgnoreCase))
            {
                firstStartIndex = idx;
                break;
            }
            if (trimmed.Length > 0 && !trimmed.StartsWith('\''))
            {
                break;
            }
        }

        int trimmedCount;
        string payloadSource;
        if (firstStartIndex is int startIdx && startIdx > 0)
        {
            trimmedCount = startIdx;
            payloadSource = string.Join('\n', lines[startIdx..]);
        }
        else
        {
            trimmedCount = 0;
            payloadSource = normalizedNewlines;
        }

        var encoded = EncodeRawDeflate(payloadSource);
        return new EncodedPayload(encoded, trimmedCount, payloadSource);
    }

    public static string EncodeRawDeflate(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var utf8 = Encoding.UTF8.GetBytes(text);

        using var ms = new MemoryStream();
        using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(utf8, 0, utf8.Length);
        }
        var compressed = ms.ToArray();
        if (compressed.Length == 0) return string.Empty;

        var sb = new StringBuilder((compressed.Length * 4 + 2) / 3 + 4);
        int i = 0;
        while (i < compressed.Length)
        {
            int b1 = compressed[i];
            int b2 = (i + 1 < compressed.Length) ? compressed[i + 1] : 0;
            int b3 = (i + 2 < compressed.Length) ? compressed[i + 2] : 0;

            int c1 = b1 >> 2;
            int c2 = ((b1 & 0x03) << 4) | (b2 >> 4);
            int c3 = ((b2 & 0x0F) << 2) | (b3 >> 6);
            int c4 = b3 & 0x3F;

            sb.Append(Alphabet[c1 & 0x3F]);
            sb.Append(Alphabet[c2 & 0x3F]);
            sb.Append(Alphabet[c3 & 0x3F]);
            sb.Append(Alphabet[c4 & 0x3F]);
            i += 3;
        }

        return sb.ToString();
    }
}
