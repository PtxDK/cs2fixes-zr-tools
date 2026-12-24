using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private string CtDraftFolder(string map) =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(CtFile())!, "recordings", map));

    private IEnumerable<string> CtDraftFiles()
    {
        var dir = CtDraftFolder(Server.MapName);
        return Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "*.json").OrderByDescending(Path.GetFileName)
            : Array.Empty<string>();
    }

    private static List<CtStep> ReadCtDraft(string file)
    {
        var steps = JsonSerializer.Deserialize<List<CtStep>>(File.ReadAllText(file), RouteJson);
        if (steps == null || steps.Count > 256 || steps.Any(s => s == null || !s.Valid))
            throw new InvalidOperationException("Invalid CT recording.");
        return steps;
    }

    private void VerifyCtSnapshot(CtCapture? run, CtStep[] snapshot)
    {
        if (run == null)
        {
            if (
                CtSteps().SequenceEqual(snapshot)
                && (
                    !File.Exists(CtFile())
                        ? snapshot.Length == 0
                        : ReadCtDraft(CtFile()).SequenceEqual(snapshot)
                )
            )
                return;
        }
        else if (
            run.Map == Server.MapName
            && run.Complete
            && run.Steps.SequenceEqual(snapshot)
            && (run.File == null || File.Exists(run.File) && ReadCtDraft(run.File).SequenceEqual(snapshot))
        )
            return;
        throw new InvalidOperationException("Markers changed. Reopen the editor.");
    }

    private void OpenCtDraft(CCSPlayerController p, string file, bool showMenu = true)
    {
        if (captures.TryGetValue(p.SteamID, out var running) && !running.Complete)
            throw new InvalidOperationException("Finish or cancel recording first.");
        if (!CtDraftFiles().Contains(file))
            throw new InvalidOperationException("Reopen saved recordings.");
        var run = new CtCapture(p.SteamID, Server.MapName)
        {
            Complete = true,
            File = file,
            Truncated = file.EndsWith(".truncated.json"),
        };
        run.Steps.AddRange(ReadCtDraft(file));
        captures[p.SteamID] = run;
        if (showMenu)
            api!.OpenMenu(CaptureMenu(p), p);
    }

    private object SavedCtMenu(CCSPlayerController p)
    {
        var menu = api!.CreateMenuWithBack("Saved CT recordings (UTC)", "zr_tools", p);
        var files = CtDraftFiles().ToArray();
        if (files.Length == 0)
            api.AddMenuOption(menu, "No recordings on this map", _ => { }, true);
        foreach (var file in files)
            api.AddMenuOption(
                menu,
                Path.GetFileNameWithoutExtension(file).Split('-') is [var date, var time, ..]
                    ? $"{date} {time}"
                    : Path.GetFileName(file),
                a => EditSafe(a, () => OpenCtDraft(a, file))
            );
        api.AddMenuOption(menu, "Back to CT Marker Editor", a =>
        {
            if (CanManage(a))
                api.OpenMenu(CtMenu(a), a);
        });
        return menu;
    }

    private object CancelCtMenu(CCSPlayerController p, CtCapture? run, string? latest)
    {
        var map = Server.MapName;
        var menu = api!.CreateMenuWithBack("Cancel CT recording?", "zr_tools", p);
        if (latest != null)
            api.AddMenuOption(
                menu,
                $"{map} | {Path.GetFileName(latest)[..Math.Min(15, Path.GetFileName(latest).Length)]} UTC",
                _ => { },
                true
            );
        api.AddMenuOption(menu, "Keep recording", a =>
        {
            if (CanManage(a))
                api.OpenMenu(CaptureMenu(a), a);
        });
        api.AddMenuOption(
            menu,
            latest != null ? "Archive latest saved on this map" : "Discard current run without saving",
            a => EditSafe(a, () =>
                {
                    if (map != Server.MapName)
                        throw new InvalidOperationException("Map changed.");
                    if (latest != null)
                    {
                        if (CtDraftFiles().FirstOrDefault() != latest)
                            throw new InvalidOperationException("Latest recording changed. Reopen recorder.");
                        ArchiveCtFile(latest);
                        foreach (var item in captures.Where(kv => kv.Value.File == latest).ToArray())
                            captures.Remove(item.Key);
                    }
                    else
                    {
                        if (run == null || run.Complete || captures.GetValueOrDefault(a.SteamID) != run)
                            throw new InvalidOperationException("Recording changed.");
                        captures.Remove(a.SteamID);
                    }
                    a.PrintToChat(ChatText.AdminPrefix + "Recording cancelled. Active markers unchanged.");
                    api.OpenMenu(CaptureMenu(a), a);
                })
        );
        return menu;
    }

    private static void ArchiveCtFile(string file)
    {
        var dir = Path.Combine(Path.GetDirectoryName(file)!, "cancelled");
        Directory.CreateDirectory(dir);
        File.Move(file, Path.Combine(dir, Path.GetFileName(file)));
    }

    private object CtListMenu(CCSPlayerController p, CtCapture? run, int page)
    {
        var map = Server.MapName;
        var snapshot = (run?.Steps ?? CtSteps()).ToArray();
        var menu = api!.CreateMenuWithBack(
            run == null ? "Active CT markers" : "Saved CT markers",
            "zr_tools",
            p
        );
        void Back(CCSPlayerController a) => api.OpenMenu(run == null ? CtMenu(a) : CaptureMenu(a), a);
        void Option(string title, Action<CCSPlayerController> action) =>
            api.AddMenuOption(menu, title, a =>
                EditSafe(a, () =>
                {
                    if (map != Server.MapName || run != null && captures.GetValueOrDefault(a.SteamID) != run)
                        throw new InvalidOperationException("Reopen CT editor.");
                    VerifyCtSnapshot(run, snapshot);
                    action(a);
                })
            );
        const int count = 6;
        page = Math.Clamp(page, 0, Math.Max(0, (snapshot.Length - 1) / count));
        if (snapshot.Length == 0)
            api.AddMenuOption(menu, "No markers", _ => { }, true);
        if (page > 0)
            Option("Previous markers", a => api.OpenMenu(CtListMenu(a, run, page - 1), a));
        foreach (int i in Enumerable.Range(0, snapshot.Length).Skip(page * count).Take(count))
        {
            var step = snapshot[i];
            var time = CtLabels.Clock(step);
            var title = CtLabels.Title(step);
            Option($"#{i + 1}  {time}  {title}", a =>
            {
                var detail = api.CreateMenuWithBack($"#{i + 1} {title}", "zr_tools", a);
                api.AddMenuOption(detail, $"{time}  {CtLabels.ActionName(step.Action)}", _ => { }, true);
                if (step.Evidence is { } evidence)
                    foreach (var line in evidence.Split(" | ").Take(4))
                        api.AddMenuOption(detail, CtLabels.Clean(line, 72), _ => { }, true);
                if (step.SourceClass != null)
                    api.AddMenuOption(
                        detail,
                        CtLabels.Clean($"{step.SourceClass} {step.SourceIndex} {step.SourceName}"),
                        _ => { },
                        true
                    );
                api.AddMenuOption(
                    detail,
                    $"{step.X:F0}, {step.Y:F0}, {step.Z:F0} {step.Output}",
                    _ => { },
                    true
                );
                api.AddMenuOption(detail, "Back to list", b =>
                {
                    if (CanManage(b))
                        api.OpenMenu(CtListMenu(b, run, page), b);
                });
                void Change(string title, bool delete) =>
                    api.AddMenuOption(detail, title, b =>
                        EditSafe(b, () =>
                        {
                            if (
                                map != Server.MapName
                                || run != null && captures.GetValueOrDefault(b.SteamID) != run
                            )
                                throw new InvalidOperationException("Reopen CT editor.");
                            VerifyCtSnapshot(run, snapshot);
                            var next = CtStep.EditMarker(run?.Steps ?? CtSteps(), snapshot, i, delete);
                            string result =
                                $"CT #{i + 1} " + (delete ? "removed." : $"changed to {next[i].Action}.");
                            if (run == null)
                                SaveCt(b, next, result);
                            else
                            {
                                if (run.File == null)
                                    throw new InvalidOperationException("Recording not saved.");
                                if (next.Count == 0)
                                {
                                    ArchiveCtFile(run.File);
                                    captures.Remove(b.SteamID);
                                    b.PrintToChat(
                                        ChatText.AdminPrefix
                                            + "Last saved marker removed. Recording archived."
                                    );
                                    Back(b);
                                    return;
                                }
                                string temp = run.File + "." + Guid.NewGuid().ToString("N") + ".tmp";
                                File.WriteAllText(temp, JsonSerializer.Serialize(next, RouteJson));
                                File.Replace(
                                    temp,
                                    run.File,
                                    run.File + "." + Guid.NewGuid().ToString("N") + ".previous"
                                );
                                run.Steps.Clear();
                                run.Steps.AddRange(next);
                                b.PrintToChat(ChatText.AdminPrefix + "Saved copy only. " + result);
                            }
                            api.OpenMenu(CtListMenu(b, run, page), b);
                        })
                    );
                Change($"Change to {CtLabels.ActionName(CtStep.Next(step.Action))}", false);
                Change($"Delete {(run == null ? "active" : "saved")} marker #{i + 1}", true);
                api.OpenMenu(detail, a);
            });
        }
        if ((page + 1) * count < snapshot.Length)
            Option("Next markers", a => api.OpenMenu(CtListMenu(a, run, page + 1), a));
        Option("Back to editor", Back);
        return menu;
    }
}
