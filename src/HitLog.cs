using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static LalaOverlay.Language;

namespace LalaOverlay;

/// <summary>
/// Every hit of your character, one by one: when, with what, how much, and whether it was critical or lucky. It can be narrowed to one kind or one skill,
/// ordered by time or by strength, and copied to a spreadsheet. Only the rows in sight are drawn, so thousands of hits cost the same as twenty.
/// </summary>
public sealed class HitLog : StackPanel
{
    const double RowHeight = 25; const int InSight = 16;
    enum Kind { All, Crit, Lucky, Both, Extra, Normal }
    Meter.HitMark[] log = Array.Empty<Meter.HitMark>(); Meter names; int[] rows = Array.Empty<int>();
    enum Order { Latest, Oldest, Strongest }
    Kind kind; Order order; int first; bool filling, onlyExtra;
    /// <summary>The skill it is narrowed to (0: all).</summary>
    public int Skill { get; private set; }
    readonly WrapPanel chips = new(), orders = new(); readonly TextBlock sum = new() { FontSize = 12, Margin = new Thickness(1, 3, 0, 7), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Rows view; readonly ScrollBar bar;

    public HitLog()
    {
        view = new Rows(this) { Height = RowHeight * InSight, ClipToBounds = true, Cursor = Cursors.Hand };
        bar = new ScrollBar { Orientation = Orientation.Vertical, SmallChange = 1, LargeChange = InSight, ViewportSize = InSight };
        bar.ValueChanged += (_, e) => { if (filling) return; Go((int)Math.Round(e.NewValue)); };
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(view); Grid.SetColumn(bar, 1); g.Children.Add(bar);
        Children.Add(chips); Children.Add(orders); Children.Add(sum); Children.Add(g);
        view.MouseWheel += (_, e) => { if (rows.Length <= InSight) return; e.Handled = true; Go(first - Math.Sign(e.Delta) * 3); };
        view.MouseLeftButtonUp += (_, e) => { int i = first + (int)(e.GetPosition(view).Y / RowHeight); if (i < rows.Length) { e.Handled = true; Only(Skill == 0 ? log[rows[i]].Skill : 0); } };
        view.ToolTip = T("Clic en un golpe: ver solo los de esa habilidad", "Click a hit: only that skill's");
    }

    // Each hit is of one kind only, so they add up to all of them. Looking at the Lucky Strikes alone, the critical ones among them can be picked.
    bool Is(in Meter.HitMark h, Kind k) => k switch { Kind.Crit => h.Crit && (onlyExtra || !h.Extra && !h.Lucky), Kind.Lucky => h.Lucky && !h.Crit, Kind.Both => h.Crit && h.Lucky, Kind.Extra => h.Extra && !onlyExtra, Kind.Normal => !h.Crit && !h.Lucky && !h.Extra, _ => true };
    /// <summary>The ultimates of an Iaido with their charges, to say them beside their hit.</summary>
    public Sigils.Cast[] Ults;
    public void Only(int skill) { Skill = skill; kind = Kind.All; first = 0; Fill(); }
    void Go(int to) { first = Math.Clamp(to, 0, Math.Max(0, rows.Length - InSight)); Paint(); }

    /// <summary>New hits come on top. If the list was moved down, it stays on the hits being looked at.</summary>
    public void Show(Meter.HitMark[] hits, Meter from)
    {
        bool same = hits.Length >= log.Length && (log.Length == 0 || hits[0] == log[0]); if (same && hits.Length == log.Length && log.Length > 0) return;
        int had = rows.Length; log = hits; names = from; if (!same) first = 0;
        Fill(); if (same && first > 0 && order == Order.Latest) Go(first + rows.Length - had);
    }

    void Fill()
    {
        var of = new List<int>(); for (int i = log.Length - 1; i >= 0; i--) if (Skill == 0 || log[i].Skill == Skill) of.Add(i);
        onlyExtra = of.Count > 0 && of.All(i => log[i].Extra);
        if (kind != Kind.All && !of.Any(i => Is(log[i], kind))) kind = Kind.All;
        var picked = of.Where(i => Is(log[i], kind)); rows = (order == Order.Strongest ? picked.OrderByDescending(i => log[i].Value) : order == Order.Oldest ? picked.Reverse() : picked).ToArray();
        chips.Children.Clear(); orders.Children.Clear();
        foreach (var (k, name) in new[] { (Kind.All, T("Todos", "All")), (Kind.Normal, T("Normales", "Normal")), (Kind.Crit, onlyExtra ? T("Críticos", "Crits") : T("Solo crítico", "Only crit")), (Kind.Lucky, T("Solo suerte", "Only lucky")), (Kind.Both, T("Crítico y suerte", "Crit and lucky")), (Kind.Extra, "Lucky Strike") })
        {
            int n = of.Count(i => Is(log[i], k)); if (n == 0 && k is not Kind.All) continue;
            Chip($"{name}  {n:N0}", kind == k, () => { kind = k; first = 0; Fill(); });
        }
        if (Skill != 0) Chip(NameOf(log.FirstOrDefault(h => h.Skill == Skill)) + "  ✕", true, () => Only(0), T("Ver todas las habilidades", "See every skill"));
        // The order is not a filter: there is always one, so its choices are apart and all in sight.
        orders.Children.Add(new TextBlock { Text = T("Orden", "Order"), FontSize = 11.5, Foreground = Brush(Styles.Soft), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 8, 5) });
        foreach (var (o, name) in new[] { (Order.Latest, T("Más recientes", "Latest")), (Order.Oldest, T("Más antiguos", "Oldest")), (Order.Strongest, T("Más fuertes", "Strongest")) })
            Chip(name, order == o, () => { order = o; first = 0; Fill(); }, null, orders);
        Chip(T("Copiar", "Copy"), false, Copy, T("Para pegarlo en Excel u hojas de cálculo", "To paste it in a spreadsheet"));
        long total = rows.Sum(i => (long)log[i].Value); int counted = Math.Max(1, rows.Length);
        sum.Foreground = Brush(Styles.Soft); sum.Text = rows.Length == 0 ? T("Todavía no hay golpes.", "No hits yet.") : T($"{rows.Length:N0} golpes  ·  {MeterLook.Short(total)} de daño  ·  promedio {MeterLook.Short((double)total / counted)}", $"{rows.Length:N0} hits  ·  {MeterLook.Short(total)} damage  ·  average {MeterLook.Short((double)total / counted)}");
        int extra = kind == Kind.Extra ? 0 : rows.Count(i => log[i].Extra); if (extra > 0) sum.Text += T($"  ·  {extra:N0} son Lucky Strike", $"  ·  {extra:N0} are Lucky Strikes");
        Go(first);
    }

    void Paint()
    {
        filling = true; bar.Maximum = Math.Max(0, rows.Length - InSight); bar.Value = first; bar.Visibility = rows.Length > InSight ? Visibility.Visible : Visibility.Collapsed; filling = false;
        view.Height = RowHeight * Math.Clamp(rows.Length, 1, InSight); view.InvalidateVisual();
    }

    string NameOf(in Meter.HitMark h) => names?.SkillName(h.Skill, h.Buff) ?? "#" + h.Skill;
    static string At(float s) => $"{(int)s / 60}:{(int)s % 60:00}.{(int)(s * 10) % 10}";
    void Copy()
    {
        var s = new StringBuilder(); s.AppendLine(string.Join('\t', T("Segundo", "Second"), T("Habilidad", "Skill"), T("Daño", "Damage"), T("Crítico", "Crit"), T("Suerte", "Lucky"), "Lucky Strike") + (Ults == null ? "" : "\t" + T("Cargas", "Charges")));
        foreach (int i in rows) { var h = log[i]; s.Append(h.At.ToString("0.0", CultureInfo.CurrentCulture)).Append('\t').Append(NameOf(h)).Append('\t').Append(h.Value).Append('\t').Append(h.Crit ? 1 : 0).Append('\t').Append(h.Lucky ? 1 : 0).Append('\t').Append(h.Extra ? 1 : 0); if (Ults != null) s.Append('\t').Append(Sigils.Behind(Ults, h.Skill, h.At, h.Value)?.Split(' ')[0] ?? ""); s.AppendLine(); }
        try { Clipboard.SetText(s.ToString()); sum.Text = T($"{rows.Length:N0} golpes copiados.", $"{rows.Length:N0} hits copied."); } catch { sum.Text = T("No se pudo copiar.", "Could not copy."); } // another program may hold the clipboard
    }

    static SolidColorBrush Brush(string c, byte a = 255) { var x = Styles.Parse(c); var b = new SolidColorBrush(Color.FromArgb(a, x.R, x.G, x.B)); b.Freeze(); return b; }
    void Chip(string text, bool on, Action click, string tip = null, Panel where = null)
    {
        var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, ToolTip = tip, Background = on ? Brush(Styles.Accent, 0x38) : Brush("#FFFFFF", 0x0C), BorderThickness = new Thickness(1), BorderBrush = on ? Brush(Styles.Accent) : Brush("#FFFFFF", 0x14),
            Child = new TextBlock { Text = text, FontSize = 11.5, Foreground = Brush(on ? Styles.Ink : Styles.Soft) } };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); }; (where ?? chips).Children.Add(b);
    }

    /// <summary>The rows in sight, drawn directly.</summary>
    sealed class Rows : FrameworkElement
    {
        static readonly Typeface Plain = new("Segoe UI"), Semi = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        readonly HitLog of; public Rows(HitLog h) { of = h; SizeChanged += (_, _) => InvalidateVisual(); }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; if (w < 50) return;
            Brush ink = Brush(Styles.Ink), soft = Brush(Styles.Soft), crit = Brush("#FF7A5C"), luck = Brush("#5BE08A"), extra = Brush("#F2C230"), stripe = Brush("#FFFFFF", 0x09);
            FormattedText Text(string s, double size, Brush c, Typeface f, double room) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, size, c, dpi) { MaxTextWidth = Math.Max(10, room), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            for (int i = 0; i < InSight && of.first + i < of.rows.Length; i++)
            {
                var h = of.log[of.rows[of.first + i]]; double y = i * RowHeight; if ((of.first + i) % 2 == 0) d.DrawRoundedRectangle(stripe, null, new Rect(0, y, w, RowHeight - 1), 4, 4);
                void Put(FormattedText t, double x) => d.DrawText(t, new Point(x, y + (RowHeight - 1 - t.Height) / 2));
                Put(Text(At(h.At), 11.5, soft, Plain, 52), 8);
                if (IconStore.Get(of.names?.SkillIcon(h.Skill) ?? "") is { } pic) d.DrawImage(pic, new Rect(62, y + 3, 18, 18));
                double end = w - 96; void Tag(string s, Brush c) { var t = Text(s, 9.5, c, Semi, 100); end -= t.Width + 14; var back = c.Clone(); back.Opacity = .18; d.DrawRoundedRectangle(back, null, new Rect(end, y + 4, t.Width + 10, 16), 3, 3); Put(t, end + 5); }
                if (h.Extra) Tag("LUCKY STRIKE", extra); if (h.Lucky) Tag(T("SUERTE", "LUCKY"), luck); if (h.Crit) Tag(T("CRÍTICO", "CRIT"), crit); if (Sigils.Behind(of.Ults, h.Skill, h.At, h.Value) is { } charges) Tag(charges, extra);
                Put(Text(of.NameOf(h), 12, ink, Plain, end - 94), 87);
                var v = Text(h.Value.ToString("N0", CultureInfo.InvariantCulture), 12.5, h.Crit ? crit : ink, Semi, 90); Put(v, w - 10 - v.Width);
            }
        }
    }
}
