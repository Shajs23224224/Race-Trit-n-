using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using TShockAPI;

namespace Triton;

/// <summary>
/// Proyectiles controlados por el servidor. Se crean como proyectiles amistosos para que
/// el motor de Terraria gestione los impactos contra NPC; el PvP se valida por separado.
/// </summary>
public sealed class ProjectileService
{
    private const int MaxPerOwner = 40;
    private const int MaxTotal = 200;

    private sealed class Shot
    {
        public int Index, Type, Owner, Account, Damage, ImmunityTicks;
        public float MaxRange;
        public long Expires;
        public readonly HashSet<int> HitNpcs = new();
        public Vector2 PreviousCenter;
    }

    private readonly List<Shot> _shots = new();
    private readonly Dictionary<(int owner, int target), long> _immune = new();

    public bool Spawn(TSPlayer owner, int type, Vector2 pos, Vector2 vel, int damage, long now,
                      int lifeTicks, float maxRange = 0f, int immunityTicks = 30)
    {
        if (owner?.TPlayer == null || owner.Account == null || damage <= 0 || lifeTicks <= 0)
            return false;
        if (_shots.Count >= MaxTotal || _shots.Count(s => s.Owner == owner.Index) >= MaxPerOwner)
            return false;

        int i = Projectile.NewProjectile(Projectile.GetNoneSource(), pos.X, pos.Y, vel.X, vel.Y,
                                         type, damage, 2f, Main.myPlayer);
        if (i < 0 || i >= Main.maxProjectiles) return false;

        Projectile p = Main.projectile[i];
        if (p == null || !p.active) return false;

        // Algunos proyectiles vanilla usados como habilidades tienen valores hostiles por defecto.
        // Reconfigurarlos en el servidor evita que dependan de un cliente o dañen al propio equipo.
        p.friendly = false; // El impacto NPC se resuelve una sola vez en el servidor.
        p.hostile = false;
        p.damage = damage;
        p.originalDamage = damage;
        p.timeLeft = Math.Min(p.timeLeft > 0 ? p.timeLeft : lifeTicks, lifeTicks);
        p.netUpdate = true;

        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, i);
        _shots.Add(new Shot
        {
            Index = i, Type = type, Owner = owner.Index,
            Account = owner.Account.ID, Damage = damage, Expires = now + lifeTicks,
            MaxRange = maxRange, ImmunityTicks = Math.Max(1, immunityTicks),
            PreviousCenter = p.Center
        });
        return true;
    }

    private static bool Same(Projectile p, Shot s) =>
        p != null && p.active && p.whoAmI == s.Index && p.type == s.Type && p.owner == Main.myPlayer;

    public void Update(long now, Action<NPC, int> onNpcTouch)
    {
        for (int k = _shots.Count - 1; k >= 0; k--)
        {
            Shot s = _shots[k];
            if (s.Index < 0 || s.Index >= Main.maxProjectiles)
            {
                _shots.RemoveAt(k);
                continue;
            }

            Projectile p = Main.projectile[s.Index];
            if (!Same(p, s)) { _shots.RemoveAt(k); continue; }

            TSPlayer owner = s.Owner >= 0 && s.Owner < TShock.Players.Length
                ? TShock.Players[s.Owner] : null;
            if (now >= s.Expires || !Combat.Alive(owner) || owner.Account == null ||
                owner.Account.ID != s.Account)
            {
                p.Kill();
                _shots.RemoveAt(k);
                continue;
            }

            // Mantiene el perfil de daño correcto aunque la IA vanilla del proyectil actualice estados.
            p.friendly = false;
            p.hostile = false;
            p.damage = s.Damage;

            // Colisión autoritativa: el servidor aplica el daño. No dependemos de que
            // el cliente procese como amistoso un proyectil creado por el servidor.
            Rectangle box = Combat.Box(p);
            Vector2 currentCenter = p.Center;
            float halfW = Math.Max(4f, p.width * 0.5f);
            float halfH = Math.Max(4f, p.height * 0.5f);
            Rectangle sweep = new(
                (int)(Math.Min(s.PreviousCenter.X, currentCenter.X) - halfW),
                (int)(Math.Min(s.PreviousCenter.Y, currentCenter.Y) - halfH),
                (int)(Math.Abs(currentCenter.X - s.PreviousCenter.X) + halfW * 2),
                (int)(Math.Abs(currentCenter.Y - s.PreviousCenter.Y) + halfH * 2));

            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (s.HitNpcs.Contains(n) || !Combat.ValidNpc(npc) ||
                    !sweep.Intersects(Combat.Box(npc))) continue;

                s.HitNpcs.Add(n);
                int direction = npc.Center.X < currentCenter.X ? -1 : 1;
                npc.StrikeNPC(new NPC.HitInfo
                {
                    Damage = Math.Max(1, s.Damage),
                    Knockback = 2f,
                    HitDirection = direction,
                    Crit = false
                });
                npc.ApplyInteraction(s.Owner, false);
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, n);
                onNpcTouch(npc, s.Account);
                p.Kill();
                _shots.RemoveAt(k);
                break;
            }
            s.PreviousCenter = currentCenter;
            if (!_shots.Contains(s)) continue;

            if (!owner.TPlayer.hostile) continue;
            foreach (TSPlayer target in TShock.Players)
            {
                if (!Combat.CanPvp(owner, target) || !box.Intersects(Combat.Box(target.TPlayer))) continue;
                if (s.MaxRange > 0 &&
                    Vector2.Distance(owner.TPlayer.Center, target.TPlayer.Center) > s.MaxRange) continue;
                var key = (s.Owner, target.Index);
                if (_immune.TryGetValue(key, out long until) && now < until) continue;

                _immune[key] = now + s.ImmunityTicks;
                int dir = target.TPlayer.Center.X < p.position.X + p.width / 2f ? -1 : 1;
                NetMessage.SendPlayerHurt(target.Index, PlayerDeathReason.LegacyDefault(),
                                          s.Damage, dir, false, true, -1);
                p.Kill();
                _shots.RemoveAt(k);
                break;
            }
        }

        foreach (var key in _immune.Where(x => now >= x.Value).Select(x => x.Key).ToList())
            _immune.Remove(key);
    }

    public void ClearOwner(int owner)
    {
        for (int k = _shots.Count - 1; k >= 0; k--)
        {
            Shot s = _shots[k];
            if (s.Owner != owner) continue;
            if (s.Index >= 0 && s.Index < Main.maxProjectiles)
            {
                Projectile p = Main.projectile[s.Index];
                if (Same(p, s)) p.Kill();
            }
            _shots.RemoveAt(k);
        }
        foreach (var key in _immune.Keys.Where(x => x.owner == owner || x.target == owner).ToList())
            _immune.Remove(key);
    }

    public void Clear()
    {
        for (int i = 0; i < Main.maxPlayers; i++) ClearOwner(i);
    }
}
