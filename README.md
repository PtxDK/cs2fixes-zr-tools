# CS2Fixes ZR Tools

CounterStrikeSharp tools for CS2Fixes Zombie Reborn: admin infection immunity, round-preserving role conversion, zombie-only bot spawning, saved route points, and obstacle recovery.

## Install

Download **ZRTools-linux-x64.zip** from [Releases](https://github.com/PtxDK/cs2fixes-zr-tools/releases), verify `SHA256SUMS`, and extract into `game/csgo`. The ZIP installs two components:

- `addons/counterstrikesharp/plugins/ZRTools`: ZR permissions, immunity, role conversion, bot spawn/kick menu, route recording.
- `addons/counterstrikesharp/plugins/ZRToolsNavigation`: native MoveTo routing and automatic zombie obstacle recovery, derived from [CS2-Bot-Nav](https://github.com/ed0ard/CS2-Bot-Nav).

Requires Linux x64, CounterStrikeSharp with .NET 10, CS2-SimpleAdmin API, and CS2Fixes with Zombie Reborn enabled. API assemblies and server configuration are not bundled into plugin directories. Navigation requires a usable NAV mesh; waypoint coordinates cannot replace one. Install this package only on ZR servers.

## Admin commands

| Chat | Client console / bind command | Purpose |
|---|---|---|
| `!zrimmunity` | `css_zrimmunity` | Toggle your infection immunity for this map |
| `!zrtools_status` | `css_zrtools_status` | Core hooks, permissions, immunity status |
| `!zrroutepoint` | `css_zr_route_point` | Append a floor point at your crosshair |
| `!zrrouteundo` | `css_zr_route_undo` | Remove the selected route's last point |
| `!zrrouteinsert` | `css_zr_route_insert` | Insert points after the aimed point on the selected route |
| `!zrrouteinsertstop` | `css_zr_route_insert_stop` | Finish insertion and return to normal append mode |
| `!zrroutedelete` | `css_zr_route_delete` | Delete the aimed point and reconnect its paths |
| `!zrroutenew` | `css_zr_route_new` | Start a separate route |
| `!zrroutebranch` | `css_zr_route_branch` | Start a branch from the aimed existing point |
| `!zrroutearrows` | `css_zr_route_arrows` | Toggle your private route arrows |
| `!zrnavroute` | `css_zrnavroute` | Spawn one zombie at point 1 and run the draft |
| `!zrnavstop` | `css_zrnavstop` | Stop the route run |
| `!zrnavjump` | `css_zrnavjump` | Manually verify jump input on the single zombie |
| `!zrnavstatus` | `css_zrnavstatus` | Navigation readiness and recovery status |

```text
bind "F7" "css_zr_route_point"
bind "F8" "css_zr_route_undo"
bind "F9" "css_zr_route_delete"
```

Console route commands use underscores; chat commands stay compact. Old compact console names remain aliases, so existing binds continue to work.

The **Admin -> Zombie Escape tools** menu provides infection immunity, make human/zombie, spawn zombie at crosshair, individual/all bot kicking, automatic population, route editing, junction percentages, and route arrows. Spawn requests increase desired quota by exactly one; the previous `bot_add_t` approach could create an extra bot. Bots are infected on spawn, cannot be cured into humans, and are excluded from the make-human menu.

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

Bots follow the saved draft automatically in both CT pre-infection and zombie states, run at normal class speed, and use jump recovery. Team/round changes reset route state. First infection selects bots before eligible humans while preserving the configured total mother-zombie quota; bots start uninfected and native ZR applies their infection class/respawn rules. Extra bots become ordinary zombies. Valid standalone maps/<map>.nav files are selected before map resources load, with packaged/default NAV used when none exists. Missing/diverted native goals are corrected at a bounded interval without overriding active jump sequences or close knife combat.

Live Naruto tests confirmed custom NAV selection from a disabled starting state, nonempty native paths, route progression beyond point 20 and ~300 units/sec running. Pool/ladder recovery and backing up through earlier points are not implemented in this release; see TESTING.md for limits.

## Generated NAV files

Finished meshes belong in `navmeshes/`, each with `<map>.nav.metadata.json` provenance. The separate local `cs2-navmesh-generator` stages independently validated results here. Release packaging verifies their identity, area count, size and SHA-256 and includes them under `maps/` in the ZIP. ZRToolsNavigation performs generic per-map selection; custom loading is implemented here, not in the generator. See `navmeshes/README.md`.

## Automatic zombie bot population

Enable `zr_auto_bots 1` from the server console or use Admin > Zombie Escape tools > Automatic bot population. `zr_auto_bots 0` disables the mode and removes bots. By default it enables on maps with saved route points and disables on maps without them. Overrides last for the current map; `zr_auto_bots auto` restores the map default. Set `AutoBotsDefaultMode` to `configured` to use `AutoBotsEnabled` as a fixed default. With connected humans present, desired bots = min(max(1, humans-1), 13-humans): one human gets one bot, three humans get two bots, seven get six, then bot count decreases to zero at thirteen humans. No humans means no bots. Population is reconciled on joins/leaves/maps and every second, counting authenticated spectators/dead humans too. Manual crosshair spawning requires automatic mode OFF; kick-all disables the mode. First-infection bot priority is preserved.

## Visualizing route points

Admin > Zombie Escape tools > Bot route editor > Show bot route arrows toggles private V-shaped arrows for every outgoing connection. The selected editing route is green, other routes blue, and terminal points use X markers. Colors follow each admin's own selection. Only admins who enable the visualization see it. Use `!zrroutearrows` or bind `css_zr_route_arrows` to a key. This does not spawn solid props or alter pathing. Markers refresh after route edits and round starts; visibility persists across maps and reconnects until plugin/server restart. Visualization supports up to 512 points. Route defaults accept any nonempty valid route; actual route movement still requires at least two points.

See [Branching routes and junction percentages](docs/branching-routes.md) for the in-game route editor, merges, splits and 1% routing.

New separate routes stay pending until their first valid point. Empty routes are removed when their final point is undone/deleted and are never saved.

## Obstacle knife swings

During confirmed obstacle recovery, bots occasionally swing their active knife while returning to forward movement before jumping. A six-second cooldown and a short 0.2-second attack pulse are built in; there are no configuration options. A player blocking the path does not trigger this behavior. It only presses attack when a knife is active, never switches to a gun, and releases its injected attack on completion, cancellation or weapon change. Normal movement/jump recovery continues. Diagnostic logs use `[ZRJumpRecovery] KNIFE`. This can help with breakable obstacles; it does not guarantee that any given map object is breakable or within knife reach.

Route placement now fits the full standing hull to uneven terrain, with bounded adjustment and clearance/support/visibility checks. See [point-picking tests and diagnostics](docs/branching-routes.md#picking-points-on-uneven-surfaces).

Route editing also supports free-fly spectator mode. Follow/chase cameras must switch to free-fly before placing, branching or deleting aimed points.
