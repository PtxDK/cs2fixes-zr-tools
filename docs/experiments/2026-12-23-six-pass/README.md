# Zombie Escape movement trials, 23 December 2026

42 rounds across seven maps, with 30 zombies and one protected CT each. Between scheduled actions the protected CT parked away from the pack. The same movement code ran on every map. The final two passes used the same binaries so we could measure repeatability.

Across the six maps where we could score the finish, 12/180 (6.7%) zombies reached WIN on the baseline and 51/180 (28.3%) on the last pass. The final build pooled over both passes scored 88/360 (24.4%). Excluding Naruto as well, because its CT replay changed, those figures are 12/150 (8.0%), 34/150 (22.7%) and 57/300 (19.0%). These are marker arrivals. Some finishers benefited from earlier teleports.

For Moria we count ladder exits before the map's catch-up teleport. Its ladder clearance rate went from 11/16 (68.8%) to 6/15 (40.0%), with 14/28 (50.0%) over the final build.

## How many zombies reached WIN?

| Map | Pass 1 | Pass 2 | Pass 3 | Pass 4 | Pass 5 | Pass 6 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| POTC | 6 | 0* | 11 | 9 | 10 | 15 |
| Rooftop Runaway | 0 | 0* | 0 | 0 | 0 | 1 |
| Jurassic Park | 5 | 7 | 11 | 7 | 11 | 11 |
| Naruto | 0 | 0 | 0 | 16 | 14 | 17 |
| BoatEscape | 0 | 2 | 0 | 0 | 0 | 0 |
| Raccoon Facility | 1 | 2 | 7 | 4 | 2 | 7 |

Each cell is out of 30. An asterisk marks a startup anomaly in pass 2. POTC and Rooftop started with zombies already infected. We kept both observations for audit and excluded them from the baseline and final comparison. After a server restart and a callback guard, later passes had normal starts.

## How fast were the finishers?

| Map | P1 wins | P1 mean (s) | P6 wins | P6 mean (s) | P5+6 wins | P5+6 mean (s) | P5+6 without detected transfer | Their mean (s) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| POTC | 6/30 | 360.5 | 15/30 | 361.9 | 25/60 | 363.1 | 0 | - |
| Rooftop Runaway | 0/30 | - | 1/30 | 199.1 | 1/60 | 199.1 | 0 | - |
| Jurassic Park | 5/30 | 205.2 | 11/30 | 206.5 | 22/60 | 200.1 | 0 | - |
| Naruto | 0/30 | - | 17/30 | 309.5 | 31/60 | 309.6 | 3 | 301.0 |
| BoatEscape | 0/30 | - | 0/30 | - | 0/60 | - | 0 | - |
| Raccoon Facility | 1/30 | 233.6 | 7/30 | 220.1 | 9/60 | 221.2 | 2 | 204.9 |

Each completion time is measured from the CT replay clock to that zombie's first valid WIN entry. The pooled mean weights each finisher once. A dash means no eligible time. Different bots finish on each pass, so a change in mean time alone cannot establish a change in speed. The CSV files also measure time since each zombie's first sample. The stricter last two columns exclude every detected large position jump before arrival, including legitimate map transports. Sampling gaps can hide transfers.

## Who avoided teleports?

| Map | P1 positive | P6 positive | P6 avoided all | P6 avoided some | P6 carried every time | P6 unresolved | P6 no event |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| POTC | 26 | 20 | 1 | 19 | 8 | 2 | 0 |
| Rooftop Runaway | 0 | 0 | 0 | 0 | 30 | 0 | 0 |
| Jurassic Park | 12 | 14 | 0 | 14 | 7 | 9 | 0 |
| Naruto | - | 20 | 2 | 18 | 10 | 0 | 0 |
| BoatEscape | 21 | 18 | 18 | 0 | 11 | 1 | 0 |
| Raccoon Facility | 12 | 27 | 8 | 19 | 2 | 1 | 0 |
| Mines of Moria | 18 | 6 | 6 | 0 | 23 | 1 | 0 |

A zombie earns positive credit if it stayed in continuous motion or held position through at least one group transfer without being moved. Positive is the sum of the two avoided columns. A bot with one confirmed avoidance and one unresolved event is in the second column of avoidances. Every avoided event also earns one credit in runs.csv. No event provides no opportunity to earn credit. Unknowns earn no credit and carry no penalty. Avoiding a transfer does not prove a bot was ahead of the pack or reached WIN.

The scorer flags displacements over 640 units within 1.05 seconds. A group event needs 15 simultaneous jumps, five clustered landings within 192 units, or a matching time and landing in at least two other trials on that map. It also includes the configured Moria cutoff. A jump within 0.55 seconds of the event counts as carried. Avoidance needs at least three samples spanning the event with gaps no longer than 0.75 seconds and steps no larger than 480 units. This is a position-based estimate. Death, respawn and scripted travel can produce similar signals.

## Mines of Moria before the catch-up teleport

| Pass | Cutoff (s) | WAIT | Ladder entrants | Exits | First ladder | Second ladder | Mean exit (s) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 109.9 | 12 | 16 | 11 | 6 | 5 | 88.8 |
| 2 | 110.3 | 16 | 14 | 12 | 5 | 7 | 88.7 |
| 3 | 110.1 | 17 | 13 | 11 | 5 | 6 | 88.8 |
| 4 | 110.1 | 17 | 12 | 10 | 4 | 6 | 90.1 |
| 5 | 109.8 | 16 | 13 | 8 | 5 | 3 | 87.6 |
| 6 | 110.0 | 11 | 15 | 6 | 4 | 2 | 90.4 |

Count each zombie once per pass. Exclude WAIT #216 users. Require a ladder start or arrival at #221 or #218 and a matching upper rung followed by the deck (#98 to #298 or #311 to #312). Exit times use the most recent half-second sample. Scoring stops at the first large jump into the catch-up zone. Raw data after that cutoff is retained for audit only.

## Where time was gained or lost

| Route checkpoint | Pass 1 | Pass 5 | Pass 6 |
| --- | ---: | ---: | ---: |
| POTC #144 | 1 at 253.8 s | 17 at 230.0 s | 19 at 234.5 s |
| POTC #385 | 3 at 284.6 s | 30 at 226.6 s | 30 at 229.7 s |
| Rooftop Runaway #58 | 8 at 87.0 s | 7 at 90.5 s | 6 at 81.7 s |
| Rooftop Runaway #273 | 0 | 19 at 201.3 s | 0 |
| Jurassic Park #195 | 4 at 183.2 s | 7 at 176.2 s | 7 at 188.6 s |
| Naruto #123 | 6 at 251.1 s | 30 at 113.5 s | 23 at 111.2 s |
| BoatEscape #67 | 16 at 147.2 s | 30 at 136.2 s | 30 at 136.1 s |
| BoatEscape #99 | 12 at 267.7 s | 24 at 266.1 s | 24 at 282.1 s |
| BoatEscape #101 | 1 at 281.8 s | 6 at 280.2 s | 1 at 281.9 s |
| Raccoon Facility #112 | 30 at 179.1 s | 30 at 149.9 s | 30 at 150.3 s |
| Raccoon Facility #132 | 17 at 206.7 s | 15 at 179.4 s | 16 at 176.9 s |
| Raccoon Facility #142 | 13 at 227.0 s | 16 at 191.3 s | 12 at 190.1 s |

Cells give the number of distinct bots with an AUTO ARRIVED entry and their mean first arrival time, rounded to the nearest tenth of a second using the preceding position sample. Branch choices, skipped nodes, catch-up events and other movement handlers can all change these counts. Checkpoints are diagnostic and never award a win.

- **POTC.** At jump #143, 33 of 36 recorded landings were near the raised platform on pass 6. Pass 1 had 12 of 206. More bots finished, with a small increase in mean finish time. These are attempts, so a single bot can contribute many failures. CT #16 still lacked a supported landing.
- **Rooftop Runaway.** The first recorded finish came in pass 6, after all 30 zombies moved together at 113 seconds. The CT stopped at unsupported marker #2. The last sample was at 227 seconds, before the 290-second cap. Check the CT landing and the narrow approach to #273 before tuning overall speed.
- **Jurassic Park.** The replay held before the ending at #6. Eleven zombies reached WIN on each of the last two passes. The mean changed from 193.7 to 206.5 seconds despite identical binaries. Every zombie had a large position jump at 88.8 seconds on pass 6.
- **Naruto.** The baseline stopped at a failed weapon pickup. From pass 2, the unattended trial could continue after three seconds. From pass 4, CT #17 could open both dojo doors and playback held before #18. The increase in finishes includes that change to the test. The earlier crouch at #123 improved before the door change.
- **BoatEscape.** The drop at #67 became much more reliable, but getting to #99 often left the zombies behind the boat. Compare #99 with #101. Two zombies finished on pass 2. In the last run 24 bots registered at #99 but only one registered at #101. The CT held before #5 to avoid triggering the ending.
- **Raccoon Facility.** Pass 3 had seven finishes. On that pass, 17 of 24 logged landings after #272 reached the intended height, compared with none of 51 on pass 2. Pass 6 matched the seven finishes in pass 3, but only 19 of 54 logged landings after #272 reached the intended height. The CT completed all nine actions after retrying #3 and #5.
- **Mines of Moria.** Both ladders remained in use. The timing difference between turns onto the ladder and the step off the lip needs a separate trial. A higher share on the WAIT route can reduce the number of entrants.

## What changed between trials

1. Pass 1 measured the starting build.
2. Pass 2 changed fall recovery, movement over lifts, drop checks, crouch clearance and steering in water. The CT replay gained optional recorded pickup handling. Before BoatEscape we reset the previous CT action index during setup and added the mean time to the live finish report.
3. Pass 3 allowed a grounded bot stranded below a route endpoint to join a nearby independent start, checked the floor along long straight segments and allowed more time to turn before a sideways jump. CT playback could retry obstructed recorded touches.
4. Pass 4 refined ladder exits, approaches to low boxes and movement off ledges near boarding points. The CT continued checking obstructed touches until a safe landing became available.
5. Pass 5 let bots stand for takeoff after crouching where headroom allowed, extended the turn before a jump when moving away from the destination, bounded retries from water onto ladders and kept slow steering on marked segments.
6. Pass 6 repeated pass 5 without further code changes. Bot choices, timing and map events vary. These trials test a set of changes together and do not isolate the effect of any one change.

## Server restart during the last trial

The scheduled 06:00 UTC LinuxGSM restart interrupted the last Moria round at 148.23 seconds, after its 109.98-second cutoff. The sixth ladder sample covers the full comparison window. The CT did not complete the rest of the replay. The archived console log shows a quit request followed by a segmentation fault during shutdown. The saved core has an unsymbolized top frame in libtier0.so. That does not establish a root cause. After restart the server reported ZR Tools ready, test disarmed, automatic population at map default, quota zero, no players or bots, and hibernation enabled.

## Files and scoring

[Round results](runs.csv) include build hash prefixes, elapsed time, win times, missed pickups, safety holds and transfer counts. [Individual zombie results](bots.csv) use round-local IDs. Match a bot by map, pass and ID. The event labels follow the timestamps in the corresponding round row. Raw logs are kept out of the repository.

From the repository root, rescore the private archive with the [offline scorer](../../../tools/score_trials.py).

```powershell
python tools/score_trials.py "$env:TEMP/ze-six-1223" docs/experiments/2026-12-23-six-pass --cutoff-zone ze_lotr_mines_of_moria_p 1750 -4270 1700 175
```

The scorer reads each pass/map directory's observations.log, summary.json and build.json. Use the complete archive to detect small groups at the same time and place across passes. The command rebuilds both CSV files. The ladder and checkpoint tables above use movement events directly from observations.log. The cutoff coordinates are for offline analysis only.
