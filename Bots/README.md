# Bot population and infection

Open **Admin → Zombie Escape tools** to spawn a bot at your crosshair, kick individual bots or switch automatic population on or off. With the default automatic policy, a map with at least one saved point enables bots. Actual path following needs two points.

## Adjust the population

In **Automatic bot population**, select **Add one bot** or **Remove one bot**. The server applies the change through its normal quota. With automatic bots on, the adjustment follows the player count for this map, even across rounds. You can remove the last bot. The automatic maximum and combined population cap still apply. Removing a bot releases a manual extra first. With automation off, the buttons change only the current quota.

**Use map default**, an explicit mode change or a map change resets the adjustment. The controls pause during bot tests. Wait for the roster to catch up with the target before adjusting again.

## Round start

Bots start as humans and can follow routes before the first infection. CS2Fixes selects eligible bots first, then fills any remaining mother-zombie slots with eligible humans. Other bots become regular zombies and return to spawn without increasing the mother count. The protected [trial CT](../Trials/README.md) is excluded.

Bots receive a 1.1x movement multiplier in both pre-infection and zombie states. The bounded 0.5-second reconciliation does not compound the multiplier, change humans, or overwrite active damage/map slowdowns. Unloading restores the normal multiplier. `css_zr_bot_speed_status` reports current bot multipliers.

### Manual zombie bots alongside automatic population

**Admin > Zombie Escape tools > Spawn zombie bot at crosshair** works while automatic population is enabled and from **free-fly spectator mode**, including an admin alone. Manual bots count as extras on top of the automatic target without a plugin-imposed maximum. Optional automatic bot/population limits do not remove manual extras. Engine/server slots still apply. Connected spectators count as people. Before initial infection, both manual and automatic bots start human and wait for native first infection. After that phase, manual spawns become zombies.

The engine's `bot_join_after_player` restriction is temporarily disabled while manual bots exist and restored afterward. Placement uses the route editor's camera and standing-clearance checks. Failed requests roll back quota, kicking a manual bot removes its reservation, map changes clear reservations, and the last person's departure removes unattended manual bots. Disabling automatic bots or kicking all bots retains its remove-all behavior. Manual reservations are runtime state, reset on map/server restart. Existing extra bots are adopted on core hot reload.

## Population commands and ammo settings

These are plugin console **commands**, so they can be placed in a `.cfg` executed after ZR Tools loads (for example `exec zr-tools-population.cfg`). They are not engine ConVars. The server-console spelling below is directly usable in cfg files. Player console/bind aliases and compact chat commands are listed explicitly. Queries without a value leave settings unchanged.

| Server console / cfg | Player console / bind | Chat | Values and defaults |
|---|---|---|---|
| `zr_auto_bots [0\|1\|auto\|+1\|-1]` | `css_zrautobots` | `!zrautobots` | `0` disables/removes bots. `1` enables. `auto` restores route/config default. `+1` adds one bot and `-1` removes one. No argument reports status |
| `zr_auto_bots_per_player [X]` | `css_zr_auto_bots_per_player` | `!zrautobotsperplayer` | Decimal `0..64`, default `1` |
| `zr_auto_bots_offset [X]` | `css_zr_auto_bots_offset` | `!zrautobotsoffset` | Integer `-64..64`, default `-1` |
| `zr_auto_bots_min [X]` | `css_zr_auto_bots_min` | `!zrautobotsmin` | Integer `0..64`, default `1`. Applies only while a real player is connected |
| `zr_auto_bots_max [X]` | `css_zr_auto_bots_max` | `!zrautobotsmax` | Integer `0..64`, default `0`: unlimited automatic bots |
| `zr_auto_bots_population_cap [X]` | `css_zr_auto_bots_population_cap` | `!zrautobotspopulationcap` | Integer `0..64`, default `0`: unlimited. Otherwise limits connected players + automatic bots |
| `zr_auto_infinite_ammo [X]` | `css_zr_auto_infinite_ammo` | `!zrautoinfiniteammo` | Integer `0..64`, default `0`: disabled. No argument or `status` reports current ratio and engine ammo value |

Underscored chat aliases matching the player-console commands are also available, such as `!zr_auto_infinite_ammo` and `!zr_auto_bots_per_player`. The compact forms in the table are recommended. The population commands also have compact console aliases matching chat: `css_zrautobotsperplayer`, `css_zrautobotsoffset`, `css_zrautobotsmin`, `css_zrautobotsmax`, `css_zrautobotspopulationcap`. Ammo also has `css_zrautoinfiniteammo`. Automatic population settings require the configured `PlayerManagementPermission` (default `@css/slay`). Ammo commands require `@css/cheats`. Server console is trusted.

Population calculation with connected real players:

```text
automatic = max(minimum, ceil(players * per_player + offset))
# Then apply max if nonzero, and population_cap - players if nonzero.
requested bots = automatic + manually added extras
```

Zero connected real players requests zero bots. With the defaults, 1 player requests 1 automatic bot, 3 request 2, 8 request 7 and 13 request 12. Fractional ratios round upward. An optional maximum wins over the minimum when they conflict. Manual extras have no plugin limit and are added after automatic limits. Actual server capacity can still prevent spawning.

The old automatic shape can be restored using `zr_auto_bots_population_cap 13` with the other population defaults. This only caps the automatic part, not manual extras. The obsolete JSON key `AutoBotsPopulationCap` is no longer used. Persistent startup defaults are `AutoBotsPerPlayer`, `AutoBotsOffset`, `AutoBotsMinimum`, `AutoBotsMaximum`, `AutoBotsTotalPopulationLimit`, `AutoBotsDefaultMode`, `AutoBotsEnabled`, and `AutoInfiniteAmmoThreshold` in `ZRTools.json`. See [the config example](../config-examples/ZRTools.json). Runtime commands do not write the JSON file. Restart/config reload restores those file defaults.

## Ammo ratio and mid-round behavior

`zr_auto_infinite_ammo 10` gives server-wide **no-reload ammo** (`sv_infinite_ammo 1`) when living zombies are at least ten times the number of living humans. One living human needs 10 zombies. Two need 20. Three need 30. Equality counts. Below the threshold the controller selects mode `0`, so reloads/ammo usage return. Zero living humans does not activate the rule. Thresholds `1..64` are supported. `0` disables automatic ownership and restores the previous engine value if the controller still owns it.

Here **humans** and **zombies** mean living CT/T roles, including bots in those roles. Dead players, spectators and HLTV do not count. This differs from population sizing, which counts connected real players regardless of their current role. Infection, cure, death, respawn, joins/leaves and round changes are reflected via queued event updates and a half-second reconciliation timer. There are no per-tick ratio checks. The setting is server-wide and therefore also applies to players joining later.

The ratio threshold persists across maps until changed, but plugin unload or config reload restores file defaults. On map end/unload, engine ownership is released safely. Manual `!infiniteammo 0|1`, `css_infinite_ammo 0|1`, its compact alias `css_infiniteammo`, or the Fun menu disables the automatic threshold before applying the manual choice. `!infiniteammo status` reports without disabling it. Direct engine changes while the automatic controller is enabled are reconciled back to the ratio result. Use the plugin's manual command to take control.

Example cfg (run after plugin load):

```cfg
zr_auto_bots auto
zr_auto_bots_per_player 1
zr_auto_bots_offset -1
zr_auto_bots_min 1
zr_auto_bots_max 0
zr_auto_bots_population_cap 0
zr_auto_infinite_ammo 10
```

For two automatic bots per connected player without a subtraction: set `zr_auto_bots_per_player 2` and `zr_auto_bots_offset 0`. Use `zr_auto_infinite_ammo 0` to disable the ratio feature. [The example cfg](../config-examples/zr-tools-population.cfg) leaves ammo automation off until you choose a threshold.

## Recovery commands

`css_zr_bot_stuck_status` reports the watchdog state. `css_zr_bot_stuck_recover` and `css_zr_bot_respawn` are internal server commands used to request guarded respawns. For movement troubleshooting see [navigation](../navigation/README.md).
