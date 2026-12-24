using System.Buffers.Binary;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace BotNav;

public partial class BotNavPlugin
{
    private string lastNavSelection = "";

    private void RegisterCustomNavSelection()
    {
        RegisterListener<Listeners.OnMapStart>(map => SelectCustomNav(map, "map-start"));
        RegisterListener<Listeners.OnServerPrecacheResources>(_ =>
            SelectCustomNav(Server.MapName, "precache")
        );
        SelectCustomNav(Server.MapName, "plugin-load");
    }

    private void SelectCustomNav(string map, string phase)
    {
        if (
            string.IsNullOrEmpty(map)
            || map != Path.GetFileName(map)
            || map.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-')
        )
            return;
        string file = Path.GetFullPath(Path.Combine(ModuleDirectory, "../../../../maps", map + ".nav"));
        bool custom = false;
        if (File.Exists(file))
        {
            try
            {
                using var stream = File.OpenRead(file);
                Span<byte> header = stackalloc byte[8];
                custom =
                    stream.Length > 256
                    && stream.Read(header) == 8
                    && BinaryPrimitives.ReadUInt32LittleEndian(header) == 0xFEEDFACE
                    && BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) is 35 or 36;
            }
            catch (IOException e)
            {
                Console.WriteLine("[ZRNavigation] NAV unreadable: " + e.Message);
            }
        }
        var flag = ConVar<bool>.Find("nav_ignore_vpk_navdata");
        if (flag == null)
        {
            Console.WriteLine("[ZRNavigation] NAV selection unavailable: engine convar missing.");
            return;
        }
        bool changed = flag.Value != custom;
        flag.Value = custom;
        string selected = map + ":" + custom;
        if (selected != lastNavSelection || changed)
        {
            Console.WriteLine(
                $"[ZRNavigation] NAV SELECT map={map}; custom={custom}; phase={phase}; file={(custom ? file : "packaged/default")}; changed={changed}"
            );
            lastNavSelection = selected;
        }
    }
}
