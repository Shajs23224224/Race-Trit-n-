using Microsoft.Xna.Framework;
using Terraria.ID;
using TShockAPI;

namespace Triton;

public sealed class DominionState
{
    public bool? Enabled;       // null = usar Dominio.Automatico
    public int Phase;
    public int PhaseTicks, IdleTicks, Pause;
}

/// <summary>Dominio de Duke Fishron: el servidor elige objetivos, fase, ataques y daño.</summary>
public sealed class Dominion
{
    private static readonly string[] Names = { "Lluvia de burbujas", "Sharknado", "Cthulhunado" };
    private readonly Func<Config> _cfg;
    private readonly ProjectileService _shots;
    private readonly Abilities _abilities;

    public Dominion(Func<Config> cfg, ProjectileService shots, Abilities abilities)
    {
        _cfg = cfg;
        _shots = shots;
        _abilities = abilities;
    }

    public void Update(TSPlayer owner, Profile p, DominionState s, long now)
    {
        DominionConfig d = _cfg().Dominio;
        if (p.Stage < 3 || !(s.Enabled ?? d.Automatico)) return;

        List<TSPlayer> targets = owner.TPlayer.hostile ? Combat.Enemies(owner, d.RadioPixeles) : new();
        if (targets.Count == 0)
        {
            // Sin objetivos no se crean ataques; la rotación se pausa y a los 30 s se reinicia.
            if (++s.IdleTicks >= 1800) { s.Phase = 0; s.PhaseTicks = 0; s.Pause = 0; }
            return;
        }
        s.IdleTicks = 0;
        if (s.Pause > 0) { s.Pause--; return; }

        int[] seconds = { d.BurbujasSegundos, d.SharknadoSegundos, d.CthulhunadoSegundos };
        if (s.PhaseTicks == 0)
        {
            owner.SendInfoMessage("Dominio de Duke Fishron: " + Names[s.Phase]);
            foreach (var t in targets.Take(d.MaxObjetivos))
                t.SendErrorMessage($"{owner.Name} desata {Names[s.Phase]}.");
        }

        int tick = s.PhaseTicks++;
        int every = _cfg().TicksAutomaticos();
        var list = targets.Take(d.MaxObjetivos).ToList();
        TSPlayer target = list[(tick / 30) % list.Count];
        Vector2 at = target.TPlayer.Center;
        float range = d.RadioPixeles;
        int immune = d.InmunidadTicks;

        void Shot(int type, Vector2 pos, Vector2 vel, int damage, int life) =>
            _shots.Spawn(owner, type, pos, vel, _abilities.Scale(damage, p), now, life, range, immune);

        switch (s.Phase)
        {
            case 0:
                if (tick % every == 0)
                    Shot(ProjectileID.Bubble, at + new Vector2(_abilities.Jitter(48f), -128f),
                         new Vector2(_abilities.Jitter(1f), 7f), d.DanoBurbuja, 60);
                break;
            case 1:
                if (tick % every == 0)
                {
                    for (int k = -1; k <= 1; k++)
                        Shot(ProjectileID.Typhoon, at + new Vector2(_abilities.Jitter(12f), k * 40f),
                             new Vector2(0f, -2f), d.DanoSharknado, 40);
                    Shot(ProjectileID.MiniSharkron, owner.TPlayer.Center,
                         Combat.Unit(at - owner.TPlayer.Center) * 11f, d.DanoSharknado, 60);
                }
                break;
            default:
                if (tick % every == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                        for (int k = -1; k <= 1; k++)
                            Shot(ProjectileID.Typhoon, at + new Vector2(side * 64f, k * 40f),
                                 new Vector2(-side * 3f, 0f), d.DanoCthulhunado, 40);
                    Shot(ProjectileID.MiniSharkron, at + new Vector2(_abilities.Jitter(80f), -160f),
                         new Vector2(0f, 10f), d.DanoCthulhunado, 60);
                }
                break;
        }

        if (s.PhaseTicks >= seconds[s.Phase] * 60)
        {
            s.PhaseTicks = 0;
            s.Phase = (s.Phase + 1) % 3;
            if (s.Phase == 0) s.Pause = d.PausaSegundos * 60;
        }
    }
}
