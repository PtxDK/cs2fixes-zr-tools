# CS2Fixes ZR Tools

CounterStrikeSharp tools for CS2Fixes Zombie Reborn: admin infection immunity, round-preserving role conversion, zombie-only bot spawning, saved route points, and obstacle recovery.

## Install

Download **ZRTools-linux-x64.zip** from [Releases](https://github.com/PtxDK/cs2fixes-zr-tools/releases), verify `SHA256SUMS`, and extract into `game/csgo`. The ZIP installs two components:

- `addons/counterstrikesharp/plugins/ZRTools`: ZR permissions, immunity, role conversion, bot spawn/kick menu, route recording.
- `addons/counterstrikesharp/plugins/ZRToolsNavigation`: native MoveTo routing and automatic zombie obstacle recovery, derived from [CS2-Bot-Nav](https://github.com/ed0ard/CS2-Bot-Nav).

Requires Linux x64, CounterStrikeSharp with .NET 10, CS2-SimpleAdmin API, and CS2Fixes with Zombie Reborn enabled. API assemblies and server configuration are not bundled into plugin directories. Navigation requires a usable NAV mesh; waypoint coordinates cannot replace one. Install this package only on ZR servers.

## Build locally or on GitHub

Every push and pull request runs [Build ZR Tools](https://github.com/PtxDK/cs2fixes-zr-tools/actions/workflows/build.yml) on a clean GitHub-hosted Linux worker. You can also use **Actions > Build ZR Tools > Run workflow**. Download the run artifact and unpack it to get `ZRTools-linux-x64.zip` and `SHA256SUMS`. Builds do not publish releases or deploy to a game server.

For local development install Python 3.10+ and the .NET 10 SDK. Run from the repository root.

```sh
python tools/build.py --fast
python tools/build.py
```

The first command compiles both plugins incrementally into `bin/Release/net10.0` and `navigation/bin/Release/net10.0`. The second also runs the state tests and writes the release ZIP and checksums to `artifacts/`. Set `DOTNET_EXE` to the SDK executable if it is outside PATH.

The first build downloads pinned public CounterStrikeSharp and SimpleAdmin archives. The script verifies SHA-256 for each archive and reference DLL, then caches the DLLs in `obj/api-cache/`. To upgrade, update the URLs and digests in `tools/build.py` together. No server credentials are needed.

## Admin commands

| Chat | Client console / bind command | Purpose |
|---|---|---|
| `!zrimmunity` | `css_zrimmunity` | Toggle your infection immunity for this map |
| `!zrtools_status` | `css_zrtools_status` | Core hooks, permissions, immunity status |
| `!zrzombiewaypoint` | `css_zr_zombie_waypoint` | Delete an aimed CT marker, otherwise select, cycle, merge or place a zombie point |
| `!zrrouteundo` | `css_zr_route_undo` | Remove the selected route's last point |
| `!zrrouteinsert` | `css_zr_route_insert` | Infer a route from the aimed point and insert after it |
| `!zrrouteinsertstop` | `css_zr_route_insert_stop` | Finish insertion and return to normal append mode |
| `!zrhumanwaypoint` | `css_zr_human_waypoint` | Place or cycle a blue CT marker, or delete an aimed zombie point and reconnect its paths |
| `!zrroutenew` | `css_zr_route_new` | Start a separate route |
| `!zrroutebranch` | `css_zr_route_branch` | Start a branch from the aimed existing point |
| `!zrroutearrows` | `css_zr_route_arrows` | Toggle your private route arrows |
| `!zrnavroute` | `css_zrnavroute` | Spawn one zombie at point 1 and run the draft |
| `!zrnavstop` | `css_zrnavstop` | Stop the route run |
| `!zrnavjump` | `css_zrnavjump` | Manually verify jump input on the single zombie |
| `!zrnavstatus` | `css_zrnavstatus` | Navigation readiness and recovery status |

```text
bind "F7" "css_zr_zombie_waypoint"
bind "F8" "css_zr_human_waypoint"
```

Replace both old waypoint binds in your CS2 console. The old commands have been removed. F7 and F8 are examples and will overwrite existing assignments. F7 edits red zombie routes and removes aimed blue CT markers. F8 edits blue CT markers and removes aimed red zombie points. Keep your preferred undo key bound to `css_zr_route_undo`. Eligible admins receive the bind examples privately once per plugin load. Use `!zrbinds` or `css_zr_binds` to see them again.

The **Admin -> Zombie Escape tools** menu provides infection immunity, make human/zombie, spawn zombie at crosshair, individual/all bot kicking, automatic population, route editing, junction percentages, and route arrows. Spawn requests increase desired quota by exactly one; the previous `bot_add_t` approach could create an extra bot. Bots wait for first infection at round start; subsequent spawns become zombies. Bots cannot be cured through the tools and are excluded from the make-human menu.

## Permissions and defaults

Immunity requires `@css/zrimmunity`; root admins inherit access. It defaults OFF. Explicitly granting `@css/zrimmunity_default` enables an eligible admin's default; root alone does not imply that default. Temporary changes reset on map change or plugin reload. On a new map, plugin defaults and current admin-file permissions apply. Reconnecting on the same map retains the SteamID-based choice. Reload changed admin files with `css_admins_reload`.

Role conversion, bot management and route recording require `PlayerManagementPermission` (default `@css/slay`). Navigation commands use their component's `AdminPermission`, also `@css/slay` by default. Root admins inherit these permissions. Native role conversion suppresses round termination only during the debug conversion call; normal game win checks remain active.

## Configuration and guides

- [Zombie bot behavior, routing, recovery and all settings](docs/zombie-bots.md)
- [Windows NAV generation and IaC deployment workflow](docs/nav-generation.md)
- [Build, release, upgrade and rollback](docs/deployment.md)
- [Test evidence and limitations](TESTING.md)
- [Navigation configuration example](config-examples/ZRToolsNavigation.json)
- [Naruto route example](examples/routes/ze_naruto_z.draft.json)

Core settings: `configs/plugins/ZRTools/ZRTools.json`. Navigation settings: `configs/plugins/ZRToolsNavigation/ZRToolsNavigation.json`. Drafts: `configs/plugins/ZRTools/routes/<map>.draft.json`. Draft writes are atomic and retain point order, yaw, editor identity and UTC timestamp. Adding the first point enables automatic bots when the route-based default is active; enabled route arrows refresh after edits. The supplied Naruto graph retains its recorded editor metadata.

CS2Fixes fingerprint differences produce warnings, not a version lock. Required native functions and usable layouts must still resolve. Navigation uses native signatures/schema anchors; CS2 updates can invalidate them and require retesting. See the licenses and attribution in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## v0.5.0: automatic bot routes and per-map navigation

Bots receive a 1.1x movement multiplier in both pre-infection and zombie states. The bounded 0.5-second reconciliation does not compound the multiplier, change humans, or overwrite active damage/map slowdowns; unloading restores the normal multiplier. `css_zr_bot_speed_status` reports current bot multipliers.

Bots follow the saved draft automatically in both CT pre-infection and zombie states, run at class speed with the bot multiplier, and use jump recovery. Team/round changes reset route state. First infection selects bots before eligible humans while preserving the configured total mother-zombie quota; bots start uninfected and native ZR applies their infection class/respawn rules. Extra bots become ordinary zombies and are also teleported back to a map CT/T spawn at initial infection (with zero velocity); this does not increase the mother-zombie quota or respawn/end the round. Valid standalone maps/<map>.nav files are selected before map resources load, with packaged/default NAV used when none exists. Missing/diverted native goals are corrected at a bounded interval without overriding active jump sequences or close knife combat.

Live Naruto tests confirmed custom NAV selection from a disabled starting state, nonempty native paths, route progression beyond point 20 and ~300 units/sec running. That initial release did not include ladder guidance or ground-route rejoining. Current behavior and remaining limits are documented below and in TESTING.md.

## Generated NAV files

Finished meshes belong in `navmeshes/`, each with `<map>.nav.metadata.json` provenance. The separate local `cs2-navmesh-generator` stages independently validated results here. Release packaging verifies their identity, area count, size and SHA-256 and includes them under `maps/` in the ZIP. ZRToolsNavigation performs generic per-map selection; custom loading is implemented here, not in the generator. See `navmeshes/README.md`.

## Automatic zombie bot population

Run `bot_kick` from the server console or admin RCON to kick all bots and pause automatic replacements for the current map. Use `zr_auto_bots auto` to restore the map default or `zr_auto_bots 1` to resume immediately. Targeted kicks leave automatic population unchanged.

Automatic population defaults to maps with saved route points. `zr_auto_bots 1` forces it ON, `zr_auto_bots 0` disables it and removes bots, and `zr_auto_bots auto` restores the configured map/default policy. Explicit enable/disable overrides and population settings persist across map changes, until changed or the plugin/config is reloaded. With connected real players present, the default automatic target is `max(1, players - 1)` with no plugin population cap; 13 players now request 12 bots. Dead players and authenticated spectators still count as connected players. No real players means no bots. See the configurable commands below; engine/server slots remain authoritative.

## Visualizing route points

**Admin > Zombie Escape tools > Show / hide markers for player** lists other connected players, including spectators. Select a name to show or hide zombie paths, arrows, numbers, labels and CT markers for that player only. Sharing ends on disconnect and grants no editing or admin permissions.

Admin > Zombie Escape tools > Show / hide markers toggles private V-shaped arrows for every outgoing connection. Zombie routes are light red with brighter, thicker strokes on the selected route. CT markers are blue. Terminal points use X markers. Colors follow each admin's own selection. Only admins who enable the visualization see it. Use `!zrroutearrows` or bind `css_zr_route_arrows` to a key. This does not spawn solid props or alter pathing. Markers refresh after route edits and round starts; visibility persists across maps and reconnects until plugin/server restart. Visualization supports up to 512 points. Route defaults accept any nonempty valid route; actual route movement still requires at least two points.

See [Branching routes and junction percentages](docs/branching-routes.md) for the in-game route editor, merges, splits and 1% routing.

An X created by cycling to NEW ROUTE saves a normal walking point. Explicit movement labels remain visible before and after connecting another waypoint. New separate routes stay pending until their first valid point. Empty routes are removed when their final point is undone/deleted and are never saved.

## Obstacle knife swings

During confirmed obstacle recovery, bots occasionally swing their active knife while returning to forward movement before jumping. A six-second cooldown and a short 0.2-second attack pulse are built in; there are no configuration options. A player blocking the path does not trigger this behavior. It only presses attack when a knife is active, never switches to a gun, and releases its injected attack on completion, cancellation or weapon change. Normal movement/jump recovery continues. Diagnostic logs use `[ZRJumpRecovery] KNIFE`. This can help with breakable obstacles; it does not guarantee that any given map object is breakable or within knife reach.

Route placement now fits the full standing hull to uneven terrain, with bounded adjustment and clearance/support/visibility checks. See [point-picking tests and diagnostics](docs/branching-routes.md#picking-points-on-uneven-surfaces).

Route editing also supports free-fly spectator mode. Follow/chase cameras must switch to free-fly before placing, branching or deleting aimed points.

## v0.9.0: ladder editing, traversal and path visualization

The normal point command `css_zr_zombie_waypoint` / `!zrzombiewaypoint` detects vertical ladder collision and saves a climb instruction automatically, including during insertion. Ordinary walls and horizontal landings retain normal placement. `css_zr_route_ladder` / `!zrrouteladder` remains an explicit override. Place an approach point before the ladder and a normal landing point on its open exit side. Use **Insert points after aimed point** to edit the middle of a path; ordinary placement appends to the selected route. X means that point has no outgoing connection, while brighter red indicates the selected editing route.

Ladder icons have exactly six lines: two rails and four rungs. Thin light red 3D lines show actual graph connections, including vertical climbs, with gaps around icons. Shared ladder junctions draw one icon. All markers retain private per-admin selection colors and the existing show/hide setting.

Climb guidance centers sideways before mounting, verifies the base floor and a clear supported approach, keeps its facing stable, accepts passed height markers, and checks the landing before dismounting. Normal approach points immediately before ladders require 24-unit horizontal / 32-unit height proximity. Turns are bounded; enemy pursuit and ordinary obstacle recovery yield during guidance. These tools assist real ladder collision and do not invent missing map/NAV links.

Low supported ledges up to 18 units use a brief forward-only step instead of jumping or sidestepping into a low doorway. Ground recovery abandons a lost climb and rejoins a nearby normal route point on the same level. Normal waypoint acceptance checks wall visibility. Sustained true inactivity can request a direct bot-only respawn, with a ten-second delay, sixty-second cooldown and two attempts per bot per round. Recovery preserves normal round flow and resets the respawned bot's route cursor.

## Fun: bullet damage multiplier

**Admin > Fun > My bullet damage multiplier / All players: bullet damage multiplier** offers numeric bullet damage multipliers, with menu presets and custom chat values. Permission: `@css/cheats`, matching Fun Commands.

| Chat | Console / bind | Effect |
| --- | --- | --- |
| `!damagemultiplier 2.5` | `css_damage_multiplier 2.5` | Set your bullets to any nonnegative finite multiplier |
| `!damagemultiplier 1` | `css_damage_multiplier 1` | Restore your normal damage |
| `!damagemultiplier` | `css_damage_multiplier` | Toggle your multiplier |
| `!damagemultiplier_all 2500` | `css_damage_multiplier_all 2500` | Set all currently connected players |
| `!damagemultiplier_all 1` | `css_damage_multiplier_all 1` | Clear everyone's multiplier |
| `!damagemultiplier status` | `css_damage_multiplier status` | Show state / applied-hit count |

Default 1x; resets on map change, disconnect or plugin/server restart. All-player grants include nonadmins and exclude later joiners. A personal restore removes that player's all-player grant. Only bullet/shotgun damage changes; knife, grenade and fire remain normal. Damage is changed in the global entity pre-damage hook, so map hitboxes are included without issuing extra hits.

**Known boss limitation:** Dark Souls Asylum Demon uses `OnHealthChanged -> Asylum_Demon_Health_Counter -> Subtract 1`. Its 99,999,999-HP physbox is a dummy hitbox. Raw bullet scaling was confirmed live (38 -> 38,000), but does not scale that separate counter deduction. Counter-based boss support is not implemented. The counter initializes at 300, then combat setup adds 300 per CT counted by the map zone check, plus New Game bonuses. Reaching zero triggers the boss death relay; it is not the normal timer-death mechanism.

## Live route snapshots

The nine live ZE layouts preserve route topology, weights, movement instructions and editor metadata. CT test actions are stored separately from zombie routes.

| Map | Points | Routes | CT markers |
| --- | ---: | ---: | ---: |
| [BoatEscape](examples/routes/ze_boatescape101_p.draft.json) | 307 | 21 | [5](examples/ct-tests/ze_boatescape101_p.json) |
| [Dark Souls](examples/routes/ze_dark_souls.draft.json) | 250 | 6 | 0 |
| [Jurassic Park](examples/routes/ze_jurassicpark_p.draft.json) | 217 | 8 | [6](examples/ct-tests/ze_jurassicpark_p.json) |
| [Mines of Moria](examples/routes/ze_lotr_mines_of_moria_p.draft.json) | 326 | 17 | [40](examples/ct-tests/ze_lotr_mines_of_moria_p.json) |
| [Mount Doom](examples/routes/ze_lotr_mount_doom_p.draft.json) | 320 | 5 | 0 |
| [Naruto](examples/routes/ze_naruto_z.draft.json) | 147 | 5 | [18](examples/ct-tests/ze_naruto_z.json) |
| [Pirates of the Caribbean](examples/routes/ze_potc_p.draft.json) | 389 | 15 | [24](examples/ct-tests/ze_potc_p.json) |
| [Raccoon Facility](examples/routes/ze_raccoon_facility_p.draft.json) | 357 | 39 | [9](examples/ct-tests/ze_raccoon_facility_p.json) |
| [Rooftop Runaway](examples/routes/ze_rooftop_runaway1_p.draft.json) | 290 | 13 | [4](examples/ct-tests/ze_rooftop_runaway1_p.json) |

[Snapshot timestamps and checksums](examples/routes/live-snapshot.json) identify the exact export. Route editing continues live; retrieve a new snapshot before publishing later work. Existing live drafts are preserved by Ansible.

## v0.9.1: insertion survives point deletion

Deleting the point immediately after an active insertion anchor keeps the anchor connected to the next surviving point. The add-point bind continues inserting in that gap rather than losing insertion mode or appending to the route end. See [deletion during insertion](docs/branching-routes.md#deleting-points-while-inserting) for remapping, undo boundaries and junction cases. Core is 0.9.1; navigation remains 0.9.0.

## v0.10.0: numeric multipliers and no-reload ammo

`!damagemultiplier <number>` and `!damagemultiplier_all <number>` now accept nonnegative finite numbers, including decimals and scientific notation. Examples: `2.5`, `2500`, `0.25`. `1` restores normal damage; `0` suppresses bullet damage. No-argument personal toggle retains the existing 1x/1000x shortcut. Menu presets are available under Fun; custom values use chat. Very large multipliers are accepted, but individual scaled hits are capped at 1,000,000,000 damage to stay within native entity-health bounds. Counter-based boss limitations remain unchanged.

**Admin > Fun > Infinite ammo (server-wide, no reload)** controls `sv_infinite_ammo 1`. Chat: `!infiniteammo 1`, `!infiniteammo 0`, or `!infiniteammo` to toggle; console/bind: `css_infinite_ammo`. Permission: `@css/cheats`. It applies immediately mid-round to the whole server, including later joiners. Disabling selects mode 0. The plugin restores the previous engine value on map end/unload if its last setting is still active, respecting external changes. CS2Fixes `cs2f_infinite_reserve_ammo` is reserve-only and is left unchanged; it does not provide the requested no-reload behavior. A manual ON/OFF/toggle disables `zr_auto_infinite_ammo` first, so manual control is not immediately overwritten. A `status` query does not change automatic control.

## Bot movement and editing (v0.11.3)

### Jump points

When placing a new waypoint after a merged endpoint, the editor inserts it before the outgoing waypoint. If there are multiple exits, select the outgoing segment and place the waypoint again.

When appending to an open route, click a point on another route with `css_zr_zombie_waypoint` to merge immediately. Click that same point again within **3 seconds** to undo the link, restore prior junction weights and activate the destination route at that point. Cancellation requires an unchanged draft. During insertion, on a finished route or within the same route, clicking a different point selects it directly. The next new point inserts after the selection or appends at an open end. At a shared point the current route wins, otherwise the first matching route is selected. Press the normal `css_zr_zombie_waypoint` bind again to cycle normal → JUMP → SLOW → WAIT → STACK → RIDE → CROUTCH → LOCK → TRY → BRANCH → NEW ROUTE → normal. This works for middle points, finished routes and insertion mode. Ladder and attack types first become jump; conversion clears obsolete ladder/attack metadata and preserves every connection. With no active route, click a marker to select its route or click empty ground to start a separate route directly at that position. This also applies on maps with only one route. The explicit `css_zr_route_jump` command and menu toggle remain available.

Place the next point beyond the obstacle to supply the jump direction. Bots run up before the marker and trigger the crouch-jump within 8 horizontal and 24 vertical units of it. Place it at takeoff and allow space on the approach. There is no planned side shuffle. Duck begins after takeoff; native goal refreshes yield during jump control. Recovery alternates normal/crouch jumps by cycle even if sideways movement resets its progress counter. Jump points display JUMP in the selected or inactive route color. Bots read updated drafts on their next round/spawn route reset.

### Swimming

Bots steer toward the current route point or visible enemy and send upward/downward swim input according to target height. Decisions reuse the **250 ms automatic-route timer**. The existing input writer applies cached directions; no per-tick route searches, traces or file reads are added. Freeze time, shallow-water walking and ladder control retain their own behavior. Map/round changes and unload clear owned input. `css_zrnavstatus` reports water level and movement input; SWIM diagnostics are rate-limited.

### Manual zombie bots alongside automatic population

**Admin > Zombie Escape tools > Spawn zombie bot at crosshair** works while automatic population is enabled and from **free-fly spectator mode**, including an admin alone. Manual bots count as extras on top of the automatic target without a plugin-imposed maximum. Optional automatic bot/population limits do not remove manual extras; engine/server slots still apply. Connected spectators count as people. Before initial infection, both manual and automatic bots start human and wait for native first infection. After that phase, manual spawns become zombies.

The engine's `bot_join_after_player` restriction is temporarily disabled while manual bots exist and restored afterward. Placement uses the route editor's camera and standing-clearance checks. Failed requests roll back quota, kicking a manual bot removes its reservation, map changes clear reservations, and the last person's departure removes unattended manual bots. Disabling automatic bots or kicking all bots retains its remove-all behavior. Manual reservations are runtime state, reset on map/server restart; existing extra bots are adopted on core hot reload.

### Breakable path blockers

Bots detect damageable `func_breakable`, `func_physbox`, physics and dynamic props with positive health within 96 units of their path. They face the actual contact point, approach knife range, and **hold primary attack** until the blocker is gone or no longer damageable. Ordinary walls, players and doors are excluded. Attack control takes priority over obstacle jumping. Detection reuses the 250 ms route timer; the existing input writer applies cached held attack, with no per-tick obstacle searches. Actual weapon damage and map filters remain authoritative: no synthetic damage or entity removal is used.

`css_zr_bot_obstacle` reports traces and attack input. BREAKABLE ATTACK logs include target health; BREAKABLE HIT logs record actual damage when reported by the entity hook. Map filters, weapon restrictions and route coverage can still prevent an individual obstruction from being cleared; see TESTING.md.

## Server-side map sound limits (v0.11.4)

Optional `configs/plugins/ZRTools/map-audio.json` maps map names to sound-event names and absolute public-volume caps from 0 to 1. See `config-examples/map-audio.json` for the two Dark Souls metal-door events (cap 0.2; authored volume 5.0). This handles direct brush-door sounds that do not expose the point_soundevent GUID output used by Stripper. Existing Stripper music controls remain independent. No standalone map-specific audio DLL or client settings change is required.

Recognized outgoing start messages and later updates for their GUID are limited for every recipient. Event hashes support original and lowercase names. Sound position and other well-formed packed parameters are preserved. Existing quieter volumes are never raised. Invalid packet layouts are left untouched and counted, active GUID tracking is bounded, and missing configuration disables the feature. Rules reload on map start; `css_zr_audio_reload` applies edits to subsequent sound starts without restarting the map. `css_zr_audio_status` reports rules, adjusted/rejected messages and tracked events. Runtime edits remain protected by IaC's seed-only copy.

## Editing waypoints

Under **Admin > Zombie Escape tools**, choose **Zombie Route Editor > Activate route...** to choose an existing route. **Place / cycle zombie waypoint** runs the same action as the zombie bind. For human markers, use **CT Marker Editor > Place / cycle human waypoint**.

- **Edit active markers** lists live CT steps. Select a numbered step to inspect, change its action or delete it immediately.
- **Saved recordings** lets you restore a previous recording after confirmation.
- Under **Record CT triggers / review**, cancel an armed recording before round start or use **Cancel current recording** to discard an in-progress run. Chat `!zrctrecord cancel` and console `css_zr_ct_record cancel` also support these actions. **Stop and save** activates the recorded markers.
- **Cancel most recent recording** archives the newest recording on this map after confirmation. This is map-wide, regardless of who recorded it. Removing the last saved marker also archives that file. Archived recordings remain under `recordings/<map>/cancelled/`. Neither operation removes active markers.

### Automatic marker descriptions

New recordings show the marker number, round time and a short description in the CT Marker Editor. On LinuxGSM servers, ZR Tools checks the local console log for map announcements shortly after a touch or button press. For example, a gate countdown beside a single touch can label that marker. Select the entry to inspect the original announcement, position and trigger details.

These labels describe timing correlations. They do not prove that the interaction caused the announcement. If several interactions overlap, the message arrives late, or the LinuxGSM log is unavailable, the menu uses the source name or entity type and ID. Check possible endings before activation. A radio prompt alone never becomes a USE marker. Older drafts work without descriptions.

## Recording CT markers

Use `!zrctrecord` in chat or `css_zr_ct_record` in the player console. Both open the recorder without arguments. Add `start` to arm the next live round, `stop` to cancel before the round or save during it, `status` for counts, or `review` to open the recorder. The compact console alias is `css_zrctrecord`. On maps without active CT markers, admins with the menu and player management permissions get one private reminder per map load.

Arming during warmup waits through warmup resets. Timing starts at the first live round_start after arming, including freeze time. Markers store the player's position, aim, elapsed server seconds, entity class, name, index and output. Standard trigger touches, button presses and post-freeze item pickups are candidates. Script-only events and outputs with another activator can be missed. Repeated outputs for the same action and entity within 250 ms coalesce.

Stop before the victory zone or let the round end. At round end or manual stop, a complete nonempty recording automatically replaces active markers and turns on normal waypoint visibility for the recorder. The previous layout is backed up alongside the recording. Interrupted, truncated and empty sessions leave active markers unchanged. Check for incidental pickups, dangerous teleports and victory triggers. Recording never starts playback. Recordings remain in `configs/plugins/ZRTools/ct-tests/recordings/<map>/` after a map change. A truncated run over 256 steps cannot be activated. The server console command `css_zr_ct_record_status` shows session and marker counts.

Playback uses recorded arrival times relative to round start plus individual delay adjustments. Manual markers still use travel estimates. Blocked destinations and pickup checks can delay playback.

## v0.18.0 - Route recovery and bot trial scoring

- Improve shared movement after falls, on ladders, across short drops and when standing up to jump after crouching.
- Retry obstructed CT touches and support optional three-second pickup attempts during unattended trials.
- Show the mean completion time for finishers. The offline scorer separates arrivals from transfer avoidance and flags gaps in the evidence.
- Review [42 trials across seven maps](docs/experiments/2026-12-23-six-pass/README.md), including the Moria ladder regression and the remaining BoatEscape boarding problem.

## v0.17.1 - Reliable bot test startup

- Pause automatic population during trials and verify the roster before advancing each stage.
- Use fill mode and automatic team assignment to avoid mass kicks during setup.
- Add Rooftop Runaway zombie waypoints and CT actions. Refresh the snapshot index and checksums for all nine maps.

## v0.17.0 - Bot trials and waypoint editing

- Run bot trials from the admin menu and measure arrivals at the zombie win marker.
- Show route markers to a selected player, including a spectator. This grants no editing permissions.
- Improve initial infection handling, jump recovery, swimming, ladder approaches and crouched exits.
- Refresh the live route and CT marker examples. Route contributor IDs are cleared in the public snapshots.

## v0.16.0 - Shared terrain guidance

- Use local support, ladder geometry and waypoint connections across all maps. Prevent unplanned jumps immediately after STACK releases.
- Include TRY branches, independent route starts, CT marker editing and recording improvements.
- See [live comparisons and limitations](docs/experiments/shared-navigation/README.md).

## v0.15.0 - CT recorder and callback crash fix

- Each of the 13 CT trigger and button subscriptions now has a distinct callback. This prevents a native map output from calling a discarded recorder delegate. Restart CS2 when upgrading from a test build with the earlier recorder.
- Record timed CT actions from the next round with `!zrctrecord start`. Markers activate at round end.
- **Rebind your waypoint keys.** The previous placement and deletion commands were removed. Use `css_zr_zombie_waypoint` and `css_zr_human_waypoint`. Admins can type `!zrbinds` for examples.
- Admins receive a private reminder on maps without CT markers.

## v0.14.0 - CT markers and route editing

- Aim at a CT marker with `css_zr_zombie_waypoint` to remove it. Use `css_zr_human_waypoint` to cycle CT actions, delete an aimed zombie point or place a CT marker on empty ground.
- Updated Moria stair steering, recovery, knife handling and route visibility.
- Includes seven zombie route snapshots and two Moria CT test markers.

## v0.13.0 - Mount Doom and bot controls

- The Mount Doom example includes 320 points. The uphill branch runs from 310 through 320 to 311. Two consecutive jump markers on short rising legs let bots accelerate before takeoff, regain footing and jump again.
- Bots steer directly across supported movable floors and return to a nearby final walking point when the path is clear and pursuit ends.
- Server console or admin RCON `bot_kick` pauses automatic replacement for the map. Use `zr_auto_bots auto` to restore the map default.

The focused hill test started bots below the climb after the escape barriers and push zone were disabled. 31 of 32 continued past the hill in the final test. The plugin leaves objective triggers under map control.

## v0.12.0: route editing and bot traversal

The normal `css_zr_zombie_waypoint` placer now detects attackable map objects, saves a separate knife target, and draws crossed-knife markers. Bots use spaced positions, approximately ten swings per batch, proceed/retry cycles, and connected attack groups for multi-object blockades. Extra bots queue and withhold attacks when players obstruct the target trace. See [attack-point placement, commands, behavior, and live-test limits](docs/attack-points.md).

With no route selected, aim at a saved point and use `css_zr_zombie_waypoint` to select its route without changing any points. Shared junctions offer a route chooser. Starting a new route explicitly keeps first-point placement behavior.

Crouch-only pipes and low passages: use `css_zr_route_crouch` / `!zrroutecrouch`, or let the normal placer detect crouched-only clearance. See [crouch points](docs/crouch-points.md).

See the [bot decision flowcharts](docs/bot-decision-flow.md) for the current route, attack, movement and recovery algorithms, with an offline interactive viewer and SVG exports.

Zombie bots now use [twenty-second stuck kill/respawn recovery](docs/stuck-recovery.md), with exemptions for productive attacks and intentional queues. Floating elevator markers can be deleted by aiming at them with the existing delete bind. All bots start new rounds as humans until initial infection, including manual extras.

[Stair and doorway corner handling](docs/stair-door-navigation.md) prevents early turns into walls and uses short, supported direct approaches when native NAV selects a large detour.

[Bounded route recovery and junction deletion](docs/bounded-route-recovery.md): backward recovery is capped at eight points without cumulative retreat. The route editor can delete a point and every connection through it, leaving the remaining sections separate (`css_zr_route_delete_all`, chat `!zrroutedeleteall`).

Point visualization includes small light red numbers matching the junction menu's one-based point IDs, visible only with private route arrows. Marked jumps launch immediately at the waypoint. Automatic box jumps use 300 ms forward preparation and early crouch, with exclusive jump-input ownership and connected approach retries after failed raised landings. Crouch steering handles bounded platform drops and recovers low approach points after falling below an unreachable target. See [crouch placement and movement](docs/crouch-points.md), [human jump capture](docs/jump-demonstrations.md) and [Raccoon jump measurements](docs/experiments/2026-12-13-box-jumps/README.md).

[Traversal recovery candidates](docs/traversal-recovery.md) cover ladder-to-pipe continuation, checked sideways crawl alignment and stale-state cleanup after external position jumps.

[Human movement captures](docs/movement-demonstrations.md) record ladder/walk/crouch demonstrations separately from ten-jump captures, without changing physics.

## Configurable automatic bots and ratio-based no-reload ammo

These are plugin console **commands**, so they can be placed in a `.cfg` executed after ZR Tools loads (for example `exec zr-tools-population.cfg`). They are not engine ConVars. The server-console spelling below is directly usable in cfg files. Player console/bind aliases and compact chat commands are listed explicitly. Queries without a value leave settings unchanged.

| Server console / cfg | Player console / bind | Chat | Values and defaults |
|---|---|---|---|
| `zr_auto_bots [0\|1\|auto]` | `css_zrautobots` | `!zrautobots` | `0` disables/removes bots; `1` enables; `auto` restores route/config default; no argument reports status |
| `zr_auto_bots_per_player [X]` | `css_zr_auto_bots_per_player` | `!zrautobotsperplayer` | Decimal `0..64`, default `1` |
| `zr_auto_bots_offset [X]` | `css_zr_auto_bots_offset` | `!zrautobotsoffset` | Integer `-64..64`, default `-1` |
| `zr_auto_bots_min [X]` | `css_zr_auto_bots_min` | `!zrautobotsmin` | Integer `0..64`, default `1`; applies only while a real player is connected |
| `zr_auto_bots_max [X]` | `css_zr_auto_bots_max` | `!zrautobotsmax` | Integer `0..64`, default `0`: unlimited automatic bots |
| `zr_auto_bots_population_cap [X]` | `css_zr_auto_bots_population_cap` | `!zrautobotspopulationcap` | Integer `0..64`, default `0`: unlimited; otherwise limits connected players + automatic bots |
| `zr_auto_infinite_ammo [X]` | `css_zr_auto_infinite_ammo` | `!zrautoinfiniteammo` | Integer `0..64`, default `0`: disabled; no argument or `status` reports current ratio and engine ammo value |

Underscored chat aliases matching the player-console commands are also available, such as `!zr_auto_infinite_ammo` and `!zr_auto_bots_per_player`; the compact forms in the table are recommended. The population commands also have compact console aliases matching chat: `css_zrautobotsperplayer`, `css_zrautobotsoffset`, `css_zrautobotsmin`, `css_zrautobotsmax`, `css_zrautobotspopulationcap`. Ammo also has `css_zrautoinfiniteammo`. Automatic population settings require the configured `PlayerManagementPermission` (default `@css/slay`); ammo commands require `@css/cheats`. Server console is trusted.

Population calculation with connected real players:

```text
automatic = max(minimum, ceil(players * per_player + offset))
# Then apply max if nonzero, and population_cap - players if nonzero.
requested bots = automatic + manually added extras
```

Zero connected real players requests zero bots. With the new defaults: 1 player requests 1 automatic bot, 3 request 2, 8 request 7 and 13 request 12. Fractional ratios round upward. An optional maximum wins over the minimum when they conflict. Manual extras have no plugin limit and are added after automatic limits; actual server capacity can still prevent spawning.

The old automatic shape can be restored using `zr_auto_bots_population_cap 13` with the other population defaults. This only caps the automatic part, not manual extras. The obsolete JSON key `AutoBotsPopulationCap` is no longer used. Persistent startup defaults are `AutoBotsPerPlayer`, `AutoBotsOffset`, `AutoBotsMinimum`, `AutoBotsMaximum`, `AutoBotsTotalPopulationLimit`, `AutoBotsDefaultMode`, `AutoBotsEnabled`, and `AutoInfiniteAmmoThreshold` in `ZRTools.json`; see [the config example](config-examples/ZRTools.json). Runtime commands do not write the JSON file. Restart/config reload restores those file defaults.

### Ammo ratio and mid-round behavior

`zr_auto_infinite_ammo 10` gives server-wide **no-reload ammo** (`sv_infinite_ammo 1`) when living zombies are at least ten times the number of living humans. One living human needs 10 zombies; two need 20; three need 30. Equality counts. Below the threshold the controller selects mode `0`, so reloads/ammo usage return. Zero living humans does not activate the rule. Thresholds `1..64` are supported; `0` disables automatic ownership and restores the previous engine value if the controller still owns it.

Here **humans** and **zombies** mean living CT/T roles, including bots in those roles; dead players, spectators and HLTV do not count. This differs from population sizing, which counts connected real players regardless of their current role. Infection, cure, death, respawn, joins/leaves and round changes are reflected via queued event updates and a half-second reconciliation timer. There are no per-tick ratio checks. The setting is server-wide and therefore also applies to players joining later.

The ratio threshold persists across maps until changed, but plugin unload or config reload restores file defaults. On map end/unload, engine ownership is released safely. Manual `!infiniteammo 0|1`, `css_infinite_ammo 0|1`, its compact alias `css_infiniteammo`, or the Fun menu disables the automatic threshold before applying the manual choice. `!infiniteammo status` reports without disabling it. Direct engine changes while the automatic controller is enabled are reconciled back to the ratio result; use the plugin's manual command to take control.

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

For two automatic bots per connected player without a subtraction: set `zr_auto_bots_per_player 2` and `zr_auto_bots_offset 0`. Use `zr_auto_infinite_ammo 0` to disable the ratio feature. [The example cfg](config-examples/zr-tools-population.cfg) leaves ammo automation off until you choose a threshold.

### Ladder surface detection and repair

Normal point placement checks the ladder collision layer behind decorative rungs and accepts inclined ladder surfaces. The explicit ladder placement tool can convert an existing point without moving it or changing its connections.

Server-console diagnostics: `css_zr_route_ladder_probe <point> [point ...]` inspects saved points; `css_zr_route_ladder_repair <point> [point ...]` converts confirmed ladder surfaces. A reference can be a current point number or an invariant `X,Y,Z` coordinate token, useful when editing renumbers points. Repair preserves existing ladder types and facing, and uses consistent adjacent ladder facing when available. Existing bots need a fresh navigation route snapshot to use saved type changes.

### Slow-walk route points

With a point selected, click that same point using `css_zr_zombie_waypoint` to cycle **normal → JUMP → SLOW → WAIT → STACK → RIDE → CROUTCH → LOCK → TRY → BRANCH → NEW ROUTE → normal**. JUMP and SLOW use upright beam lettering.

**TRY** immediately arms a branch. Place the next zombie waypoint on empty ground to start a new path from the TRY point while keeping the original continuation. Click the same point again to cycle instead. Place ordinary walking points along each reversible approach and a point beyond each possible obstruction. The bot chooses by the configured percentages. Six seconds without getting at least 20 units closer makes it retrace the reached points, ignore distractions on the way back and pick a remaining exit by weight. A bot retries the full set after exhausting all exits. Each bot remembers the TRY junction for up to 20 reached waypoints on its current branch. Reaching the 21st waypoint clears that memory and restores normal recovery. Reaching a merge, another split or a special traversal such as a jump ends the trial. Place TRY before a reversible stretch, not a one-way drop. No additional polling timer is used.

**BRANCH** starts a route from the selected waypoint. **X** uses the standard endpoint marker and immediately moves the selected point into its own route, preserving its original movement. Each old route reconnects across the gap. Place the next waypoint to extend the new route. The X follows the endpoint. Cycle the detached start again during the same map to restore its original connections. Later additions remain a separate path. Restoration refuses conflicting edits. The layout is saved immediately, but the restore history expires on map change, plugin reload or restart. The same cycle applies to the jump-toggle tool. Changing type preserves position and route connections.

A slow point holds the walk button from halfway along its incoming leg until halfway along the chosen outgoing leg. At junctions the bot uses the branch it actually follows. Adjacent slow points keep walking continuously. This applies to human and zombie bots, including pursuit while inside that route segment. The existing 250 ms navigation update computes the zone; input application performs no extra collision traces. Saved edits are picked up when a bot acquires a fresh route snapshot (for example after respawn or the next round).

### WAIT points for elevators and timed transport

Cycle an existing point to **WAIT** with `css_zr_zombie_waypoint` or the route editor's cycle item. Place it inside the elevator where bots should stand, connected to the landing/exit point (which may be far away or at a different height). The marker reads `WAIT`; crouch markers now read `CROUTCH`. Point numbers and connection lines remain visible.

Bots approach within 24 units, then stand still and choose the next branch once. They ride with the platform instead of trying to return to the original boarding height. Every 0.5 seconds, a waiting bot checks whether its selected exit is within 192 horizontal units and 18 vertical units, has a clear standing corridor, and has supported floor along the exit. A closed door, open shaft or distant landing keeps the bot waiting. Waiting overrides enemy pursuit and obstacle jumping, and is exempt from the 20-second stuck kill. It sends no Use/E input: keep an attack/use point before WAIT if the elevator needs activation. A terminal WAIT holds indefinitely until round reset, respawn or external position relocation; no arbitrary timer releases a bot into a shaft. Actual map teleports use the existing position-jump reanchor instead of counting as successful traversal.

Placement edits apply to newly acquired route snapshots, such as the next spawn or round. Waiting is transient bot state and is cleared by those resets.

WAIT, CROUTCH and SLOW are drawn upright with thin light red beam strokes, 2.1 times their original size (30% smaller than the initial upright version), individually facing each route viewer. The small light red text contains point numbers only. WAIT uses 12 strokes, CROUTCH 30, SLOW 19, and U six. Each viewer sees only their own lettering; its orientation refreshes once per second without recreating beams or performing traces. Active route lettering and connections are brighter and thicker than other light red zombie markers.

### Consecutive ladder climbs

Use ladder markers along each ascent and a walk point on each landing. Keep the next ladder connected directly to that landing. For a low pipe, use a crouch point on the exit side. A WAIT point is for transport and suspends ladder control.

Once attached, bots can combine forward and right strafe at a 45-degree yaw offset on intermediate ascending segments. The final climb uses forward input and the existing exit steering. Successful landings allow another mount after 150 ms. A bot already attached above a walk landing can advance to its sole connected ascending ladder within 64 horizontal units. After a fall, recovery searches the bounded history for a nearby lower climb.

For Moria trials, stop counting at the first simultaneous map teleport. Track each branch separately. Require continuous ascent from the lower ladder through intermediate heights and a walking exit on the upper platform. Exclude WAIT travel and external relocations. On Raccoon, verify the transition from ladder movement to a crouched traversal along the pipe.

### LOCK route point

Use the usual `css_zr_zombie_waypoint` bind on an active route to cycle from CROUTCH to LOCK. Mark the turn around a transparent barrier. Bots ignore human sightings and forget the last chase target while approaching LOCK and until they reach the following waypoint. Place that exit beyond the wall. Chain LOCK points for longer detours. Normal pursuit resumes after the exit.

### RIDE platform point

Place **RIDE** on the moving deck at its boarding position. Put the next point on the landing within 192 units horizontally and 18 vertically when docked. Bots hold still on the same platform until the exit corridor and floor are clear. Losing support or waiting 60 seconds cancels the hold. RIDE requires a following point and does not summon the platform.

### STACK rally point

With the route active, click a WAIT point again using `css_zr_zombie_waypoint` to change it to STACK. Put it on solid ground with an outgoing route. The first grounded bot within 24 units starts a shared 20-second timer. Later arrivals wait only for the remaining time. Bots resume their own routes together on the next navigation update, with independent junction choices and normal pursuit. No group persists. The next arrival starts a new timer. Round and map starts clear the timers. STACK does not check elevator exits, so keep WAIT for platform crossings.

### Knife hits

With `!zrimmunity` enabled, human admins also ignore zombie knife damage. Other damage still applies. Human teammates hitting each other with knives use a quieter swing cue (volume capped at 0.2) for matching server sound events. Check `css_zr_audio_status` for contacts, sound replacements and blocked hits.

### CT test markers

Under **Zombie Escape tools > Run / stop bot test**, spectate on the current map and choose Start. This ends warmup, replaces the bot population in stages, arms one protected CT, parks it immediately and restarts the round with 30 zombies. Stop from the same menu. With exactly one spectating route admin, the server console can invoke the same setup with `css_zr_ct_test start` and stop it with `css_zr_ct_test stop`. Round end, leaving spectate or leaving the server also stops the test. The previous quota settings and automatic mode are restored. Existing individual bots are replaced. Use a HOLD before victory actions. Stop manually if a marker cannot run.

Under **CT Marker Editor**, place markers in the order one human would visit them. They are separate from zombie routes and stored in `configs/plugins/ZRTools/ct-tests/<map>.json`. Show route arrows to see sky blue CT labels. `css_zr_human_waypoint` and `!zrhumanwaypoint` cycle an aimed CT marker, delete an aimed zombie point, or place a CT marker on empty ground. CT markers take priority on overlap. Both binds place a CT USE marker facing the button from a nearby standing position and reselect it when aimed at the same button. The explicit zombie delete menu item remains available.

* TOUCH teleports onto a floor trigger.
* PICKUP teleports onto a weapon and pulses Use. Playback pauses if no new inventory handle appears within three seconds.
* USE pulses E. For buttons use **Record USE here facing my aim** while standing within reach. Verify the resulting door or relay in game.
* HOLD stops before visiting this marker. Never include a human win or zombie kill trigger as a destination. End on a safe observation spot.

Use `css_zr_ct_delay 1.5` while aiming at a marker to add 1.5 seconds before it, or adjust in the menu. The minimum interval is the larger of 0.5 seconds and straight-line distance / 250, rounded up to the test timer. Include intermediate positions around walls and add real traversal and gate delays. This is a timing estimate, not proof of reachability.

On an isolated ZE server with automatic population disabled, manually prepare 32 bots, no active human players and an audited CT file. Run server console `css_zr_ct_test arm` before restarting the round. One live CT bot is reserved before infection. It parks motionless in a high corner away from the recorded route after each brief touch or use, waiting up to three seconds for a pickup. During this isolated test bots ignore players. The previous setting returns when playback stops. Recorded trigger_once jumps require a clear nearby landing. Use `css_zr_ct_test status` or `css_zr_ct_test stop`. The test lasts one round. Active human players cancel playback. Remove test bots after testing. No CT action awards completion. The WIN report shows the first, arithmetic mean and last completion time in seconds from round start. Each finishing zombie contributes its first arrival only. Nonfinishers are excluded from the average. The server report includes arrivals after earlier map transfers, so use position logs to separate uninterrupted runs.

For unattended diagnostics, `css_zr_ct_test unattended optional_pickups` tries each automatically recorded item pickup for three seconds. If no new weapon appears it logs a MISS and continues without the item. Ordinary playback and manual pickups still hold. An obstructed recorded TOUCH is retried once a second after 20 seconds during a bot trial. The CT stays parked until the original location passes the normal clearance and support checks. No weapon, teleport through a solid, or win is granted by a retry.

`[ZRCT] Z` logs elapsed seconds, user ID, XYZ and horizontal speed twice per second. Compare continuous zombie checkpoint arrivals and times. Exclude teleports, deaths and map wins from completion evidence.

[Six-pass results and scoring instructions](docs/experiments/2026-12-23-six-pass/README.md) show finish times, transfer credits and the limits of each measure. The offline scorer reads archived trial logs without connecting to a server.

### Zombie test finish

During setup and playback the test owns bot population. Automatic population pauses, and the normal spawn, kick and population controls in the admin menu cannot change the roster. A server-wide `bot_kick` stops the test. Use **Stop test and restore settings** to return to the previous population policy.

The test uses `bot_quota_mode fill`, `bot_join_team any` and `bot_join_after_player 0`. It waits for the same connected bots on playing teams in two consecutive samples at 4, 12, 22 and 31 bots before advancing. If the engine counts observers toward the quota, the test compensates for the observed difference. ZR handles infection and one bot stays protected. Use `css_zr_ct_test status` in the server console to see the current stage, bot target, quota and elapsed game time. Look for `[ZRCT] roster`, `[ZRCT] departure` and `[ZRCT] ABORT` in the console log to diagnose startup failures.

During a menu test, server console `css_zr_ct_test hold N` parks the CT before action N for the rest of that trial. Zombie scoring continues until round end or `css_zr_ct_test stop`.

On maps with zombie waypoints but no WIN, waypoint admins receive a chat reminder after joining, even when CT actions are already recorded.

In **Zombie Route Editor** choose **Toggle WIN on aimed zombie waypoint** or type `!zrwin` (console `css_zr_zombie_win`). WIN is stored as `win: true` on a zombie waypoint. It keeps its movement type and connections. Select another waypoint to move WIN or repeat on the same one to clear it. CT recording and playback are independent.

Use `!zrctrecord score` or `css_zr_ct_record score` for first and last arrival times and the number of unique zombies entering within 128 horizontal units and 48 vertical units. Changing the marker during a trial rechecks earlier samples. Half-second samples reject large jumps directly into the area. Review earlier map teleports separately. No finish means no automatic score.
