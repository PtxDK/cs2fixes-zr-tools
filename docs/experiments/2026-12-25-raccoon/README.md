# Raccoon Facility obstacle recovery

The cleaned-up build reached WIN with **29, 30 and 30 of 30** zombies. All 90 reached the train approach after clearing the boxes. A separate count tracks which bots finished without any detected large displacement earlier in the round.

| Raccoon build | Runs | WIN | Mean finish | Uninterrupted | Avoided a transfer | Past boxes | Train approach |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Initial control | 1 | 2/30 | 231.4 s | 0 | 12 | 11 | 7 |
| Before cleanup | 35–37 | 88/90 | 220.5 s | 48 | 44 | 90 | 90 |
| After cleanup | 38–40 | 89/90 | 220.0 s | 49 | 51 | 90 | 90 |

[All 40 rounds](raccoon.csv) · [Other maps](comparison.csv) · [Navigation guide](../../../navigation/README.md)

## Reading the results

The live trials used the same installed core, a temporary navigation assembly, 30 zombies and a protected CT following the existing recording. We compared the route and CT snapshots byte for byte. No waypoint, branch weight, trigger time, finish radius, game speed or map deadline changed. The trial stopped at all arrivals or the existing round limit. The scoreboard clock includes startup. Mean times are weighted by finishers. The single opening control is noisy. The [earlier control](../2026-12-25-quality/comparison.csv) reached 6/30.

- **WIN** is the server's existing zombie marker event. The total includes bots carried by map mechanics. **Uninterrupted** uses [the standard scorer](../../../tools/score_trials.py) to exclude position changes greater than 640 units within 1.05 seconds before WIN. Smaller moves can escape detection.
- **Avoided** counts bots that avoided at least one inferred group transfer. This is separate from WIN and can overlap with it. A bot can avoid one transfer and still experience another.
- **Section counts** are offline diagnostics. In the logs, the gate, approach, box exit and train approach are the first samples below world Y −4500, −7800, −8650 and −9100 respectively with Z above 500. Medians use only the bots reaching that section. These coordinates have no role in movement or WIN.
- **through_to_win** additionally requires a continuous track from the first sample below Y −7850 with Z above 500, through both later checkpoints to WIN. It rejects gaps over 1.05 seconds or moves over 400 units between samples. All 89 final-build finishers passed this check. Map transfers before the obstacle section still occurred. For example, in run 39 twelve tracks jumped near the gate, and one later track jumped to the box approach.
- **All three alternatives remained in use.** Across runs 38–40 the logs show 26, 23 and 41 bots launching at the three branch takeoffs #267, #332 and #272 respectively. No branch was disabled to improve the score.

## What changed

Early rounds exposed different causes for similar-looking stalls. The bot could land beside a crawl entrance and press into its face, accept a raised step from the floor, or walk off a ledge to center itself. The shared controller now checks the floor height, steers against lateral velocity and aligns with the opening on approach and retreat. It can prepare a second jump before landing, but still requires ground contact. Tight turns use the short segment between position samples. The movement code has no map or waypoint IDs.

The rounds include intermediate attempts that performed worse, including the early-duck experiment. Runs 35–37 used the final movement rules. Runs 38–40 repeated them after extracting the passage and takeoff helpers. Trial timing still varies. In run 26, many bots waited near an earlier barrier and only 18 reached WIN despite all 30 clearing the boxes. This is why the report shows obstacle crossings and actual finishes separately.

## Other maps

The comparison uses the [unchanged-layout controls](../2026-12-25-quality/comparison.md) and the same navigation build as Raccoon runs 38–40. Runs 41 and 42 identify batches. CT and route snapshots matched each control. Each round had 30 zombies. The small sample and variable transfer timing make this a regression check.

| Map | Control → current | Mean seconds | Interpretation |
| --- | --- | --- | --- |
| Naruto | 36/60 → 32/60 | 307.0 → 307.8 | 22 and 14 versus 14 and 18. Both pairs had four uninterrupted finishes. Transfer avoidance rose from 36 to 40. Two optional recorded pickups timed out in each round. The CT held before #18. |
| POTC | 13/30 → 14/30 | 369.2 → 367.0 | Both recordings stopped at unsupported CT marker #16. |
| Jurassic Park | 8/30 → 8/30 | 196.7 → 197.7 | CT held before #6. |
| BoatEscape | 0/30 → 0/30 | — | CT held before #5. Both had 19 transfer avoiders. Median closest distance differed by three units. |
| Rooftop | 0/30 → 1/30 | — → 199.1 | CT held at unsupported #2. The new round lasted 290 seconds versus 227. The one finish occurred within both windows after a transfer. |
| Moria, ladder exits | 12/17 → 18/24 | 88.2 → 87.8 | Before the first group catch-up only. Each repeat recorded 9 exits from 12 ladder entrants. |

Moria counts a connected approach, climb and deck exit on the same side. WAIT users are excluded. Its CSV timing stops at the catch-up event around 110 seconds. The ladder times are measured from trial start. The other maps use WIN. The comparison CSV includes median nearest 3D distance to WIN in game units as a secondary diagnostic. It can include transfers and proximity across walls.

Naruto had two fewer finishes per round on average. Both trials were within the earlier range, with comparable times and uninterrupted counts. Track this difference in future tests. BoatEscape and Rooftop still need a working end-to-end playback before drawing stronger conclusions.

## Repeating the check

Use the [live trial procedure](../../../Trials/README.md) with an empty server and the original CT safety holds. Keep the existing zombie finish and confirm the same route, CT recording and installed NAV before comparing. Record the navigation assembly hash, clock, WIN events and position samples. Compare multiple runs and report blocked actions and early stops. The CSV files contain aggregates only.
