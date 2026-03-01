using System.Text.Json;
using System.Text.RegularExpressions;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;

namespace DisqtModes;

public class PluginConfig
{
    public string Language { get; set; } = "fr";
    public int TipIntervalMinutes { get; set; } = 5;
    public bool ShowWelcomeMessage { get; set; } = true;
}

public class DisqtModes : BasePlugin
{
    public override string ModuleName => "Disqt Modes";
    public override string ModuleVersion => "4.0.0";
    public override string ModuleAuthor => "Disqt";

    private PluginConfig _config = new();
    private Dictionary<string, string> _lang = new();

    private string _currentMode = "practice"; // default boot mode

    private bool _headshotOnly;
    private bool _pistolOnly;
    private bool _awpOnly;

    private readonly string[] _tipKeys = {
        "tip_headshot", "tip_pistol", "tip_awp",
        "tip_bots", "tip_help", "tip_workshop", "tip_modes"
    };
    private int _tipIndex = 0;

    public override void Load(bool hotReload)
    {
        LoadConfig();
        LoadLanguage();

        Console.WriteLine($"[DisqtModes] Loaded v{ModuleVersion} with language: {_config.Language}");

        RegisterEventHandler<EventPlayerSpawn>(OnPlayerSpawn);
        RegisterEventHandler<EventPlayerConnectFull>(OnPlayerConnect);

        AddTimer(_config.TipIntervalMinutes * 60f, BroadcastTip, TimerFlags.REPEAT);
    }

    private void LoadConfig()
    {
        var configPath = Path.Combine(ModuleDirectory, "config.json");
        if (File.Exists(configPath))
        {
            var json = File.ReadAllText(configPath);
            _config = JsonSerializer.Deserialize<PluginConfig>(json) ?? new PluginConfig();
        }
    }

    private void LoadLanguage()
    {
        var langPath = Path.Combine(ModuleDirectory, "lang", $"{_config.Language}.json");
        if (File.Exists(langPath))
        {
            var json = File.ReadAllText(langPath);
            _lang = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
        }
    }

    private string L(string key) => _lang.TryGetValue(key, out var val) ? val : key;

    private string L(string key, params (string, object)[] replacements)
    {
        var text = L(key);
        foreach (var (placeholder, value) in replacements)
            text = text.Replace($"{{{placeholder}}}", value.ToString());
        return text;
    }

    private string LC(string key, params (string, object)[] replacements)
    {
        var text = L(key, replacements);
        text = text.Replace("{on}", $"{ChatColors.Green}ON{ChatColors.Default}");
        text = text.Replace("{off}", $"{ChatColors.LightRed}OFF{ChatColors.Default}");
        text = text.Replace("{cmd_headshot}", $"{ChatColors.Gold}!headshot{ChatColors.Default}");
        text = text.Replace("{cmd_pistol}", $"{ChatColors.Gold}!pistol{ChatColors.Default}");
        text = text.Replace("{cmd_awp}", $"{ChatColors.Gold}!awp{ChatColors.Default}");
        text = text.Replace("{cmd_help}", $"{ChatColors.Gold}!help{ChatColors.Default}");
        text = text.Replace("{cmd_reset}", $"{ChatColors.Gold}!reset{ChatColors.Default}");
        text = text.Replace("{cmd_restart}", $"{ChatColors.Gold}!restart{ChatColors.Default}");
        text = text.Replace("{cmd_workshop}", $"{ChatColors.Gold}!workshop{ChatColors.Default}");
        text = text.Replace("{cmd_bot_add}", $"{ChatColors.Gold}!bot add{ChatColors.Default}");
        text = text.Replace("{cmd_bot_kick}", $"{ChatColors.Gold}!bot kick{ChatColors.Default}");
        text = text.Replace("{cmd_bot}", $"{ChatColors.Gold}!bot{ChatColors.Default}");
        text = text.Replace("{cmd_practice}", $"{ChatColors.Gold}!practice{ChatColors.Default}");
        text = text.Replace("{cmd_1v1}", $"{ChatColors.Gold}!1v1{ChatColors.Default}");
        text = text.Replace("{cmd_strafe}", $"{ChatColors.Gold}!strafe{ChatColors.Default}");
        return text;
    }

    private string ColorPrefix => $" {ChatColors.Green}{L("prefix")}{ChatColors.Default}";

    private void Broadcast(string message)
    {
        Server.PrintToChatAll($"{ColorPrefix} {message}");
    }

    private void Reply(CCSPlayerController? player, string message)
    {
        if (player != null && player.IsValid)
            player.PrintToChat($"{ColorPrefix} {message}");
        else
            Server.PrintToConsole($"[DisqtModes] {message}");
    }

    private void BroadcastTip()
    {
        var humans = Utilities.GetPlayers().Count(p => p.IsValid && !p.IsBot);
        if (humans == 0) return;

        Broadcast(LC(_tipKeys[_tipIndex]));
        _tipIndex = (_tipIndex + 1) % _tipKeys.Length;
    }

    // ========== EVENTS ==========

    private HookResult OnPlayerConnect(EventPlayerConnectFull @event, GameEventInfo info)
    {
        if (!_config.ShowWelcomeMessage) return HookResult.Continue;

        var player = @event.Userid;
        if (player == null || !player.IsValid || player.IsBot) return HookResult.Continue;

        AddTimer(2f, () => {
            if (player.IsValid)
                player.PrintToChat($"{ColorPrefix} {LC("welcome")}");
        });

        return HookResult.Continue;
    }

    private HookResult OnPlayerSpawn(EventPlayerSpawn @event, GameEventInfo info)
    {
        var player = @event.Userid;
        if (player == null || !player.IsValid) return HookResult.Continue;

        if (_pistolOnly)
            AddTimer(0.1f, () => StripPrimaryWeapon(player));

        return HookResult.Continue;
    }

    // ========== HELP ==========

    [ConsoleCommand("css_help", "Show available commands")]
    public void OnHelpCommand(CCSPlayerController? player, CommandInfo command)
    {
        Reply(player, LC("help_title"));
        Reply(player, LC("help_modes"));
        Reply(player, LC("help_modifiers"));
        Reply(player, LC("help_bots"));
        Reply(player, LC("help_workshop"));
        Reply(player, LC("help_other"));
    }

    // ========== MODE SWITCHING ==========

    [ConsoleCommand("css_1v1", "Switch to 1v1 mode")]
    public void OnArenaCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (_currentMode == "1v1")
        {
            Reply(player, LC("mode_already_active", ("mode", L("mode_1v1"))));
            return;
        }
        _currentMode = "1v1";
        ResetModifiers();
        Broadcast(LC("mode_switching", ("mode", L("mode_1v1"))));
        Server.ExecuteCommand("exec 1v1.cfg");
    }

    [ConsoleCommand("css_practice", "Switch to practice mode")]
    public void OnPracticeCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (_currentMode == "practice")
        {
            Reply(player, LC("mode_already_active", ("mode", L("mode_practice"))));
            return;
        }
        _currentMode = "practice";
        ResetModifiers();
        Broadcast(LC("mode_switching", ("mode", L("mode_practice"))));
        Server.ExecuteCommand("exec practice.cfg");
    }

    // ========== WORKSHOP ==========

    private static readonly Regex WorkshopUrlPattern = new(@"steamcommunity\.com/sharedfiles/filedetails/.*[?&]id=(\d+)", RegexOptions.Compiled);

    [ConsoleCommand("css_workshop", "Load workshop map by URL or ID")]
    [CommandHelper(minArgs: 1, usage: "<workshop URL or ID>")]
    public void OnWorkshopCommand(CCSPlayerController? player, CommandInfo command)
    {
        var input = command.GetArg(1);
        var workshopMatch = WorkshopUrlPattern.Match(input);

        string workshopId = workshopMatch.Success
            ? workshopMatch.Groups[1].Value
            : input;

        if (!Regex.IsMatch(workshopId, @"^\d+$"))
        {
            Reply(player, L("workshop_invalid"));
            return;
        }

        _currentMode = "workshop";
        Broadcast(LC("map_workshop_loading", ("id", workshopId)));
        Server.ExecuteCommand($"host_workshop_map {workshopId}");
    }

    // ========== RESET ==========

    private void ResetModifiers()
    {
        _headshotOnly = false;
        _pistolOnly = false;
        _awpOnly = false;
        Server.ExecuteCommand("mp_damage_headshot_only 0");
        Server.ExecuteCommand("mp_ct_default_primary \"weapon_m4a1\"");
        Server.ExecuteCommand("mp_t_default_primary \"weapon_ak47\"");
    }

    [ConsoleCommand("css_reset", "Reset all modifiers to off")]
    public void OnResetCommand(CCSPlayerController? player, CommandInfo command)
    {
        ResetModifiers();
        Broadcast(LC("reset_all"));
    }

    [ConsoleCommand("css_restart", "Restart the current map")]
    public void OnRestartCommand(CCSPlayerController? player, CommandInfo command)
    {
        Broadcast(LC("map_restarting"));
        Server.ExecuteCommand("mp_restartgame 1");
    }

    // ========== MODIFIERS ==========

    [ConsoleCommand("css_headshot", "Toggle headshot-only mode")]
    public void OnHeadshotCommand(CCSPlayerController? player, CommandInfo command)
    {
        _headshotOnly = !_headshotOnly;
        Server.ExecuteCommand($"mp_damage_headshot_only {(_headshotOnly ? 1 : 0)}");
        Broadcast(LC(_headshotOnly ? "modifier_headshot_on" : "modifier_headshot_off"));
    }

    [ConsoleCommand("css_pistol", "Toggle pistol-only mode")]
    public void OnPistolCommand(CCSPlayerController? player, CommandInfo command)
    {
        _pistolOnly = !_pistolOnly;
        if (_awpOnly && _pistolOnly)
        {
            _awpOnly = false;
            Broadcast(LC("modifier_awp_off"));
        }

        if (_pistolOnly)
        {
            foreach (var p in Utilities.GetPlayers().Where(p => p.IsValid && p.PawnIsAlive))
                StripPrimaryWeapon(p);
            Server.ExecuteCommand("mp_ct_default_primary \"\"");
            Server.ExecuteCommand("mp_t_default_primary \"\"");
        }
        else
        {
            Server.ExecuteCommand("mp_ct_default_primary \"weapon_m4a1\"");
            Server.ExecuteCommand("mp_t_default_primary \"weapon_ak47\"");
            foreach (var p in Utilities.GetPlayers().Where(p => p.IsValid && p.PawnIsAlive))
                SwapPrimary(p, p.TeamNum == (int)CsTeam.CounterTerrorist ? "weapon_m4a1" : "weapon_ak47");
        }
        Broadcast(LC(_pistolOnly ? "modifier_pistol_on" : "modifier_pistol_off"));
    }

    [ConsoleCommand("css_awp", "Toggle AWP-only mode")]
    public void OnAwpCommand(CCSPlayerController? player, CommandInfo command)
    {
        _awpOnly = !_awpOnly;
        if (_pistolOnly && _awpOnly)
        {
            _pistolOnly = false;
            Broadcast(LC("modifier_pistol_off"));
        }

        if (_awpOnly)
        {
            Server.ExecuteCommand("mp_ct_default_primary \"weapon_awp\"");
            Server.ExecuteCommand("mp_t_default_primary \"weapon_awp\"");
            foreach (var p in Utilities.GetPlayers().Where(p => p.IsValid && p.PawnIsAlive))
                SwapPrimary(p, "weapon_awp");
        }
        else
        {
            Server.ExecuteCommand("mp_ct_default_primary \"weapon_m4a1\"");
            Server.ExecuteCommand("mp_t_default_primary \"weapon_ak47\"");
            foreach (var p in Utilities.GetPlayers().Where(p => p.IsValid && p.PawnIsAlive))
                SwapPrimary(p, p.TeamNum == (int)CsTeam.CounterTerrorist ? "weapon_m4a1" : "weapon_ak47");
        }
        Broadcast(LC(_awpOnly ? "modifier_awp_on" : "modifier_awp_off"));
    }

    // ========== BOT COMMANDS ==========

    [ConsoleCommand("css_bot", "Bot management: add/kick")]
    [CommandHelper(minArgs: 1, usage: "<add|kick> [count] [ct|t]")]
    public void OnBotCommand(CCSPlayerController? player, CommandInfo command)
    {
        var action = command.GetArg(1).ToLower();
        switch (action)
        {
            case "add":
                int count = 1;
                string team = "";

                if (command.ArgCount > 2)
                {
                    var arg2 = command.GetArg(2).ToLower();
                    if (arg2 == "ct" || arg2 == "t")
                    {
                        team = arg2;
                    }
                    else if (int.TryParse(arg2, out int parsedCount))
                    {
                        count = Math.Clamp(parsedCount, 1, 10);
                        if (command.ArgCount > 3)
                            team = command.GetArg(3).ToLower();
                    }
                }

                Server.ExecuteCommand("bot_difficulty 5");
                for (int i = 0; i < count; i++)
                {
                    if (team == "ct")
                        Server.ExecuteCommand("bot_add_ct");
                    else if (team == "t")
                        Server.ExecuteCommand("bot_add_t");
                    else
                        Server.ExecuteCommand(i % 2 == 0 ? "bot_add_ct" : "bot_add_t");
                }
                Broadcast(L("bots_added", ("count", count)));
                break;

            case "kick":
                string kickTeam = command.ArgCount > 2 ? command.GetArg(2).ToLower() : "";
                if (kickTeam == "ct")
                    Server.ExecuteCommand("bot_kick ct");
                else if (kickTeam == "t")
                    Server.ExecuteCommand("bot_kick t");
                else
                    Server.ExecuteCommand("bot_kick");
                Broadcast(L("bots_kicked"));
                break;
        }
    }

    // ========== WEAPON HELPERS ==========

    private void SwapPrimary(CCSPlayerController player, string weaponName)
    {
        var pawn = player.PlayerPawn.Value;
        if (pawn?.WeaponServices == null) return;

        var toRemove = pawn.WeaponServices.MyWeapons
            .Select(w => w.Value)
            .Where(w => w != null && w.As<CCSWeaponBase>().VData?.GearSlot == gear_slot_t.GEAR_SLOT_RIFLE)
            .ToList();

        foreach (var weapon in toRemove)
            weapon?.Remove();

        player.GiveNamedItem(weaponName);
    }

    private void StripPrimaryWeapon(CCSPlayerController player)
    {
        var pawn = player.PlayerPawn.Value;
        if (pawn?.WeaponServices == null) return;

        var toRemove = pawn.WeaponServices.MyWeapons
            .Select(w => w.Value)
            .Where(w => w != null && w.As<CCSWeaponBase>().VData?.GearSlot == gear_slot_t.GEAR_SLOT_RIFLE)
            .ToList();

        foreach (var weapon in toRemove)
            weapon?.Remove();
    }
}
