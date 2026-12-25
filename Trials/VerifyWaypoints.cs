using System.Text.Json;
using CounterStrikeSharp.API;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed record Verification(WorkshopRevision Revision, DateTime CtModified);

    private Verification? verification;

    // Called at the 30th distinct WIN entry, before a test can stop or hand
    // off to a candidate. The existing finish tracker rejects teleport entries.
    private void VerifyWaypoints()
    {
        var start = verification;
        verification = null;
        if (
            start == null
            || trial is not { Armed: true, StartingBots: { } roster } run
            || ctActor?.UserId is not int actor
            || finish == null
            || reviewLayout is not { Candidate: null } layout
            || layout.Map != Server.MapName
            || AppDomain.CurrentDomain.GetData(CandidateKey) != null
            || !WaypointVerification.Complete(roster, actor, finishTracks.Keys, finishTimes.Keys)
        )
            return;

        try
        {
            var current = start.Revision;
            string ct = CtFile();
            if (
                current != CurrentRevision()
                || current != WorkshopCatalog.ReadInstalled(ModuleDirectory, layout.Map)
                || File.GetLastWriteTimeUtc(layout.Path) != layout.Modified
                || File.GetLastWriteTimeUtc(ct) != start.CtModified
            )
                return;
            string actions = File.ReadAllText(ct);
            if (JsonSerializer.Deserialize<List<CtStep>>(actions, RouteJson)?.SequenceEqual(ctSteps) != true)
                return;
            var route = WaypointVerification.Upgrade(File.ReadAllText(layout.Path), current);
            var steps = WaypointVerification.Upgrade(actions, current);
            if (route != null)
            {
                RouteDraftStorage.Save(layout.Path, route, layout.Map);
                reviewLayout = (layout.Map, layout.Path, File.GetLastWriteTimeUtc(layout.Path), null);
                InvalidateRouteTools();
            }
            if (steps != null)
            {
                var updated = JsonSerializer.Deserialize<List<CtStep>>(steps, RouteJson)!;
                File.WriteAllText(ct + ".tmp", steps);
                File.Move(ct + ".tmp", ct, true);
                ctSteps = updated;
                if (run.CompareCtVersion == start.CtModified)
                    run.CompareCtVersion = File.GetLastWriteTimeUtc(ct);
                routeMarkersDirty = true;
            }
            if (route != null || steps != null)
                Console.WriteLine(
                    $"[ZRCT] 30/30 WIN. Updated {layout.Map} waypoint versions to {current.Stamp()} UTC."
                );
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ZRCT] Cannot update waypoint versions: " + ex.Message);
        }
    }
}
