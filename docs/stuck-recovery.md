# Twenty-second zombie stuck recovery

The navigation watchdog samples every 0.5 seconds. An alive zombie bot on an unfinished saved route, or handling an attack point, is considered stuck when it stays within 24 units of its sampled position for twenty continuous seconds. Commanded movement and apparent attempts to jump do not hide genuine lack of displacement. Grounded vertical movement, ladders, water movement and moving elevators count as progress. Airborne jump height alone does not reset the timer, so repeatedly bouncing into a closed door still times out.

The timer resets during confirmed productive attacks (target health actually decreases or a damaged entity is removed), and during deliberate attack queues waiting for a reserved slot. Human bots, dead bots, intentional bot-nav holds, map transitions, and the admin navigation test are excluded. After leaving an exempt state the bot gets a fresh twenty seconds. Damage against a living human also counts as productive combat.

Recovery uses the internal server-console-only `css_zr_bot_stuck_recover <userid>` bridge. It rechecks that the target is an alive zombie bot and initial infection is finished, then kills it under the scoped ZR round-end guard. Normal server respawn is preferred. If that same bot remains dead after six seconds in the same round/map, a guarded direct respawn is used. It never respawns a human, a disconnected/replaced controller, a later round, or an already living bot. Kill requests have a twenty-second per-bot minimum interval; the previous ten-second idle-only direct-respawn watchdog is replaced.

Diagnostics: server console `css_zr_bot_stuck_status` and console log entries `STUCK KILL REQUEST`, `STUCK KILL`, `STUCK RESPAWN FALLBACK`.

## Human bots before initial infection

Round end/prestart switches the bot spawn policy into the preinfection phase. All bots, including manually added extras, allow native human spawn/cure. Round start and bot-spawn callbacks repair any remaining living zombie bots into humans. The crosshair spawner respects the same phase. Initial infection still prefers bots for the native quota, fills remaining required slots with humans, and then converts extra bots to ordinary zombies. Later zombie respawns remain zombies.

## Floating route point deletion

Use the existing `css_zr_human_waypoint` / `!zrhumanwaypoint` command or Delete aimed point in the route editor. It now picks saved marker positions along the camera ray, without requiring the marker to be on a surface. Nearby markers within 24 units of the ray are ranked by crosshair alignment, then depth. The first solid surface limits selection so points behind walls are not selected. The former surface-near-point fallback remains. Route deletion still reconnects edges and rebases insertion state; free-fly spectator camera works as before.
