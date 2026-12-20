# Branching bot routes

Open **Admin > Zombie Escape tools > Zombie Route Editor**.

1. Aim at the floor within 64 units of an existing point and choose **Start branch from aimed point**. This creates a separate route sharing that point.
2. Use **Place / cycle zombie waypoint**, or your existing `css_zr_zombie_waypoint` bind, to append points to the selected route. Points are placed at the crosshair, not at your feet.
3. To merge, place the next point within 32 units of an existing point. The existing point is reused and your route is finished. Bots continue through that point's outgoing connections.
4. **Start separate route** selects an unsaved new route. It is created in the file only after you place its first valid point; switching routes or leaving the map without doing so saves nothing. Choose a route under **Activate route...** to continue it or undo its last point. Undoing a merge reopens that route. Shared points and other routes are preserved.
5. Aim at a junction and choose **Edit aimed junction percentages**, then select its destination point. Presets and +/-1% controls allow exact integer percentages down to 1%. The other exits share the remaining percentage, retaining their relative shares above a 1% minimum. **Reset to equal percentages** restores 50/50 for two exits, thirds for three, etc. Adding/removing an outgoing connection resets that junction to equal shares.

Routes are directed in placement order. At each junction arrival, each bot independently draws an outgoing direction using that junction's percentages. Probabilities are per decision, not a guaranteed ratio across a small group of bots. A 1% branch can therefore go unused for many arrivals. Repeated visits can choose a different exit. Duplicate connections do not multiply their probability. Loops are supported.

Bots begin at the nearest point across all routes, with vertical separation weighted to avoid selecting another floor. Existing human pursuit, running, jump recovery, and map NAV loading remain active. Bots can rejoin a point after chasing an enemy. Route and percentage snapshots load when a bot starts/reset its route, including the next round; existing followers keep their current snapshot until then.

**Show bot route arrows** displays every outgoing edge. Zombie routes are light red and CT markers are sky blue. Selected zombie routes use brighter, thicker lines, including terminal X markers. Shared connections are highlighted when they belong to your selection. Each admin sees colors for their own selection; selecting an editing route does not disable any bot routes. Colors update within one second of selection changes. They are private to admins who enable the visualization. The menu identifies destinations by point number.

Live files remain `configs/plugins/ZRTools/routes/<map>.draft.json`. Legacy version-1 linear routes load unchanged and become version 2 on the first editor save. Version 2 has one global `points` array, a `routes` array of `{id, points: [indices], closed}` records, and optional `weights` records `{from, to, percent}`. Shared indices define merges/splits; indices in JSON are zero-based, while menus show one-based point numbers. Percentage groups must include all exits and total 100. Files are validated and saved atomically. Live editing does not automatically commit to Git, and Ansible preserves existing live route files.

Limits: 4,096 unique points, 1,024 routes, and 100 exits per junction. Visualization displays up to 512 outgoing/terminal markers. Use the same release of core and navigation plugins for version-2 support.

## Delete a point at your crosshair

Bind `css_zr_human_waypoint` or use chat `!zrhumanwaypoint`. **Delete aimed point** is also in the route editor menu. Aim at the floor within 32 units of the saved point. This deletes it from every route that shares it, reconnecting each incoming path to each outgoing path. Ordinary middle points simply join their neighbors; shared junctions retain all their connections. Point numbers can shift after deletion. Only changed exit groups reset to equal percentages; unrelated junction percentages remain intact. Deleting the final saved point disables route-default auto bots. Existing bot snapshots update on the next route reset/round, as with other edits.

Console commands use underscores: `css_zr_zombie_waypoint`, `css_zr_route_undo`, `css_zr_route_new`, `css_zr_route_branch`, `css_zr_route_arrows`, `css_zr_human_waypoint`. Chat stays compact: `!zrzombiewaypoint`, `!zrrouteundo`, `!zrroutenew`, `!zrroutebranch`, `!zrroutearrows`, `!zrhumanwaypoint`. Old compact console names remain aliases, so existing binds keep working. `undo` still removes the selected route's last point; it does not restore a point removed with delete.

Empty routes are never saved. Removing the last point with undo/delete removes that route from the file and menu. One-point branch routes are valid; they already contain their shared starting point. Existing empty records are ignored by the editor and dropped on the next save.

## Picking points on uneven surfaces

The route editor fits a full 32-by-32-by-72 standing hull to the aimed terrain instead of testing only a box two units above a single ray hit. It searches upward by at most 32 units, sweeps down to supporting ground, adds a two-unit margin and verifies clearance. If needed, it searches nearby positions up to 16 units sideways. Candidates need walkable support and line of sight from the editor, so the search does not place through walls, accept unsupported air or relax standing height. Floor support cannot drop more than 16 units below the aimed surface.

This also allows picking a small step's side face when the bounded hull sweep finds a clear, supported position nearby. Existing point snapping happens before fitting and is checked again after adjustment. Actual new points are saved at the fitted coordinates; existing points are not moved.

`!zrrouteprobe` / `css_zr_route_probe` logs a read-only comparison of old clearance tests and the fitted result for your crosshair and the ground beneath your feet. It does not add points or teleport players. Server console `css_zr_route_probe_at x y z eyeX eyeY eyeZ` replays a recorded location without moving anyone. Recorded Moria coordinates are in `tests/fixtures/moria-placement.json`.

Moria regression: all nine sampled positions failed the old static hull check and passed the new native-engine search. In the first replay, eight preserved X/Y and the sample beside a breakable needed an eight-unit sideways adjustment. A later replay after map-state changes passed all nine at their original X/Y. The final replay is saved in `tests/fixtures/moria-placement-results.json`. Two later targets were correctly rejected: they remained embedded until about 76 units above the aim and exposed steep support (normal Z about 0.21), rather than a standing floor. Unit tests cover the recorded support heights, low ceilings, genuine obstructions, lack of support, steep supports, occlusion and search limits.

## Free-fly spectator editing

Route point placement, branch selection and point deletion work from a free-fly (roaming) spectator camera as well as a controlled living pawn. Spectator placement uses the controlled observer pawn's position, view offset and view angles, then the same standing-hull fit. Following another player in first-person/chase mode is rejected with a request to switch to free-fly. This avoids placing from a stale or mismatched camera. Existing binds and permissions are unchanged; no additional configuration is needed.

## Insert points into the middle of a route

Aim near an existing point, then choose **Zombie Route Editor > Insert points after aimed point** (`css_zr_route_insert`, chat `!zrrouteinsert`). The route is inferred automatically from the point, which must have a successor. A matching active route is preferred; otherwise shared points and repeated occurrences offer a choice of matching route segment. No separate route-selection step is required.

Your normal add-point bind now inserts between the starting point and its original successor: `A -> B` becomes `A -> N1 -> N2 -> B`. Each point saves immediately and the entire original suffix remains connected. Insertion also works inside finished/merged routes without reopening their endpoint. Highlighted arrows update to show the edited path.

Choose **Finish inserting (return to append)**, run `css_zr_route_insert_stop` / `!zrrouteinsertstop`, or aim at the original successor and add to finish without duplicating it. Starting/selecting another route or changing maps also ends insertion. While insertion is active, the undo bind restores the most recent insertion, including point/weight state (up to 32 recent inserts); after finishing, undo returns to its normal last-point behavior. Concurrent route-file changes cancel insertion/undo safely and ask you to select the gap again.

Only the selected route sequence changes. If another route shares the original edge, it keeps that edge. An exclusive outgoing edge transfers its percentage to its replacement. Newly created outgoing choices reset only their affected junctions to equal shares; unrelated percentages remain intact.

## Arrow visibility for the current server session

**Show/Hide bot route arrows** is inside **Zombie Route Editor**. Each admin's choice is held in memory by SteamID, survives map changes and reconnects, and resets when the plugin/server restarts. No preference file is written. Editing-route selection still resets per map; multiple routes initially appear light red until you select one.

## Deleting points while inserting

If you select A for insertion on A -> B -> C, then delete B, the graph becomes A -> C and insertion continues in that same gap. Adding N produces A -> N -> C, preserving everything after C. Deletions before the anchor remap its occurrence and all point IDs. Deleting the most recent inserted anchor falls back to the prior surviving point. Repeated points and loop closures are handled explicitly.

A known deletion updates active insertion snapshots instead of treating its own change as an unrelated edit. Previous insertion undo history is cleared at deletion, so undo cannot restore deleted points or old numbering; new insertions can be undone normally. Unrelated or external file changes still invalidate stale sessions. A deleted terminal successor returns to append mode. Deleted merge endpoints follow a unique surviving continuation; a split with multiple surviving directions requires choosing the intended segment again.
