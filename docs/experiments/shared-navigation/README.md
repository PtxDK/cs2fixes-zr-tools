# Shared navigation trials

Each live trial used 31 zombies and one protected CT. The server was empty of players. The CT used recorded actions and parked between actions. No barrier was removed by the test. Timed runs stop before known victory actions. A blocked CT action is never skipped. No map had 31 verified finishes.

Compare with [earlier trials](../2026-12-15-ze31/README.md). Historical layouts, CT behavior, spawn distribution and round durations differ. This is a practical regression check with small samples, not a statistical equivalence test. Numbers are distinct bots per checkpoint, never summed across points. For ordinary checkpoints, exclude a bot after a displacement over 570 units and use a strict 125-unit radius. Use the historical route JSON for the coordinates when point numbers have changed.

| Map | Metric | Reference | Shared guidance |
| --- | --- | --- | --- |
| Moria | Physical ladder climbs before mass displacement | 6 with comparable CT parking, estimated from positions | 7 then 8 with movement snapshots |
| Jurassic Park | 17, 23, 50, 123 | 27-29, 0-3, 0-1, 0 | 29, 0, 0, 0 |
| Raccoon | 99, 107, 126, 147, 334 | 16-17, 13-17, 1, 0, 0 | 22, 21, 1, 0, 0 |
| Naruto | 23, 31, 55, 61, 92 | 31, 0, 0-9, 0, 0 | 28, 2, 6, 0, 0 and 29, 2, 3, 0, 0 |
| POTC | 180, 16, separate approaches | 17, 14 on first shared build | 14, 11 then 18, 9 |

The earlier December 15 Moria runs recorded 13-20 climbs under different route and CT conditions. The first shared build had zero, then the short landing change recovered both lanes. The last trial had seven on one side and one on the other. A WAIT route is not a climb. Historical Moria comparison uses the later off-map parking capture. Stop at the first eight simultaneous displacements and require a fresh ladder attachment after any earlier reset.

The initial Jurassic Park bot spawn crashed before playback. Staggered population succeeded. Raccoon marker 3 had floor support but an obstructed hull. Naruto marker 3 did not yield a weapon. Both held there. POTC changes layout between rounds and has no older controlled reference. Early counts on Naruto and one POTC approach remain lower. Post-teleport samples are useful for obstacle diagnostics only.

Run `python audit.py TRIAL --reference OLD_ROUTE_JSON --points 17 23 50 123` on a directory containing observations.log, route.json and ct.json. The log needs ZRCT position samples and ZRRunSnapshot rows. The last CT proximity is a diagnostic only. Check physical traversal and every zombie before declaring a clear. All map coordinates in the scorer are offline measurements.
