using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.UserMessages;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private Dictionary<string, Dictionary<uint, (string Name, float Cap)>> mapAudioRules = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Dictionary<int, float> audioGuids = new();
    private int audioAdjusted,
        audioRejected;
    private float lastAudioLog = -100;

    private bool LoadMapAudio()
    {
        try
        {
            string path = Path.GetFullPath(
                Path.Combine(ModuleDirectory, "../../configs/plugins/ZRTools/map-audio.json")
            );
            var rules = new Dictionary<string, Dictionary<uint, (string Name, float Cap)>>(
                StringComparer.OrdinalIgnoreCase
            );
            if (File.Exists(path))
            {
                if (new FileInfo(path).Length > 262144)
                    throw new InvalidOperationException("Audio configuration is too large.");
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.GetProperty("version").GetInt32() != 1)
                    throw new InvalidOperationException("Unsupported audio config version.");
                foreach (var map in doc.RootElement.GetProperty("maps").EnumerateObject())
                {
                    if (string.IsNullOrWhiteSpace(map.Name) || rules.ContainsKey(map.Name))
                        throw new InvalidOperationException("Invalid or duplicate audio map.");
                    var entries = new Dictionary<uint, (string Name, float Cap)>();
                    foreach (var entry in map.Value.EnumerateObject())
                    {
                        float cap = entry.Value.GetSingle();
                        if (
                            string.IsNullOrWhiteSpace(entry.Name)
                            || entry.Name.Length > 256
                            || !float.IsFinite(cap)
                            || cap < 0
                            || cap > 1
                        )
                            throw new InvalidOperationException(
                                "Audio volumes must be finite values from 0 to 1."
                            );
                        foreach (string name in new[] { entry.Name, entry.Name.ToLowerInvariant() })
                        {
                            uint hash = MapAudioCodec.SoundHash(name);
                            if (
                                entries.TryGetValue(hash, out var previous)
                                && (
                                    previous.Cap != cap
                                    || !string.Equals(
                                        previous.Name,
                                        entry.Name,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                            )
                                throw new InvalidOperationException("Ambiguous sound-event hash.");
                            entries[hash] = (entry.Name, cap);
                        }
                    }
                    rules.Add(map.Name, entries);
                }
            }
            mapAudioRules = rules;
            audioGuids.Clear();
            Console.WriteLine($"[ZRMapAudio] Configuration loaded: {rules.Count} maps.");
            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine(
                "[ZRMapAudio] Invalid configuration; previous valid rules retained: " + e.Message
            );
            return false;
        }
    }

    private HookResult LimitMapAudio(UserMessage message, bool start)
    {
        float cap;
        string name;
        if (start)
        {
            if (TryFriendlyKnife(message, out uint replacement))
            {
                message.SetUInt("soundevent_hash", replacement);
                cap = .2f;
                name = "Knife.Slash (friendly)";
                friendlySwaps++;
            }
            else
            {
                if (
                    !mapAudioRules.TryGetValue(Server.MapName, out var events)
                    || !events.TryGetValue(message.ReadUInt("soundevent_hash"), out var rule)
                )
                    return HookResult.Continue;
                (name, cap) = rule;
            }
            if (message.HasField("soundevent_guid"))
            {
                int guid = message.ReadInt("soundevent_guid");
                if (audioGuids.Count >= 4096)
                    audioGuids.Remove(audioGuids.Keys.First());
                audioGuids[guid] = cap;
            }
        }
        else
        {
            if (!audioGuids.TryGetValue(message.ReadInt("soundevent_guid"), out cap))
                return HookResult.Continue;
            name = "active sound update";
        }
        byte[] original = message.HasField("packed_params")
            ? message.ReadBytes("packed_params")
            : Array.Empty<byte>();
        var limited = MapAudioCodec.Limit(original, cap);
        if (limited == null)
        {
            audioRejected++;
            if (Server.CurrentTime - lastAudioLog >= 5)
            {
                lastAudioLog = Server.CurrentTime;
                Console.WriteLine(
                    $"[ZRMapAudio] Unsupported parameter layout left unchanged: {name}; bytes={original.Length}"
                );
            }
            return HookResult.Continue;
        }
        if (!ReferenceEquals(limited, original))
        {
            message.SetBytes("packed_params", limited);
            audioAdjusted++;
            if (Server.CurrentTime - lastAudioLog >= 1)
            {
                lastAudioLog = Server.CurrentTime;
                Console.WriteLine(
                    $"[ZRMapAudio] LIMITED event={name}; cap={cap}; recipients={message.Recipients.Count}; start={start}; original_bytes={original.Length}"
                );
            }
        }
        return HookResult.Continue;
    }

    private void RegisterMapAudio()
    {
        LoadMapAudio();
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            audioAdjusted = audioRejected = 0;
            LoadMapAudio();
        });
        RegisterListener<Listeners.OnMapEnd>(audioGuids.Clear);
        HookUserMessage(208, m => LimitMapAudio(m, true));
        HookUserMessage(210, m => LimitMapAudio(m, false));
        HookUserMessage(209, m =>
        {
            audioGuids.Remove(m.ReadInt("soundevent_guid"));
            return HookResult.Continue;
        });
        AddCommand("css_zr_audio_reload", "Reload map-audio.json without restarting sounds", (p, c) =>
        {
            if (p != null && !CanManage(p))
                return;
            c.ReplyToCommand(
                LoadMapAudio()
                    ? "Map audio rules reloaded; next sound starts use them."
                    : "Audio config invalid; see server log."
            );
        });
        AddCommand("css_zr_audio_status", "Report server-side map audio limits", (p, c) =>
        {
            if (p != null && !CanManage(p))
                return;
            c.ReplyToCommand(
                $"[ZRMapAudio] map={Server.MapName}; rules={(mapAudioRules.TryGetValue(Server.MapName, out var rules) ? rules.Count : 0)}; adjusted={audioAdjusted}; rejected={audioRejected}; active={audioGuids.Count}; friendly_contacts={friendlyContacts}; friendly_swaps={friendlySwaps}; blocked_knives={blockedKnives}"
            );
        });
    }
}
