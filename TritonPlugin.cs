using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;

namespace Triton;

[ApiVersion(2, 1)]
public sealed partial class TritonPlugin : TerrariaPlugin
{
    public override string Name => "Triton";
    public override string Author => "J";
    public override string Description => "Tritón - Raza Abisal";
    public override Version Version => new(0, 2, 0);

    private sealed class State
    {
        public int Account;
        public long LastUse = -1000;
        public int LastWeaponType;
        public long LastWetBuff;
        public long NextBurstTick, BurstUntil, LastTrailTick;
        public bool Wet, Dead;
        public DominionState Dominion = new();
    }

    private Config _config;
    private ProfileStore _store;
    private ProjectileService _shots;
    private Abilities _abilities;
    private Dominion _dominion;
    private Propulsion _propulsion;
    private string _dir;
    private long _tick, _lastError = -10000;
    private readonly Dictionary<int, State> _states = new();
    private readonly Dictionary<int, (int type, HashSet<int> accounts)> _participants = new();
    private readonly List<Command> _commands = new();

    public TritonPlugin(Main game) : base(game) { Order = 5; }

    public override void Initialize()
    {
        _dir = Path.Combine(TShock.SavePath, "triton");
        Directory.CreateDirectory(_dir);
        _config = Config.Load(Path.Combine(_dir, "config.json"));
        _store = new ProfileStore(Path.Combine(_dir, "triton.sqlite"));
        _shots = new ProjectileService();
        _abilities = new Abilities(() => _config, _shots);
        _dominion = new Dominion(() => _config, _shots, _abilities);
        _propulsion = new Propulsion();

        ServerApi.Hooks.GameUpdate.Register(this, OnUpdate);
        ServerApi.Hooks.ServerLeave.Register(this, OnLeave);
        ServerApi.Hooks.NpcKilled.Register(this, OnNpcKilled);
        GetDataHandlers.NPCStrike += OnNpcStrike;
        GetDataHandlers.PlayerDamage += OnPlayerDamage;
        GeneralHooks.ReloadEvent += OnReload;
        AccountHooks.AccountDelete += OnAccountDelete;
        RegisterCommands();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ServerApi.Hooks.GameUpdate.Deregister(this, OnUpdate);
            ServerApi.Hooks.ServerLeave.Deregister(this, OnLeave);
            ServerApi.Hooks.NpcKilled.Deregister(this, OnNpcKilled);
            GetDataHandlers.NPCStrike -= OnNpcStrike;
            GetDataHandlers.PlayerDamage -= OnPlayerDamage;
            GeneralHooks.ReloadEvent -= OnReload;
            AccountHooks.AccountDelete -= OnAccountDelete;
            foreach (var c in _commands) Commands.ChatCommands.Remove(c);
            _abilities?.Clear();
            _shots?.Clear();
            _store?.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------- utilidades ----------
    private Profile ProfileOf(TSPlayer p) =>
        p != null && p.Active && p.IsLoggedIn && p.Account != null
            ? _store.Get(p.Account.ID, p.Account.Name)
            : null;

    private State StateOf(TSPlayer p)
    {
        if (_states.TryGetValue(p.Index, out var s) && s.Account == p.Account.ID) return s;
        _abilities.EndTempest(p.Index);
        _shots.ClearOwner(p.Index);
        return _states[p.Index] = new State { Account = p.Account.ID };
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            if (_tick - _lastError < 600) return;   // evita inundar el log
            _lastError = _tick;
            TShock.Log.ConsoleError("[Triton] " + ex);
        }
    }

    // ---------- bucle del mundo ----------
    private void OnUpdate(EventArgs args) => Guard(() =>
    {
        _tick++;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            TSPlayer pl = TShock.Players[i];
            Profile p = ProfileOf(pl);
            if (p == null || p.Stage == 0) continue;
            State s = StateOf(pl);

            if (!Combat.Alive(pl))
            {
                if (!s.Dead)
                {
                    s.Dead = true;
                    s.Wet = false;
                    _abilities.EndTempest(i);
                    _shots.ClearOwner(i);
                }
                continue;
            }
            s.Dead = false;
            _propulsion.Update(pl, ref s.NextBurstTick, ref s.BurstUntil, ref s.LastTrailTick, _tick);
            if (pl.TPlayer.itemAnimation > 0 || pl.TPlayer.itemTime > 0)
            {
                s.LastUse = _tick;
                s.LastWeaponType = pl.SelectedItem?.type ?? 0;
            }
            if ((_tick + i) % 10 == 0) UpdateAquatic(pl, s);
            if ((_tick + i) % 15 == 0) EnsureShellEquipped(pl);
            _abilities.Auto(pl, p, _tick);
            _dominion.Update(pl, p, s.Dominion, _tick);
        }

        _abilities.Update(_tick);
        _shots.Update(_tick, Participate);

        if (_tick % 1800 == 0)
        {
            _store.Flush();
            foreach (int k in _participants.Keys.ToList())
                if (!Main.npc[k].active || Main.npc[k].type != _participants[k].type)
                    _participants.Remove(k);
        }
    });

    private void UpdateAquatic(TSPlayer pl, State s)
    {
        Player t = pl.TPlayer;
        bool any = Collision.WetCollision(t.position, t.width, t.height);
        bool wet = any && !Collision.honey && !Collision.shimmer &&
                   !Collision.LavaCollision(t.position, t.width, t.height);
        if (wet && (!s.Wet || _tick - s.LastWetBuff >= 60))
        {
            // Los buffs viajan al cliente y este los replica al resto de jugadores.
            pl.SetBuff(BuffID.Merfolk, 120, true);
            pl.SetBuff(BuffID.Gills, 120, true);
            pl.SetBuff(BuffID.Flipper, 120, true);
            s.LastWetBuff = _tick;
        }
        s.Wet = wet;
    }


    private void EnsureShellEquipped(TSPlayer pl)
    {
        if (pl?.TPlayer == null || !pl.Active) return;
        Player player = pl.TPlayer;
        bool activeChanged = EnsureShellSlot(player.armor);
        bool loadoutChanged = false;

        // Terraria 1.4.5 mantiene tres conjuntos independientes; índice 3 es el primer accesorio.
        if (player.Loadouts != null)
        {
            foreach (EquipmentLoadout loadout in player.Loadouts)
                if (loadout?.Armor != null)
                    loadoutChanged |= EnsureShellSlot(loadout.Armor);
        }

        if (activeChanged)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, pl.Index, 3);
        if (activeChanged || loadoutChanged)
            NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, pl.Index);
    }

    private static bool EnsureShellSlot(Item[] armor)
    {
        const int firstAccessorySlot = 3;
        if (armor == null || armor.Length <= firstAccessorySlot) return false;
        Item slot = armor[firstAccessorySlot];
        if (slot != null && slot.type == ItemID.NeptunesShell && slot.stack == 1) return false;
        if (slot == null) armor[firstAccessorySlot] = slot = new Item();
        slot.SetDefaults(ItemID.NeptunesShell);
        slot.stack = 1;
        return true;
    }

    // ---------- combate ----------
    private void Participate(NPC npc, int account)
    {
        int key = npc.realLife >= 0 ? npc.realLife : npc.whoAmI;
        if (key < 0 || key >= Main.maxNPCs) return;
        if (!_participants.TryGetValue(key, out var e) || e.type != Main.npc[key].type)
            _participants[key] = e = (Main.npc[key].type, new HashSet<int>());
        e.accounts.Add(account);
    }

    private void OnNpcStrike(object sender, GetDataHandlers.NPCStrikeEventArgs e) => Guard(() =>
    {
        Profile p = ProfileOf(e.Player);
        int id = e.ID;
        if (e.Handled || p == null || p.Stage == 0 || e.Damage <= 0 || id < 0 || id >= Main.maxNPCs) return;
        NPC npc = Main.npc[id];
        if (!Combat.ValidNpc(npc)) return;
        Participate(npc, p.AccountId);
        State state = StateOf(e.Player);
        Rectangle targetBox = Combat.Box(npc);
        _abilities.TryBite(e.Player, p, targetBox, e.Damage, _tick, state.LastUse, state.LastWeaponType);
        _abilities.TryTridentShark(e.Player, p, targetBox, e.Damage, _tick, state.LastUse, state.LastWeaponType);
    });

    private void OnPlayerDamage(object sender, GetDataHandlers.PlayerDamageEventArgs e) => Guard(() =>
    {
        Profile p = ProfileOf(e.Player);
        int id = e.ID;
        if (e.Handled || !e.PVP || p == null || p.Stage == 0 || id < 0 || id >= Main.maxPlayers) return;
        TSPlayer target = TShock.Players[id];
        if (!Combat.CanPvp(e.Player, target)) return;
        State state = StateOf(e.Player);
        Rectangle targetBox = Combat.Box(target.TPlayer);
        _abilities.TryBite(e.Player, p, targetBox, e.Damage, _tick, state.LastUse, state.LastWeaponType);
        _abilities.TryTridentShark(e.Player, p, targetBox, e.Damage, _tick, state.LastUse, state.LastWeaponType);
    });

    private void OnNpcKilled(NpcKilledEventArgs e) => Guard(() =>
    {
        NPC npc = e.npc;
        if (npc == null) return;
        int key = npc.realLife >= 0 ? npc.realLife : npc.whoAmI;
        if (!_participants.Remove(key, out var entry)) return;
        if (npc.friendly || npc.townNPC || npc.SpawnedFromStatue || npc.lifeMax <= 5) return;

        long xp = (long)Math.Clamp(npc.lifeMax * _config.XpPorVidaNpc, 1, _config.XpMaximaPorNpc);
        foreach (TSPlayer pl in TShock.Players)
        {
            Profile p = ProfileOf(pl);
            if (p == null || p.Stage == 0 || !entry.accounts.Contains(p.AccountId)) continue;
            if (p.AddXp(xp, _config) > 0)
                pl.SendSuccessMessage($"Tritón: nivel {p.Level}. Puntos libres: {p.Points}.");
        }
    });

    // ---------- sesión ----------
    private void OnLeave(LeaveEventArgs e) => Guard(() =>
    {
        _abilities.EndTempest(e.Who);
        _shots.ClearOwner(e.Who);
        _states.Remove(e.Who);
        _store.Flush();
    });

    private void OnAccountDelete(AccountDeleteEventArgs args) => Guard(() => _store.Delete(args.Account.ID));

    private void OnReload(ReloadEventArgs e)
    {
        try
        {
            _config = Config.Load(Path.Combine(_dir, "config.json"));
            e.Player.SendSuccessMessage("[Triton] Configuración recargada.");
        }
        catch (Exception ex)
        {
            e.Player.SendErrorMessage("[Triton] config.json inválido; se conserva la anterior.");
            TShock.Log.ConsoleError("[Triton] " + ex.Message);
        }
    }
}
