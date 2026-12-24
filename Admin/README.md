# Admin controls

## Permissions and defaults

Immunity requires `@css/zrimmunity`. Root admins inherit access. It defaults OFF. Explicitly granting `@css/zrimmunity_default` enables an eligible admin's default. Root alone does not imply that default. Temporary changes reset on map change or plugin reload. On a new map, plugin defaults and current admin-file permissions apply. Reconnecting on the same map retains the SteamID-based choice. Reload changed admin files with `css_admins_reload`.

Role conversion, bot management and route recording require `PlayerManagementPermission` (default `@css/slay`). Navigation commands use their component's `AdminPermission`, also `@css/slay` by default. Root admins inherit these permissions. Native role conversion suppresses round termination only during the debug conversion call. Normal game win checks remain active.

| Chat | Client console / bind command | Purpose |
|---|---|---|
| `!zrimmunity` | `css_zrimmunity` | Toggle your infection immunity for this map |
| `!zrtools_status` | `css_zrtools_status` | Core hooks, permissions, immunity status |

### Knife hits

With `!zrimmunity` enabled, human admins also ignore zombie knife damage. Other damage still applies. Human teammates hitting each other with knives use a quieter swing cue (volume capped at 0.2) for matching server sound events. Check `css_zr_audio_status` for contacts, sound replacements and blocked hits.

## Managing players

Use **Admin → Zombie Escape tools** to change a player's role, toggle your own immunity or manage bots. The make-human action excludes bots. The route and CT editors require player management access. See [waypoint commands](../Routes/README.md) and [recording controls](../Trials/README.md).

## Bullet damage

**Admin > Fun > My bullet damage multiplier / All players: bullet damage multiplier** offers numeric bullet damage multipliers, with menu presets and custom chat values. Permission: `@css/cheats`, matching Fun Commands.

| Chat | Console / bind | Effect |
| --- | --- | --- |
| `!damagemultiplier 2.5` | `css_damage_multiplier 2.5` | Set your bullets to any nonnegative finite multiplier |
| `!damagemultiplier 1` | `css_damage_multiplier 1` | Restore your normal damage |
| `!damagemultiplier` | `css_damage_multiplier` | Toggle your multiplier |
| `!damagemultiplier_all 2500` | `css_damage_multiplier_all 2500` | Set all currently connected players |
| `!damagemultiplier_all 1` | `css_damage_multiplier_all 1` | Clear everyone's multiplier |
| `!damagemultiplier status` | `css_damage_multiplier status` | Show state / applied-hit count |

Default 1x. Resets on map change, disconnect or plugin/server restart. All-player grants include nonadmins and exclude later joiners. A personal restore removes that player's all-player grant. Only bullet/shotgun damage changes. Knife, grenade and fire remain normal. Damage is changed in the global entity pre-damage hook, so map hitboxes are included without issuing extra hits.

**Known boss limitation:** Dark Souls Asylum Demon uses `OnHealthChanged -> Asylum_Demon_Health_Counter -> Subtract 1`. Its 99,999,999-HP physbox is a dummy hitbox. Raw bullet scaling was confirmed live (38 -> 38,000), but does not scale that separate counter deduction. Counter-based boss support is not implemented. The counter initializes at 300, then combat setup adds 300 per CT counted by the map zone check, plus New Game bonuses. Reaching zero triggers the boss death relay. It is not the normal timer-death mechanism.

`css_damagemultiplier` and `css_damagemultiplier_all` are aliases for the console commands above.

## Server-wide ammo

Use `!infiniteammo 1` for no reload, `!infiniteammo 0` for normal ammo, or `!infiniteammo status` to inspect it. The player console accepts `css_infinite_ammo` and `css_infiniteammo`. Manual changes turn off the [automatic ammo rule](../Bots/README.md#ammo-ratio-and-mid-round-behavior).

## Server-side map sound limits

Optional `configs/plugins/ZRTools/map-audio.json` maps map names to sound-event names and absolute public-volume caps from 0 to 1. See `config-examples/map-audio.json` for the two Dark Souls metal-door events (cap 0.2. Authored volume 5.0). This handles direct brush-door sounds that do not expose the point_soundevent GUID output used by Stripper. Existing Stripper music controls remain independent. No standalone map-specific audio DLL or client settings change is required.

Recognized outgoing start messages and later updates for their GUID are limited for every recipient. Event hashes support original and lowercase names. Sound position and other well-formed packed parameters are preserved. Existing quieter volumes are never raised. Invalid packet layouts are left untouched and counted, active GUID tracking is bounded, and missing configuration disables the feature. Rules reload on map start. `css_zr_audio_reload` applies edits to subsequent sound starts without restarting the map. `css_zr_audio_status` reports rules, adjusted/rejected messages and tracked events. Runtime edits remain protected by IaC's seed-only copy.
