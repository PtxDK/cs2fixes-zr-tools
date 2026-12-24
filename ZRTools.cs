using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Memory;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using CounterStrikeSharp.API.Modules.Utils;
using CS2_SimpleAdminApi;

namespace Nvm.ZRTools;

public sealed class ToolsConfig : BasePluginConfig
{
    public string Permission { get; set; } = "@css/zrimmunity";
    public string DefaultEnabledPermission { get; set; } = "@css/zrimmunity_default";
    public bool DefaultEnabled { get; set; } = false;
    public string AutoBotsDefaultMode { get; set; } = "route";
    public bool AutoBotsEnabled { get; set; } = false;
    public double AutoBotsPerPlayer { get; set; } = 1;
    public int AutoBotsOffset { get; set; } = -1;
    public int AutoBotsMinimum { get; set; } = 1;
    public int AutoBotsMaximum { get; set; } = 0;
    public int AutoBotsTotalPopulationLimit { get; set; } = 0;
    public int AutoInfiniteAmmoThreshold { get; set; } = 0;
    public bool PreferZombieBotsAtInitialInfection { get; set; } = true;
    public string PlayerManagementPermission { get; set; } = "@css/slay";
}

public sealed partial class ZRTools : BasePlugin, IPluginConfig<ToolsConfig>
{
    public override string ModuleName => "CS2Fixes ZR Tools";
    public override string ModuleVersion => "0.19.0";
    public override string ModuleAuthor => "PtxDK";
    public ToolsConfig Config { get; set; } = new();

    public void OnConfigParsed(ToolsConfig config)
    {
        if (
            !AutoBotPopulation.Valid(
                config.AutoBotsPerPlayer,
                config.AutoBotsOffset,
                config.AutoBotsMinimum,
                config.AutoBotsMaximum,
                config.AutoBotsTotalPopulationLimit
            )
        )
            throw new InvalidOperationException("Invalid automatic bot population settings.");
        if (config.AutoInfiniteAmmoThreshold < 0 || config.AutoInfiniteAmmoThreshold > 64)
            throw new InvalidOperationException("AutoInfiniteAmmoThreshold must be between 0 and 64.");
        if (config.AutoBotsDefaultMode is not ("route" or "configured"))
            throw new InvalidOperationException("AutoBotsDefaultMode must be route or configured.");
        Config = config;
        if (autoAmmoRegistered)
            SetAutoInfiniteAmmoThreshold(config.AutoInfiniteAmmoThreshold);
        if (autoBotsRegistered)
        {
            autoBotsMapOverride = null;
            RefreshAutoBotsDefault();
        }
    }

    private ICS2_SimpleAdminApi? api;
    private readonly ImmunityState state = new();
    private PinnedFunction? infect;
    private PinnedFunction? mother;
    private PinnedFunction? initial;
    private PinnedFunction? cure;
    private readonly List<(nint controller, byte team)> excluded = new();
    private int teamOffset;
    private int blockedInfections,
        blockedMothers,
        excludedCandidates;
    private bool ready;
    private PinnedFunction? endRound;
    private readonly DebugWinGuard debugWinGuard = new();
    private int suppressedDebugWins;

    private bool Eligible(CCSPlayerController p) =>
        p.IsValid && !p.IsBot && p.SteamID != 0 && AdminManager.PlayerHasPermissions(p, Config.Permission);

    private bool ExplicitDefault(CCSPlayerController p)
    {
        var data = AdminManager.GetPlayerAdminData(p);
        return data != null
            && data.Flags.Any(domain =>
                domain.Value.Any(flag =>
                    string.Equals(
                        flag.StartsWith('@') ? flag : "@" + domain.Key.TrimStart('@') + "/" + flag,
                        Config.DefaultEnabledPermission,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            );
    }

    private bool Protected(CCSPlayerController p) =>
        IsCtActor(p)
        || ready && state.Enabled(p.SteamID, Eligible(p), Config.DefaultEnabled || ExplicitDefault(p));

    private CCSPlayerController? Controller(nint ptr)
    {
        if (ptr == 0)
            return null;
        var p = new CCSPlayerController(ptr);
        return p.IsValid ? p : null;
    }

    public override void Load(bool hotReload)
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("This prototype supports Linux x64 only.");
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            RestoreCandidates();
            awaitingInitialInfection = true;
            spawningBot = false;
            state.ResetMap();
            blockedInfections = blockedMothers = excludedCandidates = suppressedDebugWins = 0;
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            RestoreCandidates();
            spawningBot = false;
            state.ResetMap();
        });
        RegisterEventHandler<EventRoundEnd>(
            (e, i) =>
            {
                awaitingInitialInfection = true;
                return HookResult.Continue;
            },
            HookMode.Pre
        );
        RegisterEventHandler<EventRoundPrestart>(
            (e, i) =>
            {
                awaitingInitialInfection = true;
                return HookResult.Continue;
            },
            HookMode.Pre
        );
        RegisterEventHandler<EventRoundStart>(
            (e, i) =>
            {
                Server.NextWorldUpdate(RestorePreinfectionHumanBots);
                return HookResult.Continue;
            }
        );
        RegisterEventHandler<EventPlayerSpawn>(
            (e, i) =>
            {
                if (e.Userid is { IsBot: true })
                    Server.NextWorldUpdate(RestorePreinfectionHumanBots);
                return HookResult.Continue;
            }
        );
        AddCommand(
            "css_zrimmunity",
            "Toggle infection and zombie knife immunity for this map",
            ToggleCommand
        );
        AddCommand("css_zrtools_status", "Show native hook status and your immunity", Status);
        RegisterBulletDamageTools();
        RegisterInfiniteAmmoTools();
        RegisterKnifeProtection();
        RegisterMapAudio();
        RegisterBotRespawnRecovery();
        RegisterBotSpeed();
        RegisterRoutePointCommands();
        RegisterCt();
        RegisterAutoBots(hotReload);
        RegisterRouteMarkers();

        startupTimer = AddTimer(1.0f, TryInitialize, CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT);
        Server.NextFrame(TryInitialize);
    }

    private CounterStrikeSharp.API.Modules.Timers.Timer? startupTimer;
    private bool initializationFailed,
        waitingLogged,
        unloaded;

    private void TryInitialize()
    {
        // A queued NextFrame callback can outlive a reload while the server hibernates.
        if (unloaded || initializationFailed)
            return;
        if (ready)
        {
            RegisterMenus();
            return;
        }
        var path = Path.GetFullPath(
            Path.Combine(ModuleDirectory, "../../../cs2fixes/bin/linuxsteamrt64/cs2fixes.so")
        );
        if (
            !File.ReadLines("/proc/self/maps")
                .Any(line =>
                    line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is var parts
                    && parts.Length >= 6
                    && parts[5] == path
                )
        )
        {
            if (!waitingLogged)
            {
                Console.WriteLine(
                    "[ZRTools] Waiting for CS2Fixes to load; native hooks and menus remain inactive."
                );
                waitingLogged = true;
            }
            return;
        }
        try
        {
            InitializeNative();
            RegisterMenus();
        }
        catch (Exception e)
        {
            initializationFailed = true;
            Console.WriteLine("[ZRTools] ERROR: Native initialization failed; tools remain inactive: " + e);
        }
    }

    private void InitializeNative()
    {
        var path = Path.GetFullPath(
            Path.Combine(ModuleDirectory, "../../../cs2fixes/bin/linuxsteamrt64/cs2fixes.so")
        );
        using var doc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(ModuleDirectory, "compatibility.json"))
        );
        var binary = File.ReadAllBytes(path);
        var symbols = ElfSymbols.Read(binary);
        var hash = Convert.ToHexString(SHA256.HashData(binary));
        bool verified = hash.Equals(
            doc.RootElement.GetProperty("sha256").GetString(),
            StringComparison.OrdinalIgnoreCase
        );
        if (!verified)
            Console.WriteLine(
                $"[ZRTools] WARNING: CS2Fixes differs from the verified build. Detected SHA256={hash}; verified={doc.RootElement.GetProperty("sha256").GetString()}. Resolving installed symbols; compatibility testing is recommended."
            );
        var maps = File.ReadAllLines("/proc/self/maps")
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 6 && parts[5] == path)
            .ToArray();
        if (maps.Length == 0)
            throw new InvalidOperationException("CS2Fixes is not loaded in this process.");
        var first = maps.Single(parts => Convert.ToInt64(parts[2], 16) == 0);
        nint moduleBase = (nint)Convert.ToInt64(first[0].Split('-')[0], 16);
        PinnedFunction Function(string name, params DataType[] types)
        {
            var entry = doc.RootElement.GetProperty("functions").GetProperty(name);
            string symbol = entry.GetProperty("symbol").GetString()!;
            if (!symbols.TryGetValue(symbol, out var offset))
                throw new InvalidOperationException(
                    "Required infection function symbol is missing: " + symbol
                );
            nint address = moduleBase + (nint)offset;
            if (
                !maps.Any(parts =>
                    parts[1].Contains('x')
                    && (long)address >= Convert.ToInt64(parts[0].Split('-')[0], 16)
                    && (long)address + 32 <= Convert.ToInt64(parts[0].Split('-')[1], 16)
                )
            )
                throw new InvalidOperationException("Function is not in executable memory: " + name);
            var expected = Convert.FromHexString(
                entry.GetProperty("signature").GetString()!.Replace(" ", "")
            );
            var actual = new byte[expected.Length];
            Marshal.Copy(address, actual, 0, actual.Length);
            if (verified && !actual.SequenceEqual(expected))
                Console.WriteLine(
                    "[ZRTools] WARNING: Live function entry differs from the verified original (it may already be detoured): "
                        + name
                        + ". Using the resolved symbol address."
                );
            return new PinnedFunction(address, types);
        }
        teamOffset = Schema.GetSchemaOffset("CBaseEntity", "m_iTeamNum");
        infect = Function(
            "ZR_Infect",
            DataType.DATA_TYPE_POINTER,
            DataType.DATA_TYPE_POINTER,
            DataType.DATA_TYPE_BOOL
        );
        mother = Function("ZR_InfectMotherZombie", DataType.DATA_TYPE_POINTER, DataType.DATA_TYPE_POINTER);
        initial = Function("ZR_InitialInfection");
        cure = Function("ZR_Cure", DataType.DATA_TYPE_POINTER);
        endRound = Function("ZR_EndRound", DataType.DATA_TYPE_INT);
        botSpawn = Function("ZR_OnPlayerSpawn", DataType.DATA_TYPE_POINTER);
        if (infect.Handle == 0 || mother.Handle == 0 || initial.Handle == 0 || cure.Handle == 0)
            throw new InvalidOperationException("Could not resolve every required ZR function.");
        try
        {
            infect.Hook(OnInfect, HookMode.Pre);
            mother.Hook(OnMother, HookMode.Pre);
            endRound.Hook(CheckDebugRoundEnd, HookMode.Pre);
            initial.Hook(BeforeInitial, HookMode.Pre);
            initial.Hook(AfterInitial, HookMode.Post);
            botSpawn.Hook(ZombieBotSpawn, HookMode.Pre);
            cure.Hook(PreventBotCure, HookMode.Pre);
            ready = true;
        }
        catch
        {
            Detach();
            throw;
        }
        Server.NextFrame(RegisterMenus);
        Console.WriteLine(
            "[ZRTools] Native infection hooks ready. Immunity defaults OFF unless configured explicitly."
        );
    }

    public override void OnAllPluginsLoaded(bool hotReload) => RegisterMenus();

    private void RegisterMenus()
    {
        if (!ready || api != null)
            return;
        api = ICS2_SimpleAdminApi.PluginCapability.Get();
        if (api == null)
            return;
        RegisterBulletDamageMenus();
        RegisterInfiniteAmmoMenu();
        api.RegisterMenuCategory("zr_tools", "Zombie Escape tools", "@css/generic");
        api.RegisterMenu(
            "zr_tools",
            "zr_immunity",
            "My infection immunity",
            (Func<CCSPlayerController, object>)Menu,
            Config.Permission,
            "css_zrimmunity"
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_human",
            "Make player human",
            (Func<CCSPlayerController, object>)(p => PlayerMenu(p, false)),
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_zombie",
            "Make player zombie",
            (Func<CCSPlayerController, object>)(p => PlayerMenu(p, true)),
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_markers",
            "Show / hide markers",
            (Func<CCSPlayerController, object>)(
                p =>
                {
                    if (CanManage(p))
                        ToggleRouteMarkers(p);
                    var menu = api.CreateMenuWithBack("Route markers", "zr_tools", p);
                    api.AddMenuOption(
                        menu,
                        routeViewers.Contains(p.SteamID) ? "Markers visible" : "Markers hidden",
                        _ => { },
                        true
                    );
                    return menu;
                }
            ),
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_player_markers",
            "Show / hide markers for player",
            (Func<CCSPlayerController, object>)MarkerPlayerMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_trial",
            "Run / stop bot test",
            (Func<CCSPlayerController, object>)TrialMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_ct_editor",
            "CT Marker Editor",
            (Func<CCSPlayerController, object>)CtMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_route_editor",
            "Zombie Route Editor",
            (Func<CCSPlayerController, object>)RouteEditorMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_auto_bots",
            "Automatic bot population",
            (Func<CCSPlayerController, object>)AutoBotsMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_spawn_bot",
            "Spawn zombie bot at crosshair",
            (Func<CCSPlayerController, object>)SpawnBotMenu,
            Config.PlayerManagementPermission
        );
        api.RegisterMenu(
            "zr_tools",
            "zr_kick_bot",
            "Kick bots",
            (Func<CCSPlayerController, object>)KickBotMenu,
            Config.PlayerManagementPermission
        );
        Console.WriteLine(
            "[ZRTools] Registered Zombie Route Editor and CT Marker Editor under Zombie Escape tools."
        );
    }

    private object Menu(CCSPlayerController player)
    {
        var menu = api!.CreateMenuWithBack(
            $"My infection immunity: {(Protected(player) ? "ON" : "OFF")}",
            "zr_tools",
            player
        );
        api.AddMenuOption(menu, Protected(player) ? "Disable for this map" : "Enable for this map", p =>
        {
            Toggle(p);
            api.OpenMenu(Menu(p), p);
        });
        api.AddMenuOption(menu, "Reset to configured default", p =>
        {
            state.Set(p.SteamID, Config.DefaultEnabled || ExplicitDefault(p));
            p.PrintToChat(ChatText.AdminPrefix + "Immunity reset to configured default.");
            api.OpenMenu(Menu(p), p);
        });
        return menu;
    }

    private bool CanManage(CCSPlayerController p) =>
        ready && p.IsValid && AdminManager.PlayerHasPermissions(p, Config.PlayerManagementPermission);

    private object PlayerMenu(CCSPlayerController admin, bool zombie)
    {
        var menu = api!.CreateMenuWithBack(
            zombie ? "Make player zombie" : "Make player human",
            "zr_tools",
            admin
        );
        if (!CanManage(admin))
        {
            api.AddMenuOption(menu, "You do not have permission", _ => { }, true);
            return menu;
        }
        var targets = Utilities
            .GetPlayers()
            .Where(p =>
                (zombie || !p.IsBot)
                && p.TeamNum == (zombie ? 3 : 2)
                && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
            )
            .OrderBy(p => p.PlayerName)
            .ToArray();
        if (targets.Length == 0)
            api.AddMenuOption(menu, zombie ? "No living humans" : "No living zombies", _ => { }, true);
        foreach (var target in targets)
        {
            bool immune = zombie && Protected(target);
            api.AddMenuOption(
                menu,
                target.PlayerName + (immune ? " (infection immunity ON)" : ""),
                p =>
                {
                    ChangeRole(p, target, zombie);
                    Server.NextFrame(() =>
                    {
                        if (ready && p.IsValid && api != null)
                            api.OpenMenu(PlayerMenu(p, zombie), p);
                    });
                },
                immune
                    || (
                        admin.Handle != target.Handle
                        && !target.IsBot
                        && !AdminManager.CanPlayerTarget(admin, target)
                    )
            );
        }
        return menu;
    }

    private void ChangeRole(CCSPlayerController admin, CCSPlayerController target, bool zombie)
    {
        if (!CanManage(admin))
        {
            admin.PrintToChat(ChatText.Error("You do not have permission to change players."));
            return;
        }
        if (!zombie && target.IsBot)
        {
            admin.PrintToChat(ChatText.Error("Bots must remain zombies."));
            return;
        }
        if (
            !target.IsValid
            || target.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
            || target.TeamNum != (zombie ? 3 : 2)
        )
        {
            admin.PrintToChat(ChatText.AdminError("That player is no longer an eligible living target."));
            return;
        }
        if (admin.Handle != target.Handle && !target.IsBot && !AdminManager.CanPlayerTarget(admin, target))
        {
            admin.PrintToChat(ChatText.AdminError("You cannot target that player."));
            return;
        }
        if (zombie && Protected(target))
        {
            admin.PrintToChat(
                ChatText.AdminError(
                    "That player has infection immunity ON. Disable it before making them a zombie."
                )
            );
            return;
        }
        if (zombie)
        {
            debugWinGuard.Run(() => infect!.Invoke(target.Handle, target.Handle, true));
        }
        else
        {
            debugWinGuard.Run(() => cure!.Invoke(target.Handle));
            pawn.TakesDamage = true;
        }
        admin.PrintToChat(
            $"{ChatText.AdminPrefix}{(zombie ? "Made zombie:" : "Made human:")} {ChatText.Player(target.PlayerName)}."
        );
        Console.WriteLine(
            $"[ZRTools] Admin {admin.SteamID} requested {(zombie ? "zombie" : "human")} conversion for userId={target.UserId}, steamId={target.SteamID}."
        );
    }

    private void ToggleCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null)
        {
            command.ReplyToCommand("Use this command in-game. Server status: css_zrtools_status");
            return;
        }
        Toggle(player);
    }

    private void Toggle(CCSPlayerController p)
    {
        if (!Eligible(p))
        {
            p.PrintToChat(ChatText.Error("You do not have permission to change infection immunity."));
            return;
        }
        bool value = !Protected(p);
        state.Set(p.SteamID, value);
        if (value && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 } pawn && p.TeamNum == 2)
        {
            cure!.Invoke(p.Handle);
            pawn.TakesDamage = true;
        }
        p.PrintToChat(
            $"{ChatText.AdminPrefix}Your infection immunity is {ChatText.State(value)} for this map. Map changes restore configured defaults."
        );
        Console.WriteLine(
            $"[ZRTools] {p.SteamID} set self infection immunity {(value ? "ON" : "OFF")} on {Server.MapName}."
        );
    }

    private void Status(CCSPlayerController? p, CommandInfo c)
    {
        if (p != null && !Eligible(p))
            return;
        c.ReplyToCommand(
            $"{(p == null ? "[ZRTools] " : ChatText.AdminPrefix)}ready={ready}; waiting_initial={awaitingInitialInfection}; map={Server.MapName}; blocked={blockedInfections}; mother_blocked={blockedMothers}; candidates_excluded={excludedCandidates}; pending_restore={excluded.Count}; debug_round_ends_skipped={suppressedDebugWins}; debug_conversion_active={debugWinGuard.IsActive}; menu_registered={api != null}; live_bot_teams={string.Join(',', Utilities.GetPlayers().Where(b => b.IsBot && b.PawnIsAlive).Select(b => b.TeamNum))}"
        );
        if (p == null)
            foreach (var player in Utilities.GetPlayers().Where(x => !x.IsBot))
                c.ReplyToCommand(
                    $"[ZRTools] player={player.PlayerName}; eligible={Eligible(player)}; root={AdminManager.PlayerHasPermissions(player, "@css/root")}; immunity={Protected(player)}; explicit_default={ExplicitDefault(player)}"
                );
        if (p != null)
            c.ReplyToCommand(
                $"{ChatText.AdminPrefix}self={ChatText.State(Protected(p))}; default={ChatText.State(Config.DefaultEnabled || ExplicitDefault(p))}; permission={Config.Permission}"
            );
    }

    private HookResult CheckDebugRoundEnd(DynamicHook hook)
    {
        if (!debugWinGuard.IsActive)
            return HookResult.Continue;
        suppressedDebugWins++;
        return HookResult.Handled;
    }

    private HookResult OnInfect(DynamicHook hook)
    {
        var p = Controller(hook.GetParam<nint>(1));
        if (p == null || !Protected(p))
            return HookResult.Continue;
        // The native respawn path switches team and disables damage before its delayed infection.
        // Cure restores native ZR state and the human class; ordinary knife hits need no cure.
        if (p.TeamNum == 2)
            cure!.Invoke(p.Handle);
        if (p.PlayerPawn.Value is { IsValid: true } pawn)
            pawn.TakesDamage = true;
        blockedInfections++;
        return HookResult.Handled;
    }

    private HookResult OnMother(DynamicHook hook)
    {
        var p = Controller(hook.GetParam<nint>(0));
        if (p == null || !Protected(p))
            return HookResult.Continue;
        blockedMothers++;
        return HookResult.Handled;
    }

    private int lastResetTick = -1;

    private void RestorePreinfectionHumanBots()
    {
        if (!ready || !awaitingInitialInfection || lastResetTick == Server.TickCount)
            return;
        lastResetTick = Server.TickCount;
        foreach (
            var bot in Utilities
                .GetPlayers()
                .Where(b =>
                    b.IsValid
                    && b.IsBot
                    && b.TeamNum == 2
                    && b.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
                )
        )
        {
            debugWinGuard.Run(() => cure!.Invoke(bot.Handle));
            Console.WriteLine(
                $"[ZRTools] ROUND HUMAN RESET bot={bot.PlayerName}; team_after={bot.TeamNum}; waiting_initial=True; manual={manualBots.Contains(bot.Handle)}"
            );
        }
    }

    private HookResult BeforeInitial(DynamicHook hook)
    {
        if (!ready)
            return HookResult.Continue;
        RestoreCandidates();
        // The audited native function builds candidates from controller team, then performs
        // its entire synchronous draw. Hide only that eligibility byte, without SwitchTeam,
        // pawn edits, events, or network dirtying. Restore in the matching post-hook.
        var players = Utilities.GetPlayers();
        var bots = players
            .Where(p =>
                p.IsBot
                && !IsCtActor(p)
                && p.TeamNum is 2 or 3
                && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
            )
            .ToArray();
        HashSet<nint>? selected = null;
        if (Config.PreferZombieBotsAtInitialInfection && bots.Length > 0)
        {
            var ratio = ConVar<int>.Find("zr_infect_spawn_mz_ratio");
            var minimum = ConVar<int>.Find("zr_infect_spawn_mz_min_count");
            var required = ConVar<int>.Find("zr_infect_min_count_req");
            if (ratio != null && minimum != null && required != null)
            {
                var humans = players
                    .Where(p =>
                        !p.IsBot
                        && p.TeamNum == 3
                        && !Protected(p)
                        && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
                    )
                    .ToArray();
                int population = humans.Length + bots.Length;
                int total =
                    population < required.Value
                        ? 0
                        : Math.Min(
                            population,
                            Math.Max(minimum.Value, population / Math.Max(1, ratio.Value))
                        );
                int existing = bots.Count(p => p.TeamNum == 2);
                var pendingBots = bots.Where(p => p.TeamNum == 3)
                    .OrderBy(_ => Random.Shared.Next())
                    .Take(Math.Max(0, total - existing))
                    .ToArray();
                int humanSlots = InitialInfectionPlan.HumanSlots(
                    humans.Length,
                    bots.Length,
                    ratio.Value,
                    minimum.Value,
                    required.Value
                );
                selected = pendingBots
                    .Concat(humans.OrderBy(_ => Random.Shared.Next()).Take(humanSlots))
                    .Select(p => p.Handle)
                    .ToHashSet();
                initialCvars = new[]
                {
                    (ratio, ratio.Value),
                    (minimum, minimum.Value),
                    (required, required.Value),
                };
                // Native ZR infects this exact prioritized cohort and applies its mother class/respawn rules.
                ratio.Value = 64;
                minimum.Value = selected.Count;
                required.Value = 0;
                Console.WriteLine(
                    $"[ZRTools] Initial infection bot priority: quota={total}; existing_zombies={existing}; selected_bots={pendingBots.Length}; human_slots={humanSlots}."
                );
            }
            else
                Console.WriteLine(
                    "[ZRTools] WARNING: Infection convars unavailable; preserving native selection."
                );
        }
        foreach (var p in players)
        {
            if (p.TeamNum != 3 || ((selected == null || selected.Contains(p.Handle)) && !Protected(p)))
                continue;
            nint field = p.Handle + teamOffset;
            excluded.Add((p.Handle, Marshal.ReadByte(field)));
            Marshal.WriteByte(field, 1);
            excludedCandidates++;
        }
        return HookResult.Continue;
    }

    private HookResult AfterInitial(DynamicHook hook)
    {
        if (!ready)
            return HookResult.Continue;
        RestoreCandidates();
        awaitingInitialInfection = false;
        // Bots exceeding the mother-zombie quota become ordinary zombies, never human combatants.
        var extraBots = Utilities
            .GetPlayers()
            .Where(p =>
                p.IsBot
                && !IsCtActor(p)
                && p.TeamNum == 3
                && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
            )
            .ToArray();
        // Native mother zombies already return to spawn. Ordinary extra bots must do so too.
        var spawns = Utilities
            .FindAllEntitiesByDesignerName<CBaseEntity>("info_player_counterterrorist")
            .Concat(Utilities.FindAllEntitiesByDesignerName<CBaseEntity>("info_player_terrorist"))
            .Where(p => p.IsValid && p.AbsOrigin != null && p.AbsRotation != null)
            .OrderBy(_ => Random.Shared.Next())
            .ToArray();
        for (int index = 0; index < extraBots.Length; index++)
        {
            var bot = extraBots[index];
            debugWinGuard.Run(() => infect!.Invoke(bot.Handle, bot.Handle, true));
            if (bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn || bot.TeamNum != 2)
                continue;
            if (spawns.Length == 0)
            {
                Console.WriteLine(
                    $"[ZRTools] WARNING: Cannot return infected bot {bot.PlayerName} to spawn: no map spawn entities."
                );
                continue;
            }
            var spawn = spawns[index % spawns.Length];
            pawn.Teleport(spawn.AbsOrigin!, spawn.AbsRotation!, new Vector(0, 0, 0));
            Console.WriteLine(
                $"[ZRTools] Initial infection extra bot returned to spawn: bot={bot.PlayerName}; position={pawn.AbsOrigin}; ordinary_zombie=true."
            );
        }
        return HookResult.Continue;
    }

    private (ConVar<int> cvar, int value)[]? initialCvars;

    private void RestoreCandidates()
    {
        if (initialCvars != null)
        {
            foreach (var (cvar, value) in initialCvars)
                cvar.Value = value;
            initialCvars = null;
        }
        foreach (var (ptr, team) in excluded)
            Marshal.WriteByte(ptr + teamOffset, team);
        excluded.Clear();
    }

    private void Detach()
    {
        ready = false;
        spawningBot = false;
        botSpawn?.Unhook(ZombieBotSpawn, HookMode.Pre);
        cure?.Unhook(PreventBotCure, HookMode.Pre);
        RestoreCandidates();
        infect?.Unhook(OnInfect, HookMode.Pre);
        mother?.Unhook(OnMother, HookMode.Pre);
        endRound?.Unhook(CheckDebugRoundEnd, HookMode.Pre);
        initial?.Unhook(BeforeInitial, HookMode.Pre);
        initial?.Unhook(AfterInitial, HookMode.Post);
    }

    public override void Unload(bool hotReload)
    {
        unloaded = true;
        CloseCaptures();
        StopCt();
        api?.UnregisterMenu("zr_tools", "zr_markers");
        api?.UnregisterMenu("zr_tools", "zr_player_markers");
        api?.UnregisterMenu("zr_tools", "zr_trial");
        ClearDiagnosticMarkers();
        StopAutoInfiniteAmmo();
        RestoreBotSpeed();
        RestoreInfiniteAmmo();
        api?.UnregisterMenu("fun", "zr_infinite_ammo");
        bulletDamage.Reset();
        api?.UnregisterMenu("fun", "zr_bullet_damage");
        api?.UnregisterMenu("fun", "zr_bullet_damage_all");
        api?.UnregisterMenu("zr_tools", "zr_ct_editor");
        api?.UnregisterMenu("zr_tools", "zr_route_editor");
        ClearRouteMarkers();
        routeMarkerTimer?.Kill();
        StopAutoBots(hotReload);
        startupTimer?.Kill();
        Detach();
        state.ResetMap();
        api?.UnregisterMenu("zr_tools", "zr_immunity");
        api?.UnregisterMenu("zr_tools", "zr_human");
        api?.UnregisterMenu("zr_tools", "zr_zombie");
        api?.UnregisterMenu("zr_tools", "zr_spawn_bot");
        api?.UnregisterMenu("zr_tools", "zr_kick_bot");
        api?.UnregisterMenu("zr_tools", "zr_auto_bots");
    }
}
