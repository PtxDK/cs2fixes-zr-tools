namespace BotNav;

// Displacement, not commanded movement: walking into a wall must still time out.
public sealed class StuckBotWatch
{
    // A menu trial is active before its protected CT has been assigned.
    public static bool ReportOnly(bool solo, bool candidate, bool ctActive) =>
        solo || candidate || ctActive || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.Trial") is true;

    private float since = -1,
        x,
        y,
        z;
    public float Seconds { get; private set; }

    public bool Observe(
        float now,
        bool eligible,
        bool productiveAttack,
        bool queued,
        float px,
        float py,
        float pz,
        bool verticalProgress = true
    )
    {
        if (!eligible || productiveAttack || queued)
        {
            since = -1;
            Seconds = 0;
            return false;
        }
        if (
            since < 0
            || now < since
            || (px - x) * (px - x) + (py - y) * (py - y) + (verticalProgress ? (pz - z) * (pz - z) : 0)
                > 24 * 24
        )
        {
            since = now;
            x = px;
            y = py;
            z = pz;
            Seconds = 0;
            return false;
        }
        Seconds = now - since;
        if (Seconds < 20)
            return false;
        since = now;
        Seconds = 0;
        return true;
    }
}
