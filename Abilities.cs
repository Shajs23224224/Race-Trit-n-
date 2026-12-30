using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TShockAPI;

namespace Triton;

public sealed class Abilities
{
    private readonly Func<Config> _cfg;
    private readonly ProjectileService _shots;
    private readonly Random _rng = new();
    private readonly Dictionary<(int account, string ability), long> _cooldowns = new();
    private readonly Dictionary<int, (int projectileIndex, long token, long expires)> _tempests = new();
    private long _tempestToken;
    private readonly List<(long at, Action run)> _scheduled = new();

    public Abilities(Func<Config> cfg, ProjectileService shots)
    {
        _cfg = cfg;
        _shots = shots;
    }

    public int Scale(int damage, Profile p) =>
        (int)Math.Min(1000, damage * _cfg().MultiplicadorEtapa[Math.Clamp(p.Stage, 1, 3) - 1]
                                   * (1 + 0.02 * p.Power));

    private bool Ready(Profile p, string name, double seconds, long now, out int left)
    {
        left = 0;
        var key = (p.AccountId, name);
        if (_cooldowns.TryGetValue(key, out long until) && now < until)
        {
            left = (int)Math.Ceiling((until - now) / 60.0);
            return false;
        }
        _cooldowns[key] = now + (long)(seconds * 60 * (1 - Math.Min(0.40, 0.01 * p.Tide)));
        return true;
    }

    // ---------- Mordida del Tiburón ----------
    public bool IsSword(Item it)
    {
        if (it == null || it.damage <= 0 || _cfg().EspadasExcluidas.Contains(it.type)) return false;
        if (_cfg().EspadasExtra.Contains(it.type)) return true;
        return it.melee && !it.noMelee && it.useStyle == ItemUseStyleID.Swing &&
               it.pick == 0 && it.axe == 0 && it.hammer == 0;
    }

    public void TryBite(TSPlayer pl, Profile p, Rectangle target, int hitDamage, long now, long lastUse)
    {
        Item it = pl.SelectedItem;
        if (!Combat.Alive(pl) || !IsSword(it) || pl.TPlayer.itemAnimation <= 0 ||
            pl.TPlayer.itemAnimationMax <= 0 || now - lastUse > 45) return;

        // Solo golpes al alcance de la hoja (descarta casi todos los impactos lejanos).
        Vector2 c = pl.TPlayer.Center;
        var closest = new Vector2(Math.Clamp(c.X, target.Left, target.Right),
                                  Math.Clamp(c.Y, target.Top, target.Bottom));
        float reach = Math.Max(it.width, it.height) * it.scale + 80f;
        if (Vector2.Distance(c, closest) > reach) return;

        BiteConfig b = _cfg().Mordida;
        if (!Ready(p, "mordida", b.EsperaSegundos, now, out _)) return;

        int raw = b.DanoBase + (int)(Math.Max(0, hitDamage) * b.PorcentajeDelGolpe);
        int damage = Math.Min(b.DanoMaximo, Scale(raw, p));
        Vector2 dir = Combat.Unit(new Vector2(target.Center.X, target.Center.Y) - c);
        _shots.Spawn(pl, ProjectileID.MiniSharkron, c, dir * b.Velocidad, damage, now, 90);
    }

    // ---------- Activas ----------
    public string Use(string name, TSPlayer pl, Profile p, long now)
    {
        Config c = _cfg();
        AbilityConfig a = name switch { "burbuja" => c.Burbuja, "hidro" => c.Hidro, _ => c.Tibunado };
        if (!Combat.Alive(pl)) return "No puedes usar habilidades estando muerto.";
        if (p.Stage < a.Etapa) return $"Esa habilidad requiere la evolución {a.Etapa}.";
        if (!Ready(p, name, a.EsperaSegundos, now, out int left)) return $"En espera: {left} s.";

        if (name == "tibunado") { Tibunado(pl, p, a, now); return null; }

        Vector2 aim = Combat.AimDirection(pl, 640f);
        int type = name == "burbuja" ? ProjectileID.Bubble : ProjectileID.Typhoon;
        for (int i = 0; i < a.Cantidad; i++)
        {
            double angle = (i - (a.Cantidad - 1) / 2.0) * 0.18;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            var vel = new Vector2(aim.X * cos - aim.Y * sin, aim.X * sin + aim.Y * cos) * a.Velocidad;
            _shots.Spawn(pl, type, pl.TPlayer.Center, vel, Scale(a.Dano, p), now, name == "burbuja" ? 90 : 150);
        }
        return null;
    }

    // ---------- Tibunado: Tempest nativo, propiedad del jugador ----------
    private void Tibunado(TSPlayer pl, Profile p, AbilityConfig a, long now)
    {
        EndTempest(pl.Index);
        // Por debajo del límite MaxProjDamage de TShock (el cliente reenvía este proyectil).
        int damage = Math.Min(150, Scale(a.Dano, p));
        Vector2 pos = pl.TPlayer.Center;
        int i = Projectile.NewProjectile(Projectile.GetNoneSource(), pos.X, pos.Y - 48f, 0f, 0f,
                                         ProjectileID.Tempest, damage, 2f, pl.Index);
        if (i < 0 || i >= Main.maxProjectiles) return;
        Main.projectile[i].originalDamage = damage;
        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, i);

        int ticks = (int)(a.DuracionSegundos * 60 * (1 + Math.Min(0.50, 0.01 * p.Depth)));
        int projectileIndex = i;
        long token = ++_tempestToken;
        _tempests[pl.Index] = (projectileIndex, token, now + ticks);

        // El buff va después: el cliente debe tener ya el minion o descartaría el buff.
        _scheduled.Add((now + 10, () =>
        {
            if (_tempests.TryGetValue(pl.Index, out var t) && t.projectileIndex == projectileIndex &&
                t.token == token && pl.Account != null && pl.Account.ID == p.AccountId)
                pl.SetBuff(BuffID.SharknadoMinion, ticks, true);
        }));
    }

    public void EndTempest(int owner)
    {
        if (!_tempests.Remove(owner, out var t)) return;
        if (t.projectileIndex >= 0 && t.projectileIndex < Main.maxProjectiles)
        {
            Projectile pr = Main.projectile[t.projectileIndex];
            if (pr.active && pr.owner == owner && pr.type == ProjectileID.Tempest)
                pr.Kill();
        }
    }

    public void Update(long now)
    {
        for (int i = _scheduled.Count - 1; i >= 0; i--)
        {
            if (now < _scheduled[i].at) continue;
            var run = _scheduled[i].run;
            _scheduled.RemoveAt(i);
            run();
        }
        foreach (int owner in _tempests.Where(x => now >= x.Value.expires).Select(x => x.Key).ToList())
            EndTempest(owner);
    }

    public void Clear()
    {
        foreach (int owner in _tempests.Keys.ToList()) EndTempest(owner);
        _scheduled.Clear();
    }

    public float Jitter(float range) => (float)(_rng.NextDouble() * 2 - 1) * range;
}
