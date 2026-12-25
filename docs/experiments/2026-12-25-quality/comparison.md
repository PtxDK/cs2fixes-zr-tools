# Waypoint move trials

Keep the original layouts in the [scored checkpoint](README.md). Naruto #116 deserves a longer alternating test. No move showed a repeatable increase in total finishes. A higher waypoint score alone is too weak a reason to edit a route.

[Control and candidate results](comparison.csv) · [Held-out rounds](holdout.csv) · [Held-out predictions](verification.csv) · [How to run a comparison](../../../Trials/README.md#testing-a-proposed-move)

## What changed

Each trial used 30 zombies, one protected CT and the same obstacle recovery on every map. The control used the original layout. Each candidate changed one ordinary walking point in memory, using the [proposal rules](../../../Trials/README.md#testing-a-proposed-move). The navigation log confirmed the candidate graph loaded. The resulting snapshots preserved every other point, elevation, action, connection, weight and CT recording. The game used fresh map loads between measured trials. A scheduled restart before the first candidate interrupted map setup and produced no trial data.

| Map and point | Move in units | Fixed crossing, original → candidate | WIN, original → candidate | Mean seconds to WIN |
| --- | ---: | --- | --- | --- |
| Naruto #116 | 24.8 | 36/59 → 45/58 | 36/60 → 35/60 | 307.0 → 306.7 |
| POTC #113 | 29.0 | 19/23 → 25/25 | 13/30 → 7/30 | 369.2 → 371.0 |
| Rooftop #154 | 42.1 | 3/12 → 3/11 | 0/30 → 0/30 | — |
| BoatEscape #37 | 39.7 | 27/29 → 30/30 | 0/30 → 0/30 | — |
| Raccoon #7 | 15.7 | 5/5 → 8/8 | 6/30 → 4/30 | 216.1 → 223.3 |
| Moria #124 | 16.8 | 9/9 → 15/15 | Censored | — |

A fixed crossing uses the original graph for both runs. We counted a bot once on its first approach to the predecessor. It had to reach the successor without an intervening track break, regardless of its distance from the moved point. The nearest-point search and discontinuity rules match the reviewer. This avoids giving a move credit just for bringing the measurement closer to the bot. Fewer bots may enter a particular branch. A crossing measures that segment only. WIN requires reaching the separate zombie finish. Finish times average only the bots that reached WIN and include transferred bots.

Runs 7 and 8 were the Naruto controls, 9 the other controls, 10 the first candidate on each map and 11 a repeat on Naruto. The proposal used both Naruto controls, the latest controls for POTC and Moria, and pooled passes 1 and 9 for BoatEscape. Rooftop and Raccoon used exploratory proposals from pass 1 because the newer data gave no supported move. The controls and replays shared the same movement code. Build identifiers differ because the replay adds trial overlays and proposal generation. Rounds have different crowds, branch choices, trigger timing and transfer patterns. These small samples cannot establish causality.

## What to inspect next

- **Naruto.** The move halved nearby reset requests from 22 to 11. Of the bots entering the small obstacle pocket, 21/40 escaped on the original and 16/23 escaped after the move. Clean finishes rose from 4 to 9 and the number avoiding at least one group transfer rose from 36 to 43. Crossing medians varied from 16.8 and 23.0 seconds to 29.5 and 17.5 seconds. Repeat with alternating layouts before adopting it. Both optional pickups timed out in every measured round.
- **POTC.** The local median fell from 5.5 to 2.0 seconds, yet arrivals at #264 fell from 13 to 7. Both CT runs held at unsupported #16. Check the activation surface and late branch exits before further early-route changes.
- **Rooftop.** Both runs had eight last samples nearest #154 and the CT stopped at unsupported #2. The train left at 197 seconds and all tracks ended around 227 seconds after the airstrike warning. Check the CT action and clearance along #153 → #154 → #248.
- **BoatEscape.** Median crossing time rose from 2.5 to 3.5 seconds. In the replay 24 final samples clustered at #37–39. Inspect the path after #39 and whether bots can still make the departure window. The CT held before #5.
- **Raccoon.** The score at #7 rose from 75 to 84, but median crossing time rose from 1.5 to 3.5 seconds. Fifteen replay tracks ended nearest #357 or #272 at train departure. Check both late passages with the same CT timing.
- **Moria.** Stopped scoring before the group teleport at 110.11 and 110.14 seconds. The #124 crossing median fell from 9.0 to 1.5 seconds, yet median clock time at #125 rose from 24.5 to 27.6 seconds. Eight of nine and fourteen of fifteen bots reaching #124 also took WAIT. Excluding WAIT, 12/17 ladder entrants reached the deck in the control at mean 88.2 seconds and 7/12 in the replay at 92.0 seconds. A change at #124 is a poor way to test ladder performance.

The comparison CSV reports crossing time in `median_s`. The two clock columns use median first arrival events since CT playback began, including bots that reached those points elsewhere. The score columns are per run. Each score describes departures from the current layout. A bypass, a handoff to a moving platform and an intentional pause have different meanings. Inspect the adjacent points and the map trigger before deleting anything.

## Independent check on Jurassic Park

No tuning or live moves used Jurassic Park. The frozen predictions from a previous recording flagged #13 and #39. Among points with at least five measured departures in both prediction and test data, those two produced 39 slow or missed exits in 56 attempts on the first survey and 47 in 57 on the second. The remaining points produced 18 in 2,352 and 9 in 2,363 respectively. The two rounds had 9 and 8 finishes. The repeated warnings support using the score for triage. The sample contains only two flagged points on one held-out map and the bots share obstacles.

## Automatic replay check

These short integration tests are excluded from the table. The first automatic Moria replay failed to refill the roster after the control released all its bots. The corrected workflow retains the existing quota through review, checks the roster twice, and restores normal population after the replay or cancellation. A subsequent Moria control produced no supported move. The Naruto check then ran two 227-second rounds with all 31 bots present at each restart. The server selected #116 with five supporting crossings, loaded the temporary graph and produced both reviews. Its position differed from the pooled proposal and its score fell from 56 to 49. The short check tested the handoff only.

After testing, both release binaries were restored. The live route and CT files matched the original backups.
