using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>Networks of this PC, to pick by hand which one to listen on.</summary>
public record Network(string Id, string Label)
{
    public const string LocalSide = "local";
    public override string ToString() => Label;

    static uint Ip4(NetworkInterface n)
    {
        foreach (var u in n.GetIPProperties().UnicastAddresses)
            if (u.Address.AddressFamily == AddressFamily.InterNetwork) return BinaryPrimitives.ReadUInt32BigEndian(u.Address.GetAddressBytes());
        return 0;
    }

    static IEnumerable<NetworkInterface> ActiveAdapters() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && Ip4(n) != 0);

    public static List<Network> ListAll()
    {
        var r = new List<Network> { new("", T("Automática (recomendada)", "Automatic (recommended)")) };
        r.AddRange(ActiveAdapters().Select(n => new Network(n.Id, n.Name + " · " + n.Description)));
        r.Add(new(LocalSide, T("Interna de esta PC (proxy o reductor de ping)", "Internal to this PC (proxy or ping reducer)")));
        return r;
    }

    /// <summary>The model of the network card with this address.</summary>
    public static string ModelOf(uint ip) => ActiveAdapters().Where(n => Ip4(n) == ip).Select(n => n.Description).FirstOrDefault() ?? "";
    public static uint AddressOf(string id) => id == LocalSide ? 0x7F000001u : ActiveAdapters().Where(n => n.Id == id).Select(Ip4).FirstOrDefault();
}

/// <summary>TCP connections of the game, according to Windows.</summary>
public static class GameConnections
{
    static readonly HashSet<string> GameNames = new(StringComparer.OrdinalIgnoreCase) { "BPSR", "BPSR_STEAM", "BPSR_EPIC", "Blue Protocol Star Resonance", "star" };
    [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(byte[] t, ref int n, bool order, int af, int classId, int r);

    public readonly record struct Link(uint LocalIp, ushort LocalSide, uint RemoteIp, ushort RemoteSide);

    public static bool IsGame(uint pid)
    {
        try { using var p = Process.GetProcessById((int)pid); return GameNames.Contains(p.ProcessName); } catch { return false; }
    }

    static HashSet<int> games = new(); static long lookedAt = -100000;
    public static List<Link> ReadTable()
    {
        var r = new List<Link>();
        // Going through every program of the PC is the slow part: once every two seconds, and in a single pass.
        if (Environment.TickCount64 - lookedAt >= 2000)
        {
            var found = new HashSet<int>(); foreach (var p in Process.GetProcesses()) using (p) try { if (GameNames.Contains(p.ProcessName)) found.Add(p.Id); } catch { } // it closed meanwhile
            games = found; lookedAt = Environment.TickCount64;
        }
        var pids = games; if (pids.Count == 0) return r;
        int length = 0;
        GetExtendedTcpTable(null, ref length, false, 2, 5, 0);
        var b = new byte[length += 8192];
        if (GetExtendedTcpTable(b, ref length, false, 2, 5, 0) != 0) return r;
        for (int i = 0, n = BitConverter.ToInt32(b, 0); i < n; i++)
        {
            var f = b.AsSpan(4 + i * 24, 24);
            uint ra = BinaryPrimitives.ReadUInt32BigEndian(f[12..]);
            if (ra == 0 || !pids.Contains(BinaryPrimitives.ReadInt32LittleEndian(f[20..]))) continue;
            r.Add(new(BinaryPrimitives.ReadUInt32BigEndian(f[4..]), BinaryPrimitives.ReadUInt16BigEndian(f[8..]), ra, BinaryPrimitives.ReadUInt16BigEndian(f[16..])));
        }
        return r;
    }
}

/// <summary>
/// Passive listening: reads a copy of the packets that reach the game. It never sends or changes anything.
/// Uses Npcap if present; otherwise the built-in Windows mode (needs administrator).
/// </summary>
public class Capture
{
    /// <summary>The game server's address (big-endian; 0 unknown or behind a local proxy), for the ping.</summary>
    public static volatile uint ServerIp;
    /// <summary>The ping as the game sees it, in ms (-1: not known): every couple of seconds it sends the server an empty message that comes straight back. It is there behind a ping reducer too.</summary>
    public static int GamePing => pingAt != 0 && Environment.TickCount64 - pingAt < 15000 ? ping : -1;
    static volatile int ping = -1; static long pingAt;
    readonly Dictionary<FlowKey, double> asked = new();
    void Echo(FlowKey k, double at)
    {
        if (Arrives(k) && asked.Remove(k.Reversed, out double sent)) { if (at >= sent && at - sent < 5) { ping = (int)Math.Round((at - sent) * 1000); pingAt = Environment.TickCount64; } }
        else if (Arrives(k.Reversed)) { if (asked.Count > 16) asked.Clear(); asked[k] = at; }
    }
    static bool Private(uint a) => a >> 24 is 10 or 127 || a >> 20 == 0xAC1 || a >> 16 == 0xC0A8 || a == 0;
    readonly struct FlowKey : IEquatable<FlowKey>
    {
        public readonly ulong A, B;
        public FlowKey(uint sa, ushort sp, uint da, ushort dp) { A = (ulong)sa << 16 | sp; B = (ulong)da << 16 | dp; }
        FlowKey(ulong a, ulong b) { A = a; B = b; }
        public FlowKey Reversed => new(B, A);
        public bool Equals(FlowKey o) => A == o.A && B == o.B;
        public override bool Equals(object o) => o is FlowKey c && Equals(c);
        public override int GetHashCode() => A.GetHashCode() * 397 ^ B.GetHashCode();
    }

    class State { public StreamBuffer StreamBuffer; public List<(uint seq, bool syn, byte[] d)> Pending = new(); public int Bytes, LastSeen; public bool Incoming; public long Read, Missed; }

    readonly World world;
    readonly object gate = new();
    readonly Dictionary<FlowKey, State> flows = new();
    readonly HashSet<uint> opened = new();
    HashSet<FlowKey> gameFlows = new();
    HashSet<ushort> proxyPorts = new();
    volatile bool finish;
    volatile string net = "";
    /// <summary>Network picked by hand; empty = the one the game uses.</summary>
    public string Selected { get => net; set { net = value ?? ""; Error = null; lock (opened) { opened.Clear(); round++; } lock (gate) flows.Clear(); } }
    volatile int round;
    public bool GameRunning { get; private set; }
    public string Error { get; private set; }
    public bool WithoutNpcap { get; private set; }

    public Capture(World m) => world = m;

    public static bool HasNpcap => File.Exists(Path.Combine(Environment.SystemDirectory, "Npcap", "wpcap.dll")) || File.Exists(Path.Combine(Environment.SystemDirectory, "wpcap.dll"));
    public static bool IsAdmin { get { using var i = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); } }

    public void Begin(bool forceWithoutNpcap)
    {
        WithoutNpcap = forceWithoutNpcap || !HasNpcap;
        if (WithoutNpcap && !IsAdmin) return;
        new Thread(Watch) { IsBackground = true, Name = "connections" }.Start();
    }

    public void Halt() => finish = true;

    void Watch()
    {
        bool previous = false;
        while (!finish)
        {
            try
            {
                var cs = GameConnections.ReadTable();
                GameRunning = cs.Count > 0;
                if (previous && !GameRunning) { world.Forget(); lock (gate) flows.Clear(); }
                previous = GameRunning;
                var localPorts = new HashSet<ushort>(cs.Select(c => c.LocalSide));
                var keys = new HashSet<FlowKey>(cs.Select(c => new FlowKey(c.RemoteIp, c.RemoteSide, c.LocalIp, c.LocalSide)));
                var px = new HashSet<ushort>(cs.Where(c => c.RemoteIp >> 24 == 127 && !localPorts.Contains(c.RemoteSide)).Select(c => c.RemoteSide));
                lock (gate)
                {
                    gameFlows = keys; proxyPorts = px;
                    int t = Environment.TickCount;
                    foreach (var k in flows.Keys.ToList())
                    {
                        var e = flows[k];
                        if (e.StreamBuffer == null && IsGameFlow(k)) LetGo(e);
                        else if (unchecked(t - e.LastSeen) > (e.StreamBuffer == null ? 6000 : 120000)) flows.Remove(k);
                    }
                }
                int v = round; string id = net;
                uint fixedIp = id == "" ? 0 : Network.AddressOf(id);
                if (id != "" && fixedIp == 0) Error = T("La red elegida no está conectada. Elige otra o usa Automática", "The selected network is not connected. Pick another one or use Automatic");
                else
                    foreach (var ip in id != "" ? new[] { fixedIp } : cs.Select(c => c.RemoteIp >> 24 == 127 ? 0x7F000001u : c.LocalIp).Distinct().ToArray())
                        lock (opened) if (v == round && opened.Add(ip)) OpenSource(ip, v);
            }
            catch (Exception e) { Error = e.Message; }
            Thread.Sleep(500);
        }
    }

    bool IsGameFlow(FlowKey k) => Arrives(k) || Arrives(k.Reversed); // what it receives and what it sends
    bool Arrives(FlowKey k) => gameFlows.Contains(k) || (k.A >> 40 == 127 && proxyPorts.Contains((ushort)k.A));

    // With a hand-picked network the traffic may come from a VPN and not from the game: it is recognized by its content.
    static bool LooksLikeGame(ReadOnlySpan<byte> d)
    {
        if (d.Length < 22) return false;
        uint l = BinaryPrimitives.ReadUInt32BigEndian(d);
        int t = BinaryPrimitives.ReadUInt16BigEndian(d[4..]);
        if (l < 22 || l > 0xFFFFFF) return false;
        if ((t & 0x7fff) == 2) return BinaryPrimitives.ReadUInt64BigEndian(d[6..]) == 0x63335342;
        return t == (6 | 0x8000) && BinaryPrimitives.ReadUInt32BigEndian(d[10..]) == 0x28B52FFD;
    }

    void LetGo(State e)
    {
        e.StreamBuffer = new StreamBuffer();
        foreach (var (s, syn, d) in e.Pending) Forward(e, s, syn, d);
        e.Pending = null;
    }

    void Forward(State e, uint seq, bool syn, ReadOnlySpan<byte> d)
    {
        var f = e.StreamBuffer;
        f.Feed(seq, syn, d, m =>
        {
            try { Protocol.OpenSource(m, (method, x) => { if (method is not (Protocol.Movement or Protocol.LoadingEnds)) e.Incoming = true; world.HandleMessage(method, x); }); } catch { } // an unreadable message does not stop the capture
        });
        if (!e.Incoming) return; // only what the server sends: that is where the damage comes
        long read = f.Read - e.Read, missed = f.Missed - e.Missed; if (read == 0 && missed == 0) return;
        e.Read = f.Read; e.Missed = f.Missed; allRead += read; if (missed > 0) { allMissed += missed; allGaps++; if (missed > worstGap) worstGap = missed; }
        world.Received(read, missed);
    }

    // ---- how the reading goes, for the report of missing data ----
    static long allRead, allMissed, allGaps, worstGap, packets, bigPackets, biggest, noLength, cutShort, sayLess, driverLost, driverSeen; static string adapterName = "";
    /// <summary>What was read and what was not since the app was opened, and how: plain lines, no addresses.</summary>
    public static string Health() => string.Join("\n",
        T("Red", "Network") + ": " + (adapterName == "" ? "?" : adapterName) + " · " + (HasNpcap ? "Npcap" : T("sin Npcap", "without Npcap")) + " · Windows " + Environment.OSVersion.Version.Build,
        T("Leído", "Read") + $": {allRead / 1048576.0:0.0} MB · " + T("perdido", "lost") + $": {allMissed / 1048576.0:0.0} MB · " + T("cortes", "gaps") + $": {allGaps} · " + T("el mayor", "the worst") + $": {worstGap / 1024.0:0} KB",
        T("Paquetes", "Packets") + $": {packets} · " + T("grandes", "big") + $": {bigPackets} · " + T("el mayor", "the largest") + $": {biggest} B",
        T("Descartados por Npcap", "Dropped by Npcap") + $": {driverLost} / {driverSeen}",
        T("Paquetes raros", "Odd packets") + $": {noLength} / {cutShort} / {sayLess}");
    static void Weigh(int real, int said)
    {
        packets++; if (real > 1500) bigPackets++; if (real > biggest) biggest = real;
        if (said == 0) noLength++; else if (said > real) cutShort++; else if (said < real && real > 1600) sayLess++; // small ones carry filler: normal
    }

    /// <summary>One packet; at: when it passed, in seconds.</summary>
    public void Ip(ReadOnlySpan<byte> ip, double at)
    {
        if (ip.Length < 40 || ip[0] >> 4 != 4 || ip[9] != 6) return;
        int h = (ip[0] & 15) * 4, length = BinaryPrimitives.ReadUInt16BigEndian(ip[2..]);
        int real = ip.Length; if (length > 0 && length < ip.Length) ip = ip[..length];
        if (ip.Length < h + 20) return;
        var tcp = ip[h..];
        int o = (tcp[12] >> 4) * 4;
        if (o < 20 || o > tcp.Length) return;
        var d = tcp[o..];
        bool syn = (tcp[13] & 2) != 0;
        if (d.Length == 0 && !syn) return;
        var k = new FlowKey(BinaryPrimitives.ReadUInt32BigEndian(ip[12..]), BinaryPrimitives.ReadUInt16BigEndian(tcp), BinaryPrimitives.ReadUInt32BigEndian(ip[16..]), BinaryPrimitives.ReadUInt16BigEndian(tcp[2..]));
        uint seq = BinaryPrimitives.ReadUInt32BigEndian(tcp[4..]);
        lock (gate)
        {
            if (!flows.TryGetValue(k, out var e)) flows[k] = e = new State();
            e.LastSeen = Environment.TickCount;
            if (e.StreamBuffer == null && (IsGameFlow(k) || net != "" && LooksLikeGame(d))) LetGo(e);
            if (e.StreamBuffer != null)
            {
                uint s = BinaryPrimitives.ReadUInt32BigEndian(ip[12..]), t = BinaryPrimitives.ReadUInt32BigEndian(ip[16..]);
                ServerIp = !Private(s) ? s : !Private(t) ? t : 0;
                if (d.Length == 6 && BinaryPrimitives.ReadUInt32BigEndian(d) == 6 && BinaryPrimitives.ReadUInt16BigEndian(d[4..]) == 4) Echo(k, at);
                if (e.Incoming) Weigh(real, length);
                Forward(e, seq, syn, d);
            }
            else if (syn || (e.Pending.Count > 0 && e.Bytes < 4 << 20)) // new connection: kept until we know whether it belongs to the game
            {
                if (syn) { e.Pending.Clear(); e.Bytes = 0; }
                e.Pending.Add((seq, syn, d.ToArray())); e.Bytes += d.Length;
            }
        }
    }

    // ---- packet sources ----
    void OpenSource(uint ip, int v)
    {
        var t = WithoutNpcap ? new Thread(() => Execute(() => ReadRawSocket(ip, v))) : new Thread(() => Execute(() => Npcap(ip, v)));
        t.IsBackground = true; t.Start();
        void Execute(Action a) { try { a(); } catch (Exception e) { if (v != round) return; Error = e.Message; Thread.Sleep(3000); lock (opened) if (v == round) opened.Remove(ip); } }
    }

    static string AdapterName(uint ip)
    {
        if (ip >> 24 == 127) return T("interna (proxy o reductor de ping)", "internal (proxy or ping reducer)");
        try { return Network.ModelOf(ip); } catch { return ""; }
    }

    void ReadRawSocket(uint ip, int v)
    {
        var address = new IPAddress(new[] { (byte)(ip >> 24), (byte)(ip >> 16), (byte)(ip >> 8), (byte)ip });
        using var s = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.IP) { ReceiveBufferSize = 16 << 20, ReceiveTimeout = 500 };
        s.Bind(new IPEndPoint(address, 0));
        s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.HeaderIncluded, true);
        s.IOControl(IOControlCode.ReceiveAll, new byte[] { 1, 0, 0, 0 }, new byte[4]);
        Error = null; adapterName = AdapterName(ip);
        var b = new byte[65536];
        while (!finish && v == round)
        {
            int n = s.Receive(b, 0, b.Length, SocketFlags.None, out var er);
            if (er == SocketError.Success) Ip(b.AsSpan(0, n), Environment.TickCount64 / 1000.0);
            else if (er is not (SocketError.TimedOut or SocketError.MessageSize)) throw new Exception(T("Se cortó la lectura de la red", "Network reading was interrupted"));
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string d);
    [DllImport("wpcap.dll")] static extern IntPtr pcap_create(byte[] dev, byte[] err);
    [DllImport("wpcap.dll")] static extern int pcap_set_snaplen(IntPtr h, int n);
    [DllImport("wpcap.dll")] static extern int pcap_set_timeout(IntPtr h, int n);
    [DllImport("wpcap.dll")] static extern int pcap_set_buffer_size(IntPtr h, int n);
    [DllImport("wpcap.dll")] static extern int pcap_activate(IntPtr h);
    [DllImport("wpcap.dll")] static extern IntPtr pcap_geterr(IntPtr h);
    [DllImport("wpcap.dll")] static extern int pcap_datalink(IntPtr h);
    [DllImport("wpcap.dll")] static extern int pcap_compile(IntPtr h, IntPtr[] prog, byte[] f, int opt, uint mask);
    [DllImport("wpcap.dll")] static extern int pcap_setfilter(IntPtr h, IntPtr[] prog);
    [DllImport("wpcap.dll")] static extern int pcap_next_ex(IntPtr h, out IntPtr header, out IntPtr data);
    [DllImport("wpcap.dll")] static extern int pcap_findalldevs(out IntPtr list, byte[] err);
    [DllImport("wpcap.dll")] static extern void pcap_freealldevs(IntPtr list);
    [DllImport("wpcap.dll")] static extern void pcap_close(IntPtr h);

    [DllImport("wpcap.dll")] static extern int pcap_stats(IntPtr h, byte[] s);
    static byte[] C(string s) => Encoding.ASCII.GetBytes(s + "\0");

    static string FindAdapter(uint ip)
    {
        if (ip >> 24 == 127) return @"\Device\NPF_Loopback";
        if (pcap_findalldevs(out var list, new byte[256]) != 0) return null;
        try
        {
            for (var d = list; d != IntPtr.Zero; d = Marshal.ReadIntPtr(d))
                for (var a = Marshal.ReadIntPtr(d, 3 * IntPtr.Size); a != IntPtr.Zero; a = Marshal.ReadIntPtr(a))
                {
                    var sa = Marshal.ReadIntPtr(a, IntPtr.Size);
                    if (sa != IntPtr.Zero && Marshal.ReadInt16(sa) == 2 && (uint)IPAddress.NetworkToHostOrder(Marshal.ReadInt32(sa, 4)) == ip)
                        return Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(d, IntPtr.Size));
                }
        }
        finally { pcap_freealldevs(list); }
        return null;
    }

    void Npcap(uint ip, int v)
    {
        SetDllDirectory(Path.Combine(Environment.SystemDirectory, "Npcap"));
        var dev = FindAdapter(ip) ?? throw new Exception(T("No se encontró la conexión de red del juego", "The game's network connection was not found"));
        var h = pcap_create(C(dev), new byte[256]);
        if (h == IntPtr.Zero) throw new Exception(T("Npcap no pudo abrir la red", "Npcap could not open the network"));
        try
        {
            pcap_set_snaplen(h, 262144); pcap_set_timeout(h, 15); pcap_set_buffer_size(h, 16 << 20);
            if (pcap_activate(h) < 0) throw new Exception(T("Npcap no dio permiso. Cierra la app y ábrela como administrador", "Npcap denied access. Close the app and run it as administrator"));
            var prog = new IntPtr[2];
            // no web or downloads; empty segments add nothing either
            const string f = "ip and tcp and not src portrange 0-1000 and (tcp[tcpflags] & tcp-syn != 0 or (ip[2:2] - ((ip[0]&0xf)<<2) - ((tcp[12]&0xf0)>>2)) != 0)";
            if (pcap_compile(h, prog, C(f), 1, 0xFFFFFFFF) != 0 || pcap_setfilter(h, prog) != 0) throw new Exception(Marshal.PtrToStringAnsi(pcap_geterr(h)));
            int skip = pcap_datalink(h) switch { 0 => 4, 1 => 14, 12 or 101 => 0, _ => throw new Exception(T("Tipo de red no compatible", "Unsupported network type")) };
            Error = null; adapterName = AdapterName(ip); var counted = new byte[64]; long countAt = 0; uint lostWas = 0, seenWas = 0;
            var b = new byte[262144];
            while (!finish && v == round)
            {
                int r = pcap_next_ex(h, out var header, out var data);
                if (r < 0) throw new Exception(T("Se cortó la lectura de la red", "Network reading was interrupted"));
                if (Environment.TickCount64 - countAt > 2000)
                {
                    countAt = Environment.TickCount64;
                    if (pcap_stats(h, counted) == 0) { uint seen = BitConverter.ToUInt32(counted, 0), lost = BitConverter.ToUInt32(counted, 4); driverSeen += unchecked(seen - seenWas); driverLost += unchecked(lost - lostWas); seenWas = seen; lostWas = lost; }
                }
                if (r == 0) continue;
                int n = Math.Min(Marshal.ReadInt32(header, 8), b.Length);
                Marshal.Copy(data, b, 0, n);
                if (n > skip) Ip(b.AsSpan(skip, n - skip), Marshal.ReadInt32(header, 0) + Marshal.ReadInt32(header, 4) / 1e6);
            }
        }
        finally { pcap_close(h); }
    }

    /// <summary>Test: reads a .pcap recording as if it were the game.</summary>
    public void PlayBack(string path, Action<double> clock)
    {
        var b = File.ReadAllBytes(path);
        int skip = BitConverter.ToInt32(b, 20) == 0 ? 4 : 14;
        for (int p = 24; p + 16 <= b.Length;)
        {
            double t = BitConverter.ToUInt32(b, p) + BitConverter.ToUInt32(b, p + 4) / 1e6;
            int n = BitConverter.ToInt32(b, p + 8);
            clock?.Invoke(t);
            var ip = b.AsSpan(p + 16 + skip, n - skip);
            if (ip.Length >= 40)
            {
                int h = (ip[0] & 15) * 4;
                lock (gate) gameFlows.Add(new FlowKey(BinaryPrimitives.ReadUInt32BigEndian(ip[12..]), BinaryPrimitives.ReadUInt16BigEndian(ip[h..]), BinaryPrimitives.ReadUInt32BigEndian(ip[16..]), BinaryPrimitives.ReadUInt16BigEndian(ip[(h + 2)..])));
                Ip(ip, t);
            }
            p += 16 + n;
        }
    }
}
