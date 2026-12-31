using static LalaOverlay.Language;

namespace LalaOverlay;

public enum MarkerKind { Door, Guide, Maybe, Footprint, FoundFootprint, Bomb, Nappo, Cloud, EmptySpot, Flower, Crystal, Good, Bad, Neutral, Safe }
public record Marker(MarkerKind MarkerKind, double X, double Z, string Caption, bool Highlighted, bool Flagged = false, bool Decoy = false);
/// <summary>Area of the bomb a player carries. Live = about to explode; otherwise their turn has not come yet.</summary>
public record Zone(double X, double Z, double R, bool Mine, bool Live, bool Good = false, double? Gap = null, double HalfGap = 0);
/// <summary>Strip that something deadly will cross: from a point, along an angle.</summary>
public record Lane(double X, double Z, double Angle, double Reach, double HalfWidth, Tone Tone, string Tag = null);
public enum BlockCue { No, Hold, Now, GetReady, UseCd, Safe }
public record View(string Room, double Cx, double Cz, (double X, double Z)? Me, List<Marker> Markers, (double X, double Z)? Goal, List<(double X, double Z)> Route = null, double HalfSize = 32, double? Facing = null, double Climb = 0, string Alert = null, double Cooldown = 0, List<(double X, double Z)> Jumps = null, string Step = null, (double X, double Z, double R)? Danger = null, List<TimerBar> Bars = null, List<Zone> Zones = null, bool AtRisk = false, BlockCue BlockCue = BlockCue.No, string Progress = null, List<Lane> Lanes = null, List<(double X, double Z, double Angle)> Arrows = null, double Closing = 0, List<PartyRow> Party = null, string MeName = null, bool? Safe = null, List<TeamMark> Marks = null)
{
    /// <summary>Range of Search, measured in game: up to 2.48 m it always revealed and from 2.50 m on it never did.</summary>
    const double SearchRange = 2.45;

    double DistanceTo((double X, double Z) q) => Math.Sqrt((q.X - Me.Value.X) * (q.X - Me.Value.X) + (q.Z - Me.Value.Z) * (q.Z - Me.Value.Z));

    /// <summary>With footprints: true if using Search here works. Null if there are no footprints to follow.</summary>
    public bool? Search => Route == null || Me == null ? null : Route.Count > 1 && DistanceTo(Route[0]) <= SearchRange;

    /// <summary>Meters shown by the arrow: to the next footprint, or to the goal.</summary>
    public double DistanceLeft => Me == null ? 0 : Route is { Count: > 0 } ? DistanceTo(Route[0]) : Goal is { } d ? DistanceTo(d) : 0;

    /// <summary>Point of the route a few meters ahead, and how much is left in total. Looking further ahead keeps the arrow from shaking at each footprint.</summary>
    public (double X, double Z, double Missing) Ahead(double meters = 5)
    {
        var (x, z) = Me.Value;
        var a = Goal.Value; double missing = 0; bool found = false;
        foreach (var q in Route ?? new() { Goal.Value })
        {
            double l = Math.Sqrt((q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z));
            if (!found && l > 0 && missing + l >= meters) { double f = (meters - missing) / l; a = (x + (q.X - x) * f, z + (q.Z - z) * f); found = true; }
            missing += l; (x, z) = q;
        }
        return (a.X, a.Z, missing);
    }

    /// <summary>Where to turn: 0 = straight, positive = right. Null if there is no route to mark.</summary>
    public double? Turn()
    {
        if (Me is not { } y || Goal == null || Facing is not { } m) return null;
        var (x, z, missing) = Ahead();
        if (Step != null && DistanceLeft < 2.5) (x, z) = Jumps[1]; // on top of the cloud: already points to the next one
        if (Route == null && missing < 3 && Math.Abs(Climb) < 3) return null;
        if (Search == false) (x, z) = Route[0]; // off the route: straight to the next footprint
        return Math.IEEERemainder(Math.Atan2(x - y.X, z - y.Z) * 180 / Math.PI - m, 360);
    }
}

/// <summary>Tracks the surroundings in the Nappo dungeon and decides what gets drawn.</summary>
public partial class World
{
    public static bool IsDungeon(int? e) => e is 1722 or 1723; // Illusion-Shroud Illusory Moonveil Wilds, Hard and Master
    const double HalfSize = 32;
    static readonly (string n, double x, double z) DoorRoom = ("Door room", -50, -400), BombRoom = ("Bomb room", -280, -224), CloudRoom = (Golden, -187, -182);
    static readonly Dictionary<int, string> Doors = new()
    {
        [5020] = "Empty", [5021] = "Campfire", [5022] = Golden, [5023] = "Katana", [5024] = "Bow", [5025] = "Guitar",
        [5026] = BombDoor, [5027] = Shield, [5028] = "Boss", [5029] = "Go back", [5037] = "Monsters", [5038] = "Monsters", [5039] = "Monsters"
    };
    const string BombDoor = "Bomb", Shield = "Silver (shield)", Silver = "Silver Nappo", Golden = "Golden Nappo";
    // Cloud room: the hidden Golden is not sent as a Nappo but as a point; once found, the character appears right there.
    const int Hiding = 1002, Found = 140158, Cloud = 5032;
    const int Shiny = 140159, FootprintId = 5040, Explosive = 1960;
    static bool IsHint(int id) => id == 5011 || id is >= 140150 and <= 140153;
    static bool IsSilver(int id) => id is 1958 or 1961 or 10901 or 33421 or 33424;
    static bool IsNappo(int id) => IsSilver(id) || IsGolden(id);
    static bool IsGolden(int id) => id is 10900 or 33423 or 33426;

    class Entity { public bool HadFood, HadSerum; /* it was on them at some moment while in sight: if it is not there now, it ended */ public int WeaponLook; /* how their weapon looks: it changes when it is raised */ public long Uuid, OwnPower, TopHp; public bool FromStart; public Dictionary<long, long> CursedBy; /* who put each Thunder Curse on it */ public Dictionary<int, double> Nodes; public double NodesAt; /* talents, when the game sends them */ public bool Known; /* came into view with everything on it, not only changes */ public Dictionary<long, (int Id, long Created, int Duration, double At)> Eaten; public bool ClassSaid; public int Hint, HintA, HintB; public Dictionary<long, Mark> Marks; public HashSet<long> Mine; /* the ones you put on it, while tracking */ public long Aim, Break = -1, BreakMax; public int Casting; public bool HasCast; public double CastAt = double.MinValue, BrokenAt = double.MinValue; public double ChangedAt = double.MinValue, CrashedAt = double.MinValue, RanAt = double.MinValue, BornAt = double.MinValue, WarnedAt = double.MinValue, ChargedAt = double.MinValue, Bomb = double.MinValue, Burned = double.MinValue, GuitarMarkedAt = double.MinValue, MovedAt = double.MinValue, FacedAt = double.MinValue; public readonly List<(double X, double Z, double T)> AimedFrom = new(); public int Id, State, ClassId, Using, Flowers, Hits, SinCount; public long Power, Season, Hp, MaxHp, Level, SeasonLevel; public int Remodel, SigilRoom; public bool? Combat; public double EnrageAt = double.NaN, EnrageTotal, EnragedAt = double.NaN; public long Seal, Release; public bool SealBroken; /* the enrage: its countdown and what the boss gets when it comes */ public int Form; /* the transformation they are in: 14 Lucy, 15 Natsu, 16 Rimuru */ public (int Slot, int Id)[] Gear; public (int Skill, int Level, int Tier)[] SkillList; public bool HasPosition; public double X, Y, Z, Nx, Nz; public double? Facing; public string Label = ""; public readonly Dictionary<long, int> Buffs = new(), Stacks = new(); public readonly Dictionary<int, double> Applied = new(); public Dictionary<long, (long Created, int Duration)> Timing; }
    readonly Dictionary<long, Entity> entities = new();
    readonly object gate = new();
    long me;
    int classId; // mine; remembered across maps
    // Heavy Guardian, Shield Knight (tank), Verdant Oracle, Beat Performer (healer)
    static bool HasShield(int c) => c is 9 or 12 or 5 or 13;
    const int ShieldRoom = 140157, ShieldSilver = 1958, Stunned = 3340164;
    /// <summary>Shows the shield alerts with any class, to test them.</summary>
    public static bool AlwaysShield;

    // The shielded one runs until it crashes into a shield: it stays stunned for a while (2 to 10 s) and runs again.
    // The game marks each charge 1 s ahead: that is when to block, because up close it hits as soon as it starts.
    const double ChargeDelay = 1.08, FirstChargeDelay = 1.15;
    bool onTop; BlockCue blockCue;
    TimerBar ShieldAlert(IEnumerable<Entity> living, Entity p, bool hasMe)
    {
        blockCue = BlockCue.No;
        if (classId != 0 && !HasShield(classId) && !AlwaysShield) return null;
        var n = living.FirstOrDefault(e => e.Id == ShieldSilver);
        double Far(Entity e) => hasMe ? Math.Sqrt((e.X - p.X) * (e.X - p.X) + (e.Z - p.Z) * (e.Z - p.Z)) : 99;
        if (n == null)
        {
            var shieldRoom = living.FirstOrDefault(e => e.Id == ShieldRoom);
            if (shieldRoom == null) return null;
            onTop = Far(shieldRoom) <= (onTop ? 7 : 5);
            if (onTop) blockCue = BlockCue.Hold;
            return new(T("Silver con escudo", "Shield Silver"), 0, 1, Tone.Alert, T("¡Prepara el escudo!", "Get your shield ready!"), true, IconKind.Shield, 1);
        }
        double t = Clock(), far = Far(n);
        onTop = far <= (onTop ? 7 : 5); // with a margin, so the caption does not flicker
        string says = onTop ? T("¡BLOQUEA!", "BLOCK!") : T("¡Córtale el paso!", "Cut it off!"), chargeText = T("Embestida", "Charge");
        const double never = double.MinValue;
        double leavesAt = n.ChargedAt == never && n.CrashedAt == never ? n.BornAt + FirstChargeDelay : n.WarnedAt > Math.Max(n.ChargedAt, n.CrashedAt) ? n.WarnedAt + ChargeDelay : never;
        if (onTop) blockCue = BlockCue.Now;
        if (leavesAt > t - .4) return new(chargeText, Math.Max(0, leavesAt - t), ChargeDelay, Tone.Danger, says, true, IconKind.Shield);
        if (n.ChargedAt > n.CrashedAt && (t - n.ChargedAt < .5 || t - n.RanAt < .4)) return new(chargeText, 0, 1, Tone.Danger, says, true, IconKind.Shield, 1);
        blockCue = BlockCue.No;
        if (n.CrashedAt > n.ChargedAt - .01 && t - n.CrashedAt < 4) return new(T("Aturdido", "Stunned"), 0, 1, Tone.Good, T("¡Pégale!", "Hit it!"), true, IconKind.Hit, 1);
        if (onTop) blockCue = BlockCue.Hold;
        return null;
    }
    // Search does not work again until it recharges: measured, 3.2 s between uses.
    const int SearchSkill = 300487; const double SearchCooldown = 3.2;
    double searchedAt = double.MinValue;
    bool seenBomb; // the bomb of this room has been seen
    const int Dead = 9;
    Entity lost; double lostAt; // a Nappo the game stopped showing without it having died
    public Func<double> Clock = () => Environment.TickCount64 / 1000.0;
    int? scene; int master; long instance; // instance: the copy of the place you are in, different each time a dungeon is opened
    public int? Scene { get { lock (gate) return scene; } }
    int? lastScene;
    /// <summary>Tests: what the game sent since you entered the place, to enter it again.</summary>
    public static List<(uint Method, byte[] Data)> Entering;
    public bool Reading { get; private set; }

    public void Forget() { lock (gate) { sentAt = double.MinValue; entities.Clear(); lost = null; scene = null; master = 0; me = 0; classId = 0; Reading = false; loadingSince = double.NaN; } }

    Entity Get(long u) { if (!entities.TryGetValue(u, out var e)) { entities[u] = e = new Entity { Uuid = u }; if (IsPlayer(u)) Recall(u, e); } return e; }

    // The game only sends names and classes when a player appears, so they are kept for when the app is opened in the middle of a fight.
    readonly Dictionary<long, int> classes = new();
    void Recall(long u, Entity e) { if (e.Label == "") e.Label = names.GetValueOrDefault(u, ""); if (e.ClassId == 0) e.ClassId = KnownClass(u); }
    /// <summary>Whether a player is transformed right now (Lucy, Natsu, Rimuru).</summary>
    public bool IsTurned(long u) { lock (gate) return entities.TryGetValue(u == -1 ? me : u, out var e) && e.Form != 0; }
    /// <summary>The class a player was last seen with, or else the one of the talents they were seen with; 0 if not known.</summary>
    int KnownClass(long u) => classes.TryGetValue(u, out int c) && c > 0 ? c : meter != null && meter.Talents.TryGetValue(u, out var t) ? LalaOverlay.Talents.Of(t.Spec)?.Class ?? 0 : 0;
    // Changing class without changing map only says the new class once; opened later, the class remembered could be the old one, so while the game has not said it, three different skills of another class do (one alone is not enough: a few are shared).
    void KeepClass(long u, Entity e)
    {
        if (!e.ClassSaid && e.Using != 0 && Meter.ClassOfSkill(e.Using) is > 0 and var c && c != e.ClassId)
        {
            if (e.Hint != c) { e.Hint = c; e.HintA = e.Using; e.HintB = 0; }
            else if (e.HintB == 0) { if (e.Using != e.HintA) e.HintB = e.Using; }
            else if (e.Using != e.HintA && e.Using != e.HintB) { e.ClassId = c; e.Hint = 0; }
        }
        if (e.ClassId <= 0 || classes.GetValueOrDefault(u) == e.ClassId && (u != me || classId == e.ClassId)) return;
        classes[u] = e.ClassId; if (u == me) classId = e.ClassId;
        if (meter == null) return;
        if (meter.Persons.TryGetValue(u, out var k)) k.Class = e.ClassId;
        if (meter.Now is { Ended: false } f && f.People.TryGetValue(u, out var p)) p.Plays(e.ClassId, Clock());
        meter.Version++;
    }
    /// <summary>Known players, one per line: id, class and name.</summary>
    public string People
    {
        get { lock (gate) return string.Join("\n", names.TakeLast(400).Select(n => $"{n.Key}\t{classes.GetValueOrDefault(n.Key)}\t{n.Value}").Concat(longUlt.Where(l => l.Value).Select(l => $"{l.Key}\tlong\t20").TakeLast(100))); }
        set { lock (gate) foreach (var x in value.Split('\n').Select(l => l.TrimEnd('\r').Split('\t'))) if (x.Length == 3 && x[1] == "long" && long.TryParse(x[0], out long f)) longUlt[f] = true; else if (x.Length == 3 && long.TryParse(x[0], out long u) && int.TryParse(x[1], out int c) && x[2] != "") { names[u] = x[2]; if (c > 0) classes[u] = c; } }
    }

    // A loading screen, from the moment the server sends you to another place until the game says it is ready. If that word is missed, moving or a few minutes end it.
    double loadingSince = double.NaN; const double LongestLoading = 300;
    /// <summary>The game is on a loading screen.</summary>
    public bool Loading { get { lock (gate) return Clock() - loadingSince is >= 0 and < LongestLoading; } }

    public void HandleMessage(uint method, ReadOnlySpan<byte> d)
    {
        lock (gate)
        {
            if (method == Protocol.LoadingStarts) { loadingSince = Clock(); return; }
            if (method == Protocol.Marks) { OnMarks(d); return; } // empty when the last one is taken away
            if (method == Protocol.LoadingEnds) { loadingSince = double.NaN; return; }
            if (Entering != null && method is (3 or 6)) { if (method == 3) Entering.Clear(); Entering.Add((method, d.ToArray())); }
            if (method == 3) loadingSince = Clock(); else if (method == Protocol.Movement) loadingSince = double.NaN;
            if (method < Protocol.TeamMethods && method != Protocol.Movement) Reading = true;
            var r = new Pb(d);
            if (meter != null) SampleBuffs();
            if (method == Protocol.TeamMethods + 0xd) OnTeam(0xd, d); // the team was dissolved: it may come empty
            while (r.Next())
                switch (method)
                {
                    case 3 when r.Field == 1: OnEnterScene(r.Payload); break;
                    case 6 when r.Field == 1: OnAppear(r.Payload); break;
                    case 6 when r.Field == 2: { var q = new Pb(r.Payload); while (q.Next()) if (q.Field == 1 && q.Num != me) OnLeave(q.Num); break; }
                    case 0x2d when r.Field == 1: ChangedAt(r.Payload, 0); break;
                    case 0x2e when r.Field == 1: OnOwnUpdate(r.Payload); break;
                    case 0x15 when r.Field == 1: OnMyCharacter(r.Payload); break;
                    case 0x16 when r.Field == 1: OnMyChanges(r.Payload); break;
                    case 0x17 when r.Field == 1: OnDungeon(r.Payload); break;
                    case Protocol.ProfileMethod when r.Field == 1: OnProfile(r.Payload); break;
                    case >= Protocol.TeamMethods and < Protocol.ProfileMethod when r.Field == 1: OnTeam(method - Protocol.TeamMethods, r.Payload); break;
                    case Protocol.Movement when r.Field == 1: OnOwnMovement(r.Payload); break;
                }
        }
    }

    // The server returns the player's own position about 0.16 s late (over a meter when running). The game sends it earlier, together
    // with the point where it will be in 0.3 s: using both, the measured error while walking drops to about 5 cm.
    const double PredictedTime = .3;
    double sentAt = double.MinValue; (double X, double Y, double Z) since, toward;
    static (double X, double Y, double Z, double? Facing) ReadPoint(ReadOnlySpan<byte> d)
    {
        double x = 0, y = 0, z = 0; double? m = null;
        var q = new Pb(d);
        while (q.Next()) if (q.Field == 1) x = q.AsFloat; else if (q.Field == 2) y = q.AsFloat; else if (q.Field == 3) z = q.AsFloat; else if (q.Field == 4) m = q.AsFloat;
        return (x, y, z, m);
    }
    void OnOwnMovement(ReadOnlySpan<byte> d)
    {
        if (me == 0 || !entities.TryGetValue(me, out var p) || !p.HasPosition) return;
        ReadOnlySpan<byte> a = default, b = default;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 12) a = r.Payload; else if (r.Field == 13) b = r.Payload;
        if (a.Length == 0) return;
        var origin = ReadPoint(a);
        since = toward = (origin.X, origin.Y, origin.Z);
        if (b.Length > 0) { var aheadPoint = ReadPoint(b); if (Math.Abs(aheadPoint.X - origin.X) + Math.Abs(aheadPoint.Z - origin.Z) < 12) toward = (aheadPoint.X, aheadPoint.Y, aheadPoint.Z); }
        if (origin.Facing is { } facing) p.Facing = facing;
        sentAt = Clock(); Advance();
    }
    void Advance()
    {
        if (sentAt == double.MinValue || !entities.TryGetValue(me, out var p)) return;
        double k = Math.Clamp((Clock() - sentAt) / PredictedTime, 0, 1);
        p.X = since.X + (toward.X - since.X) * k; p.Y = since.Y + (toward.Y - since.Y) * k; p.Z = since.Z + (toward.Z - since.Z) * k;
    }
    // What the server returns only counts when it is not the late echo of what was already sent: a knockback, a portal.
    bool IsEcho(Entity p, double ax, double az) => sentAt != double.MinValue && Clock() - sentAt < .6 && Math.Abs(p.X - ax) + Math.Abs(p.Z - az) < 10;

    void OnEnterScene(ReadOnlySpan<byte> d)
    {
        sentAt = double.MinValue; skew = double.NaN;
        // After losing the connection, the game sends you into the same copy of the dungeon again: with its boss alive, it is still the same fight.
        long was = instance; int? before = scene ?? lastScene; instance = 0; int? now = null;
        var e = new Pb(d);
        while (e.Next()) if (e.Field == 1) { var c = new Pb(e.Payload); while (c.Next()) if (c.Field == 2) { ReadAttribute(c.Payload, out int id, out var v); if (id == 0x156) instance = (long)Pb.Varint(v); else if (id == 0x155) now = (int)Pb.Varint(v); } }
        lastScene = now; bool back = instance != 0 && instance == was && now != null && now == before;
        if (!back) { groundMarks.Clear(); vows.Clear(); } KeepFood(); entities.Clear(); lost = null; scene = null; master = 0; ResetRaid();
        if (meter != null && !(back && meter.Reentered(Clock()))) { meter.End(); if (MeterClearsOnZone) meter.Clear(); }
        var r = new Pb(d);
        while (r.Next())
            if (r.Field == 1)
            {
                var c = new Pb(r.Payload);
                while (c.Next()) if (c.Field == 2) { ReadAttribute(c.Payload, out int id, out var v); if (id == 0x155) scene = (int)Pb.Varint(v); }
            }
            else if (r.Field == 2) { long u = OnAppear(r.Payload); if (u != 0) { me = u; KeepStats(u); } }
    }

    // Every Master level is the same map: which one it is comes apart, right after entering. Outside Master it comes empty.
    void OnDungeon(ReadOnlySpan<byte> d)
    {
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 21) { var q = new Pb(r.Payload); while (q.Next()) if (q.Field == 1 && q.Num is > 0 and < 1000) master = (int)q.Num; }
    }

    void OnLeave(long u)
    {
        if (entities.TryGetValue(u, out var gone)) KeepFood(gone);
        if (entities.Remove(u, out var e) && IsNappo(e.Id) && e.HasPosition && e.State != Dead) { lost = e; lostAt = Clock(); }
    }

    static void ReadAttribute(ReadOnlySpan<byte> d, out int id, out ReadOnlySpan<byte> v)
    {
        id = 0; v = default;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) id = (int)r.Num; else if (r.Field == 2) v = r.Payload;
    }

    // Your own stats, kept across maps: the game sends them all when you appear and then only the ones that change.
    readonly Dictionary<int, long> myStats = new(); readonly List<(int, long)> readStats = new(); int statsVersion;
    public (Dictionary<int, long> Values, int Version) MyStats { get { lock (gate) { FillStats(); return (statsVersion == 0 ? new() : new(myStats), statsVersion); } } }
    public int StatsVersion { get { lock (gate) { FillStats(); return statsVersion; } } }
    public long Me { get { lock (gate) return me; } }
    public int MyClass { get { lock (gate) return classId != 0 ? classId : me != 0 && entities.TryGetValue(me, out var p) ? p.ClassId : 0; } }

    // Buff and cooldown tracking: only read while it is turned on, so turned off it costs nothing.
    bool tracking;
    public bool Tracking
    {
        get => tracking;
        set { lock (gate) { tracking = value; if (!value) { cooldowns.Clear(); sigils.Clear(); ForgetMoon(); foreach (var e in entities.Values) { e.Timing = null; e.Mine = null; } targetOf = 0; } } }
    }
    public const int FlatCooldown = 11750;
    int buffsVersion;
    public int BuffsVersion { get { lock (gate) return buffsVersion; } }
    // The game's clock against ours, from when buffs are put on: the smallest gap seen, which is the closest to the real one.
    double skew = double.NaN;
    void Skew(long serverMs) { if (serverMs <= 0) return; double s = Clock() * 1000 - serverMs; if (double.IsNaN(skew) || s < skew || s - skew > 5000) skew = s; }
    /// <summary>A moment of the game's clock, in our clock (seconds).</summary>
    double Local(long serverMs) => (serverMs + (double.IsNaN(skew) ? Clock() * 1000 - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : skew)) / 1000;
    /// <summary>Tests: the buffs of this player instead of yours.</summary>
    public static long Pretend;
    /// <summary>Your buffs now: id, stacks and when they end in our clock (0 = they do not run out).</summary>
    public void MyBuffs(List<(int Id, int Stacks, double Ends, double Total)> into)
    {
        into.Clear();
        lock (gate)
        {
            if (me == 0 || !entities.TryGetValue(Pretend != 0 ? Pretend : me, out var p)) return;
            foreach (var (i, id) in p.Buffs)
            {
                double ends = 0, total = 0;
                if (p.Timing != null && p.Timing.TryGetValue(i, out var t) && t.Duration > 0 && t.Created > 0) { ends = Local(t.Created + t.Duration); total = t.Duration / 1000.0; }
                into.Add((id, p.Stacks.GetValueOrDefault(i, 1), ends, total));
            }
        }
    }
    /// <summary>The buffs of the players around you (your party, in dungeons and raids), with their name and class.</summary>
    public void PartyBuffs(List<(string Who, int Class, int Id, int Stacks, double Ends, double Total)> into)
    {
        into.Clear();
        lock (gate)
        {
            entities.TryGetValue(me, out var p); // not known until you do something: then, everyone in sight
            foreach (var e in Around(p))
            {
                if (e.State == Dead) continue;
                foreach (var (i, id) in e.Buffs)
                {
                    double ends = 0, total = 0;
                    if (e.Timing != null && e.Timing.TryGetValue(i, out var t) && t.Duration > 0 && t.Created > 0) { ends = Local(t.Created + t.Duration); total = t.Duration / 1000.0; }
                    into.Add((e.Label, e.ClassId, id, e.Stacks.GetValueOrDefault(i, 1), ends, total));
                }
            }
        }
    }
    double fightAt = double.MinValue;
    /// <summary>Seconds since you last hit something or got hit.</summary>
    public double SinceFight { get { lock (gate) return Clock() - fightAt; } }
    /// <summary>Something besides the bars needs to know whether you fight.</summary>
    public bool FollowFight;
    const int Healing = 2; // the kind of a hit that heals
    void NoteFight(long target, ReadOnlySpan<byte> d)
    {
        // Being healed (or healing) is not a fight by itself: in town too, food and other players do it. It only counts while the game says you are in combat.
        bool busy = entities.TryGetValue(me, out var own) && own.Combat == true;
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 2) continue;
            var q = new Pb(r.Payload); long kind = 0; bool mine = false;
            while (q.Next()) if (q.Field == 4) kind = q.Num; else if (q.Field == 11) mine = q.Num == me;
            if (!mine && target != me || kind == Healing && !busy) continue;
            fightAt = Clock(); if (mine && target != me) NoteTarget(target); return;
        }
    }
    /// <summary>A skill's cooldown as the game sent it last: how long without reductions, the kind (1 = charges), how much had passed and when it came.</summary>
    public readonly record struct Cooldown(int Duration, int Kind, int Passed, double At);
    readonly Dictionary<int, Cooldown> cooldowns = new();
    int cooldownsVersion; Formless.Ready cleaveReady;
    public int CooldownsVersion { get { lock (gate) return cooldownsVersion; } }
    public bool TryCooldown(int skill, out Cooldown c) { lock (gate) return cooldowns.TryGetValue(skill, out c); }
    void OnCooldown(ReadOnlySpan<byte> d)
    {
        int level = 0, duration = 0, kind = 0, passed = 0;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) level = (int)r.Num; else if (r.Field == 3) duration = (int)r.Num; else if (r.Field == 4) kind = (int)r.Num; else if (r.Field == 5) passed = (int)r.Num;
        if (level <= 0) return;
        if (level / 100 == Formless.Cleave) cleaveReady.Said(duration, passed, Clock());
        cooldowns[level / 100] = new(duration, kind, passed, Clock()); cooldownsVersion++;
    }
    // The last stats seen of each character, kept by the app: the game only sends them all when entering a map,
    // so these fill in until then. Whatever the game sends replaces them.
    Dictionary<long, Dictionary<int, long>> remembered; long seededFor;
    public void Remember(Dictionary<long, Dictionary<int, long>> r) { lock (gate) remembered = r; }
    void FillStats()
    {
        if (me == 0 || seededFor == me || remembered == null || !remembered.TryGetValue(me, out var old)) return;
        seededFor = me; bool any = false;
        foreach (var (i, v) in old) if (myStats.TryAdd(i, v)) any = true;
        if (any) statsVersion++;
    }
    void KeepStats(long u) { if (u == 0 || u != me || readStats.Count == 0) return; foreach (var (i, v) in readStats) if (!myStats.TryGetValue(i, out var o) || o != v) { myStats[i] = v; statsVersion++; } }

    /// <summary>A monster whose sheet never came (the game sends it once, on entering: the app was opened later, or it was lost). If its fight is seen from the start, the most life it had is its whole life.</summary>
    static bool Unseen(Entity e) => !e.Known && !IsPlayer(e.Uuid);

    void ReadAttributes(Entity e, ReadOnlySpan<byte> d)
    {
        readStats.Clear();
        var r = new Pb(d);
        while (r.Next())
        {
            if (r.Field != 2) continue;
            ReadAttribute(r.Payload, out int id, out var v);
            if (id == 10) e.Id = (int)Pb.Varint(v);
            else if (id == 1) { int q0 = 0; int length = (int)Pb.Varint(v, ref q0); if (length > 0 && q0 + length <= v.Length) { var s = System.Text.Encoding.UTF8.GetString(v.Slice(q0, length)); e.Label = BotNames.GetValueOrDefault(s, s); } }
            else if (id == 100) { e.Using = (int)Pb.Varint(v); if (e.ClassId == 0 && meter != null) { if (e.Using != 0 && !IsPlayer(e.Uuid) && Math.Max(e.Hp, e.MaxHp) >= 500_000_000) { int who = meter.BossBySkill(e.Id, e.Using); if (e.Id == 0) e.Id = who; } Casting(e, e.Using); } }
            else if (id == 450) e.Aim = (long)Pb.Varint(v); // who a monster is on
            else if (id == 442) e.BreakMax = (long)Pb.Varint(v); // the break bar: full, and what is left (0: broken)
            else if (id == 443) Breaking(e, (long)Pb.Varint(v));
            else if (id == 104) { e.Combat = Pb.Varint(v) != 0; if (Unseen(e) && e.Combat == true) { e.FromStart = true; e.MaxHp = Math.Max(e.MaxHp, e.TopHp); } } // in combat: the game sets it on the first hit and clears it when combat is over
            else if (id == 200 && meter != null) { var worn = ReadGear(v); GearLog?.WriteLine($"{Clock():0.0} {(e.Uuid == me ? "ME" : "other")} {e.Uuid} known {e.Gear != null} weapon {e.Gear?.FirstOrDefault(g => g.Item1 == 200).Item2} -> {worn.FirstOrDefault(g => g.Item1 == 200).Item2} pieces {worn.Length}"); e.Gear = worn; if (RawGear == null) RawGear = Convert.ToHexString(v[..Math.Min(v.Length, 80)]); }
            else if (id == 222) e.WeaponLook = (int)Pb.Varint(v);
            else if (id == 116 && meter != null) { e.SkillList = ReadSkillList(v); if (RawSkills == null) RawSkills = Convert.ToHexString(v[..Math.Min(v.Length, 80)]); }
            else if (id == 714 && Pb.Varint(v) == 2) e.WarnedAt = Clock();
            else if (id == 71 && Pb.Varint(v) == 8) e.ChargedAt = Clock();
            else if (id == 220) { int c = (int)Pb.Varint(v); if (IsPlayer(e.Uuid)) e.Form = c is >= 14 and <= 16 ? c : 0; if (Meter.IsClass(c) || !IsPlayer(e.Uuid)) { e.ClassId = c; e.ClassSaid = c > 0; } } // transformed, it says the one of the transformation: they keep their own
            else if (id == 50) { double q = Pb.Varint(v) / 100.0; if (Math.Abs(q) < 1000) { e.Facing = q; e.FacedAt = Clock(); } }
            else if (id == 11) e.State = (int)Pb.Varint(v);
            else if (id == 50002) { e.SigilRoom = (int)Pb.Varint(v); if (tracking && e.Uuid == me) NoteSeals(v); } // how many Thunder Sigils fit
            else if (id == 121) e.Remodel = (int)Pb.Varint(v);
            else if (id == 11440) e.Season = (long)Pb.Varint(v);
            else if (id == 10000) e.Level = (long)Pb.Varint(v);
            else if (id == 10070) e.SeasonLevel = (long)Pb.Varint(v);
            else if (id == 10030) e.Power = (long)Pb.Varint(v);
            else if (id == 11310) { e.Hp = (long)Pb.Varint(v); if (Unseen(e)) { e.TopHp = Math.Max(e.TopHp, e.Hp); if (e.FromStart) e.MaxHp = e.TopHp; } }
            else if (id == 11320) e.MaxHp = (long)Pb.Varint(v);
            else if (Stats.IsStat(id) || id == FlatCooldown) readStats.Add((id, Pb.Varint(v)));
            else if (id == 52)
            {
                double x = 0, y = 0, z = 0;
                var q = new Pb(v);
                while (q.Next()) if (q.Field == 1) x = q.AsFloat; else if (q.Field == 2) y = q.AsFloat; else if (q.Field == 3) z = q.AsFloat;
                if (!e.HasPosition) { e.Nx = x; e.Nz = z; }
                e.X = x; e.Y = y; e.Z = z; e.HasPosition = true; e.MovedAt = Clock();
            }
        }
        // For a while the game can give a player other stats (exactly 10,000 max HP), and an ability score that is not theirs with them (141,006 instead of 79,485): the usual one is kept, none if it was not seen.
        if (IsPlayer(e.Uuid)) { if (e.MaxHp == BorrowedHp) e.Power = e.OwnPower; else e.OwnPower = e.Power; }
    }
    const long BorrowedHp = 10000;

    long OnAppear(ReadOnlySpan<byte> d)
    {
        long u = 0;
        ReadOnlySpan<byte> at = default, bf = default;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) u = r.Num; else if (r.Field == 3) at = r.Payload; else if (r.Field == 7) bf = r.Payload;
        if (u == 0) return 0;
        var e = entities[u] = new Entity { Uuid = u, BornAt = Clock() };
        ReadAttributes(e, at);
        KeepStats(u);
        if (IsPlayer(u)) { if (e.ClassId > 0) classes[u] = e.ClassId; if (e.Label != "") names[u] = e.Label; else e.Label = names.GetValueOrDefault(u, ClassNames.GetValueOrDefault(e.ClassId, "")); }
        if (IsNappo(e.Id)) lost = null;
        if (e.Id == Boss.Id) boss = new();
        if (e.Id == PolarNight || IsLampsis(e.Id) || e.Id == BoyceId || e.Id == NightSun) ResetRaid();
        if (e.Id is Boss3 or NightSun) { nightSeen = e.Id == NightSun; foreach (var x in entities.Values) x.SinCount = 0; } else TellNight(e.Id); // a new attempt
        if (e.Using != 0) OnRaidSkill(u, e);
        if (e.Using != 0 && meter != null && IsPlayer(u)) UsedSkill(u, e);
        if (meter != null && IsPlayer(u) && (e.Gear != null || e.SkillList != null)) SeePlayer(u, e);
        var b = new Pb(bf);
        appearing = true; while (b.Next()) if (b.Field == 2) Buff(e, b.Payload); appearing = false; if (IsPlayer(e.Uuid)) SeenWhole(e);
        if (meter != null) WhoLeft(u, e);
        e.Known = true; return u;
    }

    /// <summary>The bosses' hard enrage timers (buff → seconds, from the game's buff table).</summary>
    static readonly Dictionary<int, double> EnrageTimers = new() { [501706] = 360, [501710] = 390, [501712] = 480, [501714] = 180, [995191] = 0 };
    /// <summary>What the boss gets when its enrage comes ("Power Release").</summary>
    static readonly HashSet<int> EnrageStarts = new() { 501707, 501715, 880660 };

    void Buff(Entity e, ReadOnlySpan<byte> d, long instance = 0)
    {
        int id = 0, stacks = 1, duration = 0, level = 0; long created = 0, by = 0;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1 && instance == 0) instance = r.Num; else if (r.Field == 2) id = (int)r.Num; else if (r.Field == 8) stacks = (int)r.Num; else if (r.Field == 6) created = r.Num; else if (r.Field == 11) duration = (int)r.Num; else if (r.Field == 7) by = r.Num; else if (r.Field == 3) level = (int)r.Num;
        if (id is > 852500 and < 852900 && meter != null && IsPlayer(by)) meter.SawImprint(by, id, level);
        // A boss's hard enrage timer ("Power Seal"): when it runs out the boss gets "Power Release".
        // In the harder event fights it is a buff the table does not have: there, any long countdown the boss carries that no player put on it.
        bool eventEnrage = id != 0 && duration is >= 150_000 and <= 900_000 && meter != null && !IsPlayer(e.Uuid) && !IsPlayer(by) && meter.IsEventBoss(e.Id, Math.Max(e.Hp, e.MaxHp));
        if (EnrageTimers.TryGetValue(id, out double table) && (duration > 0 || table > 0) || eventEnrage) { Skew(created); e.EnrageTotal = duration > 0 ? duration / 1000.0 : table; e.EnrageAt = (created > 0 ? Local(created) : Clock()) + e.EnrageTotal; e.Seal = instance; if (e.EnrageAt > Clock() + 2) { e.EnragedAt = double.NaN; e.Release = 0; e.SealBroken = false; } }
        if (EnrageStarts.Contains(id) && !IsPlayer(e.Uuid)) { e.EnragedAt = Clock(); e.Release = instance; }
        if (id != 0 && meter != null && Charges.Counts(id) && IsPlayer(e.Uuid)) meter.Charge(e.Uuid, id, e.Buffs.GetValueOrDefault(instance) == id ? e.Stacks.GetValueOrDefault(instance) : 0, stacks, Clock());
        if (id != 0 && meter != null && Cycles.Counts(id) && IsPlayer(e.Uuid)) meter.Cycle(e.Uuid, id, e.Buffs.GetValueOrDefault(instance) == id ? e.Stacks.GetValueOrDefault(instance) : 0, stacks, false, Clock()); // a new one starts from none
        if (id != 0 && meter != null && Conditions.Counts(id)) { if (id != Conditions.Curse) { if (IsPlayer(e.Uuid)) meter.Sign(e.Uuid, id, stacks, Clock()); } else if (IsPlayer(by)) { (e.CursedBy ??= new())[instance] = by; meter.Sign(by, id, stacks, Clock()); } }
        if (id != 0 && meter != null && Given.Counts(id) && IsPlayer(e.Uuid)) meter.Came(e.Uuid, id, Clock());
        if (id != 0 && IsPlayer(e.Uuid)) NoteFood(e, instance, id, created, duration);
        if (Talents.Counts(id) && IsPlayer(e.Uuid)) { NoteNode(e, id); if (id == Sigils.LongFactor) longUlt[e.Uuid] = true; }
        if (tracking && id != 0 && e.Uuid == me) NoteMoon(e, instance, id);
        if (id != 0) { e.Buffs[instance] = id; e.Stacks[instance] = stacks; e.Applied[id] = Clock(); if (tracking) { if (IsPlayer(e.Uuid)) NoteSigils(e, id, stacks); (e.Timing ??= new())[instance] = (created, duration); Skew(created); buffsVersion++; NoteMine(e, instance, by); } if (marking) NoteMark(e, instance, id, by, created, duration); }
        if (id == NsTaken) TookOrb(e); else if (id == NsStruck) StruckOnOrb(e); if (id == Sin) e.SinCount++; else if (id == SinPunishment) e.SinCount = 0; // the punishment takes the stacks away (matches what the game shows) // Sin comes as a 0 s buff: each one is a stack
    }

    void OnOwnUpdate(ReadOnlySpan<byte> d)
    {
        ReadOnlySpan<byte> c = default;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 5 && r.Num != 0) me = r.Num; else if (r.Field == 1) c = r.Payload; else if (r.Field == 3 && (tracking || meter != null)) OnCooldown(r.Payload);
        ChangedAt(c, 1);
    }

    /// <summary>The first hit of an imprint can come together with the effect that tells its level: the effect is looked at before.</summary>
    void LevelsFirst(ReadOnlySpan<byte> bf)
    {
        var b = new Pb(bf);
        while (b.Next())
        {
            if (b.Field != 2) continue; var q = new Pb(b.Payload);
            while (q.Next())
            {
                if (q.Field != 5) continue; long k = 0; ReadOnlySpan<byte> v = default; var w = new Pb(q.Payload);
                while (w.Next()) if (w.Field == 1) k = w.Num; else if (w.Field == 2) v = w.Payload;
                if (k != 18) continue; int id = 0, level = 0; long by = 0; var r = new Pb(v);
                while (r.Next()) if (r.Field == 2) id = (int)r.Num; else if (r.Field == 3) level = (int)r.Num; else if (r.Field == 7) by = r.Num;
                if (id is > 852500 and < 852900 && IsPlayer(by)) meter.SawImprint(by, id, level);
            }
        }
    }

    void ChangedAt(ReadOnlySpan<byte> d, int own)
    {
        long u = 0;
        ReadOnlySpan<byte> at = default, bf = default, dm = default;
        var r = new Pb(d);
        while (r.Next()) if (r.Field == 1) u = r.Num; else if (r.Field == 2) at = r.Payload; else if (r.Field == 7) dm = r.Payload; else if (r.Field == 10) bf = r.Payload;
        if (own == 1) { if (u != 0) me = u; else u = me; }
        if (u == 0) return;
        if (dm.Length > 0 && IsPlayer(u)) OnDamage(u, dm);
        if (dm.Length > 0 && (tracking || FollowFight)) NoteFight(u, dm);
        if (dm.Length > 0 && tracking) NoteUltHits(dm);
        if (dm.Length > 0 && bf.Length > 0 && meter != null && !IsPlayer(u)) LevelsFirst(bf);
        if (dm.Length > 0 && meter != null) Measure(u, dm);
        if (at.Length > 0)
        {
            var self = Get(u); self.Using = 0;
            var (ax, ay, az, am) = (self.X, self.Y, self.Z, self.Facing);
            bool? wasCombat = self.Combat;
            int wasState = self.State;
            ReadAttributes(self, at);
            if (meter != null && IsPlayer(u) && self.State == Dead && wasState != Dead) meter.Fell(u, Clock()); else if (meter != null && IsPlayer(u) && self.State != Dead && wasState == Dead) meter.Rose(u, Clock());
            if (u == me && meter != null && wasCombat == true && self.Combat == false) meter.LeftCombat(Clock());
            KeepStats(u); if (IsPlayer(u)) KeepClass(u, self);
            if (u == me && (self.X != ax || self.Z != az || self.Y != ay || self.Facing != am))
            {
                if (IsEcho(self, ax, az)) (self.X, self.Y, self.Z, self.Facing) = (ax, ay, az, am);
                else if (self.X != ax || self.Z != az || self.Y != ay) sentAt = double.MinValue;
            }
            if (self.Id == ShieldSilver)
            {
                if (self.Using == Stunned) self.CrashedAt = Clock();
                else if (Math.Abs(self.X - ax) + Math.Abs(self.Z - az) > .05) self.RanAt = Clock();
            }
            if (self.Id == Boss.Id && self.Using != 0) boss.OnSkill(self.Using, Clock());
            if (self.Using != 0) OnRaidSkill(u, self);
            if (self.Using != 0 && tracking && IsPlayer(u)) { NoteSigilUse(u, self.Using); if (u == me) NoteMoonUse(self.Using); }
            if (self.Using != 0 && meter != null && IsPlayer(u)) UsedSkill(u, self);
            if (meter != null && IsPlayer(u) && (self.Gear != null || self.SkillList != null)) SeePlayer(u, self);
            if (own == 1 && self.Using == SearchSkill) searchedAt = Clock();
        }
        if (bf.Length == 0) return;
        var e = Get(u);
        var b = new Pb(bf);
        while (b.Next())
        {
            if (b.Field != 2) continue;
            long kind = 0, instance = 0;
            var q = new Pb(b.Payload);
            while (q.Next())
                if (q.Field == 1) kind = q.Num;
                else if (q.Field == 2) instance = q.Num;
                else if (q.Field == 5)
                {
                    long k = 0; ReadOnlySpan<byte> v = default;
                    var w = new Pb(q.Payload);
                    while (w.Next()) if (w.Field == 1) k = w.Num; else if (w.Field == 2) v = w.Payload;
                    if (k == 18)
                    {
                        Buff(e, v, instance);
                        int what = e.Buffs.GetValueOrDefault(instance);
                        if (what is >= DisguisedBuff and < DisguisedBuff + 6) e.ChangedAt = Clock();
                        if (what == GuitarMark) { guitar = Clock(); if (IsPlayer(u)) e.GuitarMarkedAt = guitar; }
                        if (what == Boss.Wind && e.Id == Boss.Id) boss.OnWind(Clock());
                        if (u == me) boss.OnMark(what, Clock());
                        if (what == Boss.CloneArrow && IsPlayer(u))
                        {
                            var o = new Pb(v); long origin = 0; while (o.Next()) if (o.Field == 7) origin = o.Num;
                            if (entities.TryGetValue(origin, out var clone) && clone.HasPosition) { e.AimedFrom.RemoveAll(q => Clock() - q.T > 8); e.AimedFrom.Add((clone.X, clone.Z, Clock())); }
                        }
                        if (what == Boss.Bomb) e.Bomb = Clock(); else if (what == Boss.Burned) e.Burned = Clock();
                        if (what == Corrosion) { var o = new Pb(v); while (o.Next()) if (o.Field == 7) holes.Remove(o.Num); } // that hole already went off
                        if (what == Seed) e.Flowers = 1;
                        else if (what == CrystalHit) e.Hits++;
                    }
                    else if (k == 19 && e.Buffs.GetValueOrDefault(instance) == Seed)
                    {
                        var c = new Pb(v);
                        while (c.Next()) if (c.Field == 1) e.Flowers = (int)c.Num;
                    }
                    else if (k == 19)
                    {
                        var c = new Pb(v); Mark mk = null; if (marking) e.Marks?.TryGetValue(instance, out mk);
                        while (c.Next())
                        {
                            if (c.Field == 3 && meter != null && e.Buffs.TryGetValue(instance, out int again) && Given.Counts(again) && IsPlayer(e.Uuid)) meter.Came(e.Uuid, again, Clock()); // put on again while it was still on
                            if (c.Field is 2 or 3) LongerFood(e, instance, c.Field, c.Num);
                            if (mk != null) { if (c.Field == 2) mk.Total = c.Num > 0 ? c.Num / 1000.0 : 0; else if (c.Field == 3) mk.Created = c.Num; }
                            if (c.Field == 1 && meter != null && e.Buffs.TryGetValue(instance, out int cycle) && Cycles.Counts(cycle) && IsPlayer(e.Uuid)) meter.Cycle(e.Uuid, cycle, e.Stacks.GetValueOrDefault(instance), (int)c.Num, false, Clock());
                            if (c.Field == 1 && meter != null && e.Buffs.TryGetValue(instance, out int told) && Conditions.Counts(told)) { if (told != Conditions.Curse) { if (IsPlayer(e.Uuid)) meter.Sign(e.Uuid, told, (int)c.Num, Clock()); } else if (e.CursedBy != null && e.CursedBy.TryGetValue(instance, out long hand)) meter.Sign(hand, told, (int)c.Num, Clock()); }
                            if (c.Field == 1 && meter != null && e.Buffs.TryGetValue(instance, out int counter) && Charges.Counts(counter) && IsPlayer(e.Uuid)) meter.Charge(e.Uuid, counter, e.Stacks.GetValueOrDefault(instance), (int)c.Num, Clock());
                            if (c.Field == 1) { if (e.Buffs.TryGetValue(instance, out int kept) && e.Stacks.GetValueOrDefault(instance) != (int)c.Num) e.Applied[kept] = Clock(); e.Stacks[instance] = (int)c.Num; buffsVersion++; }
                            else if (tracking && c.Field == 2 && e.Timing != null && e.Timing.TryGetValue(instance, out var o)) { e.Timing[instance] = (o.Created, (int)c.Num); buffsVersion++; }
                            else if (tracking && c.Field == 3 && e.Timing != null && e.Timing.TryGetValue(instance, out var o2)) { e.Timing[instance] = (c.Num, o2.Duration); buffsVersion++; }
                        }
                    }
                }
            // A counter that spends all it had goes away: that counts as coming out too.
            if (kind == 2 && meter != null && e.Buffs.TryGetValue(instance, out int filled) && Cycles.Counts(filled) && IsPlayer(u)) meter.Cycle(u, filled, e.Stacks.GetValueOrDefault(instance), 0, true, Clock());
            if (kind == 2 && meter != null && e.Buffs.TryGetValue(instance, out int spent) && Charges.Counts(spent) && IsPlayer(u)) meter.Charge(u, spent, e.Stacks.GetValueOrDefault(instance), 0, Clock());
            if (kind == 2 && meter != null && e.Buffs.TryGetValue(instance, out int over) && over != Conditions.Curse && Conditions.Counts(over) && IsPlayer(u) && !e.Buffs.Any(b => b.Value == over && b.Key != instance)) meter.Sign(u, over, 0, Clock()); // another one of the same is still on
            if (kind == 2 && IsPlayer(u) && e.Buffs.GetValueOrDefault(instance) == NsCold) coldEnded[u] = Clock();
            if (kind == 2) { if (instance == e.Release && instance != 0) { e.EnragedAt = double.NaN; e.EnrageAt = double.NaN; e.Release = 0; } else if (instance == e.Seal && Clock() < e.EnrageAt - 2) e.SealBroken = true; /* taken away before its time: that enrage does not come */ e.CursedBy?.Remove(instance); DropNode(e, instance); e.Buffs.Remove(instance); e.Stacks.Remove(instance); e.Timing?.Remove(instance); e.Mine?.Remove(instance); e.Marks?.Remove(instance); e.Eaten?.Remove(instance); eatenLonger.Remove((e.Uuid, instance)); if (eatenBefore.TryGetValue(u, out var ate)) ate.RemoveAll(x => x.Instance == instance); buffsVersion++; }
        }
    }

    static bool Near(double x, double z, (string n, double x, double z) c) => Math.Abs(x - c.x) <= RadiusOf(c) && Math.Abs(z - c.z) <= RadiusOf(c);
    // The bomb room is larger than the others: some routes end 46 m from the center.
    static double RadiusOf((string n, double x, double z) c) => c == BombRoom ? 75 : c == CloudRoom ? 45 : HalfSize;

    static (double x, double z)? DoorOf(double x, double z) // hint in the room -> which of the 4 doors
    {
        double dx = x - DoorRoom.x, dz = z - DoorRoom.z;
        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) > 25 || (dx == 0 && dz == 0)) return null;
        return Math.Abs(dx) > Math.Abs(dz) ? (DoorRoom.x + Math.Sign(dx) * 20, DoorRoom.z) : (DoorRoom.x, DoorRoom.z + Math.Sign(dz) * 20);
    }

    /// <summary>What has to be drawn now, or null if nothing should be shown.</summary>
    public View Look()
    {
        lock (gate) Advance();
        lock (gate) return (BuildView() ?? AlertOnly() ?? LookMarks()) is { } v ? v with { Bars = GuitarAlert() is { } g ? (v.Bars ?? new()).Prepend(g).ToList() : v.Bars, Marks = Mechanics.IsOn(TeamMark.Key) ? MarksNow() : null, Facing = entities.TryGetValue(me, out var p) ? p.Facing : null, Cooldown = Math.Clamp(searchedAt + SearchCooldown - Clock(), 0, SearchCooldown) } : null;
    }

    // Even with nothing to draw, the guitar is still announced.
    View AlertOnly() => (scene is not int s || IsDungeon(s)) && GuitarAlert() != null && entities.TryGetValue(me, out var p) && p.HasPosition ? LookGuitar(p) : null;

    View BuildView()
    {
        lock (gate)
        {
            entities.TryGetValue(me, out var p);
            if (LookBoyce(p, p is { HasPosition: true }) is { } boyce) return boyce; // known by the boss itself, whatever the place
            if (LookBoyceTrash(p, p is { HasPosition: true }) is { } trash) return trash;
            if (LookWirda(p, p is { HasPosition: true }) is { } wirda) return wirda;
            if (LookDenvel(p, p is { HasPosition: true }) is { } denvel) return denvel;
            if (LookBarrenTrash(p, p is { HasPosition: true }) is { } barren) return barren;
            if (LookIgoreus(p, p is { HasPosition: true }) is { } igoreus) return igoreus;
            if (LookDragonTrash(p, p is { HasPosition: true }) is { } dragon) return dragon;
            if (scene is int s && !IsDungeon(s) && !IsRaid(s)) return null;
            if (p is { ClassId: > 0 }) classId = p.ClassId;
            bool hasMe = p is { HasPosition: true };
            if (LookPolarNight(p, hasMe) is { } polarNight) return polarNight;
            if (LookNightSun(p, hasMe) is { } nightSun) return nightSun;
            if (LookBoss3(p, hasMe) is { } boss3) return boss3;
            if (LookLampsis(p, hasMe) is { } lampsis) return lampsis;
            if (IsRaid(scene)) return null;
            if (LookDisguise(p, hasMe) is { } disguise) return disguise;
            if (LookGift(p, hasMe) is { } gift) return gift;
            if (LookBoss(p, hasMe) is { } fight) return fight;
            if (LookCrystal(p, hasMe) is { } crystal) return crystal;
            if (LookClouds(p, hasMe) is { } clouds) return clouds;
            (string n, double x, double z)? room = null;
            foreach (var c in new[] { DoorRoom, BombRoom })
                if (hasMe ? Near(p.X, p.Z, c) : entities.Values.Any(e => e.HasPosition && IsUseful(e) && Near(e.X, e.Z, c))) { room = c; break; }
            if (room == null) return LookNappo(p, hasMe);
            if (room is not { } l) return null;

            var guides = new HashSet<(double, double)>();
            var hints = new HashSet<(double, double)>();
            var certain = new HashSet<(double, double)>(); // the ones that are always a door, even if others are already visible
            var ms = new List<Marker>();
            bool anyDoors = false;
            foreach (var e in entities.Values)
                if (e.HasPosition && Near(e.X, e.Z, DoorRoom) && (e.Id == Shiny || IsHint(e.Id)) && DoorOf(e.X, e.Z) is { } h)
                {
                    (e.Id == Shiny ? guides : hints).Add(h);
                    if (e.Id is >= 140150 and <= 140153) certain.Add(h);
                }
            foreach (var e in entities.Values)
            {
                if (!e.HasPosition || !Near(e.X, e.Z, l)) continue;
                if (Doors.TryGetValue(e.Id, out var label))
                {
                    bool dest = e.Id != 5029 && DoorOf(e.X, e.Z) is { } h && guides.Remove(h);
                    if (e.Id != 5029) anyDoors = true;
                    ms.Add(new(MarkerKind.Door, e.X, e.Z, label, dest || label is BombDoor or Shield or Golden, dest));
                }
                else if (e.Id == FootprintId && e.Buffs.ContainsValue(833020)) ms.Add(new(MarkerKind.FoundFootprint, e.X, e.Z, null, false));
                else if (e.Id == FootprintId && e.Buffs.ContainsValue(833009)) ms.Add(new(MarkerKind.Footprint, e.X, e.Z, null, false));
                else if (e.Id == Explosive && e.State != Dead && !e.Buffs.ContainsValue(833019) && e.Buffs.ContainsValue(833018)) ms.Add(new(MarkerKind.Nappo, e.X, e.Z, Silver, true)); // already found
                else if (e.Id == Explosive && e.State != Dead && (e.Buffs.ContainsValue(833019) || e.Buffs.ContainsValue(833018))) ms.Add(new(MarkerKind.Bomb, e.X, e.Z, "Here", true));
                else if (IsGolden(e.Id)) ms.Add(new(MarkerKind.Nappo, e.X, e.Z, "Golden Nappo", true));
                else if (IsSilver(e.Id)) ms.Add(new(MarkerKind.Nappo, e.X, e.Z, "Silver Nappo", false));
            }
            if (l == DoorRoom)
            {
                foreach (var (x, z) in guides) ms.Add(new(MarkerKind.Guide, x, z, "This way", true));
                foreach (var (x, z) in anyDoors ? certain : hints) if (!ms.Any(m => Math.Abs(m.X - x) < 8 && Math.Abs(m.Z - z) < 8)) ms.Add(new(MarkerKind.Maybe, x, z, "Maybe", false));
            }
            // Without knowing the dungeon (app opened midway) a sign that is unique to it is needed.
            if (ms.Count == 0) return null;
            (double X, double Z)? mePos = hasMe ? (p.X, p.Z) : null;
            var d = ms.Where(m => m.Highlighted).OrderByDescending(m => m.Caption switch { Golden => 3, BombDoor => 2, Shield => 1, _ => 0 }).ThenBy(m => hasMe ? Math.Pow(m.X - p.X, 2) + Math.Pow(m.Z - p.Z, 2) : 0).FirstOrDefault();
            // If the bomb has not arrived yet, the trail is still followed to the last footprint.
            if (entities.Values.Any(e => e.Id == Explosive)) seenBomb = true;
            else if (!entities.Values.Any(e => e.Id == FootprintId)) seenBomb = false;
            if (d == null && !seenBomb && hasMe && l == BombRoom && entities.Where(e => e.Value.HasPosition && e.Value.Id == FootprintId).OrderBy(e => e.Key).Select(e => e.Value).LastOrDefault() is { } finish)
            {
                var ra = Trail(finish.X, finish.Z);
                return FitAll(new(l.n, p.X, p.Z, mePos, ms, (finish.X, finish.Z), ra, Progress: progress));
            }
            // Following footprints: the whole route is shown, with the player inside.
            if (d?.MarkerKind == MarkerKind.Bomb && hasMe) return FitAll(new(l.n, p.X, p.Z, mePos, ms, (d.X, d.Z), Trail(d.X, d.Z))) with { Progress = progress };
            if (l == BombRoom && hasMe) return FitAll(new(l.n, p.X, p.Z, mePos, ms, d == null ? null : (d.X, d.Z)));
            return new(l.n, l.x, l.z, mePos, ms, d == null ? null : (d.X, d.Z), d?.MarkerKind == MarkerKind.Bomb ? Trail(d.X, d.Z) : null);
        }
    }

    public string Summary() { lock (gate) return $"me {me}, class {classId}, entities {entities.Count}, with position {entities.Values.Count(e => e.HasPosition)}, my position {(entities.TryGetValue(me, out var p) ? $"{p.X:0.0},{p.Z:0.0}" : "?")}"; }

    // For the Silver to appear every footprint has to be revealed, including the ones left behind:
    // the route goes through each missing one, always to the nearest, and ends at the bomb.
    (double X, double Z) nextStep;
    // missing[m, i]: what is left to walk from footprint i through all those in m and ending at the bomb.
    List<(double X, double Z)> plan = new(); (double, double) planEnd; double[,] missing; int[,] following;
    // Measured in 10 full searches: the Silver appears after revealing 9 of the 10; the most out-of-the-way one is skipped.
    int[] remaining = Array.Empty<int>(); int planMissing; double[] cost = Array.Empty<double>();
    void PlanRoute(List<(double X, double Z)> h, double bx, double bz, int missingCount)
    {
        static double D((double X, double Z) a, double x, double z) => Math.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));
        int n = h.Count; plan = h; planEnd = (bx, bz); planMissing = missingCount; missing = new double[1 << n, n]; following = new int[1 << n, n];
        remaining = new int[n]; cost = Enumerable.Repeat(double.MaxValue, n).ToArray();
        for (int m = 0; m < 1 << n; m++)
            for (int i = 0; i < n; i++)
            {
                if ((m >> i & 1) != 0) continue;
                if (m == 0) missing[m, i] = D(h[i], bx, bz);
                else
                {
                    double least = double.MaxValue;
                    for (int j = 0; j < n; j++)
                    {
                        if ((m >> j & 1) == 0) continue;
                        double c = D(h[i], h[j].X, h[j].Z) + missing[m & ~(1 << j), j];
                        if (c < least) { least = c; following[m, i] = j; }
                    }
                    missing[m, i] = least;
                }
                if (System.Numerics.BitOperations.PopCount((uint)m) == missingCount - 1 && missing[m, i] < cost[i]) { cost[i] = missing[m, i]; remaining[i] = m; }
            }
    }
    List<(double X, double Z)> Trail(double bx, double bz)
    {
        static double D(double ax, double az, double x, double z) => Math.Sqrt((ax - x) * (ax - x) + (az - z) * (az - z));
        var all = entities.Values.Where(e => e.HasPosition && e.Id == FootprintId && Near(e.X, e.Z, BombRoom)).ToList();
        var h = all.Where(e => !e.Buffs.ContainsValue(833020)).Select(e => (e.X, e.Z)).ToList();
        int any = all.Count - h.Count, missingCount = all.Count == 10 ? h.Count - 1 : h.Count;
        progress = all.Count == 10 ? $"{Math.Min(any, 9)}/9" : $"{any}/{all.Count}";
        var r = new List<(double X, double Z)>();
        double x = bx, z = bz;
        if (entities.TryGetValue(me, out var p) && p.HasPosition) (x, z) = (p.X, p.Z);
        // If the player reveals another footprint before the next one, the skipped ones are left for the end: the arrow does not send them back and forth.
        if (any == 0) { skipped.Clear(); reached.Clear(); }
        double Bomb((double X, double Z) q) => D(q.X, q.Z, bx, bz);
        foreach (var q in leg.Where(q => !h.Contains(q) && D(q.X, q.Z, x, z) < 4).ToList()) // just revealed by the player
        {
            var behind = h.Where(o => reached.Contains(o) && D(o.X, o.Z, x, z) > 2.45 && Bomb(o) > Bomb(q)).ToList();
            if (behind.Count == 0) continue;
            skipped.UnionWith(behind);
            skipped.UnionWith(h.Where(o => !leg.Contains(o) && Bomb(o) > D(x, z, bx, bz) + 3));
        }
        reached.UnionWith(h.Where(o => D(o.X, o.Z, x, z) <= 2.45));
        leg.Clear();
        if (missingCount <= 0) { r.Add((bx, bz)); return r; }
        var pending = h.Where(q => !skipped.Contains(q)).ToList();
        if (pending.Count > 0 && pending.Count < missingCount) missingCount = pending.Count; // first, what is still ahead
        else if (pending.Count == 0) pending = h;
        if (pending.Count > 14) // does not happen in the game (there are about 10); just in case, from nearest to nearest
            while (pending.Count > 0) { var c = pending.MinBy(q => D(q.X, q.Z, x, z)); pending.Remove(c); r.Add(c); (x, z) = c; }
        else
        {
            pending.Sort();
            if (!pending.SequenceEqual(plan) || planEnd != (bx, bz) || planMissing != missingCount) PlanRoute(pending, bx, bz, missingCount);
            double TotalCost(int i) => D(x, z, plan[i].X, plan[i].Z) + cost[i];
            // The one already in reach goes first. Otherwise the one with the shortest route, without switching over small differences.
            int goTo = Enumerable.Range(0, plan.Count).MinBy(i => D(x, z, plan[i].X, plan[i].Z)), current = plan.IndexOf(nextStep);
            if (current >= 0 && D(x, z, nextStep.X, nextStep.Z) <= 2.45) goTo = current; // waiting for the recharge: it is still the same one
            else if (D(x, z, plan[goTo].X, plan[goTo].Z) > 2.45)
            {
                goTo = Enumerable.Range(0, plan.Count).MinBy(TotalCost);
                if (current >= 0 && TotalCost(current) < TotalCost(goTo) + 5) goTo = current;
            }
            nextStep = plan[goTo];
            for (int m = remaining[goTo]; ;) { r.Add(plan[goTo]); if (m == 0) break; goTo = following[m, goTo]; m &= ~(1 << goTo); }
        }
        leg.AddRange(r);
        r.Add((bx, bz));
        return r;
    }
    readonly HashSet<(double X, double Z)> skipped = new(), reached = new(); readonly List<(double X, double Z)> leg = new(); string progress;

    // Frames everything that has to be seen, without cutting anything; the map stays still while the player walks inside.
    static View FitAll(View v, double? cx = null, double? cz = null)
    {
        var xs = v.Markers.Select(m => m.X).Append(v.Me.Value.X).ToList();
        var zs = v.Markers.Select(m => m.Z).Append(v.Me.Value.Z).ToList();
        double x = cx ?? (xs.Min() + xs.Max()) / 2, z = cz ?? (zs.Min() + zs.Max()) / 2;
        double m = Math.Max(xs.Max(q => Math.Abs(q - x)), zs.Max(q => Math.Abs(q - z)));
        return v with { Cx = x, Cz = z, HalfSize = Math.Max(cx == null ? 14 : 25, m + 1) };
    }

    // The game's helper bots arrive with their name in Chinese; the game shows the class.
    static readonly Dictionary<string, string> BotNames = new() { ["雷影剑士"] = "Stormblade", ["冰魔导师"] = "Frost Mage", ["青岚骑士"] = "Wind Knight", ["森语者"] = "Verdant Oracle", ["巨刃守护者"] = "Heavy Guardian", ["神射手"] = "Marksman", ["神盾骑士"] = "Shield Knight", ["灵魂乐手"] = "Beat Performer" };
    static readonly Dictionary<int, string> ClassNames = new() { [1] = "Stormblade", [2] = "Frost Mage", [4] = "Wind Knight", [5] = "Verdant Oracle", [9] = "Heavy Guardian", [11] = "Marksman", [12] = "Shield Knight", [13] = "Beat Performer" };
    readonly Dictionary<long, string> names = new(); // remembered across rooms
    static bool IsPlayer(long u) => (u & 0xFFFF) == 640;
    /// <summary>The same for the bars, with the ones whose place is not known yet: opened in the middle of a map, the game says it only when they (or you) move, and it only sends who is in sight.</summary>
    IEnumerable<Entity> Around(Entity p) => entities.Where(e => IsPlayer(e.Key) && e.Value != p && (p == null || !p.HasPosition || !e.Value.HasPosition || Math.Abs(e.Value.X - p.X) < 90 && Math.Abs(e.Value.Z - p.Z) < 90)).Select(e => e.Value);
    IEnumerable<Entity> Teammates(Entity p) => entities.Where(e => IsPlayer(e.Key) && e.Value != p && e.Value.HasPosition && Math.Abs(e.Value.X - p.X) < 90 && Math.Abs(e.Value.Z - p.Z) < 90).Select(e => e.Value);

    // Final fight: what is coming, how soon, and whether to get away from Nappo.
    Boss boss = new();
    View LookBoss(Entity p, bool hasMe)
    {
        if (!hasMe || !boss.Started) return null;
        var n = entities.Values.FirstOrDefault(e => e.HasPosition && e.Id == Boss.Id && e.State != Dead);
        if (n == null) return null;
        double dx = p.X - n.X, dz = p.Z - n.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d > 90) return null;
        var (bars, radius, mustLeave) = boss.Look(Clock(), d);
        mustLeave &= p.State != Dead;
        if (d < .5) { double g = (p.Facing ?? 0) * Math.PI / 180; dx = Math.Sin(g); dz = Math.Cos(g); d = 1; } // on top of Nappo: toward where the player is already facing
        (double, double)? goTo = mustLeave ? (n.X + dx / d * (radius + 4), n.Z + dz / d * (radius + 4)) : null;
        var (zones, trapped, leavesAt) = LookBombs(p, bars);
        goTo ??= leavesAt;
        var f = LookArrows(p, n, bars);
        goTo ??= f.GoTo;
        var ms = new List<Marker> { new(MarkerKind.Nappo, n.X, n.Z, "Nappo", false) };
        foreach (var c in Teammates(p))
        {
            bool down = c.State == Dead, bad = radius > 0 && Math.Sqrt((c.X - n.X) * (c.X - n.X) + (c.Z - n.Z) * (c.Z - n.Z)) < radius;
            ms.Add(new(down || bad ? MarkerKind.Bad : MarkerKind.Neutral, c.X, c.Z, c.Label + (down ? T(" · caído", " · down") : ""), false, true));
        }
        double side = Math.Min(45, Math.Max(20, ms.Select(q => Math.Max(Math.Abs(q.X - n.X), Math.Abs(q.Z - n.Z))).Append(radius).Max() + 1));
        side = Math.Max(side, Math.Max(Math.Abs(p.X - n.X), Math.Abs(p.Z - n.Z)) + 1);
        return new("Final fight", n.X, n.Z, (p.X, p.Z), ms, goTo, null, side, Danger: radius > 0 ? (n.X, n.Z, radius) : null, Bars: bars, Zones: zones, AtRisk: trapped || mustLeave || f.Inside, BlockCue: f.UseCd, Lanes: f.Lanes, Arrows: f.Arrows, Closing: f.Closing);
    }

    // Clone arrows: the clone aims for 2.9 s and shoots; the arrow chases its target, reaches it depending on the distance and keeps
    // bouncing until 4.1 s later. One touch kills. The i-frame of the ultimate (measured, .8 s) lets it through.
    const int LooseArrow = 3202; const double AimTime = 2.88, BounceTime = 4.1, LaneHalfWidth = 3;
    static readonly (double M, double S)[] FlightTable = { (0, 0), (4.2, .25), (9, .5), (15.3, .75), (23, 1), (30.5, 1.25), (60, 2.25) };
    static double FlightTime(double m) { for (int i = 1; i < FlightTable.Length; i++) if (m <= FlightTable[i].M) return FlightTable[i - 1].S + (FlightTable[i].S - FlightTable[i - 1].S) * (m - FlightTable[i - 1].M) / (FlightTable[i].M - FlightTable[i - 1].M); return FlightTable[^1].S; }
    double arrowsEnd = double.MinValue;
    (List<Lane> Lanes, List<(double X, double Z, double Angle)> Arrows, bool Inside, BlockCue UseCd, double Closing, (double, double)? GoTo) LookArrows(Entity p, Entity n, List<TimerBar> bars)
    {
        double t = Clock(); bool alive = p.State != Dead, trapped = false; (double, double)? goTo = null; double worst = LaneHalfWidth;
        var lanes = new List<Lane>(); var loose = new List<(double X, double Z, double Angle)>();
        // If the player is inside the strip, they leave by the shortest side.
        void Observe(Lane c)
        {
            lanes.Add(c);
            double g = c.Angle * Math.PI / 180, dx = Math.Sin(g), dz = Math.Cos(g), rx = p.X - c.X, rz = p.Z - c.Z, length = rx * dx + rz * dz, side = rx * dz - rz * dx;
            if (!alive || length < 0 || length > c.Reach || Math.Abs(side) > c.HalfWidth || Math.Abs(side) >= worst + 1) return;
            trapped = true; worst = Math.Abs(side); double s = side < 0 ? -1 : 1;
            goTo = (p.X + dz * s * 6, p.Z - dx * s * 6);
        }
        if (boss.NextSlash(t) is { } slash && n.Facing is { } facing && n.FacedAt > slash.AimsSince) Observe(new(n.X, n.Z, facing, 33, 3.5, Tone.Danger));

        if (trapped) { int i = bars.FindIndex(b => b.IconKind == IconKind.Slashes); if (i >= 0) bars[i] = bars[i] with { Advice = T("¡Sal de la línea roja!", "Get out of the red line!"), Tone = Tone.Danger }; }
        double first = double.MaxValue, arrives = double.MaxValue, last = double.MinValue;
        foreach (var e in Teammates(p).Append(p))
            foreach (var q in e.AimedFrom)
            {
                if (t - q.T > AimTime + BounceTime || t < q.T) continue;
                arrowsEnd = Math.Max(arrowsEnd, q.T + AimTime + BounceTime); first = Math.Min(first, q.T + 1.2);
                double dx = e.X - q.X, dz = e.Z - q.Z, d = Math.Sqrt(dx * dx + dz * dz), ang = Math.Atan2(dx, dz) * 180 / Math.PI, touch = q.T + AimTime + FlightTime(d) + .1;
                if (e == p) { if (t < touch + .1) { arrives = Math.Min(arrives, touch); last = Math.Max(last, touch); lanes.Add(new(q.X, q.Z, ang, d, 1.2, Tone.Own)); } }
                else if (t < q.T + AimTime) { var c = new Lane(q.X, q.Z, ang, 32, 1.2, Tone.Alert); if (q.T + AimTime - t < 1.2) Observe(c with { HalfWidth = LaneHalfWidth }); else lanes.Add(c); }
            }
        foreach (var e in entities.Values.Where(e => e.HasPosition && e.Id == LooseArrow && t - e.BornAt < BounceTime + .3 && t - e.MovedAt < .6))
        {
            double ang = e.Facing ?? 0, g = ang * Math.PI / 180, current = 28 * Math.Min(.3, t - e.MovedAt), x = e.X + Math.Sin(g) * current, z = e.Z + Math.Cos(g) * current;
            loose.Add((x, z, ang)); arrowsEnd = Math.Max(arrowsEnd, e.BornAt + BounceTime);
            Observe(new(x, z, ang, 16, LaneHalfWidth, Tone.Danger));
        }
        var cd = BlockCue.No; double closing = 0;
        if (alive && arrives < double.MaxValue)
        {
            // The i-frame has to cover the arrival: the warning comes a bit earlier, counting the time it takes to press.
            double useAt = Math.Max(arrives, last - .35) - .65, missing = useAt - t;
            string touch = T("¡USA EL CD YA!", "USE YOUR CD NOW!");
            bars.Add(new(T("Flecha hacia ti", "Arrow on you"), Math.Max(0, arrives - t), AimTime + 1.2, Tone.Own, missing <= 0 ? touch : T("Prepara tu iframe", "Get your i-frame ready"), true, IconKind.Arrow));
            if (t < last - .1) { cd = missing <= 0 ? BlockCue.UseCd : missing < 2 ? BlockCue.GetReady : BlockCue.No; closing = Math.Clamp(missing, 0, 2); }
        }
        else if (alive && t < arrowsEnd)
            bars.Add(new(T("Flechas rebotando", "Bouncing arrows"), arrowsEnd - t, AimTime + BounceTime, trapped ? Tone.Danger : Tone.Good, trapped ? T("¡Sal de la línea roja!", "Get out of the red line!") : t < first ? T("Atento: aún no te apuntan", "Watch out: not aimed at you yet") : T("Sin flechas hacia ti", "No arrows at you"), true, IconKind.Arrow));
        else if (alive && t - arrowsEnd < 1.2) cd = BlockCue.Safe;
        bars.Sort((a, b) => a.Remaining.CompareTo(b.Remaining));
        return (lanes, loose, trapped, cd, closing, goTo);
    }

    // Bombs: 3.8 s after the start, one per player every 1.82 s. Each one explodes 2 s later, reaches 8 m and leaves for 10 s
    // an effect that makes another blast deadly.
    const double BombRadius = 8, BombFuse = 2, FirstBomb = 5.8, BombInterval = 1.82, BurnTime = 10;
    (List<Zone> Zones, bool Inside, (double, double)? GoTo) LookBombs(Entity p, List<TimerBar> bars)
    {
        double t = Clock(), bombsStart = boss.BombsStart;
        bool phase = t - bombsStart < 16;
        var everyone = Teammates(p).Where(e => e.State != Dead).Append(p).ToList();
        bool Lit(Entity e) => t - e.Bomb < BombFuse;
        bool Waiting(Entity e) => phase && e.Bomb < bombsStart && e.State != Dead;
        var missingCount = everyone.Where(Waiting).ToList();
        var zones = new List<Zone>();
        if (missingCount.Count == 0 && !everyone.Any(Lit)) phase = false;
        // Before the first bomb all that matters is spreading out; after it, not being in the area of anyone who has theirs or is still to get it.
        bool mine = Lit(p) || Waiting(p);
        double D(Entity e) => Math.Sqrt((e.X - p.X) * (e.X - p.X) + (e.Z - p.Z) * (e.Z - p.Z));
        var onTop = everyone.Where(e => e != p && D(e) < BombRadius + 1 && (Lit(e) || phase && t - bombsStart > 2.5 && (mine || Waiting(e)))).OrderBy(e => Lit(e) ? 0 : 1).ThenBy(D).FirstOrDefault();
        foreach (var e in everyone) if (Lit(e) || Waiting(e)) zones.Add(new(e.X, e.Z, BombRadius, e == p, Lit(e)));
        string far = onTop == null ? T("Mantén distancia", "Keep your distance") : T("¡Sal de su área!", "Get out of their area!");
        var done = entities.Where(e => IsPlayer(e.Key) && (t - e.Value.Bomb < 16 && e.Value.Bomb >= bombsStart)).Select(e => e.Value).OrderBy(e => e.Bomb).ToList();
        int total = done.Count + missingCount.Count;
        for (int i = 0; i < total; i++)
        {
            var e = i < done.Count ? done[i] : null;
            double moment = e != null ? e.Bomb + BombFuse : done.Count > 0 ? done[^1].Bomb + BombFuse + BombInterval * (i - done.Count + 1) : bombsStart + FirstBomb + BombInterval * i;
            if (moment <= t) continue;
            string n = $"{T("Bomba", "Bomb")} {i + 1}/{total}";
            bars.Add(e == p ? new(T("Tu bomba", "Your bomb"), moment - t, BombFuse, Tone.Own, onTop == null ? T("¡No te acerques a nadie!", "Stay away from everyone!") : T("¡Aléjate de todos!", "Move away from everyone!"), IconKind: IconKind.Bomb)
                : new(e == null || e.Label == "" ? n : $"{n} · {e.Label}", moment - t, e != null ? BombFuse : FirstBomb + BombInterval * i, Tone.Danger, far, IconKind: IconKind.Bomb));
        }
        double burn = p.Burned + BurnTime - t;
        if (burn > 0 && p.State != Dead) bars.Add(new(T("Debuff de bomba", "Bomb debuff"), burn, BurnTime, Tone.Own, T("Otra explosión te mata", "Another blast kills you"), IconKind: IconKind.Bomb));
        bars.Sort((a, b) => a.Remaining.CompareTo(b.Remaining));
        if (onTop == null || p.State == Dead) return (zones, false, null);
        double dx = p.X - onTop.X, dz = p.Z - onTop.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d < .5) { double g = (p.Facing ?? 0) * Math.PI / 180; dx = Math.Sin(g); dz = Math.Cos(g); d = 1; }
        return (zones, true, (onTop.X + dx / d * (BombRadius + 4), onTop.Z + dz / d * (BombRadius + 4)));
    }

    // The guitar marks the players and 3 s later hits an area and stops healing.
    const int GuitarMark = 833036; const double GuitarDelay = 3;
    double guitar = double.MinValue;
    TimerBar GuitarAlert() => guitar + GuitarDelay - Clock() is var q and > 0 and <= GuitarDelay ? new(T("Guitarra", "Guitar"), q, GuitarDelay, Tone.Danger, T("¡Sepárate 8 m de los demás!", "Get 8 m away from everyone!"), true, IconKind.Guitar) : null;
    // Each marked player explodes and hits whoever is close (6.1 m hit, 7.3 m did not): together, the blasts add up.
    const double MarkRadius = 7;
    View LookGuitar(Entity p)
    {
        var others = Teammates(p).Where(e => e.State != Dead).ToList();
        var zones = others.Where(e => Clock() - e.GuitarMarkedAt is >= 0 and <= GuitarDelay).Select(e => new Zone(e.X, e.Z, MarkRadius, false, true)).ToList();
        double Clearance(double x, double z) => others.Count == 0 ? 99 : others.Min(o => Math.Sqrt((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z)));
        bool trapped = p.State != Dead && zones.Any(a => Math.Sqrt((a.X - p.X) * (a.X - p.X) + (a.Z - p.Z) * (a.Z - p.Z)) < a.R);
        (double, double)? goTo = null;
        if (trapped) // the nearest place with nobody within 8 m
            goTo = Enumerable.Range(1, 8).SelectMany(r => Enumerable.Range(0, 16).Select(i => (X: p.X + 2 * r * Math.Sin(i * Math.PI / 8), Z: p.Z + 2 * r * Math.Cos(i * Math.PI / 8)))).Where(q => Clearance(q.X, q.Z) >= MarkRadius + 1).Select(q => ((double, double)?)q).FirstOrDefault();
        return new("Guitar", p.X, p.Z, (p.X, p.Z), others.Select(o => new Marker(MarkerKind.Neutral, o.X, o.Z, o.Label, false, true)).ToList(), goTo, null, 20, Zones: zones, AtRisk: trapped);
    }

    // Gifts of the final fight: the small Nappos that appear when charging energy.
    static bool IsGift(int id) => id is >= 33421 and <= 33426;
    View LookGift(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        var l = entities.Values.Where(e => e.HasPosition && IsGift(e.Id) && e.State != Dead && Math.Abs(e.X - p.X) < 90 && Math.Abs(e.Z - p.Z) < 90).OrderBy(e => Math.Pow(e.X - p.X, 2) + Math.Pow(e.Z - p.Z, 2)).ToList();
        if (l.Count == 0) return null;
        return FitAll(new("Final fight", p.X, p.Z, (p.X, p.Z), l.Select((e, i) => new Marker(MarkerKind.Nappo, e.X, e.Z, "Gift", i == 0)).ToList(), (l[0].X, l[0].Z), Alert: T("¡Toma el regalo!", "Grab the gift!"), Bars: new() { new(T("Regalo", "Gift"), 0, 1, Tone.Good, T("¡Toma el regalo!", "Grab the gift!"), true, IconKind.Gift, 1) }));
    }

    // Final fight: while the player is disguised, which prop or teammate to get close to.
    const int DisguisedBuff = 881900, ScatteredBuff = 881940;
    Prop disguiseTarget; bool arrivedDisguise;
    static Shape? ShapeOf(Entity e, int since) { foreach (var b in e.Buffs.Values) if (b >= since && b < since + 6) return (Shape)(b - since); return null; }
    /// <summary>Only for testing with recordings: watches the fight from a disguised teammate.</summary>
    public static bool WatchTeammate;
    View LookDisguise(Entity p, bool hasMe)
    {
        if (WatchTeammate && entities.Values.FirstOrDefault(e => e.HasPosition && ShapeOf(e, ScatteredBuff) == null && ShapeOf(e, DisguisedBuff) != null) is { } mate) { p = mate; hasMe = true; }
        if (!hasMe || ShapeOf(p, DisguisedBuff) is not { } myShape) { disguiseTarget = null; return null; }
        var others = new List<Prop>();
        foreach (var e in entities.Values)
        {
            if (e == p || !e.HasPosition || e.State == Dead || Math.Abs(e.X - p.X) > 90 || Math.Abs(e.Z - p.Z) > 90) continue;
            if (ShapeOf(e, ScatteredBuff) is { } o) others.Add(new(o, e.X, e.Z)); // props carry both effects
            else if (ShapeOf(e, DisguisedBuff) is { } j) others.Add(new(j, e.X, e.Z, true));
        }
        var (goTo, target, says) = Disguise.Decide(myShape, p.X, p.Z, others, disguiseTarget, arrivedDisguise);
        disguiseTarget = target; arrivedDisguise = target != null && goTo == null;
        double left = p.ChangedAt + Disguise.Lasts - Clock();
        var bars = new List<TimerBar>();
        if (left is > 0 and <= Disguise.Lasts) { bars.Add(new(T("Escondite", "Hide"), left, Disguise.Lasts, goTo == null ? Tone.Good : Tone.Own, says, true, IconKind.Hiding)); says += $" · {Math.Ceiling(left):0} s"; }
        // What comes next, without getting in the way.
        if (boss.Started) bars.AddRange(boss.Look(Clock(), 99).Bars.Where(b => !b.Now));
        // The map only keeps where to go and, with Nappo's face, the props one can come out of.
        var everyone = others.Append(new(myShape, p.X, p.Z, true)).ToList();
        var ms = others.Where(o => o != target && o.IsTeammate).Select(o => new Marker(MarkerKind.Neutral, o.X, o.Z, "", false, true)).ToList();
        ms.AddRange(others.Where(o => o != target && Disguise.Decoy(o, everyone)).Select(o => new Marker(MarkerKind.Neutral, o.X, o.Z, "", false, false, true)));
        if (target != null) ms.Add(new(MarkerKind.Good, target.X, target.Z, Disguise.Label(target.Shape), true, target.IsTeammate));
        return FitAll(new("Hide and seek", p.X, p.Z, (p.X, p.Z), ms, goTo, Alert: says, Bars: bars));
    }

    // Torch room: with 3 flowers the player is charged and can hit the crystal; it ends after 3 hits.
    // Getting hit loses the collected flowers.
    const int CrystalId = 5035, Flower = 5036, Seed = 833016, Charged = 833052, CrystalHit = 833053;
    (double X, double Z) markedFlower;
    View LookCrystal(Entity p, bool hasMe)
    {
        if (!hasMe) return null;
        static double D(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        var c = entities.Values.FirstOrDefault(e => e.HasPosition && e.Id == CrystalId && D(e.X, e.Z, p.X, p.Z) < 45);
        if (c == null) return null;
        bool charged = p.Buffs.ContainsValue(Charged);
        int have = p.Buffs.ContainsValue(Seed) ? p.Flowers : 0;
        var flowers = entities.Values.Where(e => e.HasPosition && e.Id == Flower && e.State != Dead && D(e.X, e.Z, c.X, c.Z) < 45).Select(e => (X: e.X, Z: e.Z)).ToList();
        (double X, double Z)? goTo = null;
        if (charged) goTo = (c.X, c.Z);
        else if (flowers.Count > 0)
        {
            var f = flowers.MinBy(q => D(q.X, q.Z, p.X, p.Z));
            if (flowers.Contains(markedFlower) && D(markedFlower.X, markedFlower.Z, p.X, p.Z) < D(f.X, f.Z, p.X, p.Z) + 1.5) f = markedFlower;
            goTo = markedFlower = f;
        }
        var ms = flowers.Select(q => new Marker(MarkerKind.Flower, q.X, q.Z, null, !charged && q == goTo)).ToList();
        ms.Add(new(MarkerKind.Crystal, c.X, c.Z, $"{T("Golpes", "Hits")} {Math.Min(c.Hits, 3)}/3", charged));
        double far = ms.Select(m => Math.Max(Math.Abs(m.X - c.X), Math.Abs(m.Z - c.Z))).Append(Math.Abs(p.X - c.X)).Append(Math.Abs(p.Z - c.Z)).Max();
        return new("Crystal", c.X, c.Z, (p.X, p.Z), ms, goTo, null, Math.Max(12, far + 1), Alert: charged ? T("¡Golpea el cristal!", "Hit the crystal!") : $"{T("Flores", "Flowers")} {have}/3",
            Bars: new() { charged ? new(T("Cristal", "Crystal"), 0, 1, Tone.Good, T("¡Golpea el cristal!", "Hit the crystal!"), true, IconKind.Crystal, 1) : new($"{T("Flores", "Flowers")} {have}/3", 0, 1, Tone.Alert, null, true, IconKind.Crystal, have / 3.0) });
    }

    // The Golden hidden in the clouds: where it is and how far up.
    View LookClouds(Entity p, bool hasMe)
    {
        if (!hasMe || !Near(p.X, p.Z, CloudRoom)) return null;
        Entity Search(int id) => entities.Values.FirstOrDefault(e => e.HasPosition && e.Id == id && Near(e.X, e.Z, CloudRoom));
        var n = Search(Hiding) ?? Search(Found) ?? Search(Cloud);
        if (n == null) return null;
        // The game does not send the jumping clouds: they are fixed, measured where the players bounce.
        static double D(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        var steps = n.Y < 62 ? new[] { LowCloud } : n.Z > -169 ? CloudSteps : CloudSteps[..2];
        var finish = steps[^1];
        double target = D(p.X, p.Z, n.X, n.Z);
        bool Passed((double x, double y, double z, double height) q) => n.Y < 62 ? target < D(q.x, q.z, n.X, n.Z) : p.Y > q.height || p.Y > n.Y - 1 && target < D(p.X, p.Z, finish.x, finish.z);
        int i = n.Id == Found ? steps.Length : 0; while (i < steps.Length && Passed(steps[i])) i++;
        var ms = steps.Select((q, j) => new Marker(MarkerKind.Cloud, q.x, q.z, $"{j + 1}", j == i)).ToList();
        ms.AddRange(HidingSpots.Where(q => D(q.x, q.z, n.X, n.Z) > 6).Select(q => new Marker(MarkerKind.EmptySpot, q.x, q.z, null, false)));
        ms.Add(new(MarkerKind.Nappo, n.X, n.Z, Golden, true));
        var jumps = steps.Skip(i).Select(q => (q.x, q.z)).Append((n.X, n.Z)).ToList();
        double height = (i < steps.Length ? steps[i].y : n.Y) - p.Y;
        return FitAll(new(Golden, p.X, p.Z, (p.X, p.Z), ms, jumps[0], null, 22, null, height, Jumps: jumps, Step: i < steps.Length ? $"{T("Nube", "Cloud")} {i + 1}" : null), CloudRoom.x, CloudRoom.z);
    }
    // The three clouds it can hide in.
    static readonly (double x, double z)[] HidingSpots = { (-186.6, -164.5), (-200.1, -191.3), (-203, -172.6) };
    // The third one is only needed for the north spot; the west ones are reached from the second.
    // x, height, z, and the height above which it has already been used.
    static readonly (double x, double y, double z, double height)[] CloudSteps = { (-185.9, 56.3, -186, 62), (-189.9, 63, -181.5, 66), (-193, 68, -176.3, 71.2) };
    static readonly (double x, double y, double z, double height) LowCloud = (-189, 56.5, -182, 0);

    // Room with a single Nappo: the map stays fixed where it appeared and follows it; whatever leaves goes to the edge.
    View LookNappo(Entity p, bool hasMe)
    {
        bool InMyRoom(Entity e) => !hasMe || Math.Abs(e.Nx - p.X) <= 60 && Math.Abs(e.Nz - p.Z) <= 60;
        var living = entities.Values.Where(e => e.HasPosition && IsNappo(e.Id) && e.State != Dead && InMyRoom(e)).OrderByDescending(e => IsGolden(e.Id)).ToList();
        if (lost != null && (Clock() - lostAt > 30 || !InMyRoom(lost))) lost = null;
        // Before attacking, the shielded one waits a few seconds as a character: a good time to warn.
        living.AddRange(entities.Values.Where(e => e.HasPosition && e.Id == ShieldRoom && InMyRoom(e)));
        var n = living.FirstOrDefault() ?? lost;
        if (n == null) return null;
        (double, double) Edge(double x, double z) => (Math.Clamp(x, n.Nx - HalfSize, n.Nx + HalfSize), Math.Clamp(z, n.Nz - HalfSize, n.Nz + HalfSize));
        var ms = new List<Marker>();
        foreach (var e in living.Count > 0 ? living : new() { lost })
        {
            var (x, z) = Edge(e.X, e.Z);
            ms.Add(new(MarkerKind.Nappo, x, z, e == lost ? "Last seen" : IsGolden(e.Id) ? "Golden Nappo" : Silver, true));
        }
        var shield = ShieldAlert(living, p, hasMe);
        return new(IsGolden(n.Id) ? "Golden Nappo" : Silver, n.Nx, n.Nz, hasMe ? Edge(p.X, p.Z) : null, ms, (ms[0].X, ms[0].Z),
            Alert: shield?.Advice, Bars: shield == null ? null : new() { shield }, BlockCue: blockCue);
    }

    static bool IsUseful(Entity e) => Doors.ContainsKey(e.Id) || e.Id is Shiny or FootprintId or Explosive || IsHint(e.Id);
}
