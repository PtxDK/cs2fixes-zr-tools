namespace BotNav;

public sealed class DirectApproachWatch
{
    private bool initialized;
    private int target;
    private float x,
        y,
        z,
        since;

    public void Reset() => initialized = false;

    public bool Observe(float now, int next, float px, float py, float pz)
    {
        if (
            !initialized
            || next != target
            || (px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z) > 24 * 24
        )
        {
            initialized = true;
            target = next;
            x = px;
            y = py;
            z = pz;
            since = now;
            return false;
        }
        return now - since >= 2;
    }
}
