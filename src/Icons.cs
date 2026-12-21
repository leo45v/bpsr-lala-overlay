using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LalaOverlay;

public enum IconKind { Clock, Wind, Katana, Spear, Guitar, Bomb, Arrow, Slashes, Shield, Hit, Gift, Crystal, Hiding, Decoy }

/// <summary>Game icons (icons/, taken from Resonance Logs), or drawn here when those are hard to read, on a colored tile with a gold frame.</summary>
public static class Icons
{
    static Color C(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    static Pen P(Color c, double g) { var p = new Pen(new SolidColorBrush(c), g) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }

    static readonly Dictionary<IconKind, Geometry> drawn = new()
    {
        [IconKind.Spear] = G("M22.5,1.5 L21,10 L17.9,8.1 L4.2,21.8 L2.2,19.8 L15.9,6.1 L14,3 Z"),
        [IconKind.Guitar] = G("F0 M20,1.2 L22.8,4 L20.6,6.2 L19.6,5.2 L14.9,9.9 C16.4,12.2 15.4,14.6 13.2,15.2 C12.8,19.4 9.4,22.8 5.8,22.2 C2.8,21.7 1.3,19.2 1.8,16.8 C2.3,13.8 5.4,11.8 8.8,11 C9.4,8.6 11.8,7.6 14.1,9.1 L18.8,4.4 L17.8,3.4 Z M6.1,15.6 A2.3,2.3 0 1 0 10.7,15.6 A2.3,2.3 0 1 0 6.1,15.6 Z"),
        [IconKind.Bomb] = G("M2,14.5 A7.7,7.7 0 1 0 17.4,14.5 A7.7,7.7 0 1 0 2,14.5 Z M13.6,5.6 L17.6,9.6 L19.2,8 L15.2,4 Z M20.5,0.5 L21.3,2.9 L23.8,3.5 L21.4,4.6 L20.9,7 L19.7,4.8 L17.4,4 L19.7,2.9 Z"),
        [IconKind.Slashes] = G("M1.5,12 C7,9.5 11,6 13.5,1 C13,8 8,12.8 1.5,12 Z M5,17.5 C11.5,14.5 16,10 18.5,4 C18.5,12 13,18.3 5,17.5 Z M10.5,22.5 C16,20 20,16 22.5,10.5 C22.5,18 17.5,23.2 10.5,22.5 Z"),
        [IconKind.Gift] = G("M2.5,8 H21.5 V12 H2.5 Z M4,13.4 H11 V22.5 H4 Z M13,13.4 H20 V22.5 H13 Z M12,7.2 C6.8,7.4 4.6,5.4 6.2,3 C8.4,0.8 11.4,3.4 12,7.2 C12.6,3.4 15.6,0.8 17.8,3 C19.4,5.4 17.2,7.4 12,7.2 Z"),
    };
    static Geometry G(string t) { var g = Geometry.Parse(t); g.Freeze(); return g; }
    static readonly Pen Shadow = P(Color.FromArgb(190, 8, 10, 16), 2.4);

    static (Color light, Color dark) Tint(IconKind i) => i switch
    {
        IconKind.Wind => (C(0x3CC4AE), C(0x0B4A52)),
        IconKind.Katana => (C(0xF27A4B), C(0x6B1D14)),
        IconKind.Spear => (C(0xE8A238), C(0x6A3A0C)),
        IconKind.Guitar => (C(0xE8415F), C(0x4A0A20)),
        IconKind.Bomb or IconKind.Arrow => (C(0xB061F0), C(0x3E1466)),
        IconKind.Slashes => (C(0x5AA2F0), C(0x123A73)),
        IconKind.Shield => (C(0x45B2EE), C(0x0E4270)),
        IconKind.Hit => (C(0x5BD07E), C(0x115A34)),
        IconKind.Gift => (C(0xF2BE3E), C(0x7A4A06)),
        IconKind.Crystal => (C(0x55CDE0), C(0x0E4C63)),
        IconKind.Hiding => (C(0x78C654), C(0x23521B)),
        IconKind.Decoy => (C(0xF556C6), C(0x6B0F55)),
        _ => (C(0x7F9BC4), C(0x24344F)),
    };
    static readonly Pen Frame = P(Color.FromRgb(10, 12, 18), 2.2), InnerRim = P(Color.FromArgb(230, 255, 226, 150), 1.1);
    static readonly Brush Gloss = MakeGloss();
    static Brush MakeGloss() { var b = new LinearGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90); b.Freeze(); return b; }
    static readonly Dictionary<IconKind, (ImageSource figure, Brush backdrop)> ready = Enum.GetValues<IconKind>().ToDictionary(i => i, i =>
    {
        ImageSource f = null;
        if (!drawn.ContainsKey(i))
        {
            using var s = typeof(Icons).Assembly.GetManifestResourceStream($"icons.{i}.png");
            f = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); f.Freeze();
        }
        var (light, dark) = Tint(i);
        var b = new RadialGradientBrush(light, dark) { GradientOrigin = new Point(.35, .25), Center = new Point(.45, .4), RadiusX = .8, RadiusY = .8 }; b.Freeze();
        return (f, (Brush)b);
    });

    public static void Draw(DrawingContext d, IconKind i, double x, double y, double side)
    {
        var (figure, backdrop) = ready[i];
        d.PushTransform(new MatrixTransform(side / 32, 0, 0, side / 32, x, y));
        d.DrawRoundedRectangle(backdrop, Frame, new Rect(1.2, 1.2, 29.6, 29.6), 5, 5);
        d.DrawRoundedRectangle(Gloss, null, new Rect(2.5, 2.5, 27, 13), 4, 4);
        if (figure != null) d.DrawImage(figure, new Rect(3.4, 3.4, 25.2, 25.2));
        else
        {
            d.PushTransform(new MatrixTransform(.9, 0, 0, .9, 5.2, 5.2));
            d.DrawGeometry(null, Shadow, drawn[i]); d.DrawGeometry(Brushes.White, null, drawn[i]);
            d.Pop();
        }
        d.DrawRoundedRectangle(null, InnerRim, new Rect(2.4, 2.4, 27.2, 27.2), 4, 4);
        d.Pop();
    }
}
