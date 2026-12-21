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
    public static string Localize(string s) => s != null && !English && spanish.TryGetValue(s, out var n) ? n : s;
}
