using System.Text.Json;
using CounterStrikeSharp.API;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private (string Map, string Path, DateTime Modified)? reviewLayout;

    private void BeginTrialReview()
    {
        reviewLayout = null;
        if (trial == null)
            return;
        try
        {
            string map = Server.MapName;
            string path = RouteDraftPath(map);
            if (File.Exists(path))
                reviewLayout = (map, path, File.GetLastWriteTimeUtc(path));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ZRCT] Cannot snapshot route for review: " + ex.Message);
        }
    }

    private void FinishTrialReview()
    {
        if (reviewLayout is not { } layout)
            return;
        reviewLayout = null;
        if (finishTracks.Count == 0)
            return;

        // Copy values only. Never access a pawn, server API or mutable trial
        // collection from the worker. Edited layouts invalidate the trial.
        var samples = finishTracks.Values.Select(track => track.ToArray()).ToArray();
        _ = Task.Run(() =>
        {
            try
            {
                string json = File.ReadAllText(layout.Path);
                if (File.GetLastWriteTimeUtc(layout.Path) != layout.Modified)
                {
                    Console.WriteLine(
                        "[ZRCT] Waypoint review skipped because the route changed during playback."
                    );
                    return;
                }
                var draft = SavedRouteDraft.Parse(json, layout.Map);
                var review = new WaypointReview(draft.BuildGraph());
                foreach (var track in samples)
                    review.Observe(track);
                var result = review.Annotate(draft);
                var root = Path.GetDirectoryName(Path.GetDirectoryName(layout.Path))!;
                string output = Path.Combine(root, "reviews", layout.Map + ".draft.json");
                RouteDraftStorage.Save(output, JsonSerializer.Serialize(result, RouteJson), layout.Map);
                var lowest = result
                    .Points.Select((p, i) => (Id: i + 1, Grade: p.Quality!))
                    .Where(p => p.Grade.Exits + p.Grade.Blocked >= 5)
                    .OrderBy(p => p.Grade.Score)
                    .Take(5)
                    .Select(p => $"#{p.Id} {p.Grade.Score}/100");
                Console.WriteLine(
                    $"[ZRCT] Reviewed {layout.Map} in reviews/. Check {string.Join(", ", lowest)}"
                );
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ZRCT] Waypoint review failed: " + ex.Message);
            }
        });
    }
}
