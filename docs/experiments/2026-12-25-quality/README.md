# Obstacle recovery and waypoint review, 25 December 2026

This checkpoint preserves the unchanged route geometry before testing any moves. [Review method](../../../Trials/README.md#reading-a-waypoint-review) · [Per-map coverage](coverage.csv) · [Per-run results](runs.csv) · [Anonymous bot outcomes](bots.csv)

[Comparison of six proposed moves and two independent verification runs](comparison.md)

## Naruto

Each row uses the same NAV, CT playback, hold before #18, two optional pickup timeouts and 30 zombies per round. Time is pooled across finishers only. Avoidance credits each bot that avoided at least one inferred group transfer. A clean finish has no detected large displacement before WIN.

| Movement | WIN by run | Mean time | Clean | Avoided | Escaped the #116 pocket |
| --- | --- | ---: | ---: | ---: | ---: |
| [v0.19.0](../2026-12-24-naruto/README.md) | 20, 14 | 312.8 s | 4 | 17 | 2/48 |
| Grounded retreat, 1–4 | 14, 18, 9, 12 | 309.7 s | 4 | 49 | 16/80 |
| Repeated rises, 5–6 | 17, 11 | 308.3 s | 6 | 21 | 12/44 |
| Suspended escape, 7–8 | 22, 14 | 307.0 s | 4 | 36 | 21/40 |

The first four runs scored 53/120. During a live probe, multiple zombies had zero horizontal velocity, airborne flags and almost constant height. Two vertical rises alone rarely fired. The last revision also handles a pawn stuck aloft for four seconds. It checks floor beneath the proposed lane and ignores overlapping player bodies for terrain checks. Both final runs recorded 30/30 arrivals at #86. Nearby reset requests fell from 22 in each preceding round to 9 and 13. The small number of rounds and variable final countdown limit conclusions about total WIN performance. The previous report defines the pocket and passage crossing used for this comparison.

## First survey of the other maps

| Map | WIN | Mean time | What to investigate |
| --- | ---: | ---: | --- |
| BoatEscape | 0 | — | Nine last samples nearest #39, closest approach to WIN 570 units. CT held before #5. |
| Jurassic Park | 9 | 201.3 s | Reserved for verification. CT held before #6. |
| Moria | — | — | Before transfer at 110.14 s, 9/13 ladder entrants reached the deck at mean 91.7 s. Excluded 16 WAIT users. Check the slow approach at #124. |
| POTC | 10 | 370.1 s | All 18 arrivals at #64 targeted #65, none registered arrival there. Check the variable branch. CT stopped at unsupported #16. |
| Raccoon | 2 | 231.3 s | Eight ended nearest #357, seven near #276. Several jump points sit close to parallel paths. The train left at 235 s. |
| Rooftop | 0 | — | Ladder #272 registered three nearby resets. CT stopped at unsupported #2. The airstrike ended 29 tracks near 227 s, the final sample was at 261 s. |

The initial survey used the grounded build except for Jurassic Park, which used the repeated-rise build. The navigation hash in each row identifies the build. The [Moria scoring rules](../2026-12-23-six-pass/README.md#mines-of-moria-before-the-catch-up-teleport) use a separate pre-transfer ladder metric. All graded Moria samples precede the cutoff. The zero scored WIN field there reflects censoring.

## Verification and coverage

We froze the scoring logic and predictions from the archived Jurassic Park pass 7 before the new trial. Two points below 80 with at least five measured departures in both runs had 39 slow or missed exits in 56 attempts. The other 111 comparable points had 18 in 2,352. This is a small validation set with correlated samples. Use this result to prioritize manual review. Jurassic Park is excluded from tuning and proposed moves.

All 2,603 points received metadata. 1,624 had a position observation, 1,293 had at least five measured departures and 66 of those scored below 80. Dark Souls and Mount Doom have no CT recording. Their estimates and all other unvisited points use geometry only. The Naruto metadata pools eight runs with the original positions to reflect recurring issues across builds. Score files are anonymized. Raw telemetry and server backups stay private.
