# Attack points for map blockades

Attack points are saved route nodes with a separate aimed damage target. Use the existing `css_zr_zombie_waypoint` bind: aiming at `func_breakable*`, `func_physbox*`, damageable physics/dynamic props, doors, or standard, physical, rotating and momentary buttons creates an attack point automatically. Confirmed ladder collision at the aimed face takes priority over automatic attack detection, even on a breakable brush. To deliberately mark the covering object for attack, use `css_zr_route_attack`. Aim around knife height on the object, on the side bots can approach from. Placement finds supported standing ground beside the object instead of using the wall contact as the bot's feet.

The marker is crossed blades, with a line to an X at the saved target contact. The editor searches up to 512 units down and checks for knife-height contact with the same object. A raised breakable such as a ladder cover can be marked from below. The editor warns when it is out of knife range. Another player or a map event must lower or destroy it before bots can proceed. Route connection lines remain visible. Add multiple attack points consecutively, then a normal continuation beyond the blockade. Consecutive connected attack nodes form a group, including points on different objects. A normal walking node separates groups. The group is computed from graph links, not entity health or shared target names.

## Runtime cycle

At an attack node, a bot reserves an available standing position in front of the marked face. Positions are spaced at least 38 units from other reserved positions; at most three candidate positions are considered for each marked face. Extra bots queue outside knife range. Different attack points still share the spatial reservation check, so nearby points do not deliberately assign overlapping positions.

The bot aims only at the saved target identity/contact and holds primary knife attack. The route timer checks actual advances of the knife's next-primary-attack tick and switches to a proceed attempt after approximately ten swings. A 12-second attack watchdog prevents an unusual weapon state from trapping the bot in that phase. A three-second proceed attempt must produce actual forward progress toward the continuation; merely looking at a clear ray is not success. If blocked, it returns to the attack point and repeats. For a connected attack group it cycles to another group member on a failed proceed attempt, so several positions/objects receive further batches. Destroyed targets release the bot and its reservation. An attack node can be an endpoint while editing, but needs a continuation to test progress through the blockade.

A short hull trace must reach the marked entity before the planned knife input is enabled. If another player blocks that trace, the bot withholds its swing. Spaced positions and queuing reduce bots knifing one another; these are sampled checks, not a guarantee against a player stepping into a swing between samples. These planned attacks do not depend on the target reporting positive health: some scripted map objects use outputs instead of ordinary health. Names/classes are checked so an obstructing player or unrelated entity is not intentionally substituted for the marked target.

Decision-making, target traces, slot selection, and progress checks use the existing 250 ms route timer. Per-tick handling applies cached movement/aim/button inputs only. There is no new per-tick search or trace. Generic obstacle attacks remain available away from explicit attack points. Planned attack/queue phases are excluded from idle-respawn recovery. Normal spawn, team-change route rebuilding, round/map cleanup, and bot removal release the state/reservations.

## Editor and commands

- `css_zr_zombie_waypoint` / `!zrzombiewaypoint`: usual multi-point placer; attack types are automatic.
- `css_zr_route_attack` / `!zrrouteattack`: explicit fallback for a scripted target not detected automatically.
- `css_zr_route_attack_clear` / `!zrrouteattackclear`: restore the aimed attack marker to walking without deleting the route links.
- Existing insertion, deletion and undo work with attack metadata. Aiming at the target X also selects its associated route point.
- `css_zr_bot_attack_status`: report active bot/point, group, reserved slot, phase and swing count.
- `css_zr_bot_obstacle`: existing trace/damage diagnostics.

Use **Zombie Route Editor > Place / cycle zombie waypoint** for automatic attack detection. Usual management permissions apply. Spectator free-fly placement uses the same camera handling as normal points.

Draft schema remains version 2; old routes without `attack` metadata remain valid. Attack nodes use `movement: "attack"` and an `attack` object containing `x`, `y`, `z`, `entityClass`, and `entityName`. Target handles are not persisted across rounds. All runtime consumers must be upgraded together because older releases reject the new movement type.

Route editing persists immediately through the existing atomic draft save/backup. Newly spawned bots read the new graph; bots already running keep their existing graph snapshot until spawn/team/round route reset. For a live edit test, spawn a new zombie bot after adding the attack group and its continuation, or test in the following round. Live map-specific damage and crowd behavior still need verification on representative blockades; Raccoon is the first requested test.

## Validation

Both Linux assemblies build without warnings/errors. The clean release snapshot passes 398 regression checks, including grouped targets, ten-swing/probe/return transitions, blocked traces, progress direction/height, marker geometry, point serialization and older published route snapshots. The paused recovery experiment is excluded. Live ZE loading and command/menu registration are checked independently; a full Raccoon multi-bot destruction test requires the administrator's marked targets.

Each knife batch also presses E/Use once while facing the marked target, at the beginning of the batch. The input is released on the next cached-input update; it is rearmed only when a new batch starts. This uses normal game interaction, so targets must support Use for it to have an effect.

Planned attack approach/return/knifing owns movement: generic jump and low-step recovery runs only during its forward probe. Once a passage succeeds, incidental proximity cannot rejoin the consumed approach prefix; explicit stuck backtracking remains available. This prevents a bot from repeatedly returning to an already passed attack station.

A forward probe completes only after crossing the marked breakable face and seeing a clear continuation, so lateral movement along a blocked door cannot falsely finish it. Button points require a clear continuation but do not require crossing the button wall.

Target selection first traces the exact saved contact, then uses a small hull fallback when needed. A teammate blocking the ray is never bypassed by that fallback. The attack watchdog measures clear attack time, so moving back into position or waiting for teammates does not consume its twelve-second budget.

The normal placer also detects `func_door`, `func_door_rotating`, `prop_door_rotating`, and `func_button` even when they are not damageable. They use the same Use/knife routine, with a normal continuation beyond the opening. Static world surfaces are not automatically converted.

Autonomous tests: if destroying a cover exposes a real door, the runtime adopts that door instead of continuing to search for the vanished cover. Closed/opening door state is read from the installed game schema. After one Use and a knife batch, bots deliberately wait while it remains blocking, without repeatedly toggling it or backtracking. This wait is exempt from stuck killing; once open, normal forward probing and genuine stuck recovery resume.
