using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace LalaOverlay;

/// <summary>
/// The fine print of a saved fight, compressed in one line: healing and damage taken over time, uses of each skill, buffs, deaths with their last hits,
/// the boss's life and what it hit with. Fights saved before it simply do not have the line.
/// </summary>
public static partial class MeterHistory
{
    /// <summary>Your own hits are saved always; those of others when they were kept (see <see cref="Charges.Knows"/>), in fights that lasted a little and for the ones who did most, so the files do not grow too much.</summary>
    static bool SaveHits(Meter.Fighter p, int n, double secs) => p.Own || p.Tested || p.Uuid == -1 || secs >= 10 && n < 10;
    static string N(double v, string f = "0.#") => v.ToString(f, Inv);
    static void Series(StringBuilder s, char kind, List<long> v)
    {
        if (v.Count == 0) return;
        s.Append(kind); for (int i = 0; i < v.Count; i += 2) s.Append('|').Append(v[i] + (i + 1 < v.Count ? v[i + 1] : 0)); s.Append('\n');
    }
    static void Detail(StringBuilder s, Meter.Fighter p, int n, bool hits)
    {
        s.Append("@|").Append(n).Append('|').Append(N(p.Watched)).Append('|').Append(N(p.Blind)).Append('\n');
        if (p.Talents != null) s.Append("n|").Append(Talents.Write(p.Talents)).Append('\n');
        if (p.Worn != null || p.Carried != null) s.Append("E|").Append(string.Join(',', (p.Worn ?? Array.Empty<(int, int, int, bool)>()).Select(g => $"{g.Item1}:{g.Item2}:{g.Item3}{(g.Item4 ? ":1" : "")}"))).Append('|').Append(string.Join(',', (p.Carried ?? Array.Empty<(int, int, long)>()).Select(i => $"{i.Item1}:{i.Item2}:{i.Item3}"))).Append('\n');
        Series(s, 'h', p.HealPer); Series(s, 't', p.TakenPer);
        foreach (var k in p.Wounds.Values.Where(k => k.Taken > 0).OrderByDescending(k => k.Taken).Take(20)) s.Append("w|").Append(k.Id).Append('|').Append(k.Buff ? 1 : 0).Append('|').Append(k.Taken).Append('|').Append(k.Hits).Append('|').Append(k.Max).Append('\n');
        foreach (var g in p.Casts.GroupBy(c => c.Skill))
        {
            s.Append("k|").Append(g.Key).Append('|'); int last = 0; bool first = true;
            foreach (var c in g) { int at = (int)(c.T * 10); if (!first) s.Append(','); s.Append(at - last); last = at; first = false; }
            s.Append('\n');
        }
        foreach (var (id, b) in p.Buffs.Where(b => b.Value.Seconds >= .5).OrderByDescending(b => b.Value.Seconds).Take(120)) s.Append("u|").Append(id).Append('|').Append(N(b.Seconds)).Append('|').Append(N(b.Stacks)).Append('|').Append(b.Times).Append('|').Append(b.Most).Append('\n');
        foreach (var f in p.Falls)
        {
            s.Append("d|").Append(N(f.At));
            foreach (var b in f.Blows) s.Append('|').Append(N(b.At, "0.##")).Append(':').Append(b.Skill).Append(':').Append(b.Buff ? 1 : 0).Append(':').Append(b.By).Append(':').Append(b.Amount).Append(':').Append(b.Heal ? 1 : 0).Append(':').Append(N(b.Life, "0.###"));
            s.Append('\n');
            if (!string.IsNullOrEmpty(f.By.Name)) s.Append("D|").Append((int)f.By.How).Append('|').Append(f.By.Name.Replace('|', ' ').Replace('\n', ' ')).Append('\n'); // of the fall just above
        }
        foreach (var g in p.Cycled.GroupBy(c => c.Rule))
        {
            s.Append("i|").Append(Cycles.All[g.Key].Counter).Append('|'); int last = 0; bool first = true;
            foreach (var c in g) { int at = (int)Math.Round(c.At * 10); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(c.Value); last = at; first = false; }
            s.Append('\n');
        }
        foreach (var g in p.Given.GroupBy(c => c.Rule)) // by the skill's id, so the order of the rules can change
            s.Append("G|").Append(Given.All[g.Key].Skill).Append('|').Append(string.Join(',', g.Select(c => (int)Math.Round(c.At * 10) + ":" + (c.Came ? 1 : 0)))).Append('\n');
        if (p.Extras.Count > 0)
        {
            s.Append("e|"); int last = 0; bool first = true;
            foreach (var c in p.Extras) { int at = (int)Math.Round(c.At * 10); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(c.Over); last = at; first = false; }
            s.Append('\n');
        }
        s.Append("x|").Append(p.Both).Append('\n');
        // Your hits one by one, by skill: tenths since the one before, amount and how it was.
        if (hits) foreach (var g in p.Log.GroupBy(h => (h.Skill, h.Buff)))
        {
            s.Append("l|").Append(g.Key.Skill).Append('|').Append(g.Key.Buff ? 1 : 0).Append('|'); int last = 0; bool first = true;
            foreach (var h in g) { int at = (int)Math.Round(h.At * 10); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(h.Value); if ((h.Flags & 7) != 0) s.Append(':').Append(h.Flags & 7); last = at; first = false; }
            s.Append('\n');
        }
        if (hits && p.Signs.Count > 0 && p.Log.Any(h => h.Skill == Moon.Divine)) s.Append("v|").Append(Moon.Divine).Append('|').Append(string.Join(',', p.Log.Where(h => h.Skill == Moon.Divine).Select(h => (int)Math.Round(h.At * 100)))).Append('\n');
        if (hits) foreach (var g in p.Charged.GroupBy(c => c.Rule)) // by the counter's id, so the order of the rules can change
        {
            s.Append("q|").Append(Charges.All[g.Key].Counter).Append('|'); int last = 0; bool first = true;
            foreach (var c in g) { int at = (int)Math.Round(c.At * 10); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(c.Up); last = at; first = false; }
            s.Append('\n');
        }
        if (hits) foreach (var g in p.Landed.GroupBy(c => c.Skill))
        {
            s.Append("y|").Append(g.Key).Append('|'); int last = 0; bool first = true;
            foreach (var c in g) { int at = (int)Math.Round(c.At * 10); if (!first) s.Append(','); s.Append(at - last); last = at; first = false; }
            s.Append('\n');
        }
        if (hits && p.Pressed.Count > 0)
        {
            s.Append("z|"); int last = 0; bool first = true;
            foreach (var c in p.Pressed) { int at = (int)Math.Round(c.At * 10); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(c.Skill); last = at; first = false; }
            s.Append('\n');
        }
        if (hits) foreach (var g in p.Signs.GroupBy(c => c.Buff))
        {
            // In hundredths: a tenth is not enough to tell whether a buff was on when a hit came.
            s.Append("J|").Append(g.Key).Append('|'); int last = 0; bool first = true;
            foreach (var c in g) { int at = (int)Math.Round(c.At * 100); if (!first) s.Append(','); s.Append(at - last).Append(':').Append(c.Stacks); last = at; first = false; }
            s.Append('\n');
        }
        if (p.Revived.Count > 0) s.Append("r|").Append(string.Join('|', p.Revived.Select(t => N(t)))).Append('\n');
    }
    static void FightDetail(StringBuilder s, Meter.Fight f)
    {
        if (f.BossCurve.Count > 0) { s.Append('b'); for (int i = 0; i < f.BossCurve.Count; i += 2) s.Append('|').Append(f.BossCurve[i] < 0 ? "" : N(f.BossCurve[i], "0.####")); s.Append('\n'); }
        if (f.BreakCurve.Any(b => b >= 0)) { s.Append('g'); for (int i = 0; i < f.BreakCurve.Count; i += 2) { float a = f.BreakCurve[i], b = i + 1 < f.BreakCurve.Count ? f.BreakCurve[i + 1] : a; s.Append('|').Append(a < 0 ? "" : N(Math.Min(a, b < 0 ? a : b), "0.###")); } s.Append('\n'); }
        foreach (var a in f.Aims) s.Append("a|").Append(N(a.T)).Append('|').Append(Clean(a.Name)).Append('|').Append(a.Class).Append('\n');
        foreach (var g in f.BossCasts.GroupBy(c => c.Skill)) s.Append("c|").Append(g.Key).Append('|').Append(string.Join(',', g.Select(c => N(c.T) + ":" + N(c.Long)))).Append('\n');
        foreach (var m in f.Marks.Values.Where(m => m.On.Count > 0))
            s.Append("m|").Append(m.Id).Append('|').Append(N(m.Total)).Append('|').Append(m.Most).Append('|').Append(string.Join(',', m.On.Select(o => N(o.From) + ":" + N(o.To))))
             .Append('|').Append(string.Join('\t', m.By.OrderByDescending(b => b.Value).Take(8).Select(b => Clean(b.Key.Name).Replace('\t', ' ') + "\t" + b.Key.Class + "\t" + b.Value))).Append('\n');
        foreach (var k in f.Foes.Values.OrderByDescending(k => k.Damage).Take(60))
            s.Append("f|").Append(k.Id).Append('|').Append(k.Buff ? 1 : 0).Append('|').Append(k.By).Append('|').Append(k.Hits).Append('|').Append(k.Damage).Append('|').Append(string.Join(',', k.Times.Select(t => N(t)))).Append('\n');
    }

    static string Pack(string text)
    {
        using var o = new MemoryStream();
        using (var z = new BrotliStream(o, CompressionLevel.Optimal, true)) z.Write(Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(o.GetBuffer(), 0, (int)o.Length);
    }
    static string Unpack(string text)
    {
        using var z = new BrotliStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
        using var r = new StreamReader(z, Encoding.UTF8);
        return r.ReadToEnd();
    }

    static void ReadDetail(string text, Meter.Fight f, List<Meter.Fighter> people)
    {
        double D(string s) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : 0;
        long L(string s) => long.TryParse(s, out long v) ? v : 0;
        Meter.Fighter p = null;
        foreach (var line in text.Split('\n'))
        {
            var x = line.Split('|'); if (x.Length < 2) continue;
            switch (x[0])
            {
                case "@": int n = (int)L(x[1]); p = n >= 0 && n < people.Count ? people[n] : null; if (p != null) p.Both = -1; if (p != null && x.Length > 2) { p.Watched = D(x[2]); p.Blind = x.Length > 3 ? D(x[3]) : p.Power == 0 ? p.Watched : 0; } break; // earlier versions did not note it: without the power, they were not seen coming
                case "n" when p != null && x.Length > 3: p.Talents = Talents.Parse(p.Name, x[1], x[2], x[3]); break;
                case "E" when p != null && x.Length > 2:
                    p.Worn = x[1] == "" ? null : x[1].Split(',').Select(q => q.Split(':')).Where(q => q.Length > 2).Select(q => ((int)L(q[0]), (int)L(q[1]), (int)L(q[2]), q.Length > 3)).ToArray();
                    foreach (var q in x[2].Split(',').Select(q => q.Split(':')).Where(q => q.Length > 2)) p.Imagines[(int)L(q[0])] = new Meter.Imagine { Id = (int)L(q[0]), Tier = (int)L(q[1]), Damage = L(q[2]) };
                    break;
                case "e" when p != null: { long at = 0; foreach (var t in x[1].Split(',')) { var z = t.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Extras.Add((at / 10f, (int)L(z[1]))); } break; }
                case "A" or "B": ReadFoe(x, f, p); break;
                case "x" when p != null: p.Both = L(x[1]); break;
                case "b": for (int i = 1; i < x.Length; i++) f.BossCurve.Add(x[i] == "" ? -1 : (float)D(x[i])); break;
                case "g": for (int i = 1; i < x.Length; i++) f.BreakCurve.Add(x[i] == "" ? -1 : (float)D(x[i])); break;
                case "a" when x.Length > 3: f.Aims.Add(((float)D(x[1]), x[2], (int)L(x[3]))); break;
                case "c" when x.Length > 2: foreach (var q in x[2].Split(',')) { var z = q.Split(':'); if (z.Length == 2) f.BossCasts.Add(((float)D(z[0]), (float)D(z[1]), (int)L(x[1]))); } break;
                case "m" when x.Length > 5:
                {
                    var m = new Meter.BossMark { Id = (int)L(x[1]), Total = D(x[2]), Most = (int)L(x[3]) };
                    foreach (var o in x[4].Split(',')) { var z = o.Split(':'); if (z.Length == 2) m.On.Add(((float)D(z[0]), (float)D(z[1]))); }
                    var y = x[5].Split('\t'); for (int i = 0; i + 2 < y.Length; i += 3) m.By[(y[i], (int)L(y[i + 1]))] = (int)L(y[i + 2]);
                    f.Marks[m.Id] = m; break;
                }
                case "f" when x.Length > 6: { var k = new Meter.FoeSkill { Id = (int)L(x[1]), Buff = x[2] == "1", By = (int)L(x[3]), Hits = L(x[4]), Damage = L(x[5]) }; if (x[6] != "") foreach (var t in x[6].Split(',')) k.Times.Add((float)D(t)); f.Foes[k.Id] = k; break; }
                case "h" when p != null: for (int i = 1; i < x.Length; i++) p.HealPer.Add(L(x[i])); break;
                case "t" when p != null: for (int i = 1; i < x.Length; i++) p.TakenPer.Add(L(x[i])); break;
                case "w" when p != null && x.Length > 5: p.Wounds[(int)L(x[1])] = new Meter.Skill { Id = (int)L(x[1]), Buff = x[2] == "1", Taken = L(x[3]), Hits = L(x[4]), Max = L(x[5]) }; break;
                case "k" when p != null && x.Length > 2: { long at = 0; int id = (int)L(x[1]); foreach (var t in x[2].Split(',')) { at += L(t); p.Casts.Add((at / 10f, id)); } break; }
                case "u" when p != null && x.Length > 5: p.Buffs[(int)L(x[1])] = new Meter.BuffTime { Seconds = D(x[2]), Stacks = D(x[3]), Times = (int)L(x[4]), Most = (int)L(x[5]) }; break;
                case "l" when p != null && x.Length > 3:
                {
                    int id = (int)L(x[1]); bool buff = x[2] == "1"; long at = 0; var k = p.Of(p.Skills, id, buff);
                    foreach (var q in x[3].Split(','))
                    {
                        var z = q.Split(':'); if (z.Length < 2) continue; at += L(z[0]); int how = z.Length > 2 ? (int)L(z[2]) & 7 : 0; long v = Math.Clamp(L(z[1]), 0, uint.MaxValue);
                        p.Log.Add(new(at / 10f, id, (uint)v, (byte)(how | (buff ? 8 : 0)))); k.Note(at / 10.0, v, (how & 1) != 0, (how & 6) != 0); if ((how & 7) == 3) k.Both++; if ((how & 4) != 0) { k.Extra++; p.LuckyDamage += v; }
                    }
                    break;
                }
                case "q" when p != null && x.Length > 2:
                {
                    int rule = Array.FindIndex(Charges.All, r => r.Counter == (int)L(x[1])); if (rule < 0) break; long at = 0;
                    foreach (var q in x[2].Split(',')) { var z = q.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Charged.Add(new(at / 10f, (byte)rule, (byte)Math.Clamp(L(z[1]), 0, 255))); }
                    break;
                }
                case "i" when p != null && x.Length > 2:
                {
                    int rule = Array.FindIndex(Cycles.All, r => r.Counter == (int)L(x[1])); if (rule < 0) break; long at = 0;
                    foreach (var q in x[2].Split(',')) { var z = q.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Cycled.Add(new(at / 10f, (byte)rule, (short)Math.Clamp(L(z[1]), -999, 9999))); }
                    break;
                }
                case "j" when p != null && x.Length > 2: { long at = 0; int id = (int)L(x[1]); foreach (var t in x[2].Split(',')) { var z = t.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Signs.Add(new(at / 10f, id, (short)Math.Clamp(L(z[1]), 0, 999))); } break; }
                case "J" when p != null && x.Length > 2: { long at = 0; int id = (int)L(x[1]); foreach (var t in x[2].Split(',')) { var z = t.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Signs.Add(new(at / 100f, id, (short)Math.Clamp(L(z[1]), 0, 999))); } break; }
                case "v" when p != null && x.Length > 2: { int id = (int)L(x[1]), nth = 0; var at = x[2].Split(','); for (int i = 0; i < p.Log.Count && nth < at.Length; i++) if (p.Log[i].Skill == id) p.Log[i] = p.Log[i] with { At = L(at[nth++]) / 100f }; break; }
                case "G" when p != null && x.Length > 2:
                {
                    int rule = Given.RuleOf((int)L(x[1])); if (rule < 0) break;
                    foreach (var t in x[2].Split(',')) { var z = t.Split(':'); if (z.Length > 1) p.Given.Add(new(L(z[0]) / 10f, (byte)rule, z[1] == "1")); }
                    break;
                }
                case "z" when p != null && x.Length > 1: { long at = 0; foreach (var t in x[1].Split(',')) { var z = t.Split(':'); if (z.Length < 2) continue; at += L(z[0]); p.Pressed.Add((at / 10f, (int)L(z[1]))); } break; }
                case "y" when p != null && x.Length > 2: { long at = 0; int id = (int)L(x[1]); foreach (var t in x[2].Split(',')) { at += L(t); p.Landed.Add((at / 10f, id)); } break; }
                case "r" when p != null: for (int i = 1; i < x.Length; i++) p.Revived.Add(D(x[i])); break;
                case "D" when p != null && x.Length > 2 && p.Falls.Count > 0: p.Falls[^1].By = new(x[2], (Meter.Whose)L(x[1])); break;
                case "d" when p != null:
                    p.Falls.Add(new Meter.Fall { At = D(x[1]), Blows = x.Skip(2).Select(b => b.Split(':')).Where(b => b.Length == 7).Select(b => new Meter.Blow(D(b[0]), (int)L(b[1]), b[2] == "1", (int)L(b[3]), L(b[4]), b[5] == "1", D(b[6]))).ToArray() });
                    break;
            }
        }
        foreach (var q in people) if (q.Log.Count > 0) { var sorted = q.Log.OrderBy(h => h.At).ToList(); q.Log.Clear(); q.Log.AddRange(sorted); if (q.Both < 0) q.Both = q.Log.Count(h => (h.Flags & 7) == 3); }
        FillMain(f, people);
        f.BossCasts.Sort((a, b) => a.T.CompareTo(b.T));
        foreach (var q in people) q.Casts.Sort((a, b) => a.T.CompareTo(b.T));
    }
}
