using System.Buffers.Binary;
using System.IO;

namespace LalaOverlay;

/// <summary>Schema-less protobuf reader that does not copy data.</summary>
public ref struct Pb
{
    readonly ReadOnlySpan<byte> b;
    int p;
    public int Field;
    public long Num;
    public ReadOnlySpan<byte> Payload;

    public Pb(ReadOnlySpan<byte> data) { b = data; p = 0; Field = 0; Num = 0; Payload = default; }

    public static long Varint(ReadOnlySpan<byte> b, ref int p)
    {
        ulong r = 0;
        for (int s = 0; s < 64; s += 7)
        {
            if (p >= b.Length) throw new InvalidDataException();
            byte c = b[p++];
            r |= (ulong)(c & 127) << s;
            if (c < 128) return (long)r;
        }
        throw new InvalidDataException();
    }

    public static long Varint(ReadOnlySpan<byte> b) { int p = 0; return b.Length == 0 ? 0 : Varint(b, ref p); }

    public bool Next()
    {
        if (p >= b.Length) return false;
        long h = Varint(b, ref p);
        Field = (int)(h >> 3); Num = 0; Payload = default;
        int w = (int)(h & 7);
        if (Field <= 0) throw new InvalidDataException();
        if (w == 0) { Num = Varint(b, ref p); return true; }
        long n = w switch { 1 => 8, 5 => 4, 2 => Varint(b, ref p), _ => -1 };
        if (n < 0 || n > b.Length - p) throw new InvalidDataException();
        Payload = b.Slice(p, (int)n); p += (int)n;
        return true;
    }

    public float AsFloat => Payload.Length == 4 ? BitConverter.ToSingle(Payload.ToArray(), 0) : 0;
}

/// <summary>Reassembles one direction of a TCP connection and delivers the game's complete messages.</summary>
public class StreamBuffer
{
    uint nextSeq; bool synced, had;
    /// <summary>Bytes given on as messages, bytes that never were (lost, or useless without what was lost), and how many times it happened.</summary>
    public long Read, Missed; public int Gaps;
    void Miss(long bytes) { if (bytes > 0) { Missed += bytes; Gaps++; } }
    readonly Dictionary<uint, byte[]> queue = new();
    byte[] buf = new byte[1 << 16];
    int n;

    static bool IsValid(ReadOnlySpan<byte> b)
    {
        uint l = BinaryPrimitives.ReadUInt32BigEndian(b);
        int k = BinaryPrimitives.ReadUInt16BigEndian(b[4..]) & 0x7fff;
        return l >= 6 && l < 0x1000000 && k >= 1 && k <= 8;
    }

    void Push(ReadOnlySpan<byte> d)
    {
        if (n + d.Length > buf.Length) Array.Resize(ref buf, Math.Max(buf.Length * 2, n + d.Length));
        d.CopyTo(buf.AsSpan(n)); n += d.Length;
    }

    public void Feed(uint seq, bool syn, ReadOnlySpan<byte> d, Action<byte[]> onMessage)
    {
        if (syn) { nextSeq = seq + 1; synced = had = true; n = 0; queue.Clear(); return; }
        if (d.Length == 0) return;
        if (!synced)
        {
            if (d.Length < 6 || !IsValid(d)) return;
            if (had && (int)(seq - nextSeq) is > 0 and < 1 << 26 and var hole) Miss(hole); // what went by until it could be followed again
            nextSeq = seq; synced = had = true;
        }
        int diff = (int)(seq - nextSeq);
        if (diff < 0) { if (diff + d.Length <= 0) return; d = d[-diff..]; seq = nextSeq; }
        if (seq == nextSeq) { Push(d); nextSeq += (uint)d.Length; }
        else
        {
            queue[seq] = d.ToArray();
            if (queue.Count > 80) Resync();
        }
        while (queue.Count > 0 && TakeNext()) { }
        int p = 0;
        while (n - p >= 6)
        {
            var r = buf.AsSpan(p, n - p);
            if (!IsValid(r)) { Miss(n - p); synced = false; queue.Clear(); p = n; break; }
            int l = (int)BinaryPrimitives.ReadUInt32BigEndian(r);
            if (r.Length < l) break;
            Read += l; onMessage(r[..l].ToArray()); p += l;
        }
        if (p > 0) { Buffer.BlockCopy(buf, p, buf, 0, n - p); n -= p; }
    }

    /// <summary>The next piece that was waiting. One already covered by a resend cut in other places is let go (its tail, if new, counts): left there, they piled up over the hours until old data was read again.</summary>
    bool TakeNext()
    {
        if (queue.Remove(nextSeq, out var q)) { Push(q); nextSeq += (uint)q.Length; return true; }
        foreach (var k in queue.Keys)
        {
            int covered = (int)(nextSeq - k); if (covered <= 0) continue;
            queue.Remove(k, out q);
            if (covered < q.Length) { Push(q.AsSpan(covered)); nextSeq += (uint)(q.Length - covered); }
            return true;
        }
        return false;
    }

    void Resync() // a packet was lost: continue at the next message start
    {
        int half = n; n = 0; // the message it was in the middle of goes too
        var order = queue.Keys.OrderBy(k => (int)(k - nextSeq)).ToList();
        int i = order.FindIndex(k => queue[k].Length >= 6 && IsValid(queue[k]));
        if (i < 0) { Miss(half); queue.Clear(); synced = false; return; }
        for (int j = 0; j < i; j++) queue.Remove(order[j]);
        Miss(half + (int)(order[i] - nextSeq)); nextSeq = order[i];
    }
}

public static class Protocol
{
    const ulong GameService = 0x63335342;
    /// <summary>What the game sends to the server; only the player's own movement is read from it.</summary>
    public const uint OutgoingService = 0x0626ad66, Movement = 0x20005;
    /// <summary>The team messages (joining, leaving, moving between groups) and your own profile, which repeats the team.</summary>
    const ulong TeamService = 966773353, ProfileService = 625772963;
    public const uint TeamMethods = 0x100000, ProfileMethod = 0x200000;
    /// <summary>A loading screen: the server sends you to another place (about a second before the map), and the game says it has finished loading.</summary>
    const ulong TravelService = 78136601;
    public const uint Marks = 0x57;
    public const uint LoadingStarts = 0x300000, LoadingEnds = 0x300001;
    public delegate void OnMessage(uint method, ReadOnlySpan<byte> data);

    static byte[] Decompress(ReadOnlySpan<byte> d)
    {
        using var e = new ZstdSharp.DecompressionStream(new MemoryStream(d.ToArray()));
        using var s = new MemoryStream();
        e.CopyTo(s);
        return s.ToArray();
    }

    public static void OpenSource(ReadOnlySpan<byte> m, OnMessage arrives)
    {
        for (int p = 0; p + 6 <= m.Length;)
        {
            long l = BinaryPrimitives.ReadUInt32BigEndian(m[p..]);
            if (l < 6 || p + l > m.Length) return;
            int kind = BinaryPrimitives.ReadUInt16BigEndian(m[(p + 4)..]), k = kind & 0x7fff;
            bool z = (kind & 0x8000) != 0;
            var d = m.Slice(p + 6, (int)l - 6);
            p += (int)l;
            if (k == 2 && d.Length >= 16)
            {
                ulong service = BinaryPrimitives.ReadUInt64BigEndian(d);
                uint method = BinaryPrimitives.ReadUInt32BigEndian(d[12..]);
                if ((uint)service == OutgoingService) { if (method != Movement) continue; }
                else if (service == TeamService) { if (method is not (1 or 3 or 4 or 0xd or 0x12 or 0x1d)) continue; method |= TeamMethods; }
                else if (service == ProfileService) { if (method != 1) continue; method = ProfileMethod; }
                else if (service == TravelService) { if (method == 3) arrives(LoadingStarts, default); continue; }
                else if (service == GameService && method == 4) { arrives(LoadingEnds, default); continue; }
                else if (service != GameService || method is not (3 or 6 or 0x15 or 0x16 or 0x17 or 0x2d or 0x2e or Marks)) continue; // the only things used (0x15: your full character, on entering each map; 0x16: what changes in it; 0x17: the dungeon, on entering it; Marks: the ones the group puts on the ground and on players)
                d = d[16..];
                arrives(method, z ? Decompress(d) : d);
            }
            else if (k is 5 or 6 && d.Length > 4) { d = d[4..]; OpenSource(z ? Decompress(d) : d, arrives); }
        }
    }
}
