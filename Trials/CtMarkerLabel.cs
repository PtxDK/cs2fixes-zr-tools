using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private static CPointWorldText? CreateCtLabel(CtStep step, int index)
    {
        var label = Utilities.CreateEntityByName<CPointWorldText>("point_worldtext");
        if (label == null)
            return null;
        label.MessageText = $"CT #{index + 1} {step.Action} {CtLabels.Clock(step)}";
        label.Enabled = true;
        label.Fullbright = true;
        label.DrawBackground = false;
        label.FontName = "Arial";
        label.FontSize = 32;
        label.WorldUnitsPerPx = .25f;
        label.Color = CtMarker;
        label.JustifyHorizontal =
            PointWorldTextJustifyHorizontal_t.POINT_WORLD_TEXT_JUSTIFY_HORIZONTAL_CENTER;
        label.ReorientMode = PointWorldTextReorientMode_t.POINT_WORLD_TEXT_REORIENT_AROUND_UP;
        label.Teleport(new Vector(step.X, step.Y, step.Z + 32), UprightLabelAngles(), null);
        label.DispatchSpawn();
        return label;
    }
}
