# Zombie bots and routes

## Behavior

CS2Fixes ZR Tools enforces living bots as zombies through native spawn/cure hooks. Menu spawning ray-traces the admin's crosshair onto floor, checks space, requests one additional T bot with quota, infects it and places it at that location. Spawn/kick operations are admin actions; the package does not enable a permanent bot population by default.

Native AI handles sight, pursuit and combat. With a generated NAV, a zombie can pursue visible humans independently of route commands. The operator confirmed a bot followed them to the end of Naruto after recovery improvements. This validates that observed pursuit run, not autonomous completion of every route or every ZE map.

## Draft recording and playback

Bind `css_zr_route_point` to a key. Each press saves the floor point under the crosshair. `css_zr_route_undo` removes the last point. Drafts are per-map and persist across restarts. The live editor file is separate from DLL release files; deployments must not overwrite ongoing in-game edits.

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

## Automatic population mode (local test)

`zr_auto_bots 1` enables automatic population control; `zr_auto_bots 0` disables it and clears bots. Query `zr_auto_bots` for current humans/target. Admins can use `!zrautobots 1` or Admin > Zombie Escape tools > Automatic bot population. `AutoBotsDefaultMode` defaults to `route`: maps with one or more valid saved route points enable automatic bots, and maps without points disable them. Adding the first or removing the last point updates this default live. Console/menu overrides last until map change or plugin reload; `zr_auto_bots auto` or **Use map default** clears an override. Set `AutoBotsDefaultMode` to `configured` to use `AutoBotsEnabled` as a fixed default instead. `AutoBotsPopulationCap` defaults to 13.

Connected authenticated humans count, including spectators/dead players; bots and HLTV do not. Desired bots = min(max(1, humans-1), cap-humans), with zero bots if no humans or humans >= cap. Targets for 0-13 humans: 0,1,1,2,3,4,5,6,5,4,3,2,1,0. Native quota normal controls population, reconciled on joins/leaves/maps and every second. Round-start bots still wait for native initial infection; later spawns become zombies. The mode owns bot population while enabled; manual crosshair spawning requires it OFF. Kick-all disables it to avoid immediate replacements. Human players are never kicked to enforce the cap.

## Visualizing route points

Admin > Zombie Escape tools > Bot route editor > Show bot route arrows toggles private V-shaped arrows for every outgoing connection. The selected editing route is green, other routes blue, and terminal points use X markers. Colors follow each admin's own selection. Only admins who enable the visualization see it. Use `!zrroutearrows` or bind `css_zr_route_arrows` to a key. This does not spawn solid props or alter pathing. Markers refresh after route edits and round starts; visibility persists across maps and reconnects until plugin/server restart. Visualization supports up to 512 points. Route defaults accept any nonempty valid route; actual route movement still requires at least two points.

## Obstacle knife swings

During confirmed obstacle recovery, bots occasionally swing their active knife while returning to forward movement before jumping. A six-second cooldown and a short 0.2-second attack pulse are built in; there are no configuration options. A player blocking the path does not trigger this behavior. It only presses attack when a knife is active, never switches to a gun, and releases its injected attack on completion, cancellation or weapon change. Normal movement/jump recovery continues. Diagnostic logs use `[ZRJumpRecovery] KNIFE`. This can help with breakable obstacles; it does not guarantee that any given map object is breakable or within knife reach.
