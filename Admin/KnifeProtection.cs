using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.UserMessages;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly Dictionary<int, int> friendlySources = new();
    private int friendlyContacts,
        friendlySwaps,
        blockedKnives;
    private static readonly Dictionary<uint, uint> KnifeSounds = new()
    {
        [MapAudioCodec.SoundHash("Knife.Hit")] = MapAudioCodec.SoundHash("Knife.Slash"),
        [MapAudioCodec.SoundHash("Knife.Stab")] = MapAudioCodec.SoundHash("Knife.Slash"),
        [MapAudioCodec.SoundHash("knife.hit")] = MapAudioCodec.SoundHash("knife.slash"),
        [MapAudioCodec.SoundHash("knife.stab")] = MapAudioCodec.SoundHash("knife.slash"),
    };

    private bool TryFriendlyKnife(UserMessage message, out uint replacement)
    {
        if (!KnifeSounds.TryGetValue(message.ReadUInt("soundevent_hash"), out replacement))
            return false;
        return message.HasField("source_entity_index")
            && friendlySources.TryGetValue(message.ReadInt("source_entity_index"), out int tick)
            && Server.TickCount - tick is >= 0 and <= 1;
    }

    private void RegisterKnifeProtection()
    {
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            friendlySources.Clear();
            friendlyContacts = friendlySwaps = blockedKnives = 0;
        });
        RegisterListener<Listeners.OnEntityTakeDamagePre>(
            (entity, info) =>
            {
                if (
                    (info.BitsDamageType & DamageTypes_t.DMG_SLASH) == 0
                    || entity.DesignerName != "player"
                    || info.Attacker.Value is not { IsValid: true, DesignerName: "player" } source
                    || source.Handle == entity.Handle
                )
                    return HookResult.Continue;
                var victim = entity.As<CCSPlayerPawn>();
                var attacker = source.As<CCSPlayerPawn>();
                if (
                    victim.TeamNum != 3
                    || attacker.WeaponServices?.ActiveWeapon.Value is not { IsValid: true } weapon
                    || !(
                        weapon.DesignerName.StartsWith("weapon_knife", StringComparison.Ordinal)
                        || weapon.DesignerName == "weapon_bayonet"
                    )
                )
                    return HookResult.Continue;
                if (KnifePolicy.Friendly(attacker.TeamNum, victim.TeamNum))
                {
                    friendlyContacts++;
                    friendlySources[(int)attacker.Index] = friendlySources[(int)weapon.Index] =
                        Server.TickCount;
                    return HookResult.Continue;
                }
                if (
                    attacker.TeamNum == 2
                    && victim.Controller.Value is { IsValid: true } controller
                    && KnifePolicy.Block(
                        attacker.TeamNum,
                        victim.TeamNum,
                        Protected(controller.As<CCSPlayerController>())
                    )
                )
                {
                    info.Damage = 0;
                    blockedKnives++;
                    return HookResult.Handled;
                }
                return HookResult.Continue;
            }
        );
    }
}
