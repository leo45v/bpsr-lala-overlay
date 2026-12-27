using System.Runtime.InteropServices;

namespace LalaOverlay;

/// <summary>
/// The game's frames per second, from Windows' own record of the frames each program shows (the one the usual FPS meters read). Nothing is touched in the game.
/// Windows only lets administrators and the "Performance Log Users" group read it: without that there is no number.
/// </summary>
public static class Fps
{
    const string Name = "LalaOverlayFps";
    const uint AccessDenied = 5;
    static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    static readonly object gate = new(), turn = new();
    static readonly Queue<(long T, ulong Chain)> frames = new();
    static readonly EventRecordCallback onEvent = OnEvent; // kept: Windows holds on to it
    static ulong session; static volatile uint watched; static uint wanted; static long lastSeen;
    /// <summary>Windows did not allow reading it.</summary>
    public static bool Denied { get; private set; }

    /// <summary>Follows that program (0: none). Costs nothing while it does not change.</summary>
    public static void Watch(uint pid)
    {
        if (pid == wanted) return;
        wanted = pid;
        Task.Run(() => { lock (turn) { uint now = wanted; if (now == watched) return; Close(); watched = now; if (now != 0 && !Denied) try { Start(now); } catch { Close(); } } });
    }

    /// <summary>Frames per second in the last second (-1: not known).</summary>
    public static int Now()
    {
        lock (gate)
        {
            if (session == 0 || frames.Count < 2 || Environment.TickCount64 - lastSeen > 3000) return -1;
            // A program can show more than one picture: the game is the one with the most frames.
            var most = frames.GroupBy(f => f.Chain).OrderByDescending(g => g.Count()).First();
            long first = most.First().T, last = most.Last().T;
            return last - first < 2_000_000 ? -1 : (int)Math.Round((most.Count() - 1) * 10_000_000.0 / (last - first));
        }
    }

    static Fps() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop();
    public static void Stop() { lock (turn) { wanted = 0; Close(); } }

    static void Close()
    {
        if (session != 0) { Control(session); session = 0; }
        watched = 0; lock (gate) frames.Clear();
    }

    static IntPtr Properties()
    {
        const int size = 120, room = size + 256;
        var p = Marshal.AllocHGlobal(room); for (int i = 0; i < room; i++) Marshal.WriteByte(p, i, 0);
        Marshal.WriteInt32(p, 0, room); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000);
        Marshal.WriteInt32(p, 48, 16); Marshal.WriteInt32(p, 52, 4); Marshal.WriteInt32(p, 56, 16); // small buffers: it is little data
        Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); // live, handed over every second
        Marshal.WriteInt32(p, 116, size);
        return p;
    }
    static void Control(ulong handle) { var p = Properties(); try { ControlTrace(handle, handle == 0 ? Name : null, p, 1); } finally { Marshal.FreeHGlobal(p); } }

    static void Start(uint pid)
    {
        Control(0); // one left behind if the app was closed by force
        var p = Properties(); uint r; ulong h;
        try { r = StartTrace(out h, Name, p); } finally { Marshal.FreeHGlobal(p); }
        if (r != 0) { Denied = r == AccessDenied; return; }
        session = h;
        // Only that program, and only "a frame was shown".
        var ids = Marshal.AllocHGlobal(4); var events = Marshal.AllocHGlobal(8); var filters = Marshal.AllocHGlobal(32);
        try
        {
            Marshal.WriteInt32(ids, (int)pid);
            Marshal.WriteByte(events, 0, 1); Marshal.WriteByte(events, 1, 0); Marshal.WriteInt16(events, 2, 2); Marshal.WriteInt16(events, 4, 42); Marshal.WriteInt16(events, 6, 55);
            Marshal.WriteInt64(filters, 0, ids.ToInt64()); Marshal.WriteInt32(filters, 8, 4); Marshal.WriteInt32(filters, 12, unchecked((int)0x80000004));
            Marshal.WriteInt64(filters, 16, events.ToInt64()); Marshal.WriteInt32(filters, 24, 8); Marshal.WriteInt32(filters, 28, unchecked((int)0x80000200));
            var e = new EnableParameters { Version = 2, Filters = filters, Count = 2 }; var id = Dxgi;
            r = EnableTraceEx2(h, ref id, 1, 4, ulong.MaxValue, 0, 0, ref e);
        }
        finally { Marshal.FreeHGlobal(ids); Marshal.FreeHGlobal(events); Marshal.FreeHGlobal(filters); }
        if (r != 0) { Denied = r == AccessDenied; Control(h); session = 0; return; }
        var log = Marshal.AllocHGlobal(448); var name = Marshal.StringToHGlobalUni(Name);
        for (int i = 0; i < 448; i++) Marshal.WriteByte(log, i, 0);
        Marshal.WriteIntPtr(log, 8, name); Marshal.WriteInt32(log, 28, 0x10000100); Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(onEvent));
        ulong reader = OpenTrace(log);
        if (reader == ulong.MaxValue) { Denied = Marshal.GetLastWin32Error() == AccessDenied; Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(name); Control(h); session = 0; return; }
        new Thread(() => { ProcessTrace(new[] { reader }, 1, IntPtr.Zero, IntPtr.Zero); CloseTrace(reader); Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(name); }, 256 * 1024) { IsBackground = true, Name = "fps" }.Start(); // ends by itself when the session stops
    }

    static void OnEvent(IntPtr record)
    {
        if (Marshal.PtrToStructure<Guid>(record + 24) != Dxgi || (uint)Marshal.ReadInt32(record, 12) != watched) return;
        int size = (ushort)Marshal.ReadInt16(record, 86); if (size < 12) return;
        var data = Marshal.ReadIntPtr(record, 96); if ((Marshal.ReadInt32(data, 8) & 1) != 0) return; // only a test: nothing was shown
        long t = Marshal.ReadInt64(record, 16);
        lock (gate) { frames.Enqueue((t, (ulong)Marshal.ReadInt64(data))); while (frames.Count > 0 && t - frames.Peek().T > 10_000_000) frames.Dequeue(); lastSeen = Environment.TickCount64; }
    }

    [StructLayout(LayoutKind.Sequential)] struct EnableParameters { public uint Version, Property, Flags; public Guid Source; public IntPtr Filters; public uint Count; }
    delegate void EventRecordCallback(IntPtr record);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")] static extern uint StartTrace(out ulong handle, string name, IntPtr properties);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")] static extern uint ControlTrace(ulong handle, string name, IntPtr properties, uint code);
    [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong handle, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, ref EnableParameters parameters);
    [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", SetLastError = true)] static extern ulong OpenTrace(IntPtr log);
    [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr from, IntPtr to);
    [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong handle);
}
