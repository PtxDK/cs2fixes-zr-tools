# Zombie route editor

Open **Admin → Zombie Escape tools → Cycle markers (Off / On / Details)**, then **Zombie Route Editor**. Pick free keys in the CS2 console. These examples replace any existing F7 and F8 bindings.

```cfg
bind "F7" "css_zr_zombie_waypoint"
bind "F8" "css_zr_human_waypoint"
```

F7 edits red zombie waypoints and removes an aimed blue CT action. F8 edits blue CT actions and removes an aimed red waypoint. Use `!zrbinds` or `css_zr_binds` to repeat the instructions. Use free-fly mode when editing from Spectator.

See [common waypoint placement mistakes and how to test a fix](../docs/waypoint-placement.md) for examples from live runs.

## Create and edit

Click empty ground to begin a route or click an existing marker to select it. With an active route, click beyond its open end to extend it. For a point with several exits, select the segment you want to edit.

When appending, click a point on another route to merge. Click the same point again within **three seconds** to cancel the merge, restore the weights and activate the destination route. The draft must be unchanged. During insertion, on a finished route or within the same route, clicking a different point selects it directly.

The editor writes updates atomically. The overlay refreshes immediately. A bot keeps its current graph until it acquires a new snapshot, usually on respawn or the next round.

## Commands

| Chat | Client console / bind command | Purpose |
|---|---|---|
| `!zrzombiewaypoint` | `css_zr_zombie_waypoint` | Delete an aimed CT marker, otherwise select, cycle, merge or place a zombie point |
| `!zrride <number>` | `css_zr_ride <number>` | Reattach an existing RIDE to the aimed platform top without rewiring its route |
| `!zrrouteundo` | `css_zr_route_undo` | Remove the selected route's last point |
| `!zrrouteinsert` | `css_zr_route_insert` | Infer a route from the aimed point and insert after it |
| `!zrrouteinsertstop` | `css_zr_route_insert_stop` | Finish insertion and return to normal append mode |
| `!zrhumanwaypoint` | `css_zr_human_waypoint` | Place or cycle a blue CT marker, or delete an aimed zombie point and reconnect its paths |
| `!zrroutenew` | `css_zr_route_new` | Start a separate route |
| `!zrroutebranch` | `css_zr_route_branch` | Start a branch from the aimed existing point |
| `!zrroutearrows` | `css_zr_route_arrows` | Cycle your private marker view |
| `!zrroutejump` | `css_zr_route_jump` | Cycle the aimed point |
| `!zrroutecrouch` | `css_zr_route_crouch` | Place or convert a crouch point |
| `!zrrouteladder` | `css_zr_route_ladder` | Force a ladder point |
| `!zrrouteattack` | `css_zr_route_attack` | Mark an attack target |
| `!zrrouteattackclear` | `css_zr_route_attack_clear` | Change an attack to walking |
| `!zrroutedeleteall` | `css_zr_route_delete_all` | Delete the point and every connection without reconnecting |
| `!zrrouteprobe` | `css_zr_route_probe` | Trace placement without changing the route |
| `!zrwin` | `css_zr_zombie_win` | Toggle the [trial finish](../Trials/README.md#zombie-test-finish) |

## Cycle a selected point

Both waypoint binds copy the aim at keypress. The game applies the edit on its next frame so first-use placement, file saves and marker updates run outside CS2's network command budget. This also applies to the first point on a new map. A map change, disconnect, change of camera pawn or loss of permission cancels the queued edit. A deferred edit taking more than 50 ms logs a timing warning for diagnosis.

Click the selected point again to move through the choices in `WaypointCycle.cs`. After WALK or LADDER comes JUMP. ATTACK appears only when a target is available. For a breakable window, aim at the glass from the side the bots will approach. A usable ladder takes priority. If the glass covers a ladder and blocks the climbing position, the editor tries ATTACK on the glass instead. The bot still needs a clear standing position on your side of the window. The remaining choices are SLOW, WAIT, STACK, RIDE, CROUTCH, LOCK, TRY, BRANCH, X and back to WALK. BRANCH and X are editing actions. X detaches the point as a walking start. Only movements are saved in the draft.

For tight passages and breakable targets see [crouch placement](../docs/crouch-points.md) and [attack points](../docs/attack-points.md).

## Visualizing route points

**Admin > Zombie Escape tools > Show / hide markers for player** lists other connected players, including spectators. Select a name to show or hide zombie paths, arrows, action labels and CT markers without numbers or versions for that player only. Sharing ends on disconnect and grants no editing or admin permissions.

**Cycle markers (Off / On / Details)**, `!zrroutearrows` and `css_zr_route_arrows` cycle the same private view.

1. **Off** is the default.
2. **Markers** shows the route, action labels and WIN beacon without waypoint numbers.
3. **Details** adds numbers and map versions to zombie and CT markers. Chat shows the current map, UTC revision, Workshop item and manifest to you alone. The next press turns everything off.

A tag such as `#42 v20251114.221321` means waypoint 42 on the Workshop revision updated on 14 November 2025 at 22:13:21 UTC. After [a qualifying run](../Trials/README.md#workshop-verification), the newest verified version appears first and the original placement version follows in parentheses. Unknown dates are omitted. A point with no version history shows only its number. Cycling keeps the Zombie Escape tools menu open.

New zombie points, manual CT actions and recorded CT steps save `mapVersion.placed` with the Workshop item ID, manifest ID and Unix update time. The route file's top-level `version` still describes the JSON format. ZR Tools checks the local Steam Workshop installation in the background when the map loads. It matches the map inside a VPK to the installed manifest. If the lookup is pending, missing, unreadable or ambiguous, the map loads normally and editing remains available with unknown placement versions.

V-shaped arrows show outgoing connections. Zombie routes are light red with brighter, thicker strokes on the selected route. CT markers are blue. Terminal points use X markers. Colors follow each admin's own selection. Admins can also share the overlay with another player. Use `!zrroutearrows` or bind `css_zr_route_arrows` to a key. This does not spawn solid props or alter pathing. Markers refresh after route edits and round starts. Visibility persists across maps and reconnects until plugin/server restart. Visualization shows up to 512 outgoing or terminal markers. Route defaults accept any nonempty valid route. Actual route movement still requires at least two points.

See [Branching routes and junction percentages](../docs/branching-routes.md) for the in-game route editor, merges, splits and 1% routing.

Use `css_zr_route_arrows_show name-or-steamid` in the server console to show markers to a connected route admin. `css_zr_route_probe_at x y z eyeX eyeY eyeZ` replays a placement trace.

## Jump and climb

Route placement now fits the full standing hull to uneven terrain, with bounded adjustment and clearance/support/visibility checks. See [point-picking tests and diagnostics](../docs/branching-routes.md#picking-points-on-uneven-surfaces).

Place the next point beyond the obstacle to supply the jump direction. Bots run up before the marker and trigger the crouch-jump within 8 horizontal and 24 vertical units of it. Place it at takeoff and allow space on the approach. There is no planned side shuffle. Duck begins after takeoff. Native goal refreshes yield during jump control. Recovery alternates normal/crouch jumps by cycle even if sideways movement resets its progress counter. Jump points display JUMP in the selected or inactive route color. Bots read updated drafts on their next round/spawn route reset.

The normal point command `css_zr_zombie_waypoint` / `!zrzombiewaypoint` detects vertical ladder collision and saves a climb instruction automatically, including during insertion. Ordinary walls and horizontal landings retain normal placement. `css_zr_route_ladder` / `!zrrouteladder` remains an explicit override. Place an approach point before the ladder and a normal landing point on its open exit side. Use **Insert points after aimed point** to edit the middle of a path. Ordinary placement appends to the selected route. X means that point has no outgoing connection, while brighter red indicates the selected editing route.

Ladder icons have exactly six lines: two rails and four rungs. Thin light red 3D lines show actual graph connections, including vertical climbs, with gaps around icons. Shared ladder junctions draw one icon. All markers retain private per-admin selection colors and the existing show/hide setting.

### Ladder surface detection and repair

Normal point placement checks the ladder collision layer behind decorative rungs and accepts inclined ladder surfaces. The explicit ladder placement tool can convert an existing point without moving it or changing its connections.

Server-console diagnostics: `css_zr_route_ladder_probe <point> [point ...]` inspects saved points. `css_zr_route_ladder_repair <point> [point ...]` converts confirmed ladder surfaces. A reference can be a current point number or an invariant `X,Y,Z` coordinate token, useful when editing renumbers points. Repair preserves existing ladder types and facing, and uses consistent adjacent ladder facing when available. Existing bots need a fresh navigation route snapshot to use saved type changes.

## Branching and slow walking

**TRY** immediately arms a branch. Place the next zombie waypoint on empty ground to start a new path from the TRY point while keeping the original continuation. Click the same point again to cycle instead. Place ordinary walking points along each reversible approach and a point beyond each possible obstruction. The bot chooses by the configured percentages. After six seconds without getting at least 20 units closer, it retraces the points it reached, ignores distractions on the way back and picks a remaining exit by weight.

On a nearly level WALK, a grounded bot can turn back sooner. After 1.5 seconds without progress it checks up to 144 units ahead at chest height, above the centre and on both sides. A broad wall on two consecutive checks half a second apart can trigger a return after two seconds. Players, triggers and recognised breakables do not qualify. Progress, a pause or a clear check cancels the evidence. The log shows `TRY RETURN` with `reason=barrier` or `reason=timeout`. The return walk uses the full timeout.

A bot retries the full set after exhausting all exits. Each bot remembers the TRY junction for up to 20 reached waypoints on its current branch. Reaching the 21st waypoint clears that memory and restores normal recovery. Reaching a merge, another split or a special traversal such as a jump ends the trial. Place TRY before a reversible stretch, not a one-way drop. No additional polling timer is used.

**BRANCH** starts a route from the selected waypoint. **X** uses the standard endpoint marker and immediately moves the selected point into its own route, as a walking point. Each old route reconnects across the gap. Place the next waypoint to extend the new route. The X follows the endpoint. Cycle the detached start again during the same map to restore its original connections. Later additions remain a separate path. Restoration refuses conflicting edits. The layout is saved immediately, but the restore history expires on map change, plugin reload or restart. The same cycle applies to the jump-toggle tool. Changing type preserves position and route connections.

A slow point holds the walk button from halfway along its incoming leg until halfway along the chosen outgoing leg. At junctions the bot uses the branch it actually follows. Adjacent slow points keep walking continuously. This applies to human and zombie bots, including pursuit while inside that route segment. The existing 250 ms navigation update computes the zone. Input application performs no extra collision traces. Saved edits are picked up when a bot acquires a fresh route snapshot (for example after respawn or the next round).

### WAIT points for elevators and timed transport

Cycle an existing point to **WAIT** with `css_zr_zombie_waypoint` or the route editor's cycle item. Place it inside the elevator where bots should stand, connected to the landing/exit point (which may be far away or at a different height). The marker reads `WAIT`. Crouch markers now read `CROUTCH`. Connection lines appear in both visible modes. Point numbers appear in Details.

Bots approach within 24 units, then stand still and choose the next branch once. They ride with the platform instead of trying to return to the original boarding height. Every 0.5 seconds, a waiting bot checks whether its selected exit is within 192 horizontal units and 18 vertical units, has a clear standing corridor, and has supported floor along the exit. A closed door, open shaft or distant landing keeps the bot waiting. Waiting overrides enemy pursuit and obstacle jumping, and is exempt from the 20-second stuck kill. It sends no Use/E input: keep an attack/use point before WAIT if the elevator needs activation. A terminal WAIT holds indefinitely until round reset, respawn or external position relocation. No arbitrary timer releases a bot into a shaft. Actual map teleports use the existing position-jump reanchor instead of counting as successful traversal.

### Consecutive ladder climbs

Use ladder markers along each ascent and a walk point on each landing. Keep the next ladder connected directly to that landing. For a low pipe, use a crouch point on the exit side. A WAIT point is for transport and suspends ladder control.

Once attached, bots can combine forward and right strafe at a 45-degree yaw offset on intermediate ascending segments. The final climb uses forward input and the existing exit steering. Successful landings allow another mount after 150 ms. A bot already attached above a walk landing can advance to its sole connected ascending ladder within 64 horizontal units. After a fall, recovery searches the bounded history for a nearby lower climb.

For Moria trials, stop counting at the first simultaneous map teleport. Track each branch separately. Require continuous ascent from the lower ladder through intermediate heights and a walking exit on the upper platform. Exclude WAIT travel and external relocations. On Raccoon, verify the transition from ladder movement to a crouched traversal along the pipe.

### LOCK route point

Use the usual `css_zr_zombie_waypoint` bind on an active route to cycle from CROUTCH to LOCK. Mark the turn around a transparent barrier. Bots ignore human sightings and forget the last chase target while approaching LOCK and until they reach the following waypoint. Place that exit beyond the wall. Chain LOCK points for longer detours. Normal pursuit resumes after the exit.

### RIDE platform point

Put a **WAIT** on safe ground outside the platform's travel path. Aim at the visible top of a uniquely named moving lift or track train and press `css_zr_zombie_waypoint`. The usual bind places an attached **RIDE** when appending or inserting a point. You can also cycle an existing point to RIDE while aiming at the moving top. The editor saves the platform's name, class and local offset. The RIDE label and connecting lines follow it on the marker refresh.

To attach an existing RIDE, aim at the platform directly over a single unbound RIDE and use the same bind. If several markers overlap or the deck has moved sideways, aim at the desired spot and use `!zrride <number>` instead. Confirm the point number after deleting any marker. An unnamed or ambiguous platform cannot be attached by name. A plain RIDE on the initial deck still supports contact-based riding.

Put the next point on the landing within 192 units horizontally and 18 vertically when docked. Bots hold still on the same platform until the exit corridor and floor are clear. Losing support or waiting 60 seconds cancels the hold. RIDE requires a following point and does not summon the platform.

### STACK rally point

With the route active, click a WAIT point again using `css_zr_zombie_waypoint` to change it to STACK. Put it on solid ground with an outgoing route. The first grounded bot within 24 units starts a shared 20-second timer. Later arrivals wait only for the remaining time. Bots resume their own routes together on the next navigation update, with independent junction choices and normal pursuit. No group persists. The next arrival starts a new timer. Round and map starts clear the timers. STACK does not check elevator exits, so keep WAIT for platform crossings.

## Where to read the code

`RouteTools.cs` dispatches the two binds. `WaypointEditor.cs` applies a cycle or detach action. `RouteDocument.cs` describes the saved file and projects it into `RouteGraph.cs`. One `GraphCursor.cs` instance per bot follows those connections, remembers a short return path and picks weighted exits. Display numbers start at one. Graph indexes start at zero.
