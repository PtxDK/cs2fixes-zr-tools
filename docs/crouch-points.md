# Crouch route points

Use `css_zr_route_crouch` (chat `!zrroutecrouch`) or **Zombie Route Editor → Place / cycle zombie waypoint**. It adds a point, or converts the aimed existing point. In insertion mode it retains the original continuation.

The usual `css_zr_zombie_waypoint` automatically falls back to crouched clearance when standing placement fails. Crouch points use a 32×32×54 hull instead of the standing 72-unit height. Their marker shows a crouched figure under a low roof.

Place several points close together along narrow pipes or crawl spaces, then a normal point outside the low ceiling. Bots crouch while approaching crouch points and through the outgoing leg, and stand only after reaching a normal point with standing clearance. Ladder exits toward crouch points check crouched clearance. Native jump recovery is suppressed during crouch traversal.

Nearby clear crouch legs use cached forward steering, with corridor traces on the existing 250 ms route update, not every tick. No jumping or teleporting across gaps is introduced. Existing bots retain their route snapshot until their next route reset/spawn.

Crouch placement uses a 0.03125-unit floor margin, so lifting the hull does not reject pipes with almost exactly crouched-height clearance. Standing placement retains its two-unit margin.

Raccoon autonomous tests exposed descending ladders and tight crouched exits. Direction now follows incoming point heights. Descending rungs cannot be accepted at the upper floor. Crouched exit/crawl clearance uses actual feet and supported floor heights without a two-unit upward offset. A validated exit can issue one short native jump press if still attached. Mount and exit collision probes are throttled to 250 ms.


### Descending from crouched platforms

Crouch steering can now follow a lower connected waypoint across a box top before dropping. It validates a 24-unit horizontal lookahead against the full crouch body and checks support no more than 96 units below. This avoids tracing diagonally through the box itself. Native route goal corrections yield while validated local crouch steering is active. Once the bot drops more than 18 units below the previous crouch point, it can stand if headroom is clear rather than carrying the old platform crouch requirement across the floor. Clearance checks remain in the 250 ms route update.

Server-console diagnostics: `css_zr_crouch_status` reports each bot's loaded target, movement type, cached local goal, jump ownership and loaded point count. Saved route edits are adopted at the next route initialization (spawn/round reset); a running bot may still use its older snapshot.

Regression validation covers placement, bounded exits and recovery. Actual traversal results require live observation; bounded floor/headroom validation is retained.


Automatic placement also compares fitted standing and crouching positions. If standing requires shifting more than eight units sideways but a crouching hull fits substantially closer to the aimed spot, normal point placement chooses crouch instead of silently moving the point out from under the roof. Existing saved walk points retain their type; this affects newly placed points.

Captured classification case: Raccoon feet (-239.95932, -8538.243, 896.03125), crouch fit at original XY and Z=896.0625, standing fit shifted sixteen units along Y. Standing hull checks remain unchanged. When a fall leaves a crouch destination above the reachable jump range, the movement controller releases premature crouch (if headroom permits) and searches at most eight connected predecessor steps for a nearby approach at the bot's current floor height.


With a route active, aim at any existing marker and press the normal `css_zr_zombie_waypoint` bind again. Any non-jump movement type becomes jump; jump becomes walk. This works for middle points, finished routes and insertion mode. Conversion clears obsolete attack and ladder metadata while preserving route edges. With no active route the first click selects its route; points outside the active route retain merge behavior. Explicit `css_zr_route_jump` / `!zrroutejump` and the menu toggle use the same conversion.

Route visualization includes a small white world-text number above every point. Labels match the one-based point numbers in junction menus, including shared points. They follow the same private route-arrow visibility toggle and are removed with the markers on refresh/unload/map change. Each point uses one text entity, without extra beams to draw digit strokes.


### Ladder handoff candidate and verification limits

Ladder mount/exit geometry probes exclude player/NPC contents so crowding does not classify the map opening itself as blocked. Physical player collision still applies. Mount checks use crouched height when the bot is crouching and avoid a two-unit floor lift; crouch exit support margin matches tight point placement. Raised-box approach recovery does not run while ladder guidance is active. `css_zr_ladder_status` compares the original player-inclusive and geometry-only exit traces. Geometry probes remain throttled to 250 ms.

This candidate passed 492 regression checks, but a new measured ladder success rate has not been established. Map-triggered teleports and other position discontinuities never count as successful traversal. A successful ladder attempt must show the continuous climb followed by a grounded exit onto the pipe before map catch-up actions occur. Reaching later points after a ladder timeout is not evidence that the ladder worked.

Raccoon elevator investigation: boarding points 285/356 connect to upper-floor points 286/357. Logs show repeated native-goal correction outside the right elevator while targeting 356; no successful boarding was established by that evidence. The present controller has no dedicated moving-platform boarding/ride handoff. This remains a separate unresolved traversal limitation.
