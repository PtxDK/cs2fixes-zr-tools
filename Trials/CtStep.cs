using System.Text.Json.Serialization;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed record CtStep(
    float X,
    float Y,
    float Z,
    float Pitch,
    float Yaw,
    string Action,
    float Delay,
    float? ButtonX = null,
    float? ButtonY = null,
    float? ButtonZ = null,
    float? Arrival = null,
    string? SourceClass = null,
    string? SourceName = null,
    string? Output = null,
    uint? SourceIndex = null,
    string? Purpose = null,
    string? Evidence = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WaypointVersion? MapVersion = null
)
{
    public static List<CtStep> EditMarker(
        IReadOnlyList<CtStep> current,
        CtStep[] snapshot,
        int index,
        bool delete
    )
    {
        if (index < 0 || index >= snapshot.Length || !current.SequenceEqual(snapshot))
            throw new InvalidOperationException("Markers changed. Reopen the editor.");
        var result = current.ToList();
        if (delete)
            result.RemoveAt(index);
        else
            result[index] = result[index] with { Action = Next(result[index].Action) };
        return result;
    }

    public static bool CanStartRecording(bool? warmup) => warmup is false;

    public bool OptionalPickup(bool allow) =>
        allow && Action == "PICKUP" && Arrival.HasValue && SourceClass == "item_pickup" && Output == "pickup";

    public bool CanLandForPickup(float floorZ, float normalZ) =>
        Action == "PICKUP"
        && Arrival.HasValue
        && SourceClass == "item_pickup"
        && Z - floorZ is > 18 and <= 96
        && normalZ >= .55f;

    public bool DuplicateOf(CtStep other) =>
        Arrival is float t
        && other.Arrival is float next
        && next >= t
        && next - t < .25f
        && SourceIndex == other.SourceIndex
        && SourceClass == other.SourceClass
        && SourceName == other.SourceName
        && Action == other.Action;

    public float Due(float start, float now, float x, float y, float z) =>
        Arrival is float t ? start + t + Delay : now + SecondsFrom(x, y, z);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid =>
        (Arrival == null || Arrival >= 0 && float.IsFinite(Arrival.Value))
        && float.IsFinite(X)
        && float.IsFinite(Y)
        && float.IsFinite(Z)
        && float.IsFinite(Pitch)
        && float.IsFinite(Yaw)
        && Delay is >= 0 and <= 600
        && Action is "TOUCH" or "PICKUP" or "USE" or "HOLD";

    public bool MatchesButton(float x, float y, float z) =>
        ButtonX is float bx
        && ButtonY is float by
        && ButtonZ is float bz
        && (x - bx) * (x - bx) + (y - by) * (y - by) + (z - bz) * (z - bz) <= 32 * 32;

    public static CtStep Button(float x, float y, float z, float tx, float ty, float tz)
    {
        float dx = tx - x,
            dy = ty - y,
            dz = tz - z - 64;
        if (dx * dx + dy * dy + dz * dz > 72 * 72)
            throw new InvalidOperationException("No standing position within use range of this button.");
        return new(
            x,
            y,
            z,
            -MathF.Atan2(dz, MathF.Sqrt(dx * dx + dy * dy)) * 180 / MathF.PI,
            MathF.Atan2(dy, dx) * 180 / MathF.PI,
            "USE",
            0,
            tx,
            ty,
            tz
        );
    }

    public static bool UseCtEditor(bool button, bool ct, bool zombie) => button || ct || !zombie;

    public static string Next(string action) =>
        action switch
        {
            "TOUCH" => "PICKUP",
            "PICKUP" => "USE",
            "USE" => "HOLD",
            _ => "TOUCH",
        };

    public float SecondsFrom(float x, float y, float z) =>
        Delay + MathF.Max(.5f, MathF.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y) + (Z - z) * (Z - z)) / 250);
}

public sealed record ZombieFinish(float X, float Y, float Z, float Radius = 128, float Height = 48)
{
    public bool Contains(float x, float y, float z) =>
        Math.Abs(z - Z) <= Height && (x - X) * (x - X) + (y - Y) * (y - Y) <= Radius * Radius;
}

public readonly record struct FinishSample(float Time, float X, float Y, float Z)
{
    public bool Entered(ZombieFinish goal, FinishSample previous)
    {
        float dt = Time - previous.Time;
        if (
            dt <= 0
            || dt > 0.85f
            || !goal.Contains(X, Y, Z)
            || goal.Contains(previous.X, previous.Y, previous.Z)
        )
            return false;
        float limit = dt * 700 + 24;
        return Math.Pow(X - previous.X, 2) + Math.Pow(Y - previous.Y, 2) + Math.Pow(Z - previous.Z, 2)
            <= limit * limit;
    }
}
