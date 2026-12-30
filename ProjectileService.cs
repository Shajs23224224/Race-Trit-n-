using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using TShockAPI;

namespace Triton;

/// <summary>
/// Proyectiles propiedad del servidor (índice 255): dañan NPC de forma nativa y no generan
/// paquetes de impacto de ningún cliente, así que no pueden reactivar la Mordida.
/// El daño PvP lo decide y lo envía este servicio tras validar CanPvp.
/// </summary>
public sealed class ProjectileService
{
    private const int MaxPerOwner = 40;
    private const int MaxTotal = 200;

    private sealed class Shot
    {
        public int Index, Identity, Type, Owner, Account, Damage, ImmunityTicks;
        public float MaxRange;
        public long Expires;
    }

    private readonly List<Shot> _shots = new();
    private readonly Dictionary<(int owner, int target), long> _immune = new();

    public void Spawn(TSPlayer owner, int type, Vector2 pos, Vector2 vel, int damage, long now,
                      int lifeTicks, float maxRange = 0f, int immunityTicks = 30)
    {
        if (_shots.Count >= MaxTotal || _shots.Count(s => s.Owner == owner.Index) >= MaxPerOwner) return;

        int i = Projectile.NewProjectile(Projectile.GetNoneSource(), pos.X, pos.Y, vel.X, vel.Y,
                                         type, damage, 2f, Main.myPlayer);
        if (i < 0 || i >= Main.maxProjectiles) return;
        NetMessage.SendData(Terraria.ID.MessageID.SyncProjectile, -1, -1, null, i);

        _shots.Add(new Shot
        {
            Index = i, Identity = Main.projectile[i].identity, Type = type, Owner = owner.Index,
            Account = owner.Account.ID, Damage = damage, Expires = now + lifeTicks,
            MaxRange = maxRange, ImmunityTicks = immunityTicks
        });
    }

    private static bool Same(Projectile p, Shot s) =>
        p.active && p.identity == s.Identity && p.type == s.Type && p.owner == Main.myPlayer;

    public void Update(long now, Action<NPC, int> onNpcTouch)
    {
        for (int k = _shots.Count - 1; k >= 0; k--)
        {
            Shot s = _shots[k];
            Projectile p = Main.projectile[s.Index];
            if (!Same(p, s)) { _shots.RemoveAt(k); continue; }

            TSPlayer owner = TShock.Players[s.Owner];
            if (now >= s.Expires || !Combat.Alive(owner) || owner.Account == null || owner.Account.ID != s.Account)
            {
                p.Kill();
                _shots.RemoveAt(k);
                continue;
            }

            Rectangle box = Combat.Box(p);

            // Zona ampliada con la velocidad: anota autoría antes de que el motor resuelva el golpe.
            Rectangle reach = box;
            reach.Inflate((int)Math.Abs(p.velocity.X) + 8, (int)Math.Abs(p.velocity.Y) + 8);
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!Combat.ValidNpc(npc) || !reach.Intersects(Combat.Box(npc))) continue;
                npc.ApplyInteraction(s.Owner);
                onNpcTouch(npc, s.Account);
            }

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
    }

    public void ClearOwner(int owner)
    {
        for (int k = _shots.Count - 1; k >= 0; k--)
        {
            Shot s = _shots[k];
            if (s.Owner != owner) continue;
            Projectile p = Main.projectile[s.Index];
            if (Same(p, s)) p.Kill();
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
