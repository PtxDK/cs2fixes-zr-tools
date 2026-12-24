namespace Nvm.ZRTools;

internal static class InitialInfectionPlan
{
    public static int HumanSlots(int humans, int bots, int ratio, int minimum, int required)
    {
        int population = humans + bots;
        int total = population < required ? 0 : Math.Max(minimum, population / Math.Max(1, ratio));
        return Math.Clamp(total - bots, 0, humans);
    }
}
