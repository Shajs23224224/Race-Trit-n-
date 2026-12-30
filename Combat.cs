using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TShockAPI;

namespace Triton;

/// <summary>Reglas de elegibilidad: todo daño a jugadores pasa por CanPvp.</summary>
public static class Combat
{
    public static Rectangle Box(Entity e) => new((int)e.position.X, (int)e.position.Y, e.width, e.height);

    public static bool Alive(TSPlayer p) =>
        p != null && p.Active && !p.Dead && p.TPlayer.active && !p.TPlayer.dead && p.TPlayer.statLife > 0;

    public static bool CanPvp(TSPlayer a, TSPlayer b)
    {
        if (!Alive(a) || !Alive(b) || a.Index == b.Index || a.GodMode || b.GodMode || b.TPlayer.immune) return false;
        Player x = a.TPlayer, y = b.TPlayer;
        if (!x.hostile || !y.hostile) return false;
        return x.team == 0 || x.team != y.team;
    }

    public static List<TSPlayer> Enemies(TSPlayer owner, float radius) =>
        TShock.Players
            .Where(t => CanPvp(owner, t) &&
                        Vector2.DistanceSquared(owner.TPlayer.Center, t.TPlayer.Center) <= radius * radius)
            .OrderBy(t => Vector2.DistanceSquared(owner.TPlayer.Center, t.TPlayer.Center))
            .ToList();

    public static bool ValidNpc(NPC n) =>
        n != null && n.active && n.life > 0 && !n.friendly && !n.townNPC && n.type != NPCID.TargetDummy &&
        !n.dontTakeDamage && !n.immortal;

    /// <summary>
    /// Objetivo de los ataques automáticos: enemigo PvP o, si no hay, NPC hostil más cercano,
    /// siempre a la vista. Devuelve null si no hay a quién atacar.
    /// </summary>
    public static Entity AutoTarget(TSPlayer owner, float radius)
    {
        Player me = owner.TPlayer;
        bool Visible(Entity e) =>
            Collision.CanHit(me.position, me.width, me.height, e.position, e.width, e.height);

        TSPlayer enemy = Enemies(owner, radius).FirstOrDefault(t => Visible(t.TPlayer));
        if (enemy != null) return enemy.TPlayer;

        NPC best = null;
        float bestDist = radius * radius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!ValidNpc(n) || n.lifeMax <= 5) continue;     // ignora animalitos
            float d = Vector2.DistanceSquared(me.Center, n.Center);
            if (d < bestDist && Visible(n)) { best = n; bestDist = d; }
        }
        return best;
    }

    /// <summary>Enemigo PvP más cercano; si no hay, NPC; si no, hacia donde mira.</summary>
    public static Vector2 AimDirection(TSPlayer owner, float radius)
    {
        Vector2 from = owner.TPlayer.Center;
        var enemy = Enemies(owner, radius).FirstOrDefault();
        if (enemy != null) return Unit(enemy.TPlayer.Center - from);

        NPC best = null;
        float bestDist = radius * radius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!ValidNpc(n)) continue;
            float d = Vector2.DistanceSquared(from, n.Center);
            if (d < bestDist) { best = n; bestDist = d; }
        }
        return best != null ? Unit(best.Center - from) : new Vector2(owner.TPlayer.direction, 0f);
    }

    public static Vector2 Unit(Vector2 v)
    {
        float len = v.Length();
        return len < 0.001f ? new Vector2(1f, 0f) : v / len;
    }
}
