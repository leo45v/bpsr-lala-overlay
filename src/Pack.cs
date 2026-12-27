using System.Buffers.Text;
using System.IO;
using System.IO.Compression;

namespace LalaOverlay;

/// <summary>The tables that the program carries inside. pack.mjs leaves them column by column; here they come back line by line, as they were.</summary>
public static class Pack
{
    public static Stream Open(string name)
    {
        using var s = typeof(Pack).Assembly.GetManifestResourceStream(name + ".br"); if (s == null) return null;
        using var z = new BrotliStream(s, CompressionMode.Decompress); using var all = new MemoryStream(); z.CopyTo(all);
        var b = all.GetBuffer(); int size = (int)all.Length, at = 0;
        ReadOnlySpan<byte> Line(ref int from) { int n = b.AsSpan(from, size - from).IndexOf((byte)'\n'); var l = b.AsSpan(from, n); from += n + 1; return l; }
        static long Number(ReadOnlySpan<byte> l) { Utf8Parser.TryParse(l, out long v, out _); return v; }
        var o = new MemoryStream((int)Number(Line(ref at))); Span<byte> digits = stackalloc byte[24]; bool first = true;
        while (at < size)
        {
            var head = Line(ref at); int gap = head.IndexOf((byte)' '), rows = (int)Number(head[..gap]); var how = head[(gap + 1)..].ToArray();
            var from = new int[how.Length]; var sum = new long[how.Length];
            for (int c = 0; c < how.Length; c++) { from[c] = at; for (int r = 0; r < rows; r++) Line(ref at); }
            for (int r = 0; r < rows; r++)
            {
                if (!first) o.WriteByte((byte)'\n'); first = false;
                for (int c = 0; c < how.Length; c++)
                {
                    var v = Line(ref from[c]); if (v.Length == 1 && v[0] == 1) break; // this row ends before
                    if (c > 0) o.WriteByte((byte)'\t');
                    if (how[c] == '=') { o.Write(v); continue; }
                    sum[c] += Number(v); Utf8Formatter.TryFormat(sum[c], digits, out int n); o.Write(digits[..n]);
                }
            }
        }
        o.Position = 0; return o;
    }
}
