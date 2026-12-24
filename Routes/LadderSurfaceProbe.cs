using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly TraceOptions ladderSurfaceCollision = new()
    {
        InteractsAs = Contents.Player,
        InteractsWith = Contents.Ladder,
        InteractsExclude = Contents.Player | Contents.Npc,
    };

    private LadderPick? NearbyLadderSurface(SavedRoutePoint point, CBasePlayerPawn? pawn)
    {
        LadderPick? best = null;
        float score = float.MaxValue;
        foreach (float height in new[] { 0f, 24, -24 })
        foreach (float angle in new[] { point.Yaw, 0, 45, 90, 135, 180, 225, 270, 315 })
        {
            float rad = angle * MathF.PI / 180,
                dx = MathF.Cos(rad),
                dy = MathF.Sin(rad);
            var from = new Vector(point.X + dx * 64, point.Y + dy * 64, point.Z + height);
            var end = new Vector(point.X - dx * 8, point.Y - dy * 8, point.Z + height);
            var hit = Trace.TraceEndShape(from, end, pawn, ladderSurfaceCollision);
            if (
                !LadderPointDetection.IsLadder(
                    hit.DidHit(),
                    hit.IsAllSolid,
                    TraceEntity(hit) == "player",
                    hit.Normal.Z,
                    true
                )
            )
                continue;
            float distance = MathF.Pow(hit.EndPos.X - point.X, 2) + MathF.Pow(hit.EndPos.Y - point.Y, 2);
            if (distance > 48 * 48)
                continue;
            var visible = Trace.TraceEndShape(from, hit.EndPos, pawn, placementCollision);
            if (
                visible.DidHit()
                && Math.Pow(visible.EndPos.X - hit.EndPos.X, 2) + Math.Pow(visible.EndPos.Y - hit.EndPos.Y, 2)
                    > 24 * 24
            )
                continue;
            float facing = MathF.Atan2(-hit.Normal.Y, -hit.Normal.X) * 180 / MathF.PI;
            float delta = (facing - (point.LadderYaw ?? point.Yaw) + 540) % 360 - 180;
            float current = distance + height * height + delta * delta * .25f;
            if (current >= score)
                continue;
            score = current;
            best = new(
                new Vector(point.X, point.Y, point.Z),
                MathF.Atan2(-hit.Normal.Y, -hit.Normal.X) * 180 / MathF.PI
            );
        }
        return best;
    }

    private void SetLadderPoint(CCSPlayerController player, SavedRouteDraft draft, int node, float yaw)
    {
        string before = EditorSnapshot(draft);
        draft.Points[node] = draft.Points[node] with { Movement = "ladder", LadderYaw = yaw, Attack = null };
        CommitEditor(draft);
        string after = EditorSnapshot(draft);
        foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
        {
            cursor.Expected = after;
            cursor.History.Clear();
        }
        player.PrintToChat(ChatText.AdminPrefix + $"Point #{node + 1}: LADDER.");
    }

    private void RegisterLadderSurfaceProbe()
    {
        foreach (string command in new[] { "css_zr_route_ladder_probe", "css_zr_route_ladder_repair" })
        {
            bool repair = command.EndsWith("repair");
            AddCommand(command, "Server console: inspect or repair saved point ladder types", (p, c) =>
            {
                if (p != null)
                    return;
                if (c.ArgCount < 2)
                {
                    c.ReplyToCommand("Append saved point numbers.");
                    return;
                }
                var draft = ReadEditor();
                var pawn = Utilities
                    .GetPlayers()
                    .FirstOrDefault(a => a.IsValid && !a.IsBot)
                    ?.PlayerPawn.Value;
                var changes = new List<(int Point, float Yaw)>();
                for (int i = 1; i < c.ArgCount; i++)
                {
                    int id;
                    string token = c.GetArg(i);
                    if (token.Contains(','))
                    {
                        var parts = token.Split(',');
                        var xyz = new float[3];
                        if (parts.Length != 3)
                        {
                            c.ReplyToCommand("Invalid coordinate reference.");
                            return;
                        }
                        for (int axis = 0; axis < 3; axis++)
                            if (
                                !float.TryParse(
                                    parts[axis],
                                    System.Globalization.NumberStyles.Float,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    out xyz[axis]
                                ) || !float.IsFinite(xyz[axis])
                            )
                            {
                                c.ReplyToCommand("Invalid coordinate reference.");
                                return;
                            }
                        id =
                            draft.Points.FindIndex(v =>
                                Math.Pow(v.X - xyz[0], 2)
                                    + Math.Pow(v.Y - xyz[1], 2)
                                    + Math.Pow(v.Z - xyz[2], 2)
                                <= 1
                            ) + 1;
                    }
                    else if (!int.TryParse(token, out id))
                    {
                        c.ReplyToCommand("Invalid point number.");
                        return;
                    }
                    if (id < 1 || id > draft.Points.Count)
                    {
                        c.ReplyToCommand("Point no longer exists.");
                        return;
                    }
                    var saved = draft.Points[id - 1];
                    var graph = draft.BuildGraph();
                    var adjacent = graph
                        .Previous[id - 1]
                        .Concat(graph.Next[id - 1])
                        .Where(n =>
                            draft.Points[n].Movement == "ladder" && draft.Points[n].LadderYaw.HasValue
                        )
                        .Select(n => draft.Points[n].LadderYaw!.Value)
                        .ToArray();
                    float? knownYaw =
                        adjacent.Length > 0
                        && adjacent.All(y => Math.Abs((y - adjacent[0] + 540) % 360 - 180) < 15)
                            ? adjacent[0]
                            : null;
                    var surface = NearbyLadderSurface(
                        knownYaw.HasValue ? saved with { LadderYaw = knownYaw } : saved,
                        pawn
                    );
                    c.ReplyToCommand(
                        $"[ZRLadderSurface] point={id}; movement={saved.Movement}; position={saved.X:F2},{saved.Y:F2},{saved.Z:F2}; ladder_found={surface != null}; facing={surface?.Yaw}; repair={repair}"
                    );
                    if (surface != null && repair && saved.Movement != "ladder")
                        changes.Add((id - 1, knownYaw ?? surface.Yaw));
                }
                if (changes.Count > 0)
                {
                    string before = EditorSnapshot(draft);
                    foreach (var item in changes)
                        draft.Points[item.Point] = draft.Points[item.Point] with
                        {
                            Movement = "ladder",
                            LadderYaw = item.Yaw,
                            Attack = null,
                        };
                    CommitEditor(draft);
                    string after = EditorSnapshot(draft);
                    foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
                    {
                        cursor.Expected = after;
                        cursor.History.Clear();
                    }
                    c.ReplyToCommand(
                        $"[ZRLadderSurface] Repaired {changes.Count} points; positions and connections preserved."
                    );
                }
            });
        }
    }
}
