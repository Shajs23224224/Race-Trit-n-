using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TShockAPI;

namespace Triton;

/// <summary>
/// Movimiento abisal server-side. Los microdesplazamientos son deliberadamente pequeños
/// y se aplican solo cuando el espacio de destino está libre.
/// </summary>
public sealed class Propulsion
{
    private const long CycleTicks = 60L * 60L;
    private const long BurstTicks = 6L * 60L;
    private const long MicroStepInterval = 6L;
    private const float NormalSpeed = 8.0f;
    private const float BurstSpeed = 17.5f;
    private const float NormalAcceleration = 0.42f;
    private const float BurstAcceleration = 1.35f;
    private const float NormalMicroStep = 1.5f;
    private const float BurstMicroStep = 3.0f;

    public void Update(TSPlayer pl, ref long nextBurst, ref long burstUntil,
                       ref long lastMicroStep, long tick)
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
        int horizontal = player.controlRight == player.controlLeft
            ? 0 : (player.controlRight ? 1 : -1);
        if (horizontal == 0 || player.mount.Active || player.grappling[0] >= 0 ||
            player.pulley || player.dead || player.wet && player.mount.Active)
            return;

        bool burst = tick < burstUntil;
        float maxSpeed = burst ? BurstSpeed : NormalSpeed;
        float acceleration = burst ? BurstAcceleration : NormalAcceleration;
        float target = horizontal * maxSpeed;

        if (Math.Abs(player.velocity.X - target) > acceleration)
            player.velocity.X += Math.Sign(target - player.velocity.X) * acceleration;
        else
            player.velocity.X = target;

        if (tick - lastMicroStep >= MicroStepInterval)
        {
            lastMicroStep = tick;
            float step = burst ? BurstMicroStep : NormalMicroStep;
            Vector2 offset = new(horizontal * step, 0f);
            Vector2 allowed = Collision.TileCollision(player.position, offset,
                player.width, player.height, false, false, player.gravDir);
            if (Math.Abs(allowed.X - offset.X) < 0.01f)
            {
                player.position += offset;
                // El paquete PlayerControls sincroniza posición y velocidad sin activar
                // la animación/efecto de un teletransporte convencional.
                NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, pl.Index);
            }
        }

        if (burst)
        {
            // Estela azul/cian visible para los clientes. Se transmite como polvo nativo.
            int dustIndex = Dust.NewDust(player.position + new Vector2(0f, player.height * 0.45f),
                player.width, Math.Max(4, player.height / 3), DustID.BlueCrystalShard,
                -horizontal * 1.5f, 0.2f, 80, new Color(90, 235, 255), 1.35f);
            if (dustIndex >= 0 && dustIndex < Main.maxDust)
            {
                Dust dust = Main.dust[dustIndex];
                dust.noGravity = true;
                dust.velocity *= 0.35f;
                dust.scale = 1.25f;
                NetMessage.SendData(MessageID.Dust, -1, -1, null, dustIndex);
            }
        }

        if (tick % 6 == 0)
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, pl.Index);
    }
}
