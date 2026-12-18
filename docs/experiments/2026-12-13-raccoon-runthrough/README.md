# Raccoon runthrough: marked bot stalls

Recorded 2026-12-13, starting 21:47:49 UTC (22:47:49 Copenhagen). Observation only: no bot movement, route or plugin changes during this recording. The recorder is stopped.

112 polls captured 16 location/state clusters. These are candidate stalls, not 16 proven independent geometry defects. A candidate means at least five seconds within a 48-unit area; nearby observations within 96 units share a mark. Reported pause durations are the longest continuous interval observed within the recording window, not necessarily the total time stuck. Queues, gate waits, pursuit and active attack samples are separated. A moving/fighting bot may still be correctly stationary.

Twelve large position discontinuities were flagged. These are not credited as successful traversal. Some old targets persist after such jumps, so later target failures are distinguished from the earlier ladder/elevator geometry. Sampling alone does not prove which map entity or command caused a discontinuity. Five stuck-kill events were recorded; one early doorway bot was killed by the existing twenty-second watchdog.

## Priority for follow-up

1. **S07:** first ladder to pipe, target 135. Three bots paused at the actual ladder top before map catch-up. Do not count later positions near the boxes as successful exits.
2. **S06:** descending ladder target 126, two bots observed, up to 16.2 seconds near its exit/top area.
3. **S11:** final low passage around (-211, -8458, 896), four bots, targets 345/359. Target positions include a same-height crouch point and a raised point; inspect these as separate approach cases.
4. **S10:** box takeoff and crouch continuation, three bots, up to 14.1 seconds. Distinguish reaching the top from successfully leaving it.
5. **S05/S08/S14/S15:** reset/rejoin after map movement. Examples include bots at Y around -7800 to -8000 still targeting the first pipe at Y -7010 or an elevator around Y -3676. S14 remained locally stalled for 26.3 observed seconds.
6. **S01/S02/S04:** earlier doorway/corridor approaches, with S04 recurring for two bots.

## Candidate problem marks

| Mark | Area / evidence | Loaded target IDs | Bots | Longest observed pause | Position X, Y, Z |
|---|---|---|---:|---:|---|
| S01 | Early doorway / repeated stuck kill | 39 | 1 | 6.1s | 281.1, -240.0, 0.0 |
| S02 | Early raised doorway approach | 186 | 1 | 8.1s | 528.2, -1511.5, 344.0 |
| S04 | Upper corridor / corner approach | 115 | 2 | 8.1s | -8.9, -4383.1, 848.0 |
| S05 | Old target retained after position jump | 104 | 1 | 8.1s | -46.8, -3923.1, 887.6 |
| S06 | Descending ladder / bottom exit | 126 | 2 | 16.2s | 275.8, -6122.9, 848.0 |
| S07 | First ladder into crouched pipe | 135 | 3 | 14.2s | -106.4, -7016.0, 826.0 |
| S08 | Mixed box approach and stale ladder target after jump | 135, 288 | 3 | 20.2s | -92.5, -7965.7, 896.0 |
| S10 | Box takeoff / landing / crouch continuation | 294, 293, 354 | 3 | 14.1s | 53.7, -7898.9, 896.0 |
| S11 | Final low passage and nearby raised crouch target | 345, 359 | 4 | 18.2s | -210.8, -8457.9, 896.0 |
| S14 | Stale first-ladder target after jump | 135 | 1 | 26.3s | -218.2, -7803.0, 896.0 |
| S15 | Stale elevator target after jump | 347 | 1 | 6.1s | -164.1, -7993.9, 896.0 |

## Interaction, combat or transient marks

These are retained so intentional waiting is not silently discarded or misreported as an algorithm failure. S13 overlaps the low passage but has interaction/pursuit-state samples, unlike the problem samples grouped under S11. S16 is a short spawn pause after a reset and needs confirmation before calling it a pathing defect.

| Mark | Area / evidence | Loaded target IDs | Bots | Longest observed pause | Position X, Y, Z |
|---|---|---|---:|---:|---|
| S03 | Interaction/combat wait, review separately | 248 | 1 | 6.1s | -45.3, -3493.4, 336.0 |
| S09 | Interaction/combat wait, review separately | 355 | 1 | 6.1s | -42.4, -8008.2, 956.0 |
| S12 | Stale second-ladder target after jump; pursuit/wait samples | 285 | 1 | 6.1s | -174.3, -7990.4, 896.0 |
| S13 | Interaction/combat samples at same area as S11 | 345 | 1 | 10.1s | -210.8, -8457.9, 896.0 |
| S16 | Spawn pause after respawn; not confirmed path failure | 42 | 1 | 6.1s | 141.0, 133.0, -144.0 |

## Point numbers and raw evidence

Target IDs in this report are from each bot's loaded route snapshot. Editing points can renumber the visible draft while already-running bots retain an older snapshot. World coordinates and recorded target coordinates in `stalls.json` are the reliable references; avoid blindly editing a current point solely from an old number.

Full snapshots, event logs, route versions and a separate clearance diagnostic remain on the server under `/var/tmp/zr-raccoon-observation/20261213T214749Z`. A downloaded archive is retained locally in the user's temporary directory. The overview SVG marks all clusters; the end-section SVG enlarges the box/crawl area. The plots are top-down XY projections, so different floors can overlap; use the Z values in the table.

[Overview](overview.svg) · [Final section](end-section.svg) · [Machine-readable evidence](stalls.json)
