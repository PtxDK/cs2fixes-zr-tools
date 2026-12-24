# Navigation refactor comparison, 24 December 2026

One round per map with 30 zombies and a protected CT. The [previous two passes](../2026-12-23-six-pass/README.md) used the same baseline build. This test ran the local refactor built at 6f76b15. The subsequent naming and documentation edits preserved the compiled method bodies. No waypoint files were edited.

## Finish arrivals

| Map | Pass 5 | Pass 6 | Refactor | Mean finish (s) | No detected jump in position |
| --- | ---: | ---: | ---: | ---: | ---: |
| BoatEscape | 0 | 0 | 1 | 287.9 | 0 |
| Jurassic Park | 11 | 11 | 8 | 198.2 | 0 |
| Naruto | 14 | 17 | 6 | 303.2 | 2 |
| POTC | 10 | 15 | 13 | 367.5 | 0 |
| Raccoon Facility | 2 | 7 | 5 | 223.9 | 3 |
| Rooftop Runaway | 0 | 1 | 1 | 197.7 | 0 |
| Total out of 180 | 37 | 51 | 34 | | 5 |

Only finishers contribute to the mean. Five arrivals had no detected position jump, compared with two and three before. This filter cannot prove a continuous traversal. One trial per map is too little to establish equivalent performance.

Naruto needs a repeat. All 30 bots reached #80 but only 17 reached #86, down from 30 and 28. Map damage killed 25 at 313 seconds, compared with 320 and 319 seconds in the prior passes. The same two recorded pickups timed out in all three trials. On Jurassic Park, eight reached #205 compared with eleven previously. Twenty nonfinishers ended closest to #69–72.

POTC and Rooftop held at unsupported CT markers #16 and #2 respectively, as before. Rooftop samples ended at 227 seconds. The CT respected the configured holds on the other maps.

## Moria ladders

Stop scoring at 110.14 seconds, the first transfer into the catch-up zone. Exclude the 15 WAIT users. Of 13 ladder entrants, 11 cleared the upper deck, four of five via the first ladder and seven of eight via the second. Mean exit time was 84.8 seconds. The same start, rung and deck checks gave 8/13 and 6/15 previously. Do not count later arrivals as finishes.

[Round summaries](runs.csv) and [round-local bot records](bots.csv) use the [baseline scorer](../../../tools/score_trials.py) with the same Moria cutoff zone. The comparison uses the original published pass 5 and 6 results. The new pass uses all seven passes for transfer detection. Raw logs remain private.
