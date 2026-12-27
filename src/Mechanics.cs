using System.Globalization;
using System.IO;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Every boss with alerts, grouped by raid or dungeon, and each of its mechanics. Each mechanic can be turned off in the window:
/// its alerts and its rows in the party list are then left out. A mechanic is recognized by the start of its alert text,
/// in both languages, and by the icon of its party rows.
/// </summary>
public static class Mechanics
{
    public record Mech(string Key, string Es, string En, string WhatEs, string WhatEn, string[] Starts, IconKind[] Rows = null, bool TankRows = false, bool WheelRows = false)
    {
        public string Name => T(Es, En);
        public string What => T(WhatEs, WhatEn);
    }

    public record Boss(string Key, string Es, string En, Func<string, bool> Room, Mech[] Mechs) { public string Name => T(Es, En); }
    public record Place(string Es, string En, Boss[] Bosses) { public string Name => T(Es, En); }

    static readonly string[] Everyone = { "Daño a todos", "Hits everyone" };

    public static readonly Place[] All =
    {
        new("Raid · Twilight's Edge", "Raid · Twilight's Edge", new Boss[]
        {
            new("polar", "Lampsis: Polar Night", "Lampsis: Polar Night", r => r == "Lampsis: Polar Night", new Mech[]
            {
                new("polar.half", "Golpe a media arena", "Half-arena hit", "Avisa qué mitad golpea y hacia dónde ir.", "Tells which half is hit and where to go.", new[] { "Golpea el", "North side hit", "South side hit" }),
                new("polar.holes", "Agujeros negros", "Black holes", "Los círculos que explotan si alguien entra; los tanks los absorben.", "The circles that blow up when someone walks in; tanks soak them.", new[] { "Agujeros negros", "Black holes" }),
                new("polar.cones", "Conos", "Cones", "Cuándo explotan los conos y dónde pararse.", "When the cones explode and where to stand.", new[] { "Explotan los conos", "Cones explode" }),
                new("polar.orbs", "Esferas y choque", "Orbs and crash", "Esferas de luz y oscuridad, y el choque: salta o esquiva justo al chocar.", "Light and dark orbs, and the crash: jump or dodge right when they collide.", new[] { "Esferas de luz", "Light and dark orbs", "Chocan las esferas", "Orbs collide", "Lejos de la esfera oscura", "Too far from the dark orb" }),
                new("polar.dark", "Oscuridad y esferas de luz", "Darkness and light spheres", "La oscuridad que sube cada segundo fuera de las esferas de luz, y tus cargas.", "The darkness that grows every second outside the light spheres, and your stacks.", new[] { "Empieza la oscuridad", "Darkness starts", "Busca una esfera de luz", "Find a light sphere", "Esferas en el centro", "Spheres at the center", "Dark Corrosion" }),
                new("polar.all", "Daño a todos", "Hits everyone", "El golpe que llega a toda la raid.", "The hit on the whole raid.", Everyone),
            }),
            new("lampsis", "Lampsis: Nightmare", "Lampsis: Nightmare", r => r == "Lampsis", LampsisMechs("lampsis")),
            new("lampsishard", "Lampsis: Hard", "Lampsis: Hard", r => r == "Lampsis (Hard)", LampsisMechs("lampsishard")),
            new("midnight", "Lampsis: Midnight Sun", "Lampsis: Midnight Sun", r => r == "Lampsis: Midnight Sun", new Mech[]
            {
                new("midnight.pulse", "Adds y pulso", "Adds and pulse", "Los 3 adds: mientras vivan, un pulso golpea a toda la raid cada segundo.", "The 3 adds: while they live, a pulse hits the whole raid every second.", new[] { "Adds:", "¡PULSO", "PULSE" }),
                new("midnight.ground", "Charcos", "Puddles", "Avisa si estás dentro de un charco o zona del suelo.", "Tells you when you stand in a puddle or ground area.", new[] { "¡Estás en un charco", "You are in a puddle" }),
                new("midnight.marks", "Marcas del jefe", "Boss marks", "Cuando el jefe te marca: zonas que caen cerca de ti o a tus pies.", "When the boss marks you: areas that fall around you or at your feet.", new[] { "¡Te marcó", "Marked!", "Marca: deja", "Mark: leaves", "Te marcó el jefe", "Marked by the boss" }),
                new("midnight.sin", "Sin y castigo", "Sin and punishment", "Las cargas de Sin de cada uno y cuánto le queda al castigo.", "Everyone's Sin stacks and how long the punishment lasts.", Array.Empty<string>(), new[] { IconKind.Dark }),
            }),
        }),
        new("Jefe · Boyce", "Boss · Boyce", new Boss[]
        {
            new("boycetrash", "Antes del jefe", "Before the boss", r => r == "Boyce · Trash", new Mech[]
            {
                new("boycetrash.guilt", "Guilt: golpe al tank", "Guilt: tank hit", "El golpe de la primera sala que mata a quien está en la línea del tank.", "The hit of the first room that kills whoever is in line with the tank.", new[] { "Guilt" }),
                new("boycetrash.bow", "Arquero (Marksman)", "Marksman", "Cuándo te apunta y su lluvia de flechas.", "When it aims at you, and its arrow rain.", new[] { "El arquero", "The Marksman", "Lluvia de flechas", "Arrow rain" }),
                new("boycetrash.spear", "Lancero (Wind Knight)", "Wind Knight", "Su combo de frente, avisado antes de que salga.", "Its frontal combo, told before it starts.", new[] { "Combo del lancero", "Wind Knight combo" }),
                new("boycetrash.sword", "Mandoble (Mercenary)", "Mercenary", "Sus tres golpes seguidos y el golpe de frente.", "Its three hits in a row and the frontal hit.", new[] { "Mandoble", "Mercenary" }),
                new("boycetrash.mage", "Mago (Frost Mage)", "Frost Mage", "Su explosión de hielo.", "Its ice burst.", new[] { "Mago", "Frost Mage" }),
            }),
            new("boyce", "Anti-Imagine Boyce", "Anti-Imagine Boyce", r => r == "Boyce", new Mech[]
            {
                new("boyce.echo", "Ice Echo", "Ice Echo", "Tus cargas y las del grupo: con ellas algunos golpes matan.", "Your stacks and the group's: with them some hits kill.", new[] { "Ice Echo" }, new[] { IconKind.Crystal }),
                new("boyce.cross", "Rayos en cruz", "Beam grid", "Tres tandas de rayos de lado a lado y dónde pararse.", "Three waves of beams across the arena and where to stand.", new[] { "Rayos en cruz", "Beam grid" }),
                new("boyce.burst", "Explosiones", "Bursts", "Las explosiones en las que hay que pegarse al jefe o a un clon.", "The bursts where you have to be next to the boss or a clone.", new[] { "Zero-Degree Burst", "Explosión grande", "Big burst", "Meteoros y explosión", "Meteors and big burst" }),
                new("boyce.beams", "Rayos de los clones", "Clone beams", "Los rayos que siguen a cada uno y los del centro.", "The beams that follow each player and the ones on the center.", new[] { "Rayos que te siguen", "Beams that follow", "Rayos al centro", "Beams on the center", "Un clon sale", "A clone comes" }),
                new("boyce.thrust", "Golpe al marcado (Frost Thrust)", "Hit on the marked player (Frost Thrust)", "A quién apunta y si estás muy cerca de él.", "Who it is aimed at and whether you are too close.", new[] { "Frost Thrust" }),
                new("boyce.ground", "Hielo y meteoros", "Ice and meteors", "Las marcas de Ice Spike, los meteoros y el hielo del suelo.", "The Ice Spike marks, the meteors and the ice on the ground.", new[] { "Ice Spike", "Meteor Storm", "¡Estás en el hielo", "You are in the ice" }),
                new("boyce.all", "Daño a todos y medio mapa", "Hits everyone and half the map", "El golpe a todo el grupo y Frost Assault.", "The hit on the whole group and Frost Assault.", new[] { "Daño a todos", "Hits everyone", "Frost Assault" }),
            }),
        }),
        new("Mazmorra · Illusory Moonveil Wilds", "Dungeon · Illusory Moonveil Wilds", new Boss[]
        {
            new("nappo", "Nappo y su mazmorra", "Nappo and its dungeon", r => !r.StartsWith("Lampsis") && !r.StartsWith("Boyce"), new Mech[]
            {
                new("nappo.guitar", "Guitarra", "Guitar", "Cuándo sale la guitarra y a quién apunta.", "When the guitar comes and who it targets.", new[] { "Guitarra", "Guitar", "Posible guitarra", "Possible guitar" }),
                new("nappo.katana", "Katana", "Katana", "El golpe de katana.", "The katana hit.", new[] { "Golpe de katana", "Katana hit" }),
                new("nappo.arrows", "Flechas", "Arrows", "Flechas hacia ti, a todos, rebotando y clones con flechas.", "Arrows at you, at everyone, bouncing, and clones with arrows.", new[] { "Flecha", "Arrow", "Flechas rebotando", "Bouncing arrows", "Clones con flechas", "Clones with arrows", "Sin flechas", "No arrows" }),
                new("nappo.bombs", "Bombas", "Bombs", "Tu bomba, su debuff y cuándo otra explosión te mata.", "Your bomb, its debuff and when another blast kills you.", new[] { "Tu bomba", "Your bomb", "Debuff de bomba", "Bomb debuff", "Otra explosión", "Another blast" }),
                new("nappo.wind", "Viento", "Wind", "El viento y cuándo explota.", "The wind and when it explodes.", new[] { "Viento", "Wind", "Explota el viento", "Wind explodes" }),
                new("nappo.hide", "Cortes y escondite", "Slashes and hiding", "Los cortes y dónde esconderse.", "The slashes and where to hide.", new[] { "Escondite", "Hide", "Cortes o escondite", "Slashes or hiding", "Corte", "Slash" }),
                new("nappo.all", "Daño a todos", "Hits everyone", "Daño constante a todos y golpes a toda la party.", "Constant damage and hits on the whole party.", new[] { "Daño constante", "Constant damage", "Daño a todos", "Hits everyone" }),
            }),
        }),
        new("Mazmorra · Dark Mist Fortress", "Dungeon · Dark Mist Fortress", new Boss[]
        {
            new("denvel", "Denvel", "Denvel", _ => false, new Mech[]
            {
                new("denvel.void", "Void Corruption", "Void Corruption", "Las cargas que dejan las bolas negras: cada una hace que recibas 1% más de daño.", "The stacks the black orbs leave: each one makes you take 1% more damage.", Array.Empty<string>()),
            }),
        }),
    };


    /// <summary>The same mechanics in Hard and in Nightmare, each with its own switches.</summary>
    static Mech[] LampsisMechs(string k) => new Mech[]
        {
            new(k + ".pizza", "Pizzas", "Pizzas", "Quién lleva pizza, si está cerca del grupo y dónde estás a salvo.", "Who carries a pizza, whether it is too close to the group and where you are safe.", new[] { "Pizza en ti", "Pizza on you", "Giant Light Scissors", "Muy cerca del grupo", "Too close to the group" }, new[] { IconKind.Cone }),
            new(k + ".spear", "Lanza", "Spear", "A quién apunta la lanza gigante.", "Who the giant spear is aimed at.", new[] { "Giant Light Spear" }, new[] { IconKind.Spear }),
            new(k + ".swords", "Espadas (cargas de luz)", "Swords (light stacks)", "Cargas de Light Accumulation: explotan a 15, al acabarse o al saltar.", "Light Accumulation stacks: they blow at 15, when they run out or on a jump.", new[] { "Light Accumulation", "¡VAS A EXPLOTAR", "YOU ARE ABOUT TO BLOW", "¡EXPLOTAN", "BLOW UP", "Explotan espadas", "Swords about to blow" }, new[] { IconKind.Slashes }),
            new(k + ".strike", "Golpe al tank", "Tank strike", "El golpe al frente del jefe: quién lo recibe y si nadie está al frente.", "The hit in front of the boss: who takes it and whether nobody is there.", new[] { "Golpe al tank", "Tank strike", "¡NADIE AL FRENTE", "NOBODY IN FRONT", "¡ESPADAS EN LA RAID", "SWORDS ON THE RAID", "Ráfaga del tank", "Tank follow-up", "Cleave", "Vulnerable: cambien", "Vulnerable: swap" }, TankRows: true),
            new(k + ".orbs", "Orbes (Consecutive Explosion)", "Orbs (Consecutive Explosion)", "Qué orbe explota, quién lo come y quién no debe repetir.", "Which orb goes off, who soaks it and who must not soak again.", new[] { "Orbe ", "Orb ", "Consecutive Explosion" }, new[] { IconKind.Bomb }),
            new(k + ".clone", "Clones que persiguen", "Chasing clones", "A quién sigue un clon.", "Who a clone is chasing.", new[] { "Te persigue una figura", "A light figure is chasing" }, new[] { IconKind.Figure }),
            new(k + ".lightbound", "Figuras de luz (Lightbound)", "Light figures (Lightbound)", "Las figuras que cierran el círculo; en Hard solo matan a los marcados.", "The figures closing in; in Hard they only kill marked players.", new[] { "Lightbound", "¡Todos juntos", "Everyone stack" }),
            new(k + ".wheel", "Rueda de runas", "Rune wheel", "En qué anillo debe estar cada uno cuando el jefe se pone escudo.", "Which ring each player must stand on when the boss shields.", new[] { "Anillo ", "Ring: " }, WheelRows: true),
            new(k + ".all", "Daño a todos", "Hits everyone", "El golpe que llega a toda la raid.", "The hit on the whole raid.", Everyone),
        };

    static readonly HashSet<string> off = new();
    static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MapaNappo", "mecanicas.txt");

    public static bool IsOn(string key) => !off.Contains(key);
    public static void Set(string key, bool on) { if (on) off.Remove(key); else off.Add(key); Save(); }

    public static void TurnOff(IEnumerable<string> keys) { foreach (var k in keys) off.Add(k); } // replays only, not saved
    public static void Load() { try { foreach (var l in File.ReadAllLines(File_)) if (l.Trim() != "") off.Add(l.Trim()); } catch { } }
    static void Save() { try { Directory.CreateDirectory(Path.GetDirectoryName(File_)); File.WriteAllLines(File_, off.OrderBy(x => x, StringComparer.Ordinal)); } catch { } }

    static Boss BossOf(string room) => room == null ? null : All.SelectMany(p => p.Bosses).FirstOrDefault(b => b.Room(room));

    static Mech MechOf(Boss b, TimerBar bar) => b.Mechs.Where(m => m.Starts.Any(s => bar.Label.StartsWith(s, false, CultureInfo.InvariantCulture))).OrderByDescending(m => m.Starts.Max(s => bar.Label.StartsWith(s, false, CultureInfo.InvariantCulture) ? s.Length : 0)).FirstOrDefault();

    /// <summary>Leaves out what belongs to a turned-off boss or mechanic. The death recap is always kept.</summary>
    public static List<TimerBar> Filter(string room, List<TimerBar> bars)
    {
        var b = BossOf(room);
        if (bars == null || b == null) return bars;
        if (!IsOn(b.Key)) return new();
        return bars.Where(x => MechOf(b, x) is not { } m || IsOn(m.Key)).ToList();
    }

    public static List<PartyRow> Filter(string room, List<PartyRow> rows)
    {
        var b = BossOf(room);
        if (rows == null || b == null) return rows;
        bool On(PartyRow r)
        {
            if (r.Fallen > 0) return true;
            if (!IsOn(b.Key)) return false;
            var m = b.Mechs.FirstOrDefault(m => r.Tank ? m.TankRows : r.Wheel ? m.WheelRows : m.Rows?.Contains(r.IconKind) == true);
            return m == null || IsOn(m.Key);
        }
        return rows.Where(On).ToList();
    }
}
