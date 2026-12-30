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

    private bool CoolingDown(Profile p, string name, long now, out int left)
    {
        left = 0;
        if (!_cooldowns.TryGetValue((p.AccountId, name), out long until) || now >= until)
            return false;
        left = (int)Math.Ceiling((until - now) / 60.0);
        return true;
    }

    private void StartCooldown(Profile p, string name, double seconds, long now)
    {
        double reduction = 1 - Math.Min(0.40, 0.01 * p.Tide);
        _cooldowns[(p.AccountId, name)] = now + Math.Max(1, (long)(seconds * 60 * reduction));
    }

    // ---------- Mordida del Tiburón ----------
    public bool IsSword(Item it)
    {
        if (it == null || it.damage <= 0 || _cfg().EspadasExcluidas.Contains(it.type)) return false;
        if (_cfg().EspadasExtra.Contains(it.type)) return true;
        return it.melee && !it.noMelee && it.useStyle == ItemUseStyleID.Swing &&
               it.pick == 0 && it.axe == 0 && it.hammer == 0;
    }

    public bool TryBite(TSPlayer pl, Profile p, Rectangle target, int hitDamage, long now,
                        long lastUse, int lastWeaponType)
    {
        Item it = pl.SelectedItem;
        if (!Combat.Alive(pl) || !IsSword(it) || it.type != lastWeaponType ||
            now - lastUse < 0 || now - lastUse > 20) return false;

        Vector2 c = pl.TPlayer.Center;
        var closest = new Vector2(Math.Clamp(c.X, target.Left, target.Right),
                                  Math.Clamp(c.Y, target.Top, target.Bottom));
        float reach = Math.Max(it.width, it.height) * it.scale + 80f;
        if (Vector2.Distance(c, closest) > reach) return false;

        BiteConfig b = _cfg().Mordida;
        if (CoolingDown(p, "mordida", now, out _)) return false;

        int raw = b.DanoBase + (int)(Math.Max(0, hitDamage) * b.PorcentajeDelGolpe);
        int damage = Math.Min(b.DanoMaximo, Scale(raw, p));
        Vector2 dir = Combat.Unit(new Vector2(target.Center.X, target.Center.Y) - c);
        if (!_shots.Spawn(pl, ProjectileID.MiniSharkron, c, dir * b.Velocidad,
                          damage, now, 90)) return false;
        StartCooldown(p, "mordida", b.EsperaSegundos, now);
        return true;
    }

    // ---------- Disparo automático con armas de asta/tridente ----------
    public bool IsTrident(Item it) =>
        it != null && it.damage > 0 && _cfg().ArmasTridente.Contains(it.type);

    public bool TryTridentShark(TSPlayer pl, Profile p, Rectangle target, int hitDamage,
                                long now, long lastUse, int lastWeaponType)
    {
        Item it = pl.SelectedItem;
        if (!Combat.Alive(pl) || !IsTrident(it) || it.type != lastWeaponType ||
            now - lastUse < 0 || now - lastUse > 20) return false;

        Vector2 center = pl.TPlayer.Center;
        var closest = new Vector2(Math.Clamp(center.X, target.Left, target.Right),
                                  Math.Clamp(center.Y, target.Top, target.Bottom));
        float reach = Math.Max(it.width, it.height) * it.scale + 192f;   // lanzas largas
        if (Vector2.Distance(center, closest) > reach) return false;

        BiteConfig cfg = _cfg().Mordida;
        if (CoolingDown(p, "tridente_tiburon", now, out _)) return false;

        // El disparo de tridente tiene una escala propia: no hereda el daño base
        // reducido de Mordida (15), que dejaba el proyectil en apenas 15-16 puntos.
        int raw = _cfg().DanoBaseTridente +
                  (int)(Math.Max(0, hitDamage) * _cfg().PorcentajeGolpeTridente);
        int damage = Math.Min(_cfg().DanoMaximoTridente, Scale(raw, p));
        Vector2 direction = Combat.Unit(new Vector2(target.Center.X, target.Center.Y) - center);
        // El proyectil solicitado explícitamente para el disparo de tridente es el 408.
        // Velocidad fija alta para que salga con rapidez y alcance al objetivo sin demora.
        const int tridentSharkProjectile = 408;
        const float tridentSharkSpeed = 32f;
        if (!_shots.Spawn(pl, tridentSharkProjectile, center, direction * tridentSharkSpeed,
                          damage, now, 30, pierce: true)) return false;
        StartCooldown(p, "tridente_tiburon", cfg.EsperaSegundos, now);
        return true;
    }

    // ---------- Activas ----------
    public string Use(string name, TSPlayer pl, Profile p, long now)
    {
        Config c = _cfg();
        AbilityConfig a = name switch
        {
            "burbuja" => c.Burbuja,
            "hidro" => c.Hidro,
            _ => c.Tibunado
        };
        if (!Combat.Alive(pl)) return "No puedes usar habilidades estando muerto.";
        if (p.Stage < a.Etapa) return $"Esa habilidad requiere la evolución {a.Etapa}.";
        if (CoolingDown(p, name, now, out int left)) return $"En espera: {left} s.";

        if (name == "tibunado")
        {
            if (!Tibunado(pl, p, a, now)) return "No se pudo invocar el Tibunado; inténtalo de nuevo.";
            StartCooldown(p, name, a.EsperaSegundos, now);
            return null;
        }

        Vector2 aim = Combat.AimDirection(pl, 640f);
        int type = name == "burbuja" ? ProjectileID.Bubble : ProjectileID.Typhoon;
        if (Volley(pl, p, a, type, aim, now, name == "burbuja" ? 90 : 150) == 0)
            return "No hay espacio para crear los proyectiles. Inténtalo de nuevo.";
        StartCooldown(p, name, a.EsperaSegundos, now);
        return null;
    }

    private int Volley(TSPlayer pl, Profile p, AbilityConfig a, int type, Vector2 aim,
                       long now, int life)
    {
        int spawned = 0;
        for (int i = 0; i < a.Cantidad; i++)
        {
            double angle = (i - (a.Cantidad - 1) / 2.0) * 0.18;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            var vel = new Vector2(aim.X * cos - aim.Y * sin, aim.X * sin + aim.Y * cos) * a.Velocidad;
            if (_shots.Spawn(pl, type, pl.TPlayer.Center, vel, Scale(a.Dano, p), now, life))
                spawned++;
        }
        return spawned;
    }

    // ---------- Ataques automáticos ----------
    public void Auto(TSPlayer pl, Profile p, long now)
    {
        Config c = _cfg();
        if (!c.AtaquesAutomaticos || CoolingDown(p, "auto", now, out _)) return;
        // Intervalo fijo: Marea no lo reduce.
        _cooldowns[(p.AccountId, "auto")] = now + c.TicksAutomaticos();

        Entity target = Combat.AutoTarget(pl, c.RangoAutomaticoPixeles);
        if (target == null) return;
        Vector2 aim = Combat.Unit(target.Center - pl.TPlayer.Center);

        if (p.Stage >= c.Burbuja.Etapa)
            Volley(pl, p, c.Burbuja, ProjectileID.Bubble, aim, now, 90);
        if (p.Stage >= c.Hidro.Etapa)
            Volley(pl, p, c.Hidro, ProjectileID.Typhoon, aim, now, 90);

        // El Tempest ya dispara solo mientras existe: aquí solo se invoca cuando está listo.
        if (p.Stage >= c.Tibunado.Etapa && !CoolingDown(p, "tibunado", now, out _) &&
            Tibunado(pl, p, c.Tibunado, now))
            StartCooldown(p, "tibunado", c.Tibunado.EsperaSegundos, now);
    }

    // ---------- Tibunado: Tempest nativo, propiedad del jugador ----------
    private bool Tibunado(TSPlayer pl, Profile p, AbilityConfig a, long now)
    {
        EndTempest(pl.Index);
        int damage = Math.Min(150, Scale(a.Dano, p));
        Vector2 pos = pl.TPlayer.Center;
        int i = Projectile.NewProjectile(Projectile.GetNoneSource(), pos.X, pos.Y - 48f, 0f, 0f,
                                         ProjectileID.Tempest, damage, 2f, pl.Index);
        if (i < 0 || i >= Main.maxProjectiles || !Main.projectile[i].active) return false;
        Main.projectile[i].originalDamage = damage;
        Main.projectile[i].netUpdate = true;
        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, i);

        int ticks = (int)(a.DuracionSegundos * 60 * (1 + Math.Min(0.50, 0.01 * p.Depth)));
        int projectileIndex = i;
        long token = ++_tempestToken;
        _tempests[pl.Index] = (projectileIndex, token, now + ticks);

        _scheduled.Add((now + 10, () =>
        {
            if (_tempests.TryGetValue(pl.Index, out var t) && t.projectileIndex == projectileIndex &&
                t.token == token && pl.Account != null && pl.Account.ID == p.AccountId)
                pl.SetBuff(BuffID.SharknadoMinion, ticks, true);
        }));
        return true;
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
        _cooldowns.Clear();
    }

    public float Jitter(float range) => (float)(_rng.NextDouble() * 2 - 1) * range;
}
