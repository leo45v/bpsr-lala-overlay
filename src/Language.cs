namespace LalaOverlay;

/// <summary>Texts are shown in neutral Spanish or in English, depending on what is picked in the window.</summary>
public static class Language
{
    public static bool English = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";
    public static string T(string es, string en) => English ? en : es;

    // Fixed names of rooms, doors and map spots: internally they are always in English.
    static readonly Dictionary<string, string> spanish = new()
    {
        ["Door room"] = "Sala de puertas", ["Bomb room"] = "Cuarto de la bomba", ["Final fight"] = "Pelea final", ["Hide and seek"] = "Escondite", ["Crystal"] = "Cristal", ["Guitar"] = "Guitarra",
        ["Empty"] = "Vacía", ["Campfire"] = "Fogata", ["Bow"] = "Arco", ["Go back"] = "Volver", ["Monsters"] = "Monstruos", ["Bomb"] = "Bomba", ["Silver (shield)"] = "Silver (escudo)",
        ["Gift"] = "Regalo", ["Last seen"] = "Última posición", ["This way"] = "Por aquí", ["Here"] = "Aquí está", ["Maybe"] = "Posible"
    };
    // Names that came inside shared codes, or that this program put on a bar: what may be written in a saved file, in Spanish and in English. What a person wrote is not here, and stays.
    static readonly (string Spanish, string English, string Before)[] saved =
    {
        ("Ondas (máx. 50)", "Waves (max 50)", "Ondas (gastar a 50)"), ("Ondas rápidas 10 s", "Faster waves 10 s", null), ("Center Stage", "Center Stage", "Center Stage 15 s"),
        ("Recargas", "Cooldowns", null), ("Rotación", "Rotation", null), ("Moonstrike rotación", "Moonstrike rotation", null),
        ("Divine doble", "Double Divine", null), ("Cargas del Divine", "Divine charges", null), ("Divine listo", "Divine ready", null), ("Tonatiuh activo", "Tonatiuh active", null),
        ("Muku activo", "Muku active", null), ("Stormflash activo", "Stormflash active", null), ("Stacks de Tonatiuh", "Tonatiuh stacks", null),
    };
    /// <summary>One of those names in the language of now; any other text comes back as it is. "Barra 2" and "Preajuste 2" are "Bar 2" and "Preset 2".</summary>
    public static string Saved(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        foreach (var (es, en, before) in saved) if (s == es || s == en || s == before) return T(es, en);
        int cut = s.LastIndexOf(' '); if (cut < 1 || cut == s.Length - 1 || s.AsSpan(cut + 1).ContainsAnyExceptInRange('0', '9')) return s;
        string first = s[..cut], number = s[cut..];
        return first is "Barra" or "Bar" ? T("Barra", "Bar") + number : first is "Preajuste" or "Preset" ? T("Preajuste", "Preset") + number : first is "Moonstrike rotación" or "Moonstrike rotation" ? Saved(first) + number : s;
    }
    public static string Localize(string s) => s != null && !English && spanish.TryGetValue(s, out var n) ? n : s;
}
