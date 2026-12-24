namespace BotNav;

// A recovery attempt needs continuous inactivity; real movement or ineligibility restarts the delay.
public sealed class IdleRespawnWatch
{
    private float since = -1,
        nextTry = -1,
        x,
        y,
        z;
    private int attempts;

    public static bool IsLadderSegment(int index, int length, int type, int how) =>
        index > 0 && index < length && (type is 4 or 5 || (index < length - 1 && how is 4 or 5));

    public string Status => $"since={since:F1},now-independent-next={nextTry:F1},attempts={attempts}";

    public bool Observe(float now, bool eligible, float px, float py, float pz)
    {
        if (!eligible)
        {
            since = -1;
            return false;
        }
        if (
            since < 0
            || now < since
            || (px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z) > 24 * 24
        )
        {
            since = now;
            x = px;
            y = py;
            z = pz;
            return false;
        }
        if (now - since < 10 || now < nextTry || attempts >= 2)
            return false;
        attempts++;
        nextTry = now + 60;
        since = now;
        return true;
    }
}
