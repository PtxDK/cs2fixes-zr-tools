using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private string? revisionMap;
    private Task<WorkshopRevision?>? revision;

    private void LoadWorkshopRevision(string map)
    {
        // Never block map startup, placement or bot navigation on Steam files.
        // Replacing the task on each load also discards late results from old maps.
        revisionMap = map;
        string directory = ModuleDirectory;
        revision = Task.Run(() => WorkshopCatalog.ReadInstalled(directory, map));
    }

    private WorkshopRevision? CurrentRevision()
    {
        if (revisionMap != Server.MapName)
            LoadWorkshopRevision(Server.MapName);
        return revision is { IsCompletedSuccessfully: true } ? revision.Result : null;
    }

    private WaypointVersion? CurrentPlacement() => CurrentRevision() is { } current ? new(current) : null;

    private string WorkshopStatus() =>
        CurrentRevision() is { } current
            ? $"{Server.MapName} v{current.Stamp()} UTC (Workshop {current.WorkshopId}, manifest {current.Manifest})."
            : $"{Server.MapName} Workshop revision unknown.";

    private void PrintWorkshopRevision(CCSPlayerController admin) =>
        admin.PrintToChat(ChatText.AdminPrefix + WorkshopStatus());
}
