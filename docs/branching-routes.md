# Branching bot routes

Open **Admin > Zombie Escape tools > Bot route editor**.

1. Aim at the floor within 64 units of an existing point and choose **Start branch from aimed point**. This creates a separate route sharing that point.
2. Use **Add point / merge at crosshair**, or your existing `css_zr_route_point` bind, to append points to the selected route. Points are placed at the crosshair, not at your feet.
3. To merge, place the next point within 32 units of an existing point. The existing point is reused and your route is finished. Bots continue through that point's outgoing connections.
4. **Start separate route** selects an unsaved new route. It is created in the file only after you place its first valid point; switching routes or leaving the map without doing so saves nothing. Select any route in the menu to continue it or undo its last point. Undoing a merge reopens that route. Shared points and other routes are preserved.
5. Aim at a junction and choose **Edit aimed junction percentages**, then select its destination point. Presets and +/-1% controls allow exact integer percentages down to 1%. The other exits share the remaining percentage, retaining their relative shares above a 1% minimum. **Reset to equal percentages** restores 50/50 for two exits, thirds for three, etc. Adding/removing an outgoing connection resets that junction to equal shares.

Routes are directed in placement order. At each junction arrival, each bot independently draws an outgoing direction using that junction's percentages. Probabilities are per decision, not a guaranteed ratio across a small group of bots. A 1% branch can therefore go unused for many arrivals. Repeated visits can choose a different exit. Duplicate connections do not multiply their probability. Loops are supported.

Bots begin at the nearest point across all routes, with vertical separation weighted to avoid selecting another floor. Existing human pursuit, running, jump recovery, and map NAV loading remain active. Bots can rejoin a point after chasing an enemy. Route and percentage snapshots load when a bot starts/reset its route, including the next round; existing followers keep their current snapshot until then.

**Show bot route arrows** displays every outgoing edge. Splits are yellow V arrows; ordinary edges are cyan and terminal points orange X markers. They are private to admins who enable the visualization. The menu identifies destinations by point number.

Live files remain `configs/plugins/ZRTools/routes/<map>.draft.json`. Legacy version-1 linear routes load unchanged and become version 2 on the first editor save. Version 2 has one global `points` array, a `routes` array of `{id, points: [indices], closed}` records, and optional `weights` records `{from, to, percent}`. Shared indices define merges/splits; indices in JSON are zero-based, while menus show one-based point numbers. Percentage groups must include all exits and total 100. Files are validated and saved atomically. Live editing does not automatically commit to Git, and Ansible preserves existing live route files.

Limits: 4,096 unique points, 1,024 routes, and 100 exits per junction. Visualization displays up to 512 outgoing/terminal markers. Use the same release of core and navigation plugins for version-2 support.

## Delete a point at your crosshair

Bind `css_zr_route_delete` or use chat `!zrroutedelete`. **Delete aimed point** is also in the route editor menu. Aim at the floor within 32 units of the saved point. This deletes it from every route that shares it, reconnecting each incoming path to each outgoing path. Ordinary middle points simply join their neighbors; shared junctions retain all their connections. Point numbers can shift after deletion. Only changed exit groups reset to equal percentages; unrelated junction percentages remain intact. Deleting the final saved point disables route-default auto bots. Existing bot snapshots update on the next route reset/round, as with other edits.

Console commands use underscores: `css_zr_route_point`, `css_zr_route_undo`, `css_zr_route_new`, `css_zr_route_branch`, `css_zr_route_arrows`, `css_zr_route_delete`. Chat stays compact: `!zrroutepoint`, `!zrrouteundo`, `!zrroutenew`, `!zrroutebranch`, `!zrroutearrows`, `!zrroutedelete`. Old compact console names remain aliases, so existing binds keep working. `undo` still removes the selected route's last point; it does not restore a point removed with delete.

Empty routes are never saved. Removing the last point with undo/delete removes that route from the file and menu. One-point branch routes are valid; they already contain their shared starting point. Existing empty records are ignored by the editor and dropped on the next save.
