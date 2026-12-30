using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TShockAPI;

namespace Triton;

/// <summary>
/// Propulsión abisal basada exclusivamente en estadísticas y buffs nativos.
/// No modifica posición ni velocidad física y no envía paquetes de teletransporte.
/// </summary>
public sealed class Propulsion
{
    private const long CycleTicks = 60L * 60L;
    private const long BurstTicks = 6L * 60L;
    private const long TrailInterval = 6L;

    public void Update(TSPlayer pl, ref long nextBurst, ref long burstUntil,
                       ref long lastTrailTick, long tick)
    {
        if (!Combat.Alive(pl)) return;

        if (nextBurst <= 0)
            nextBurst = tick + CycleTicks;

        if (tick >= nextBurst)
        {
            burstUntil = tick + BurstTicks;
            nextBurst += CycleTicks;
        }

        Player player = pl.TPlayer;
        bool burst = tick < burstUntil;

        // Buff nativo: el cliente calcula la aceleración y el desplazamiento
        // mediante el código normal de Terraria, sin correcciones de posición.
        pl.SetBuff(BuffID.Swiftness, 120, true);

        // Modificadores nativos de carrera; el motor los reinicia y recalcula
        // durante su ciclo normal de efectos. No se altera player.velocity.
        player.moveSpeed += burst ? 0.70f : 0.20f;
        player.maxRunSpeed += burst ? 3.5f : 1.0f;
        player.runAcceleration += burst ? 0.18f : 0.05f;

        if (!burst || tick - lastTrailTick < TrailInterval)
            return;

        lastTrailTick = tick;
        int direction = player.direction == 0 ? 1 : player.direction;
        Vector2 trailPosition = player.Center - new Vector2(direction * 18f, 0f);
        int visualIndex = Projectile.NewProjectile(Projectile.GetNoneSource(),
            trailPosition.X, trailPosition.Y, 0f, 0f, ProjectileID.Typhoon, 0, 0f, pl.Index);
        if (visualIndex < 0 || visualIndex >= Main.maxProjectiles)
            return;

        Projectile visual = Main.projectile[visualIndex];
        visual.friendly = false;
        visual.hostile = false;
        visual.damage = 0;
        visual.knockBack = 0f;
        visual.tileCollide = false;
        visual.timeLeft = 10;
        visual.alpha = 75;
        visual.scale = 0.65f;
        visual.netUpdate = true;
        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, visualIndex);
    }
}
