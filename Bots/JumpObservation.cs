#nullable enable
namespace Nvm.Routes;

// End only after real airtime followed by stable ground contact; sample timing is server time.
public sealed class JumpObservation
{
    public float Started { get; }
    public bool Airborne { get; private set; }
    public float LandedAt { get; private set; } = -1;

    public JumpObservation(float started)
    {
        Started = started;
    }

    public string? Sample(float now, bool grounded)
    {
        if (!grounded)
        {
            Airborne = true;
            LandedAt = -1;
        }
        else if (Airborne)
        {
            if (LandedAt < 0)
                LandedAt = now;
            if (now - LandedAt >= .2f)
                return "landed";
        }
        return now - Started >= 6 ? "timeout" : null;
    }
}
