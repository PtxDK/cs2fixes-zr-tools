using System.Text.Json;
using Nvm.Routes;
using Nvm.ZRTools;

internal static class WaypointVersionTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(
            RouteMarkerSelection.Next(default) == MarkerMode.Markers
                && RouteMarkerSelection.Next(MarkerMode.Markers) == MarkerMode.Details
                && RouteMarkerSelection.Next(MarkerMode.Details) == MarkerMode.Off,
            "markers default off and cycle through plain and detailed views"
        );

        var roster = Enumerable.Range(1, 31).ToArray();
        var zombies = roster.Skip(1).ToArray();
        check(
            WaypointVerification.Complete(roster, 1, zombies, zombies),
            "30 distinct original zombies reached WIN"
        );
        check(
            !WaypointVerification.Complete(roster, 1, zombies, zombies.Take(29).Append(2))
                && !WaypointVerification.Complete(roster, 1, zombies, zombies.Take(29).Append(32))
                && !WaypointVerification.Complete(roster, 1, zombies.Append(32), zombies)
                && !WaypointVerification.Complete(roster, 31, zombies, zombies),
            "partial runs, duplicates, substitutions and CT finishes cannot verify a map"
        );

        const string legacy = """
            {"version":2,"map":"test","routes":[{"id":"main","points":[0,1]}],"points":[
              {"x":0,"y":0,"z":0,"custom":123},{"x":72,"y":0,"z":0,"win":true}]}
            """;
        var old = new WorkshopRevision("123", "18000000000000000000", 1700000000);
        var current = new WorkshopRevision("123", "12345", 1700000001);
        var draft = SavedRouteDraft.Parse(legacy, "test");
        check(
            draft.BuildGraph().FinishIndex == 1
                && draft.Points[0].MapVersion == null
                && WaypointVersion.Label(1, null) == "#1",
            "map and WIN load with no Workshop metadata"
        );
        check(
            WaypointVersion.Label(2, new(null, old)) == "#2 v20231114.221320"
                && WaypointVersion.Label(3, new(old)) == "#3 v20231114.221320"
                && WaypointVersion.Label(4, new(old with { Updated = 0 })) == "#4",
            "marker labels omit missing or invalid dates and keep known revisions"
        );
        var first = WaypointVerification.Upgrade(legacy, old)!;
        var point = SavedRouteDraft.Parse(first, "test").Points[0];
        check(
            point.MapVersion == new WaypointVersion(null, old) && first.Contains("\"custom\": 123"),
            "verify legacy points without inventing placement dates or dropping fields"
        );
        var options = SavedRouteDraft.Json;
        draft.Points[0] = point with { MapVersion = new(old), Quality = new(70, 1, 1, 0, 0, 0, []) };
        var json = JsonSerializer.Serialize(draft, options);
        var upgraded = WaypointVerification.Upgrade(json, current)!;
        var after = SavedRouteDraft.Parse(RouteDraftStorage.Normalize(upgraded, "test"), "test");
        check(
            after.Points[0].MapVersion == new WaypointVersion(old, current)
                && after.Points[0].Quality?.Score == 70
                && after.Points[1].MapVersion == new WaypointVersion(null, current)
                && after.BuildGraph().FinishIndex == 1
                && WaypointPlan.Fingerprint(draft) == WaypointPlan.Fingerprint(after),
            "newer Workshop version preserves graph, scores, placement and proposal fingerprint"
        );
        check(
            WaypointVerification.Upgrade(upgraded, old) == null
                && WaypointVerification.Upgrade(upgraded, current) == null
                && WaypointVerification.Upgrade(
                    upgraded,
                    current with
                    {
                        WorkshopId = "321",
                        Updated = 1700000002,
                    }
                ) == null,
            "no downgrade, redundant update or cross-item update"
        );
        var step = new CtStep(1, 2, 3, 4, 5, "USE", 0, Arrival: 2.5f, MapVersion: new(old));
        string actions = WaypointVerification.Upgrade(
            JsonSerializer.Serialize(new[] { step }, options),
            current
        )!;
        var ct = JsonSerializer.Deserialize<CtStep[]>(actions, options)!.Single();
        check(
            ct == (step with { MapVersion = new(old, current) })
                && WaypointVersion.Label(42, ct.MapVersion)
                    == "#42 v20231114.221321 (placed 20231114.221320)",
            "CT timing and action survive verification with both timestamps in UTC"
        );
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            TestWorkshop(temp.FullName, check, old);
        }
        finally
        {
            temp.Delete(true);
        }
    }

    private static void TestWorkshop(string root, Action<bool, string> check, WorkshopRevision old)
    {
        string plugin = Path.Combine(root, "csgo/addons/counterstrikesharp/plugins/ZRTools");
        string platform = OperatingSystem.IsWindows() ? "win64" : "linuxsteamrt64";
        string workshop = Path.Combine(root, "bin", platform, "steamapps/workshop");
        string file = Path.Combine(workshop, "appworkshop_730.acf");
        WorkshopRevision? Read() => WorkshopCatalog.ReadInstalled(plugin, "test");
        check(Read() == null, "missing Steam installation returns unknown");
        Directory.CreateDirectory(workshop);
        File.WriteAllText(file, "\"WorkshopItemsInstalled\" { \"123\" {");
        check(Read() == null, "incomplete Steam metadata returns unknown");
        const string item = """
            "123" { "manifest" "18000000000000000000" "timeupdated" "1700000000" }
            """;
        File.WriteAllText(
            file,
            "\"WorkshopItemsInstalled\" {"
                + item
                + "} \"WorkshopItemDetails\" {"
                + item.Replace("1700000000", "1800000000")
                + "}"
        );
        string package = Path.Combine(
            Directory.CreateDirectory(Path.Combine(workshop, "content/730/123")).FullName,
            "123_dir.vpk"
        );
        File.WriteAllBytes(package, [1, 2, 3]);
        check(Read() == null, "truncated VPK has no version");
        using (var tree = new MemoryStream())
        {
            tree.Write("vpk\0maps\0"u8);
            foreach (string name in new[] { "test_skybox", "test" })
            {
                tree.Write(System.Text.Encoding.UTF8.GetBytes(name + "\0"));
                tree.Write(new byte[16]);
                tree.Write([255, 255]);
            }
            tree.Write([0, 0, 0]);
            using var writer = new BinaryWriter(File.Create(package));
            writer.Write(0x55aa1234);
            writer.Write(2);
            writer.Write((int)tree.Length);
            writer.Write(new byte[16]);
            writer.Write(tree.ToArray());
        }
        check(
            Read() == old && WorkshopCatalog.Find(workshop, "tes") == null,
            "use installed manifest and exact map after the skybox"
        );
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            check(Read() == null, "locked Workshop file cannot prevent map load");
        string duplicate = Directory.CreateDirectory(Path.Combine(workshop, "content/730/456")).FullName;
        File.Copy(package, Path.Combine(duplicate, "456.vpk"));
        File.WriteAllText(file, "\"WorkshopItemsInstalled\" {" + item + item.Replace("123", "456") + "}");
        check(Read() == null, "ambiguous Workshop item returns unknown");
    }
}
