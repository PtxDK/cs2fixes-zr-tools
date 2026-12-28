namespace BotNav;

// Keep the recorded line while the view turns. Forward and left are projections
// of the requested world-space direction onto the new camera axes.
public readonly record struct TravelView(float Yaw, float Pitch, float Forward, float Left)
{
    public static TravelView Step(float yaw, float pitch, float desired, float move, float seconds)
    {
        float dt = Math.Clamp(seconds, 0, .1f);
        float delta = MathF.IEEERemainder(desired - yaw, 360);
        yaw = MathF.IEEERemainder(yaw + Math.Clamp(delta, -360 * dt, 360 * dt), 360);
        pitch -= Math.Clamp(pitch, -180 * dt, 180 * dt);
        var (left, forward) = MathF.SinCos((move - yaw) * MathF.PI / 180);
        return new(yaw, pitch, forward, left);
    }

    public ulong Buttons =>
        (
            Forward > .1f ? 8UL
            : Forward < -.1f ? 16UL
            : 0UL
        )
        | (
            Left > .1f ? 512UL
            : Left < -.1f ? 1024UL
            : 0UL
        );
}
