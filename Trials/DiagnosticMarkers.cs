using System.Drawing;
using System.Globalization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed record DiagnosticMarker(ulong Owner, CBaseEntity Entity);

    private readonly List<DiagnosticMarker> diagnosticMarkers = new();

    private void ClearDiagnosticMarkers()
    {
        foreach (var marker in diagnosticMarkers)
            if (marker.Entity.IsValid)
                marker.Entity.Remove();
        diagnosticMarkers.Clear();
    }

    private void RegisterDiagnosticMarkers()
    {
        AddCommand("css_zr_debug_mark_clear", "Server console: remove temporary diagnostic markers", (p, c) =>
        {
            if (p != null)
                return;
            ClearDiagnosticMarkers();
            c.ReplyToCommand("[ZRDebugMark] Cleared.");
        });
        AddCommand(
            "css_zr_debug_mark",
            "Server console: owner label x y z; private temporary location marker",
            (p, c) =>
            {
                if (p != null)
                    return;
                if (c.ArgCount != 6)
                {
                    c.ReplyToCommand("Usage: css_zr_debug_mark owner label x y z");
                    return;
                }
                var owner = Utilities
                    .GetPlayers()
                    .FirstOrDefault(a =>
                        a.IsValid
                        && !a.IsBot
                        && CanManage(a)
                        && (
                            a.PlayerName.Equals(c.GetArg(1), StringComparison.OrdinalIgnoreCase)
                            || a.SteamID.ToString() == c.GetArg(1)
                        )
                    );
                string label = c.GetArg(2);
                var xyz = new float[3];
                if (
                    owner == null
                    || !System.Text.RegularExpressions.Regex.IsMatch(label, "^[A-Za-z0-9_-]{1,16}$")
                    || diagnosticMarkers.Count >= 96
                )
                {
                    c.ReplyToCommand("[ZRDebugMark] Invalid owner, label or marker limit.");
                    return;
                }
                for (int i = 0; i < 3; i++)
                    if (
                        !float.TryParse(
                            c.GetArg(i + 3),
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out xyz[i]
                        )
                        || !float.IsFinite(xyz[i])
                        || Math.Abs(xyz[i]) > 100000
                    )
                    {
                        c.ReplyToCommand("[ZRDebugMark] Invalid coordinates.");
                        return;
                    }
                var created = new List<CBaseEntity>();
                float x = xyz[0],
                    y = xyz[1],
                    z = xyz[2];
                void Beam(float ax, float ay, float az, float bx, float by, float bz)
                {
                    var b = Utilities.CreateEntityByName<CBeam>("beam");
                    if (b == null)
                        return;
                    b.Render = Color.Magenta;
                    b.Width = b.EndWidth = 2;
                    b.Teleport(new Vector(ax, ay, az), new QAngle(0, 0, 0), null);
                    b.EndPos.X = bx;
                    b.EndPos.Y = by;
                    b.EndPos.Z = bz;
                    b.DispatchSpawn();
                    created.Add(b);
                }
                Beam(x, y, z + 4, x, y, z + 124);
                Beam(x - 18, y, z + 4, x + 18, y, z + 4);
                Beam(x, y - 18, z + 4, x, y + 18, z + 4);
                var text = Utilities.CreateEntityByName<CPointWorldText>("point_worldtext");
                if (text != null)
                {
                    text.MessageText = label;
                    text.FontName = "Arial";
                    text.Enabled = true;
                    text.Fullbright = true;
                    text.DrawBackground = false;
                    text.FontSize = 64;
                    text.WorldUnitsPerPx = .25f;
                    text.Color = Color.Magenta;
                    text.JustifyHorizontal =
                        PointWorldTextJustifyHorizontal_t.POINT_WORLD_TEXT_JUSTIFY_HORIZONTAL_CENTER;
                    text.ReorientMode = PointWorldTextReorientMode_t.POINT_WORLD_TEXT_REORIENT_AROUND_UP;
                    text.Teleport(new Vector(x, y, z + 132), new QAngle(0, 0, 0), null);
                    text.DispatchSpawn();
                    created.Add(text);
                }
                foreach (var entity in created)
                    diagnosticMarkers.Add(new(owner.SteamID, entity));
                AddTimer(
                    900,
                    () =>
                    {
                        foreach (var entity in created)
                        {
                            if (entity.IsValid)
                                entity.Remove();
                            diagnosticMarkers.RemoveAll(m => ReferenceEquals(m.Entity, entity));
                        }
                    },
                    TimerFlags.STOP_ON_MAPCHANGE
                );
                c.ReplyToCommand(
                    $"[ZRDebugMark] {label}; owner={owner.PlayerName}; position={x:F2},{y:F2},{z:F2}; entities={created.Count}; expires=15min"
                );
            }
        );
        RegisterListener<Listeners.CheckTransmit>(list =>
        {
            foreach (var (info, player) in list)
            foreach (var marker in diagnosticMarkers)
                if (
                    marker.Entity.IsValid
                    && (player == null || !player.IsValid || player.SteamID != marker.Owner)
                )
                    info.TransmitEntities.Remove(marker.Entity);
        });
        RegisterListener<Listeners.OnMapEnd>(ClearDiagnosticMarkers);
    }
}
