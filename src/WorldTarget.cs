namespace LalaOverlay;

/// <summary>The enemy you are hitting and what you have put on it. Only followed while the tracking of buffs is on.</summary>
public partial class World
{
    long targetOf; double targetAt = double.MinValue;

    void NoteMine(Entity e, long instance, long by)
    {
        if (IsPlayer(e.Uuid)) return;
        if (by == me && me != 0) (e.Mine ??= new()).Add(instance); else e.Mine?.Remove(instance);
    }
    // With several enemies at once it stays on one while it keeps being hit, and prefers the one with the most life (the boss).
    void NoteTarget(long u)
    {
        if (IsPlayer(u) || !entities.TryGetValue(u, out var e)) return;
        if (u != targetOf && Clock() - targetAt < 1.5 && entities.TryGetValue(targetOf, out var o) && !Gone(o) && o.MaxHp >= e.MaxHp) return;
        targetOf = u; targetAt = Clock();
    }
    static bool Gone(Entity e) => e.State == Dead || e.MaxHp > 0 && e.Hp <= 0;

    /// <summary>What you have put on the enemy you are hitting: id, stacks and when each ends in our clock (0 = it does not run out). False: no enemy in the last seconds.</summary>
    public bool TargetBuffs(List<(int Id, int Stacks, double Ends, double Total)> into)
    {
        into.Clear();
        lock (gate)
        {
            double now = Clock();
            if (targetOf == 0 || now - targetAt > 8 || !entities.TryGetValue(targetOf, out var e) || Gone(e)) return false;
            if (e.Mine != null) foreach (var i in e.Mine)
            {
                if (!e.Buffs.TryGetValue(i, out int id)) continue;
                double ends = 0, total = 0;
                if (e.Timing != null && e.Timing.TryGetValue(i, out var t) && t.Duration > 0 && t.Created > 0) { ends = Local(t.Created + t.Duration); total = t.Duration / 1000.0; }
                if (ends > 0 && now > ends + .5) continue; // its end was missed
                into.Add((id, e.Stacks.GetValueOrDefault(i, 1), ends, total));
            }
            return true;
        }
    }
}
