using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

namespace Nvm.Routes;

// Steam may already advertise a newer manifest in WorkshopItemDetails.
// Only WorkshopItemsInstalled describes the local packages.
internal static class WorkshopCatalog
{
    internal static WorkshopRevision? ReadInstalled(string directory, string map)
    {
        try
        {
            var platform = OperatingSystem.IsWindows() ? "win64" : "linuxsteamrt64";
            var root = Path.GetFullPath(
                Path.Combine(directory, "../../../../../bin", platform, "steamapps/workshop")
            );
            return Find(root, map);
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ZRTools] Workshop metadata unavailable: " + ex.Message);
            return null;
        }
    }

    internal static WorkshopRevision? Find(string root, string map)
    {
        string path = Path.Combine(root, "appworkshop_730.acf");
        if (string.IsNullOrEmpty(map) || !File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024)
            return null;
        string acf = File.ReadAllText(path);
        var installed = Regex.Match(
            acf,
            @"""WorkshopItemsInstalled""\s*\{(?<items>(?:[^{}]|\{[^{}]*\})*)\}",
            RegexOptions.IgnoreCase
        );
        WorkshopRevision? result = null;
        foreach (Match item in Regex.Matches(installed.Groups["items"].Value, @"""(\d+)""\s*\{([^{}]*)\}"))
        {
            string id = item.Groups[1].Value;
            string package = Path.Combine(root, "content", "730", id, id);
            string file = File.Exists(package + "_dir.vpk") ? package + "_dir.vpk" : package + ".vpk";
            if (!File.Exists(file) || !ContainsMap(file, map))
                continue;
            // Duplicate map names across items are ambiguous.
            string Field(string name) =>
                Regex
                    .Match(item.Groups[2].Value, $@"""{name}""\s*""(\d+)""", RegexOptions.IgnoreCase)
                    .Groups[1]
                    .Value;
            string manifest = Field("manifest");
            if (
                result != null
                || !ulong.TryParse(manifest, out var value)
                || value == 0
                || !long.TryParse(Field("timeupdated"), out var updated)
                || updated is <= 0 or > 253402300799
            )
                return null;
            result = new(id, manifest, updated);
        }
        return result;
    }

    // Read just the VPK directory, never the map payload. A skybox can precede
    // the playable entry in the maps/*.vpk list.
    private static bool ContainsMap(string path, string map)
    {
        using var file = File.OpenRead(path);
        using var reader = new BinaryReader(file);
        if (file.Length < 12 || reader.ReadUInt32() != 0x55aa1234)
            return false;
        uint version = reader.ReadUInt32(),
            size = reader.ReadUInt32();
        if (version is not (1 or 2) || size > 4 * 1024 * 1024)
            return false;
        file.Position = version == 2 ? 28 : 12;
        ReadOnlySpan<byte> tree = reader.ReadBytes((int)size);
        var start = "vpk\0maps\0"u8;
        int offset = tree.IndexOf(start);
        if (offset < 0 || (offset > 0 && tree[offset - 1] != 0))
            return false;
        tree = tree[(offset + start.Length)..];
        while (!tree.IsEmpty)
        {
            int end = tree.IndexOf((byte)0);
            if (end <= 0 || tree.Length < end + 19)
                return false;
            var entry = tree[(end + 1)..];
            int length = 18 + BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]);
            if (length > entry.Length || entry[16] != 255 || entry[17] != 255)
                return false;
            if (Encoding.UTF8.GetString(tree[..end]).Equals(map, StringComparison.OrdinalIgnoreCase))
                return true;
            tree = entry[length..];
        }
        return false;
    }
}
