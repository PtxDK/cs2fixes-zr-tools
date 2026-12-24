namespace Nvm.ZRTools;

public static class LadderPointDetection
{
    public static bool SameFace(float dx, float dy, float dz) =>
        dx * dx + dy * dy + dz * dz <= 24.01f * 24.01f;

    public static bool IsLadder(bool hit, bool embedded, bool player, float normalZ, bool ladderSurface) =>
        hit && !embedded && !player && float.IsFinite(normalZ) && MathF.Abs(normalZ) < .95f && ladderSurface;
}
