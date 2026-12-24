using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace BotNav;

// Read only the fields needed for route recovery and diagnostics.
internal static class NavMem
{
    public static bool Ready { get; private set; }

    // Native fields relative to schema anchors.
    public static int Task;
    public static int PathLength;
    public static int PathBase;

    // --- constant intra-struct layout -------------------------------------
    public const int PathSegmentStride = 0x48;  // sizeof(Path::Segment)
    public const int PathCount         = 256;   // MAX_PATH_LENGTH
    public const int ElemPos           = 0x2C;  // Path::Segment.pos    (Vector: world goal point of this node)


    public static void Resolve(ILogger log)
    {
        try
        {
            int taskEntity = Schema.GetSchemaOffset("CCSBot", "m_taskEntity");
            int pathIndex = Schema.GetSchemaOffset("CCSBot", "m_pathIndex");
            Task       = taskEntity - sizeof(int);
            PathLength = pathIndex - 0x78;
            PathBase   = PathLength - PathCount * PathSegmentStride;

            Ready = Task > 0 && PathBase > 0;
            if (Ready)
                log.LogInformation($"[BotNav] NavMem resolved: task=0x{Task:X} pathIndex=0x{pathIndex:X} pathLen=0x{PathLength:X} pathBase=0x{PathBase:X}");
            else
                log.LogError("[BotNav] NavMem: schema returned invalid offsets; nav reads disabled.");
        }
        catch (Exception ex)
        {
            Ready = false;
            log.LogError($"[BotNav] NavMem.Resolve failed: {ex.Message}");
        }
    }

    // --- raw primitives (handle is a live in-process CCSBot*) --------------
    public static unsafe int   ReadInt  (nint h, int off) => *(int*)  (h + off);


    public static unsafe Vector ReadVec(nint h, int off)
    {
        float* p = (float*)(h + off);
        return new Vector(p[0], p[1], p[2]);
    }

    // Return the address of Path::Segment element i within m_path[]
    public static nint Elem(nint botHandle, int i) => botHandle + PathBase + i * PathSegmentStride;

}
