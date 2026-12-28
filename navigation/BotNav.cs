using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace BotNav;

public partial class BotNavPlugin : BasePlugin, IPluginConfig<NavigationConfig>
{
    public override string ModuleName => "ZR Tools Navigation";
    public override string ModuleVersion => "0.24.1";
    public override string ModuleAuthor => "PtxDK; BotNav by ed0ard & XBribo";
    public override string ModuleDescription => "Per-bot navigation read & control.";

    // void CCSBot::MoveTo(CCSBot* this, const Vector* pos, RouteType route).
    private const string MoveToWindowsSignature =
        "F2 0F 10 02 F2 0F 11 81 E8 02 00 00 8B 42 08 48 8D 91 E0 02 00 00 89 81 F0 02 00 00 44 89 81 F4 02 00 00 E9 ? ? ? ?";

    // Linux x64: RDI=this, RSI=pos, EDX=route; stores goal at +0x2E0 and route at +0x2EC.
    private const string MoveToLinuxSignature =
        "48 8B 06 48 89 87 E0 02 00 00 8B 46 08 48 8D B7 D8 02 00 00 89 97 EC 02 00 00 89 87 E8 02 00 00 E9 ? ? ? ?";

    // RouteType enum
    public enum RouteType
    {
        Default = 0,
        Fastest = 1,
        Safest = 2,
        Retreat = 3,
    }

    // CCSBot* (arg1), Vector* (arg2), int route (arg3). IntPtr maps to DATA_TYPE_POINTER.
    private MemoryFunctionVoid<nint, nint, int>? _moveTo;
    private bool _moveToReady;

    // Reusable Vector whose native buffer backs the pointer we pass to MoveTo.
    private readonly Vector _argVec = new(0, 0, 0);

    public override void Load(bool hotReload)
    {
        RegisterNavigationTools();
        try
        {
            _moveTo = new MemoryFunctionVoid<nint, nint, int>(
                OperatingSystem.IsLinux() ? MoveToLinuxSignature : MoveToWindowsSignature
            );
            _moveToReady = _moveTo.Handle != 0;
        }
        catch (Exception ex)
        {
            _moveToReady = false;
            Logger.LogError(
                $"[BotNav] Failed to resolve CCSBot::MoveTo signature, MoveTo disabled: {ex.Message}"
            );
        }

        // Resolve all CCSBot navigation field offsets from the live schema.
        NavMem.Resolve(Logger);
        if (_moveToReady && NavMem.Ready && Config.EnableAutomaticSavedRoutes)
            Nvm.ZRTools.BotFollowers.Active = followers;
    }

    public override void Unload(bool hotReload)
    {
        Nvm.ZRTools.BotFollowers.Active = null;
        StopJumpDemonstrations("plugin_unloaded");
        StopMovementDemonstrations("plugin_unloaded");
        automaticRouteTimer?.Kill();
        ClearSlowGuidance();
        ClearSwimming();
        ClearBreakables();
        automaticRoutes.Clear();
        EndRoute();
        ClearLadderGuidance();
        ClearCrouches();
        ClearStuckWatches();
        cornerInputs.Clear();
        cornerNotes.Clear();
        CancelJumpPulses();
    }

    // ---- Core: resolve CCSBot* and invoke MoveTo ----------------------------------

    private void InvokeMoveTo(CCSBot bot, float x, float y, float z, RouteType route)
    {
        if (!_moveToReady || _moveTo == null || bot.Handle == nint.Zero)
            return;

        // Write into the reusable Vector's native buffer, then pass its Handle as Vector*.
        _argVec.X = x;
        _argVec.Y = y;
        _argVec.Z = z;

        _moveTo.Invoke(bot.Handle, _argVec.Handle, (int)route);
    }
}
