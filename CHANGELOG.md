# Changes

## v0.25.0 - Bot navigation and trial controls

- Spread attackers across adjacent breakable panels, check for a supported opening and keep the front row striking when a teammate obscures the target. The waypoint editor can mark glass blocking a ladder.
- Keep climbing bots centered, carry them past a ladder lip and improve running takeoffs across level gaps. Recheck support when a crouched landing disappears.
- Recognize riders carried past a boarding marker. Correct sideways drift on jumps from a moving vehicle to a raised landing.
- Follow an admin using a short trail of supported positions. Use **Automatic bot population** to add or remove a bot without losing automatic scaling.
- Log stuck zombies during trials instead of killing them after 20 seconds. Normal rounds retain stuck recovery.
- Include the tested Naruto alternate path and timed human actions, the Helm’s Deep door route and CT markers, and updated Moria marker version metadata. Existing server drafts take precedence over release examples.

See the [map comparisons and limitations](https://github.com/PtxDK/cs2fixes-zr-tools/blob/v0.25.0/README.md#latest-progression-and-regression-results).

## v0.24.1 - Helm’s Deep zombie waypoints

- Include 351 zombie waypoints across 14 routes for [Helm’s Deep](https://steamcommunity.com/sharedfiles/filedetails/?id=3182611588). The shared Ansible playbook seeds the route on servers without a saved draft and preserves existing edits.
- The route enables the default automatic bot population and makes the map eligible for waypoint-filtered voting. This release adds no CT recording or zombie WIN marker.
- Admin follow and bot navigation use the same code as v0.24.0.

## v0.24.0 - Follow an admin

- Aim at a living bot and choose **Zombie Escape tools → Toggle follow me at crosshair**. Repeat on the same bot to release it.
- Let individual bots follow an admin on supported ground and use native navigation around cover. Released bots resume from the nearest saved route.
- Clear orders when a pawn leaves play or a new round starts. Automated trials exclude manual follow orders.

See the [verification report](https://github.com/PtxDK/cs2fixes-zr-tools/blob/v0.24.0/README.md#latest-progression-and-regression-results) for test coverage and limitations.

## v0.23.0 - Bot traversal and waypoint editing

- Improve recovery at raised steps, ladder takeoffs, underwater ladder remounts, intentional drops and elevated vehicle exits. Separate camera turns from sideways braking.
- Allow a bot to return sooner from a TRY branch when repeated checks confirm a broad obstruction. Preserve the normal timeout for inconclusive cases.
- Capture the original aim for both waypoint binds and apply edits on the next game frame. This keeps first-use placement work outside client command processing.
- Refresh the BoatEscape, Jurassic Park and Naruto examples. See the [placement guide](https://github.com/PtxDK/cs2fixes-zr-tools/blob/v0.23.0/docs/waypoint-placement.md) for advice on ladders, jumps and vehicles.
- The [seven-map comparison](https://github.com/PtxDK/cs2fixes-zr-tools/blob/v0.23.0/README.md#latest-progression-and-regression-results) covers 59 completed rounds. Paired finishes rose from 318/420 to 365/420, including layout edits. On the four unchanged routes, finishes were 216/240 and 215/240. Raccoon lost seven clean finishes. The later TRY and editor changes were outside the sweep.

## v0.22.0 - Moving platforms and shared obstacle recovery

- Attach RIDE waypoints to moving platforms. Bots use the recorded stop, live deck position and direction of travel to board and disembark.
- Improve ladder alignment, attacks on breakable panels, raised jumps and recovery at corners and gaps.
- Refresh the BoatEscape, Rooftop Runaway and Pirates of the Caribbean routes. Move the BoatEscape helicopter WAIT within boarding range.
- See the [seven-map comparison](https://github.com/PtxDK/cs2fixes-zr-tools/blob/v0.22.0/README.md#latest-progression-and-regression-results) for finish times, transfers and remaining limitations.

## v0.21.0 - Workshop versions and waypoint display

- Cycle markers in Zombie Escape tools through Off, On and Details. Details adds numbers, shows known revisions and prints the current map revision privately.
- Save the installed Workshop revision for new zombie and CT markers. Missing Workshop data leaves map loading and editing available.
- After 30 original zombies reach WIN in a staged test, record the verified map revision while preserving the original placement history.

## v0.20.0 - Obstacle recovery and waypoint reviews

- Improved shared obstacle recovery for tight turns, ladder dismounts, raised jumps and low openings. See the [navigation guide](navigation/README.md) and [live results](docs/experiments/2026-12-25-raccoon/README.md).
- Added [waypoint quality reviews and reversible comparison trials](Trials/README.md#testing-a-proposed-move). The saved layouts retain their original coordinates.

## v0.19.0 - Shared bot navigation and map contributions

- Added an in-game command reference, contribution instructions and a [new-map NAV guide](docs/nav-generation.md).
- Recorded [seven-map comparison results](docs/experiments/2026-12-24-refactor/README.md), including slower progression on Naruto.

- Removed the twelve upstream `bot_nav_*` console commands and their public BotNav control methods. External scripts and plugins calling those interfaces will need to change.
- `!zrnavroute` now uses the same branch selection, movement and recovery as a normal round. It requires automatic routes enabled, an empty bot roster and zero quota.
- Shared the saved waypoint model between editing, display and navigation. The on-disk format and the two waypoint binds are unchanged.
- Removed the following obsolete settings from the navigation configuration. `RouteRejoinRadius`, `RouteNoProgressSeconds`, `RouteNoPathSeconds`, `RouteBacktrackPoints`, `RouteRecoveryRetrySeconds`, `PursuitGraceSeconds`. See the [navigation settings](navigation/README.md#navigation-settings).
- Grouped the source and operator guides by feature and added a C# formatting check.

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

## v0.11.4

Optional `configs/plugins/ZRTools/map-audio.json` maps map names to sound-event names and absolute public-volume caps from 0 to 1. See `config-examples/map-audio.json` for the two Dark Souls metal-door events (cap 0.2; authored volume 5.0). This handles direct brush-door sounds that do not expose the point_soundevent GUID output used by Stripper. Existing Stripper music controls remain independent. No standalone map-specific audio DLL or client settings change is required.

Recognized outgoing start messages and later updates for their GUID are limited for every recipient. Event hashes support original and lowercase names. Sound position and other well-formed packed parameters are preserved. Existing quieter volumes are never raised. Invalid packet layouts are left untouched and counted, active GUID tracking is bounded, and missing configuration disables the feature. Rules reload on map start; `css_zr_audio_reload` applies edits to subsequent sound starts without restarting the map. `css_zr_audio_status` reports rules, adjusted/rejected messages and tracked events. Runtime edits remain protected by IaC's seed-only copy.

## v0.11.3

Added jump markers, swimming, manual bot reservations and breakable obstacle detection.

## v0.10.0: numeric multipliers and no-reload ammo

`!damagemultiplier <number>` and `!damagemultiplier_all <number>` now accept nonnegative finite numbers, including decimals and scientific notation. Examples: `2.5`, `2500`, `0.25`. `1` restores normal damage; `0` suppresses bullet damage. No-argument personal toggle retains the existing 1x/1000x shortcut. Menu presets are available under Fun; custom values use chat. Very large multipliers are accepted, but individual scaled hits are capped at 1,000,000,000 damage to stay within native entity-health bounds. Counter-based boss limitations remain unchanged.

**Admin > Fun > Infinite ammo (server-wide, no reload)** controls `sv_infinite_ammo 1`. Chat: `!infiniteammo 1`, `!infiniteammo 0`, or `!infiniteammo` to toggle; console/bind: `css_infinite_ammo`. Permission: `@css/cheats`. It applies immediately mid-round to the whole server, including later joiners. Disabling selects mode 0. The plugin restores the previous engine value on map end/unload if its last setting is still active, respecting external changes. CS2Fixes `cs2f_infinite_reserve_ammo` is reserve-only and is left unchanged; it does not provide the requested no-reload behavior. A manual ON/OFF/toggle disables `zr_auto_infinite_ammo` first, so manual control is not immediately overwritten. A `status` query does not change automatic control.

## v0.9.1: insertion survives point deletion

Deleting the point immediately after an active insertion anchor keeps the anchor connected to the next surviving point. The add-point bind continues inserting in that gap rather than losing insertion mode or appending to the route end. See [deletion during insertion](docs/branching-routes.md#deleting-points-while-inserting) for remapping, undo boundaries and junction cases. Core is 0.9.1; navigation remains 0.9.0.

## v0.9.0

Added ladder placement and traversal, route visualization and ground recovery.

## v0.5.0

Added automatic routes and standalone NAV selection.
