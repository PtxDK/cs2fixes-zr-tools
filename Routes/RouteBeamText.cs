namespace Nvm.ZRTools;

// Compact single-stroke capitals standing upright above the route point; no font/text entities.
public static class RouteBeamText
{
    private static readonly Dictionary<char, float[][]> Glyphs = new()
    {
        ['Y'] = new[]
        {
            new float[] { 0, 10, 3, 5 },
            new float[] { 6, 10, 3, 5 },
            new float[] { 3, 5, 3, 0 },
        },
        ['J'] = new[]
        {
            new float[] { 0, 10, 6, 10 },
            new float[] { 5, 10, 5, 2 },
            new float[] { 5, 2, 4, 0 },
            new float[] { 4, 0, 1, 0 },
            new float[] { 1, 0, 0, 2 },
        },
        ['M'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 3, 5 },
            new float[] { 3, 5, 6, 10 },
            new float[] { 6, 10, 6, 0 },
        },
        ['P'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 6, 10 },
            new float[] { 6, 10, 6, 5 },
            new float[] { 6, 5, 0, 5 },
        },
        ['N'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 6, 0 },
            new float[] { 6, 0, 6, 10 },
        },
        ['B'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 5, 10 },
            new float[] { 5, 10, 6, 8 },
            new float[] { 6, 8, 5, 5 },
            new float[] { 5, 5, 0, 5 },
            new float[] { 5, 5, 6, 2 },
            new float[] { 6, 2, 5, 0 },
            new float[] { 5, 0, 0, 0 },
        },
        [' '] = Array.Empty<float[]>(),
        ['D'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 4, 10 },
            new float[] { 4, 10, 6, 8 },
            new float[] { 6, 8, 6, 2 },
            new float[] { 6, 2, 4, 0 },
            new float[] { 4, 0, 0, 0 },
        },
        ['E'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 6, 10 },
            new float[] { 0, 5, 5, 5 },
            new float[] { 0, 0, 6, 0 },
        },
        ['K'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 5, 6, 10 },
            new float[] { 0, 5, 6, 0 },
        },
        ['S'] = new[]
        {
            new float[] { 6, 10, 0, 10 },
            new float[] { 0, 10, 0, 5 },
            new float[] { 0, 5, 6, 5 },
            new float[] { 6, 5, 6, 0 },
            new float[] { 6, 0, 0, 0 },
        },
        ['L'] = new[] { new float[] { 0, 10, 0, 0 }, new float[] { 0, 0, 6, 0 } },
        ['W'] = new[]
        {
            new float[] { 0, 10, 1, 0 },
            new float[] { 1, 0, 3, 6 },
            new float[] { 3, 6, 5, 0 },
            new float[] { 5, 0, 6, 10 },
        },
        ['A'] = new[]
        {
            new float[] { 0, 0, 3, 10 },
            new float[] { 3, 10, 6, 0 },
            new float[] { 1.2f, 4, 4.8f, 4 },
        },
        ['I'] = new[]
        {
            new float[] { 0, 10, 6, 10 },
            new float[] { 3, 10, 3, 0 },
            new float[] { 0, 0, 6, 0 },
        },
        ['T'] = new[] { new float[] { 0, 10, 6, 10 }, new float[] { 3, 10, 3, 0 } },
        ['C'] = new[]
        {
            new float[] { 6, 10, 0, 10 },
            new float[] { 0, 10, 0, 0 },
            new float[] { 0, 0, 6, 0 },
        },
        ['R'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 0, 10, 6, 10 },
            new float[] { 6, 10, 6, 5 },
            new float[] { 6, 5, 0, 5 },
            new float[] { 3, 5, 6, 0 },
        },
        ['O'] = new[]
        {
            new float[] { 1, 0, 0, 2 },
            new float[] { 0, 2, 0, 8 },
            new float[] { 0, 8, 1, 10 },
            new float[] { 1, 10, 5, 10 },
            new float[] { 5, 10, 6, 8 },
            new float[] { 6, 8, 6, 2 },
            new float[] { 6, 2, 5, 0 },
            new float[] { 5, 0, 1, 0 },
        },
        ['U'] = new[]
        {
            new float[] { 0, 10, 0, 2 },
            new float[] { 0, 2, 1, 0 },
            new float[] { 1, 0, 3, 0 },
            new float[] { 3, 0, 5, 0 },
            new float[] { 5, 0, 6, 2 },
            new float[] { 6, 2, 6, 10 },
        },
        ['H'] = new[]
        {
            new float[] { 0, 0, 0, 10 },
            new float[] { 6, 0, 6, 10 },
            new float[] { 0, 5, 6, 5 },
        },
    };

    public static RouteLadderMarker.Line[] Lines(string word, float x, float y, float z, float yaw)
    {
        float angle = (float.IsFinite(yaw) ? yaw : 0) * MathF.PI / 180,
            rightX = MathF.Sin(angle),
            rightY = -MathF.Cos(angle);
        var result = new List<RouteLadderMarker.Line>();
        float offset = -(word.Length * 8 - 2) / 2f;
        foreach (char letter in word)
        {
            foreach (var stroke in Glyphs[letter])
            {
                float a = (offset + stroke[0]) * 2.1f,
                    b = stroke[1] * 2.1f,
                    c = (offset + stroke[2]) * 2.1f,
                    d = stroke[3] * 2.1f;
                result.Add(
                    new(
                        x + rightX * a,
                        y + rightY * a,
                        z + 12 + b,
                        x + rightX * c,
                        y + rightY * c,
                        z + 12 + d
                    )
                );
            }
            offset += 8;
        }
        return result.ToArray();
    }
}
