# ZE navigation trials • 15 December 2026

Each round reached 32 concurrent live zombie bots. These are short observation windows, with one round per setting and uncontrolled branch choices. Compare the same physical checkpoint within each map. No verified full clears.

| Runs | Map | Checkpoint in run order | Interpretation |
|---|---|---|---|
| 1–3 | Moria | 17, 15, 16 | Attached low on a ladder and walked on the upper deck. Reject both slow approaches. |
| 4–6 | Naruto | 14, 15, 32 | Near #23. Added the turn before #17 and a jump before #22. |
| 7–9 | BoatEscape | 2, 1, 30 | Near #17. Earlier aligned #14 takeoff cleared the initial bottleneck. Investigate water at #35–36. |
| 10–12 | Jurassic Park | 9, 3, 22 | Near #17 beyond fence. Straightened #11–14. Water exit around #22–23 remains. |
| 13–16 | Dark Souls | 0, 0, 14, 19 | Near #130. Runs 15–16 used the map's start button input at 28 seconds. No observed boss arena entry or boss assistance. |
| 17–20 | Raccoon | See below | Distinguish elevator approaches from boarding and riding. |

## Raccoon

| Run | Opening | Second checkpoint | Lift approach | Upper area | Boarded | Seen low then high in cabin |
|---|---|---|---|---|---|---|
| 17 | 23 | 18 | 15 | 0 | 4 | 0 |
| 18 | 32 | 21 | 10 | 1 | 4 | 1 |
| 19 | 22 | 13 | 10 | 0 | 4 | 0 |
| 20 | 27 | 11 | 9 | 0 | 3 | 0 |

17 used the original route. 18 tested tighter arrival and early steering. 19 aligned exits #37, #62 and #64 with observed crossings using baseline steering. 20 used 18's steering and centered #244 and #268 outside the doors and #271 and #339 inside with WAIT on both. Buttons open the doors. A threshold trigger starts the cabin. Door travel alone does not demonstrate a ride.

## Evidence and limits

The archive on ZE is /var/backups/zombie-escape/route-trials-20. Run analysis.py with that directory as argument in interactive Python to call the metric functions. Results include settings and source route hashes. Direct enables earlier corner steering. The trial patch applies to the server build source. Candidate JSON files are private experimental snapshots including editor metadata. Keep separate from production routes. Retest the promising geometry with production steering before adopting it.

Samples are roughly one second apart. Landmark counts use unique bot IDs within 165 units on runs 4–16. Raccoon uses successive Y and height thresholds. Exclude bots after a sampled displacement over 570 units for those landmarks and stop at eight simultaneous displacements. Moria requires ladder attachment after any such displacement. Cabin occupancy is separately sampled inside the shaft. Slow observations count samples below 36 speed outside tagged waits and queues. Main-route milestones track target selection, not physical traversal. A 33rd CT could not join alongside 32 zombies. No human objective runner participated.
