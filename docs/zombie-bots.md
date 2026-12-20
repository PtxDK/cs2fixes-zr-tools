# Zombie bots and routes

## Behavior

CS2Fixes ZR Tools enforces living bots as zombies through native spawn/cure hooks. Menu spawning ray-traces the admin's crosshair onto floor, checks space, requests one additional T bot with quota, infects it and places it at that location. Spawn/kick operations are admin actions; the package does not enable a permanent bot population by default.

Native AI handles sight, pursuit and combat. With a generated NAV, a zombie can pursue visible humans independently of route commands. The operator confirmed a bot followed them to the end of Naruto after recovery improvements. This validates that observed pursuit run, not autonomous completion of every route or every ZE map.

## Draft recording and playback

Bind `css_zr_zombie_waypoint` to a key. Each press saves the floor point under the crosshair. `css_zr_route_undo` removes the last point. Drafts are per-map and persist across restarts. The live editor file is separate from DLL release files; deployments must not overwrite ongoing in-game edits.

`!zrnavroute` reads a snapshot of the draft, requires at least two points and no existing bots, spawns one zombie, and places it at point 1. This initial placement is the only teleport in playback. It sends a single native MoveTo for the next point and checks arrival at 10 Hz. It does not reissue MoveTo every 0.1 seconds: that earlier approach frequently stalled.

Within the configured horizontal radius and vertical tolerance, the furthest eligible remaining waypoint is accepted and earlier unvisited ones are logged as skipped. This prevents backtracking after pursuit passes a later point. Close crossings/stacked floors can need smaller radii; matching does not independently trace visibility to a waypoint. Native visible-human pursuit takes priority: route progress is tracked, but no new waypoint goal is sent during that pursuit. After sight is lost for the grace period, a single goal resumes the current route leg. The per-leg timeout pauses during pursuit; overall timeout remains active.

By default the route-owned bot is removed at finish/cancellation; set RemoveRouteBotOnFinish=false to retain it under native AI. Other bots are not deliberately kicked by route cleanup. `!zrnavstop` ends an active run. Newly recorded points affect the next run, not a running snapshot.

## Obstacle recovery

Recovery works for every living zombie bot, including manually spawned bots with no route active. It keeps separate state per pawn and requires attempted path movement, little position progress, ground contact and a forward collision. Human players are never controlled.

At a snag the helper steps briefly to one side, then the other, returns toward the center, and presses forward through a jump. Subsequent attempts reverse the initial side; crouch preparation can be used on retries or when standing headroom is restricted. Inputs use bot buttons and queued movement controls; no velocity launch or mid-route teleport is used. Recovery movement follows the next native path node even while the bot's gaze tracks a human. Near-zero input direction, player-body collisions, ladders and airborne bots are excluded. After repeated failures it rests before retrying instead of jumping every tick.

Logs identify sequences, airborne events, route transitions, skipped points and timeouts. Side-stepping can still fail at tall walls, closed doors, difficult jumps or incorrect mesh connections. Do not equate a positive area count with correct all-stage coverage. The native Hold control was tested and drifted; route playback does not depend on it.

## Navigation settings

| Setting | Default | Meaning |
|---|---:|---|
| EnableAutomaticJumpRecovery | true | Recovery independent of route playback |
| AdminPermission | @css/slay | Permission for navigation commands |
| WaypointRadius | 128 | Horizontal pass-through radius, game units |
| WaypointHeightTolerance | 64 | Vertical acceptance limit |
| PursuitGraceSeconds | 2 | Continue native pursuit after losing sight |
| StuckSeconds | 0.9 | No-progress interval before a collision response |
| ProgressDistance | 24 | Movement that resets the stuck anchor |
| RecoveryCooldownSeconds | 2.5 | Minimum interval between attempts |
| RecoveryAttemptsBeforeRest | 3 | Attempts before a short rest |
| RecoveryRestSeconds | 4 | Rest after repeated failed attempts |
| SideSpeed / ForwardSpeed | 140 / 220 | Movement-input speeds |
| SideFirstSeconds | 0.18 | First side step |
| SideOppositeSeconds | 0.36 | Opposite side step |
| SideReturnSeconds | 0.18 | Return step |
| PreJumpSeconds | 0.33 | Forward/crouch preparation after side steps |
| JumpPressSeconds | 0.35 | Jump button pulse |
| ForwardAfterJumpSeconds | 1 | Forward input after takeoff |
| DuckAfterJumpSeconds | 0.9 | Crouch duration after takeoff when selected |
| WaypointTimeoutSeconds | 60 | Maximum unpaused time per route leg |
| RouteTimeoutSeconds | 600 | Overall route-run limit |
| RemoveRouteBotOnFinish | true | Remove the route-owned bot at run end |

Invalid or non-finite settings are rejected. Consult NavigationConfig.cs for accepted ranges. Reload ZRToolsNavigation after editing settings; stop any route first. Owned input bits are released on map end/unload.

## v0.5.0: running and AI goal correction

ForceBotRunning (default true) sets living bots to running, including humans waiting for first infection and clears walk input, preserving normal zombie-class speed and required crouching/jump recovery. EnforceZombieForwardGoals (default true) checks for missing/diverted paths or movement away from the destination, correcting at most once per GoalCorrectionIntervalSeconds (default 1). Visible human positions are remembered only during the pursuit grace period; beyond PursuitMeleeDistance (default 96) chase goals can override native retreat, while close knife combat remains native. Route goals resume when pursuit expires. AUTO HURT / AUTO CORRECT logs help correlate deviations with damage; damage-triggered retreat has not yet been established as the cause.

Route playback, full-speed running, and obstacle recovery apply to both CT bots waiting for first infection and T zombie bots. Native visible-human pursuit takes priority only for zombie bots. Team changes reset route state and choose a new entry point from the resulting position; humans added by real players are never controlled. First-infection priority still determines when bots become zombies and reserves remaining mother-zombie slots for eligible human players.

## Automatic population mode (v0.9.0)

`zr_auto_bots 1` enables automatic population control; `zr_auto_bots 0` disables it and clears bots. Query `zr_auto_bots` for current humans/target. Admins can use `!zrautobots 1` or Admin > Zombie Escape tools > Automatic bot population. `AutoBotsDefaultMode` defaults to `route`: maps with one or more valid saved route points enable automatic bots, and maps without points disable them. Adding the first or removing the last point updates this default live. Console/menu overrides last until map change or plugin reload; `zr_auto_bots auto` or **Use map default** clears an override. Set `AutoBotsDefaultMode` to `configured` to use `AutoBotsEnabled` as a fixed default instead. `AutoBotsPopulationCap` defaults to 13.

Connected authenticated humans count, including spectators/dead players; bots and HLTV do not. Desired bots = min(max(1, humans-1), cap-humans), with zero bots if no humans or humans >= cap. Targets for 0-13 humans: 0,1,1,2,3,4,5,6,5,4,3,2,1,0. Native quota normal controls population, reconciled on joins/leaves/maps and every second. Round-start bots still wait for native initial infection; later spawns become zombies. The mode owns bot population while enabled; manual crosshair spawning requires it OFF. Kick-all disables it to avoid immediate replacements. Human players are never kicked to enforce the cap.

## Visualizing route points

Admin > Zombie Escape tools > Zombie Route Editor > Show bot route arrows toggles private V-shaped arrows for every outgoing connection. Zombie routes are light red with a brighter selected route, CT markers are blue, and terminal points use X markers. Colors follow each admin's own selection. Only admins who enable the visualization see it. Use `!zrroutearrows` or bind `css_zr_route_arrows` to a key. This does not spawn solid props or alter pathing. Markers refresh after route edits and round starts; visibility persists across maps and reconnects until plugin/server restart. Visualization supports up to 512 points. Route defaults accept any nonempty valid route; actual route movement still requires at least two points.

## Obstacle knife swings

During confirmed obstacle recovery, bots occasionally swing their active knife while returning to forward movement before jumping. A six-second cooldown and a short 0.2-second attack pulse are built in; there are no configuration options. A player blocking the path does not trigger this behavior. It only presses attack when a knife is active, never switches to a gun, and releases its injected attack on completion, cancellation or weapon change. Normal movement/jump recovery continues. Diagnostic logs use `[ZRJumpRecovery] KNIFE`. This can help with breakable obstacles; it does not guarantee that any given map object is breakable or within knife reach.

## Idle bot respawn recovery (v0.9.0)

A zombie bot with an active unfinished route, no pursuit, no recent damage, no movement input and near-zero velocity for ten continuous seconds is respawned directly. It rejoins near its new spawn location with a fresh route cursor. The core validates the bot target and uses the scoped ZR win guard; it never kills the bot or restarts the round. Before first infection this recovery is disabled. Normal jump recovery stays active. Climbing, airborne/frozen bots, upcoming native ladder segments and route targets over 64 units above/below the bot are excluded. Both navigation and core limit recovery to one attempt per minute and two per bot per round. This replaces the experimental forced movement fallback. It does not repair broken ladder connections.

## Guided ladder points (v0.9.0)

In Zombie Route Editor, choose **Place / cycle zombie waypoint** while aiming at the vertical climbing face around the middle of the ladder. Bind `css_zr_route_ladder`, or use `!zrrouteladder`. It works in append and insertion mode, including free-fly spectator. The point saves `movement: "ladder"` and the facing derived from the climbing face; it intentionally requires no floor under the point. Add a normal point on the clear landing at the top after it. Use insertion to put the ladder point between an existing bottom and top point.

The bot aligns to that face and holds forward/upward aim through the climb. Near the saved landing it checks standing-hull clearance and support before steering toward that exit, avoiding the blocked side. Ladder points require 32-unit horizontal / 16-unit height proximity before advancing. Normal jump/side-step recovery, enemy pursuit and idle respawn recovery yield during the guided climb. Guidance stops after 20 seconds if it cannot complete and waits ten seconds before retrying. It does not teleport the bot or invent ladder collision. Current bots use their route snapshot from spawn; respawn to load newly edited ladder instructions. Test climbing and the exit before publishing.

Spawn recovery regression: the native START node's traversal value may be stale (Dark Souls recorded `type=ON_GROUND, how=4` at START on a flat two-node path). Recovery inspects upcoming segment types and only interior-node traversal values, excluding START/terminal traversal sentinels. Otherwise an ordinary spawn could be falsely classified as a ladder and never receive idle respawn recovery.

## Low doorsteps (v0.9.0)

Dark Souls doorway around X -3930 / Y -9950 has a 17-unit sill. A standing hull clears at feet Z 104; jumping higher intersects the overhead `func_movelinear`. The helper proactively detects a 2–18-unit supported ledge with unobstructed full standing clearance and holds forward for 0.65 seconds, without jumping, crouching, knife input or side steps. It checks both vertical lift clearance and a raised forward sweep. Closed blockades, players, unsupported ground and larger obstacles cannot trigger this step recovery. Normal obstacle jump recovery and idle respawn recovery remain separate. Diagnostic: `[ZRJumpRecovery] LOW STEP`. Live logs confirmed LOW STEP activation and subsequent doorway route progression; repeated map-start and blocked-door behavior still need broader testing.

Ladder exit handoff: active climbs accept crossed/passed ladder markers within a 64-unit horizontal climbing corridor, so 250 ms samples cannot miss a 16-unit height band. Normal landing points are not consumed while still attached or airborne. Once attached, the helper keeps the climbing face instead of turning back to a middle marker, latches one collision-checked exit direction, turns at a bounded 240 degrees/second and yields once grounded on the landing. Route ordering must place all base points before the climb; a base point after the landing explicitly commands a return down the ladder.

Normal `css_zr_zombie_waypoint` / `!zrzombiewaypoint` placement automatically saves a ladder climb instruction when the aimed vertical surface has the game's ladder collision flag. This also applies while inserting points. Ordinary walls and horizontal landings retain normal placement. `css_zr_route_ladder` remains an explicit override. Saved ladder points appear as a small upright ladder with exactly six lines: two rails and four rungs, preserving private selected-green / other-blue coloring. A shared ladder junction draws one icon rather than overlapping icons for every exit.

## Rejoining an escape route after a fall (v0.9.0)

Guided climbing is abandoned when a grounded bot has moved more than 128 units from its ladder target or fallen more than 64 units below its peak. It resumes at the nearest nonterminal normal route point within 64 units of height and 768 units horizontally, including points on another saved route. An abandoned or stalled climb explicitly resets the cursor to that nearest ground entry; overlapping floor contacts do not interrupt a normal ladder approach. Ten seconds without approaching the target also permits a ground rejoin, with ten seconds between retries. Active pursuit and real ladder climbing suspend this recovery. The route snapshot is preserved, and no teleport, kill, respawn or round restart is used. Log: `[ZRNavigation] GROUND REJOIN`.

Normal waypoint arrival also requires an unobstructed chest-height trace, so the 128-unit arrival radius cannot skip a corner or accept a point through a wall/closed door. Bots and players crossing that trace are ignored for arrival; ladder markers retain their climb-specific rules.

Route visualization includes thin green/blue 3D connections between linked points, with gaps around icons; only actual directed graph edges are drawn. A green route means the selected editing route, not a connected continuation from every nearby point. X means no outgoing connection. Ordinary Add point appends; use Insert points after aimed point to modify a route in the middle. Ladder approach guidance centers sideways before mounting, and refuses to push a grounded bot from behind the saved climbing face.

Normal approach points immediately before ladder instructions use a 24-unit arrival radius and 32-unit height tolerance. This prevents a bot from skipping the base while still off to the side and asking native navigation to find a path directly to a point high up the ladder.

Approach control may start up to 320 units from the ladder on its saved base floor, after checking an unobstructed standing corridor and supported ground at four positions. This prevents native navigation from choosing an offset route toward a marker high up the ladder. Wrong floors and unsupported gaps do not activate approach control.

### Fun: bullet damage multiplier

Admin → Fun → My bullet damage multiplier / All players: bullet damage multiplier provides normal 1x and 1000x options. `!damagemultiplier 1000` enables your own bullets; `!damagemultiplier 1` restores normal; no argument toggles. `!damagemultiplier_all 1000` grants 1000x to every currently connected player, including nonadmins; `!damagemultiplier_all 1` clears everyone's boost. Later joiners are not included. Permission: `@css/cheats`, matching Fun Commands. Console/binds use `css_damage_multiplier` and `css_damage_multiplier_all`.

Default 1x; resets on map change, disconnect or plugin/server restart. A personal restore also removes that player's all-player grant. Only bullet/shotgun damage is changed, including damage to map entities such as boss breakables; knife, grenade and fire damage retain normal values. The global entity pre-damage hook changes the damage amount rather than issuing extra hits. Dark Souls Asylum Demon is confirmed to use a separate hit counter: `Asylum_Demon_Hitbox.OnHealthChanged` sends `Subtract 1` to `Asylum_Demon_Health_Counter`; reaching zero fires the death relay through `FireUser4`. The 99,999,999-HP physbox is a dummy hitbox. Raw bullet damage scaling does not scale this counter deduction, so the current multiplier does not accelerate this boss’s normal death condition. Counter-based boss support is not implemented yet. `!damagemultiplier status` reports your state; server console `css_damage_multiplier status` reports applied hit count. Logs: `[ZRTools] BULLET DAMAGE`.

## Numeric damage and server-wide no-reload controls

Damage grants store an individual numeric multiplier, rather than a fixed enabled flag. The personal/all-connected commands accept finite nonnegative numbers; 1 restores normal damage, 0 removes bullet damage, and decimals below 1 reduce it. A personal setting replaces that player's all-player grant. Existing connection/reset/permission rules are unchanged. Each scaled hit is bounded at 1,000,000,000 to avoid native health overflow; no multiplier limit of 1000 remains.

The Fun menu's Infinite ammo (server-wide, no reload) item uses native `sv_infinite_ammo` mode 1, not CS2Fixes' infinite-reserve timer. Use `!infiniteammo 1|0` or the no-argument toggle mid-round. Mode 0 disables no-reload behavior; reserve settings controlled separately by CS2Fixes remain untouched. Map end/unload restores the previous engine setting when no external change has superseded this plugin's setting.

## Bot movement and editing (v0.11.3)

### Jump points

Place a normal point on clear floor before a fence, then use the add-point bind on that same endpoint again to toggle **WALK / JUMP**. Repeating at the current insertion anchor does the same while preserving its continuation. To change other existing points, use **Zombie Route Editor > Toggle aimed point: walk / jump**, chat `!zrroutejump`, or bind `css_zr_route_jump`. Ladder points remain ladder points. The existing draft stores `movement: "jump"`; no duplicate point or edge is added.

Place the next point beyond the obstacle to supply the jump direction. Bots approach within 28 units horizontally and 24 vertically, drive forward for **300 ms**, then crouch-jump while holding forward through flight. Allow room before the obstacle for that run-up. There is no planned side shuffle. Duck begins after takeoff; native goal refreshes yield during jump control. Recovery alternates normal/crouch jumps by cycle even if sideways movement resets its progress counter. Jump icons are raised upward arrows in the selected/inactive route color. Bots read updated drafts on their next round/spawn route reset.

### Swimming

Bots steer toward the current route point or visible enemy and send upward/downward swim input according to target height. Decisions reuse the **250 ms automatic-route timer**. The existing input writer applies cached directions; no per-tick route searches, traces or file reads are added. Freeze time, shallow-water walking and ladder control retain their own behavior. Map/round changes and unload clear owned input. `css_zrnavstatus` reports water level and movement input; SWIM diagnostics are rate-limited.

### Manual zombie bots alongside automatic population

**Admin > Zombie Escape tools > Spawn zombie bot at crosshair** works while automatic population is enabled and from **free-fly spectator mode**, including an admin alone. Manual bots count as extras on top of the automatic target within the combined population cap. Connected spectators count as people. Explicit manual spawns become zombies immediately; ordinary automatic round-start bots still wait for native first infection.

The engine's `bot_join_after_player` restriction is temporarily disabled while manual bots exist and restored afterward. Placement uses the route editor's camera and standing-clearance checks. Failed requests roll back quota, kicking a manual bot removes its reservation, map changes clear reservations, and the last person's departure removes unattended manual bots. Disabling automatic bots or kicking all bots retains its remove-all behavior. Manual reservations are runtime state and reset on core reload/server restart.

### Breakable path blockers

Bots detect damageable `func_breakable`, `func_physbox`, physics and dynamic props with positive health within 96 units of their path. They face the actual contact point, approach knife range, and **hold primary attack** until the blocker is gone or no longer damageable. Ordinary walls, players and doors are excluded. Attack control takes priority over obstacle jumping. Detection reuses the 250 ms route timer; the existing input writer applies cached held attack, with no per-tick obstacle searches. Actual weapon damage and map filters remain authoritative: no synthetic damage or entity removal is used.

`css_zr_bot_obstacle` reports traces and attack input. BREAKABLE ATTACK logs include target health; BREAKABLE HIT logs record actual damage when reported by the entity hook. Map filters, weapon restrictions and route coverage can still prevent an individual obstruction from being cleared; see TESTING.md.

## Server-side map sound limits (v0.11.4)

Optional `configs/plugins/ZRTools/map-audio.json` maps map names to sound-event names and absolute public-volume caps from 0 to 1. See `config-examples/map-audio.json` for the two Dark Souls metal-door events (cap 0.2; authored volume 5.0). This handles direct brush-door sounds that do not expose the point_soundevent GUID output used by Stripper. Existing Stripper music controls remain independent. No standalone map-specific audio DLL or client settings change is required.

Recognized outgoing start messages and later updates for their GUID are limited for every recipient. Event hashes support original and lowercase names. Sound position and other well-formed packed parameters are preserved. Existing quieter volumes are never raised. Invalid packet layouts are left untouched and counted, active GUID tracking is bounded, and missing configuration disables the feature. Rules reload on map start; `css_zr_audio_reload` applies edits to subsequent sound starts without restarting the map. `css_zr_audio_status` reports rules, adjusted/rejected messages and tracked events. Runtime edits remain protected by IaC's seed-only copy.
