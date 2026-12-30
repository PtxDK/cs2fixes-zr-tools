# Bot navigation

Read `AutomaticRoutes.cs` first. The same code runs for all maps, including the [solo test](#one-bot-test). Map data comes from [saved routes](../Routes/README.md) and navigation meshes.

## A movement update

1. **Acquire a route.** Every 250 ms, `TickAutomaticRoutes` visits live bots except the protected CT. Bots acquiring a route in the same update share a graph. Each bot owns its own cursor and movement state in `AutomaticRoute.cs`.
2. **Choose an action.** `UpdateBotRoute` handles position jumps and falls first. A platform hold, ladder, obstacle or attack can take control. Pursuit can change the goal while the cursor continues to observe reached points.
3. **Advance or recover.** `AdvanceWaypoint` validates the next arrival. Ground recovery can rejoin a connected point. `IssueRouteGoal` sends a native MoveTo only when no more specific controller owns steering.
4. **Apply input.** `NavigationLifecycle.cs` writes the cached actions in order every tick. WAIT runs last so a hold can suppress movement.

See the [decision flow](../docs/bot-decision-flow.md), [bounded recovery](../docs/bounded-route-recovery.md), [stuck detection](../docs/stuck-recovery.md) and [traversal recovery](../docs/traversal-recovery.md).

## Admin follow

A follow order overrides only the selected bot. Each quarter second the bot checks the admin’s current position. It checks the floor and body clearance for the next stride, so a walkable slope can lead to an admin on higher ground. When the admin rounds a corner the bot can retrace up to 24 recent grounded positions. Native navigation handles obstructed approaches with at most one new path request per second. The server console command `css_zrnavstatus` reports the follow mode, distance, height and trail length. Releasing a bot lets it acquire the nearest saved route again. The two plugins share pawn handles with serial numbers through the application domain. Orders expire when either pawn leaves play.

## Steering and recovery

**Direct movement.** `CornerSteering.cs` uses the line to the goal for the view. A correction for sideways momentum can change the direction of movement without swinging the camera. `TravelView.Step` takes the shortest yaw turn at up to 360 degrees per second and moves pitch toward level at up to 180 degrees per second. It projects the corrected direction onto the new forward and left axes, so the bot can strafe through a turn immediately. After a gap longer than 100 ms it starts again from the pawn's view. These limits apply while the corner controller owns input. Combat, jumps and ladder exits can still change the view.

**Climbing.** On an attached, ascending vertical ladder, `LadderApproachSteering.Centering` measures the sideways distance to the rung across the face. The bot faces into the ladder and presses forward between rungs. It adds a bounded sideways correction only when it drifts more than 32 units from the line. Turning 45 degrees for a diagonal climb can pull a bot onto another face in a narrow shaft. Sloping ladders, downward movement and dismounts keep their own controls. A running jump toward a ladder skips the settling delay at 120 units per second of forward speed. A slow or backwards approach can still take time to align.

A bot stalled just below a WALK exit checks for a breakable panel within knife reach directly overhead. After a clear strike opportunity it checks again on the next 250 ms route sample. A player blocking the trace prevents the strike. Other clearance probes keep their one-second interval.

First ground contact can leave the bot balanced on the lip. If the checked WALK landing is still ahead, the bot keeps walking toward it until the next route update. This prevents a native jump back into the shaft. A passed marker, sideways crawl or JUMP exit never requests this extra step.

**Uphill stalls.** The sampled obstruction check observes movement within 40 horizontal units of its starting position. A grounded bot targeting a WALK 48–336 units away and more than 18 through 68 units higher can retry after one second. A moving bot resets the observation. The existing support and clearance checks must still approve the retreat lane. The three-second cooldown, ordinary four-second stall window and airborne checks still apply outside the early retry.

**Walking off a ledge.** For a connected WALK to a lower WALK, the bot checks that the landing has a floor and that a player fits through the opening. Native navigation can turn the bot back between those checks. The controller now keeps the verified input for at most 450 ms, without refreshing its timestamp. It releases that input on takeoff, a goal change or leaving the approach. A fresh probe must approve the next interval.

**Swimming.** A swimmer can lose ladder contact after advancing the cursor to an upper rung. After two seconds without progress, `SwimmingSteering.PreviousMount` can recover a reachable lower rung on the same ascending chain if the target is more than 112 units above the swimmer. It stops at a non-ladder edge. The existing lane trace, branch checks and retry interval apply. No new graph search or hull trace runs in the per-tick input writer.

See the [placement guide](../docs/waypoint-placement.md) for deciding when to change a marker. Use the [trial results](../README.md#latest-progression-and-regression-results) to check whether a local improvement translated to more arrivals.

## Narrow approaches and doors

Keep steering through the handoff between long walk segments. A low incline can block a horizontal hull. Before jumping, check whether a bot can walk the rise in supported steps. After a ladder, accept a close, grounded landing on the intended exit. The larger sideways tolerance applies only to crouched exits.

For a WALK to WALK climb taller than a standing player, `RouteTerrain.OnRise` checks the recorded grade. `ClearLandingPath` checks at most 112 units ahead in steps of at most 16 units, using the player's width for both floor and body clearance. A waypoint can count as reached while the bot is still climbing. Continue steering toward the next forward WALK until the bot is within one step of the crest. A gap, obstruction or stall returns control to normal navigation. Explicit jumps and ladders keep their own controls.

**Missing jump landings.** When a grounded bot misses a direct JUMP → CROUCH, it checks the landing before committing to another run-up. If the floor has gone, it can aim one or two points farther along a single path. Every skipped surface must be missing and the new destination needs a supported, clear walk. The redirect leaves the actual arrival count unchanged. It cannot skip a normal crawl, a ladder exit, a RIDE or an interaction.

A crowd can hide a breakable from the front bot. During route following, trace the panel without players and check for allies between the attacker and the hit separately. Pursuit keeps the normal player trace. At consecutive side-by-side breakable markers, bots reserve straight knife positions before sharing panels from the sides. The floor check uses the full width of a bot on ramps and ignores players. A closer bot already in the lane gets first choice, and the attacker checks for teammates before swinging. Waiting bots hold if their assigned position lacks a supported path. When the trace hits the frame beyond the marked face, bots check for remaining boards at other heights before leaving the queue. Unnamed panels work too. Each front bot checks its own lane at several heights. If that bot has recently done damage during a batch of ten swings and the passage is still blocked, the bot keeps its place for the next batch. A missed batch still triggers a movement probe. Connect the markers in order across the face and place a WALK beyond the opening. A branch, switch or second obstacle in depth ends the row.

Once per second a bot confronting a breakable checks for a way through. For a marked panel, the exit WALK must be at least eight units beyond its face. A WALK beside the panel can be clear while the panel still needs to be hit. At a single side panel, bots trace past teammates to check whether the panel is gone and leave the exposed wall or door alone. The knife lane must still be clear before they swing. It tries the direct walk first, then checks either side, up to 128 units. It checks a full standing hull and supported footing on the approach, through the gap and out to the WALK. A clear path releases the knife and the reserved position. A closed gap or missing floor leaves normal attack handling in control. See [BreakablePassage.cs](BreakablePassage.cs).

## Moving platforms

[Placement](../Routes/README.md#ride-platform-point) records the attachment in local coordinates. `MovingPlatform.cs` resolves a unique named mover. The navigation plugin keeps only its round-local handle and offset. Legacy RIDE points can bind to the deck under their saved position. A missing attachment leaves the route readable. A WAIT must see a clear, supported approach onto the correct deck before release. If a bound lift rests below a solid world floor, bots can stand on the pad over the anchor and wait to be picked up. An elevated platform does not qualify. Place WAIT far enough back to allow for braking.

For a vehicle crossing a gap, attach RIDE to the deck while it is at the boarding stop. Place the next waypoint at the destination. On trips over 512 horizontal units, `RouteWait.AtBerth` checks the live anchor against the saved stop (24 units horizontally, 12 vertically). A bot can step down up to 72 units or jump up to 56 within a 164-unit approach. The landing must be on the attached vehicle and the body trace must clear the opening. The gap itself need not have floor. An ordinary WAIT or vertical lift still checks the entire walk.

A vehicle can pick a bot up while it is still holding at WAIT, before it reaches the RIDE marker. The route sample recognizes the passenger when the bot is on the exact attached entity, more than 192 horizontal units from the boarding marker and closer to the single WALK exit than the boarding marker was. This applies only to trips longer than 512 horizontal units. The bot then holds on the vehicle and uses the ordinary exit checks. A nearby player, a different platform or a vertical lift cannot trigger this transition.

Put the first WALK after a long RIDE on solid ground outside the vehicle, where the opening passes the landing. The bot can leave before the vehicle stops if that point is within 164 horizontal units and between 160 units below and 52 units above the deck. For a rise over 18 units, the bot uses the same checked jump as on boarding. The landing must be clear and supported by something other than the vehicle or another player. On a jump to shore, the bot steers against sideways momentum from the vehicle and releases forward input after the short jump hold and landing. Boarding still aims at the moving deck. Marking the cabin floor again can strand riders during descent.

On a ladder, the existing clearance check can detect a breakable panel overhead. A stalled climber with a knife looks up and attacks for at most a quarter second. The trace runs at most once per second during a stall. If the panel remains solid, inspect its damage settings and the approach before moving the exit.

For a level gap, place JUMP on the takeoff and WALK on the far side. With 128 to 224 units between them and at most 22 units of elevation change, `RouteJump.LevelLanding` uses the existing sideways drift correction. When that WALK is the only exit and the bot is running toward it at 120 units per second or faster, the takeoff can also register within 20 units of the marker while staying within eight units along the direction of travel. This lets a slightly off-center runner jump without turning back or launching too early. The normal height and ground checks still apply.

For short consecutive jumps, a slow bot gets a brief run-up. For a jump across a gap into a rising ladder, place the first ladder marker on its face. Jump steering corrects sideways speed during the approach and hands control to ladder guidance on contact. Vertical climbs and drops use the usual ladder controls.

On a rising JUMP → JUMP → WALK sequence, native movement can clear the steps before the route registers a takeoff. The sampled update accepts the upper WALK when the bot is grounded within 24 horizontal units and eight vertical units of it. The check requires a clear, supported path across the landing and ignores teammates. It never advances through an undecided split or an active TRY detour. The tick handler does no extra tracing.

`MovingDeck.cs` handles jumps leading through a short sequence of walk markers onto a descending ride. It checks floor at takeoff and landing on the route sample. Once supported, bots advance to the marked part of the moving deck and wait for an exit. A verified jump past a missing exit step targets the next walk marker so the bot keeps moving forward. Branches and other movement instructions stop this lookahead.

## One-bot test

Start with no bots, a zero quota and a graph with at least two points. `SoloTrial.cs` requests one bot and places it at the first waypoint. The normal route loop then chooses branches and handles recovery. A [full CT test](../Trials/README.md) and a solo run cannot share the quota.

| Chat | Client console / bind command | Purpose |
|---|---|---|
| `!zrnavroute` | `css_zrnavroute` | Start one bot at point 1 on the normal graph |
| `!zrnavstop` | `css_zrnavstop` | Stop the route run |
| `!zrnavjump` | `css_zrnavjump` | Manually verify jump input on the single zombie |
| `!zrnavstatus` | `css_zrnavstatus` | Navigation readiness and recovery status |

## Collision and movement

Climb guidance centers sideways before mounting, verifies the base floor and a clear supported approach, keeps its facing stable, accepts passed height markers, and checks the landing before dismounting. Normal approach points immediately before ladders require 24-unit horizontal / 32-unit height proximity. Turns are bounded. Enemy pursuit and ordinary obstacle recovery yield during guidance. These tools assist real ladder collision and do not invent missing map/NAV links.

### Swimming

Bots steer toward the current route point or visible enemy and send upward/downward swim input according to target height. Decisions reuse the **250 ms automatic-route timer**. The existing input writer applies cached directions. No per-tick route searches, traces or file reads are added. Freeze time, shallow-water walking and ladder control retain their own behavior. Map/round changes and unload clear owned input. `css_zrnavstatus` reports water level and movement input. SWIM diagnostics are rate-limited.

### Breakable path blockers

Bots detect damageable `func_breakable`, `func_physbox`, physics and dynamic props with positive health within 96 units of their path. They face the actual contact point, approach knife range, and **hold primary attack** until the blocker is gone or no longer damageable. Ordinary walls, players and doors are excluded. Attack control takes priority over obstacle jumping. Detection reuses the 250 ms route timer. The existing input writer applies cached held attack, with no per-tick obstacle searches. Actual weapon damage and map filters remain authoritative: no synthetic damage or entity removal is used.

`css_zr_bot_obstacle` reports traces and attack input. BREAKABLE ATTACK logs include target health. BREAKABLE HIT logs record actual damage when reported by the entity hook. Map filters, weapon restrictions and route coverage can still prevent an individual obstruction from being cleared. See TESTING.md.

## Obstacle knife swings

During confirmed obstacle recovery, bots occasionally swing their active knife while returning to forward movement before jumping. A six-second cooldown and a short 0.2-second attack pulse are built in. There are no configuration options. A player blocking the path does not trigger this behavior. It only presses attack when a knife is active, never switches to a gun, and releases its injected attack on completion, cancellation or weapon change. Normal movement/jump recovery continues. Diagnostic logs use `[ZRJumpRecovery] KNIFE`. This can help with breakable obstacles. It does not guarantee that any given map object is breakable or within knife reach.

## Navigation settings

| Setting | Default | Meaning |
|---|---:|---|
| EnableAutomaticSavedRoutes | true | Read saved graphs for living bots |
| ForceBotRunning | true | Run when the current action allows it |
| EnforceZombieForwardGoals | true | Correct missing or diverted goals |
| GoalCorrectionIntervalSeconds | 1 | Minimum time between goal corrections |
| PursuitMeleeDistance | 96 | Keep native combat near the target |
| EnableAutomaticJumpRecovery | true | Recovery independent of route playback |
| AdminPermission | @css/slay | Permission for navigation commands |
| WaypointRadius | 128 | Horizontal pass-through radius, game units |
| WaypointHeightTolerance | 64 | Vertical acceptance limit |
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
| WaypointTimeoutSeconds | 60 | Time without progress before refreshing a goal or ending a solo run |
| RouteTimeoutSeconds | 600 | Overall solo run limit |
| RemoveRouteBotOnFinish | true | Remove the route-owned bot at run end |

Invalid or non-finite settings are rejected. Consult NavigationConfig.cs for accepted ranges. Reload ZRToolsNavigation after editing settings. Stop any route first. Owned input bits are released on map end/unload.

## Server diagnostics

| Command | Reports |
| --- | --- |
| `css_zr_run_snapshot` | Current route progress |
| `css_zr_route_recovery_status` | Target and allowed backtrack window |
| `css_zr_corner_status` / `css_zr_crouch_status` | Current steering and crouch state |
| `css_zr_ladder_status` / `css_zr_ladder_probe_at x y z landing-point` | Exit clearance or a replay of a ladder probe |
| `css_zr_bot_attack_status` / `css_zr_bot_obstacle` | Attack batches, reservations and nearby blockers |

To capture a player's inputs use `!zrjumpcapture` (`css_zr_jump_capture`) or `!zrmovecapture` (`css_zr_move_capture`) with `start`, `stop` or `status`. See [jump captures](../docs/jump-demonstrations.md) and [movement captures](../docs/movement-demonstrations.md).

## Mesh selection

A valid standalone `maps/<map>.nav` takes precedence over the packaged default. [Generate a mesh](../docs/nav-generation.md) in the separate generator, then place it with its metadata under `navmeshes/`. Packaging validates each file. A positive area count alone cannot guarantee a path between two points.

## Recovering from stationary jumps

An ordinary walking target can stay unreachable even as the bot repeatedly gains height. The sampled route update watches horizontal progress. After a stalled takeoff or a longer standstill it checks floor support and a player-sized hull for a new run-up. The bot alternates sides on retries. Two rises from the low band also allow a brief lateral input when the route update never sees a landing. A bot suspended at the same height for four seconds can also try this input. A continuous fall cannot qualify. Checks stay out of the tick handler.

The retry preserves the current cursor and yields to special movement, attacks, waits and pursuit. During normal play the 20-second stuck watchdog remains the fallback. Bot tests log `TEST STALL` with the bot, target and location instead of killing the bot. A grounded bot stranded for six seconds at least 192 units below a WALK or LOCK can resume from a nearby, reachable WALK or LOCK that connects back to the climb. See [ObstacleRetry.cs](ObstacleRetry.cs) for the observation window and [JumpRecovery.cs](JumpRecovery.cs) for the collision checks.

## Ladders out of water

A swimmer can end up underneath a landing. When a climb has a single ladder marker with a recorded facing, deep swimmers aim 72 units in front of it. Once the marker is within 112 units vertically, they swim into the face and release jump near contact. Multi-marker climbs retain their recorded approach from depth. A swimmer swept behind a nearby ladder backs out below the lip. This uses the existing 250 ms steering sample.

If the bot falls from a shared landing, `SwimmingSteering.PreviousMount` can retrace the last incoming edge it actually used. It still checks the return path and the cursor's recovery limits. A bot with no known approach cannot choose an arbitrary incoming ladder.

For a ladder ending at a JUMP marker, the exit probe checks the floor and corridor. On landing, steering passes directly to the takeoff controller. Crouched exits keep their own landing check.

## Raised steps and low passages

Keep the jump marker at takeoff and put the next marker at the intended landing height. Use a crouch marker inside a low opening. A flat walk marker on a box lip can lead into a crawl or another step up. No new marker types or configuration settings are needed.

- **Approach.** A short, level walk can cross a tight turn between samples. `GraphCursor` checks the segment against the original radius and still checks visibility. A verified walk corrects sideways drift and suppresses native jumps until another controller takes over.
- **Takeoff.** The bot can build forward speed after a slow crawl. On closely spaced rising jumps it can prepare the next takeoff in the air but must land before jumping again. A bot directly below a takeoff uses the outgoing direction only when there is one exit.
- **Landing.** Both steps of a raised sequence require the right height. A failed jump into a crawl that gained less than one step gives the bot time to release duck before a retry. A sideways ladder dismount can advance to the next crawl marker only after a confirmed landing near its height and position.
- **Short rising jumps.** Release forward input on landing. A bot that misses the next step can retry within 64 units if its feet are still level with the lower step. This avoids backing off a narrow ledge. When the last jump leads to a nearby raised WALK marker, use the same alignment and drift correction for the turn onto it.
- **Clearance.** `CrawlPassage.cs` samples the wall facing the bot and checks up to nine offsets for an opening. It checks the full crouched hull and floor before steering through the gap. A bot backing out can use the same alignment. If the opening is unclear, the bot can slide along the face or try a short supported approach. The tick handler uses cached directions and current velocity without searching or tracing.

Use `css_zr_crouch_status` to check the selected lane and `css_zr_corner_status` to see why a walk was accepted or rejected. See the [recovery trials](../docs/experiments/2026-12-25-raccoon/README.md) for what the finish counts measure.
