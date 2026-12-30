using Terraria.ID;
using TShockAPI;

namespace Triton;

public sealed partial class TritonPlugin
{
    private static readonly string[] StageNames = { "Sin raza", "Tritón", "Tritón Abisal", "Soberano de las Profundidades" };
    private static readonly string[] Active = { "burbuja", "hidro", "tibunado", "dominio" };

    private void RegisterCommands()
    {
        Add(new Command("triton.use", OnRace, _config.Comando) { AllowServer = false, HelpText = "Raza Tritón" });
        foreach (string name in Active)
        {
            string n = name;
            Add(new Command("triton.use", a => Guard(() => UseAbility(a.Player, n)), n) { AllowServer = false });
        }
        Add(new Command("triton.admin", OnAdmin, "tritonadmin") { HelpText = "Administración de Tritón" });
    }

    private void Add(Command c)
    {
        _commands.Add(c);
        Commands.ChatCommands.Add(c);
    }

    private static string Plain(string s) =>
        s.ToLowerInvariant().Replace("\u0301", "").Replace("ó", "o").Replace("á", "a");

    private void OnRace(CommandArgs args) => Guard(() =>
    {
        TSPlayer pl = args.Player;
        Profile p = ProfileOf(pl);
        if (p == null) { pl.SendErrorMessage("Inicia sesión primero (/login)."); return; }

        string sub = args.Parameters.Count > 0 ? Plain(args.Parameters[0]) : "ayuda";
        string arg = args.Parameters.Count > 1 ? Plain(args.Parameters[1]) : "";

        if (sub == "elegir")
        {
            if (arg != "triton") { pl.SendErrorMessage($"Uso: /{_config.Comando} elegir Tritón"); return; }
            if (p.Stage > 0) { pl.SendErrorMessage("Ya eres un Tritón."); return; }
            p.Stage = 1;                 // conserva nivel y XP si la abandonó antes
            _store.Save(p);
            pl.SendSuccessMessage("Ahora eres un Tritón.");
            GiveShell(pl, p);
            return;
        }
        if (sub == "ayuda")
        {
            pl.SendInfoMessage($"/{_config.Comando} elegir Tritón | info | evolucionar | atributo <poder|marea|profundidad> [n]");
            pl.SendInfoMessage("/burbuja /hidro /tibunado /dominio | caparazon | abandonar confirmar");
            return;
        }
        if (p.Stage == 0) { pl.SendErrorMessage($"Primero usa /{_config.Comando} elegir Tritón"); return; }

        switch (sub)
        {
            case "info":
                pl.SendInfoMessage($"{StageNames[p.Stage]} | Nivel {p.Level} | XP {p.Xp}/{p.XpToNext(_config)}");
                pl.SendInfoMessage($"Puntos {p.Points} | Poder {p.Power} | Marea {p.Tide} | Profundidad {p.Depth}");
                break;
            case "evolucionar":
                if (p.Stage >= 3) { pl.SendErrorMessage("Ya alcanzaste la evolución máxima."); break; }
                int need = p.Stage == 1 ? _config.NivelAbisal : _config.NivelSoberano;
                if (p.Level < need) { pl.SendErrorMessage($"Necesitas nivel {need}."); break; }
                p.Stage++;
                _store.Save(p);
                pl.SendSuccessMessage($"Has evolucionado: {StageNames[p.Stage]}.");
                break;
            case "atributo":
                Spend(pl, p, arg, args.Parameters.Count > 2 ? args.Parameters[2] : "1");
                break;
            case "caparazon":
                GiveShell(pl, p);
                break;
            case "abandonar":
                if (arg != "confirmar") { pl.SendErrorMessage($"Usa /{_config.Comando} abandonar confirmar"); break; }
                p.Stage = 0;
                _store.Save(p);
                _abilities.EndTempest(pl.Index);
                _shots.ClearOwner(pl.Index);
                _states.Remove(pl.Index);
                pl.SendSuccessMessage("Has abandonado la raza.");
                break;
            default:
                if (Active.Contains(sub)) UseAbility(pl, sub);
                else pl.SendErrorMessage($"Subcomando desconocido. /{_config.Comando} ayuda");
                break;
        }
    });

    private void GiveShell(TSPlayer pl, Profile p)
    {
        if (!_config.EntregarCaparazonDeNeptuno || p.ShellDelivered) return;
        if (!pl.InventorySlotAvailable)
        {
            pl.SendErrorMessage($"Libera un hueco y usa /{_config.Comando} caparazon.");
            return;
        }
        p.ShellDelivered = true;
        _store.Save(p);                  // se guarda antes para que no pueda duplicarse
        pl.GiveItem(ItemID.NeptunesShell, 1);
        pl.SendInfoMessage("Equipa el Caparazón de Neptuno como accesorio para transformarte en el agua.");
    }

    private void Spend(TSPlayer pl, Profile p, string attr, string amountText)
    {
        if (!int.TryParse(amountText, out int n) || n <= 0 || n > p.Points)
        {
            pl.SendErrorMessage($"Cantidad no válida. Puntos libres: {p.Points}.");
            return;
        }
        int current = attr switch { "poder" => p.Power, "marea" => p.Tide, "profundidad" => p.Depth, _ => -1 };
        if (current < 0) { pl.SendErrorMessage("Atributos: poder, marea, profundidad."); return; }
        if (current + n > 50) { pl.SendErrorMessage("Máximo 50 por atributo."); return; }
        if (attr == "poder") p.Power += n;
        else if (attr == "marea") p.Tide += n;
        else p.Depth += n;
        p.Points -= n;
        _store.Save(p);
        pl.SendSuccessMessage($"{attr}: {current + n}.");
    }

    private void UseAbility(TSPlayer pl, string name)
    {
        Profile p = ProfileOf(pl);
        if (p == null || p.Stage == 0) { pl.SendErrorMessage("No eres un Tritón (o no has iniciado sesión)."); return; }

        if (name == "dominio")
        {
            if (p.Stage < 3) { pl.SendErrorMessage("Exclusivo del Soberano de las Profundidades."); return; }
            DominionState d = StateOf(pl).Dominion;
            d.Enabled = !(d.Enabled ?? _config.Dominio.Automatico);
            pl.SendSuccessMessage(d.Enabled.Value
                ? "Dominio activado: actuará con PvP y enemigos en el radio."
                : "Dominio desactivado.");
            return;
        }
        string error = _abilities.Use(name, pl, p, _tick);
        if (error != null) pl.SendErrorMessage(error);
    }

    // /tritonadmin xp|nivel|evolucion <jugador> <valor>
    private void OnAdmin(CommandArgs args) => Guard(() =>
    {
        TSPlayer admin = args.Player;
        if (args.Parameters.Count < 3 || !int.TryParse(args.Parameters[2], out int value) || value < 0)
        {
            admin.SendErrorMessage("Uso: /tritonadmin <xp|nivel|evolucion> <jugador> <valor>");
            return;
        }
        var found = TSPlayer.FindByNameOrID(args.Parameters[1]);
        Profile p = found.Count == 1 ? ProfileOf(found[0]) : null;
        if (p == null) { admin.SendErrorMessage("Jugador no encontrado, ambiguo o sin sesión."); return; }

        switch (Plain(args.Parameters[0]))
        {
            case "xp":
                p.AddXp(value, _config);
                break;
            case "nivel":                // reinicia XP y atributos
                p.Level = Math.Clamp(value, 1, _config.NivelMaximo);
                p.Xp = 0;
                p.Points = p.Level - 1;
                p.Power = p.Tide = p.Depth = 0;
                break;
            case "evolucion":
                p.Stage = Math.Clamp(value, 0, 3);
                break;
            default:
                admin.SendErrorMessage("Acción desconocida.");
                return;
        }
        _store.Save(p);
        admin.SendSuccessMessage($"{found[0].Name}: {StageNames[p.Stage]}, nivel {p.Level}.");
    });
}
