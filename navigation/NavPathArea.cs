using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

// The computed path and its target points / nav areas.
public partial class BotNavPlugin
{
    private readonly record struct PathNodeSnapshot(Vector Position);

    private readonly record struct PathSnapshot(int Index, int Length, PathNodeSnapshot[] Nodes);

    private static bool TryReadPathSnapshot(CCSBot bot, out PathSnapshot snapshot, out string error)
    {
        nint botHandle = bot.Handle;
        snapshot = default;
        error = "path changed while reading";

        for (int attempt = 0; attempt < 2; attempt++)
        {
            int firstIndex = bot.PathIndex;
            int firstLength = NavMem.ReadInt(botHandle, NavMem.PathLength);
            if (!ValidatePathBounds(firstIndex, firstLength, out error))
                return false;

            if (firstLength == 0)
            {
                snapshot = new PathSnapshot(firstIndex, firstLength, Array.Empty<PathNodeSnapshot>());
                error = string.Empty;
                return true;
            }

            var nodes = new PathNodeSnapshot[firstLength];
            for (int index = 0; index < firstLength; index++)
            {
                nint element = NavMem.Elem(botHandle, index);
                Vector position = NavMem.ReadVec(element, NavMem.ElemPos);
                if (!IsFinite(position))
                {
                    error = $"node {index} contains a non-finite position";
                    return false;
                }

                nodes[index] = new PathNodeSnapshot(position);
            }

            int secondIndex = bot.PathIndex;
            int secondLength = NavMem.ReadInt(botHandle, NavMem.PathLength);
            if (firstIndex == secondIndex && firstLength == secondLength)
            {
                snapshot = new PathSnapshot(firstIndex, firstLength, nodes);
                error = string.Empty;
                return true;
            }
        }

        return false;
    }

    // Validate the active range before dereferencing path elements
    private static bool ValidatePathBounds(int index, int length, out string error)
    {
        if (length < 0 || length > NavMem.PathCount)
        {
            error = $"invalid path length {length}";
            return false;
        }

        if (length == 0)
        {
            error = string.Empty;
            return true;
        }

        if (index < 0 || index > length)
        {
            error = $"invalid path index {index} for length {length}";
            return false;
        }

        error = string.Empty;
        return true;
    }

    // Check all vector components before formatting the snapshot
    private static bool IsFinite(Vector value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
