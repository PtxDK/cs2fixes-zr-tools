# Branching bot routes

Open **Admin > Zombie Escape tools > Bot route editor**.

1. Aim at the floor within 64 units of an existing point and choose **Start branch from aimed point**. This creates a separate route sharing that point.
2. Use **Add point / merge at crosshair**, or your existing `css_zrroutepoint` bind, to append points to the selected route. Points are placed at the crosshair, not at your feet.
3. To merge, place the next point within 32 units of an existing point. The existing point is reused and your route is finished. Bots continue through that point's outgoing connections.
4. **Start separate route** begins a route without a shared starting point. Select any route in the menu to continue it or undo its last point. Undoing a merge reopens that route. Shared points and other routes are preserved.
5. Aim at a junction and choose **Edit aimed junction percentages**, then select its destination point. Presets and +/-1% controls allow exact integer percentages down to 1%. The other exits share the remaining percentage, retaining their relative shares above a 1% minimum. **Reset to equal percentages** restores 50/50 for two exits, thirds for three, etc. Adding/removing an outgoing connection resets that junction to equal shares.

Routes are directed in placement order. At each junction arrival, each bot independently draws an outgoing direction using that junction's percentages. Probabilities are per decision, not a guaranteed ratio across a small group of bots. A 1% branch can therefore go unused for many arrivals. Repeated visits can choose a different exit. Duplicate connections do not multiply their probability. Loops are supported.

Bots begin at the nearest point across all routes, with vertical separation weighted to avoid selecting another floor. Existing human pursuit, running, jump recovery, and map NAV loading remain active. Bots can rejoin a point after chasing an enemy. Route and percentage snapshots load when a bot starts/reset its route, including the next round; existing followers keep their current snapshot until then.

**Show bot route arrows** displays every outgoing edge. Splits are yellow V arrows; ordinary edges are cyan and terminal points orange X markers. They are private to admins who enable the visualization. The menu identifies destinations by point number.

Live files remain `configs/plugins/ZRTools/routes/<map>.draft.json`. Legacy version-1 linear routes load unchanged and become version 2 on the first editor save. Version 2 has one global `points` array, a `routes` array of `{id, points: [indices], closed}` records, and optional `weights` records `{from, to, percent}`. Shared indices define merges/splits; indices in JSON are zero-based, while menus show one-based point numbers. Percentage groups must include all exits and total 100. Files are validated and saved atomically. Live editing does not automatically commit to Git, and Ansible preserves existing live route files.

Limits: 4,096 unique points, 1,024 routes, and 100 exits per junction. Visualization displays up to 512 outgoing/terminal markers. Use the same release of core and navigation plugins for version-2 support.
