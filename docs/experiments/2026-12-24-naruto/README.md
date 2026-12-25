# Naruto release comparison, 24 December 2026

**Keep v0.19.0.** The four live rounds did not reproduce a consistent drop in WIN arrivals after the refactor. The earlier six-finish result coincided with a fast leader, a late pack and two stuck resets at the foot of the final stairs. The old release also triggered an early ending. The most useful next experiment is earlier recovery when a bot repeatedly jumps in place after reaching a waypoint.

## Four new rounds

| Run | Release | WIN / 30 | Mean finish | WIN without detected transfer | Avoided ≥1 transfer | Still sampled after damage |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 1 | v0.19.0 | 20 | 308.2 s | 4 | 13 | 16 |
| 2 | v0.18.0 | 14 | 311.6 s | 0 | 9 | 9 |
| 3 | v0.18.0 | 12 | 304.5 s | 2 | 14 | 6 |
| 4 | v0.19.0 | 14 | 319.5 s | 0 | 4 | 7 |

Pooling finishers, v0.19.0 scored 34/60 (56.7%) at 312.85 s and v0.18.0 scored 26/60 (43.3%) at 308.33 s. The old version had more bots avoid at least one group transfer (23 versus 17). Only six finishers across both versions had no detected large displacement. Two rounds per release give limited evidence. Bots in a round share doors, collisions, transfers and a deadline, so each bot is not an independent trial.

## Why the earlier round finished with six

The map's unfiltered touch trigger near #90 (Hammer ID 3006) starts the final hold on the tested difficulty. The first zombie reached this area within one sample of the announcement. The map starts closing the final door 20 seconds later and applies lethal damage at 25 seconds. The CT requested #17 between 279.30 and 279.38 seconds and held before #18. The WIN radius at #118 extends to the approach side of the door. A bot can reach WIN and still die outside.

| Round | Median #80 | Started hold | At #85 by hold | Reached #86 before damage | Damage | WIN |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Previous baseline 5 | 279.7 | 295.3 | 12 | 30 | 320.3 | 14 |
| Previous baseline 6 | 279.7 | 294.9 | 10 | 28 | 319.8 | 17 |
| Earlier refactor | 289.2 | 288.5 | 5 | 16 | 313.1 | 6 |
| 1 | 283.0 | 295.5 | 16 | 27 | 320.6 | 20 |
| 2 | 280.7 | 295.0 | 8 | 29 | 320.1 | 14 |
| 3 | 281.8 | 288.0 | 6 | 23 | 313.1 | 12 |
| 4 | 288.9 | 302.9 | 10 | 28 | 327.9 | 14 |

All times are seconds from the CT replay clock. In the earlier refactor round the hold had started before half the pack reached #80. Run 3 reproduced the same early damage on the older code, with the pack seven seconds further ahead. Run 4 reproduced the late pack on the new code, with nearly 15 seconds more time. The [earlier report](../2026-12-24-refactor/README.md) counted 17 arrivals at #86 over the full log. The table counts only arrivals strictly before the sample containing the damage announcement.

## Where the bots lost time

* **#116 → #117.** Between 142 and 231 seconds, 86 of 120 bot tracks entered a 12-unit horizontal radius around (3718, −4204). Only 10 subsequently crossed Y = −4000 in the passage before 231 seconds. In run 4, 29 entered and none crossed there. Only two registered #117 overall. The first three runs had 12, 13 and 16 arrivals there. The fortress catch-up transfer brought stragglers downstream. All 30 bots in each round eventually registered #80.
* **#80 → #85.** The first two runs had almost the same deadline. Median stair traversal took 12.3 s in run 1 and 20.8 s in run 2. Across four runs, 19/65 bots with a pause of at least four seconds on the stairs reached WIN, compared with 41/55 without one. The longest pauses clustered at #80, #81 and #83. A pause can include waiting behind another bot. These counts show an association and do not establish the cause of the delay.

## Code comparison and next test

Compared [v0.18.0 with v0.19.0](https://github.com/PtxDK/cs2fixes-zr-tools/compare/v0.18.0...v0.19.0). The old `CheckRouteRecovery` had no callers. Both versions use [ground recovery](../../../navigation/GroundRouteRecovery.cs) and the same [goal correction](../../../navigation/ZombieGoalCorrection.cs) decisions when the native path is missing or ends away from its goal. The refactor shares a sampled graph per update, keeps a cursor per bot and applies sustained inputs in one ordered [tick handler](../../../navigation/NavigationLifecycle.cs). This comparison cannot rule out subtler timing effects.

For the next test, detect repeated takeoffs with little horizontal progress. Try backing up to get a new approach angle when the landing is clear. Preserve deliberate waits, queues, productive attacks and ladder exits. Compare pocket escapes, stair pauses, transfer avoidance and WIN across maps. Keep map coordinates and waypoint IDs in analysis only.

## Method and data

Reloaded the same Workshop map for every round. Verified both release assemblies, the custom NAV and the same route and CT file hashes. Each round had 30 zombies, one protected CT parked between actions and a 350-second limit. Recorded pickups #3 and #4 timed out after three seconds in every run. The three historical runs used development builds and are excluded from release totals.

[Round summaries](runs.csv) · [Waypoint timings](waypoints.csv) · [Round-local bot results](bots.csv)

The [scorer](../../../tools/score_trials.py) credits avoiding a detected group transfer separately from WIN. A jump of more than 640 units within 1.05 seconds excludes a finish from the uninterrupted count. Sampling can miss transfers. The after-damage column counts tracks still present over three seconds after the final announcement. Times of navigation events use the preceding position sample, with about half a second of uncertainty. WIN uses the plugin event time.

The pocket check uses X 3600–3900 and Y −4450 to −3750. Reset requests count events within 110 units of (3700, −4200, 200) in that time window. The stairs check uses X 6500–7000, Y −3050 to −2600 and Z 420–670 from 240 seconds until damage. A pause lasts while samples stay within 40 units of their starting position, with gaps at most 0.75 seconds. The waypoint CSV attributes each bot's longest pause of at least four seconds to the nearest stair point within 130 units. Traversal medians include only pairs observed in order before damage. Raw logs remain private.
