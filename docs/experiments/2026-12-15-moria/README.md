# Moria ladder trials, 15 December 2026

Ten 32-zombie rounds on ze_lotr_mines_of_moria_p. The two human examples took different routes. Both used sustained forward input over short landings. The changes to steering are scoped to Moria. No bot positions were set by the test.

| Run | Lower ladder | Left deck | Right deck | Confirmed total | Early resets |
|---|---:|---:|---:|---:|---:|
|1|13|0|0|0|43|
|2|8|0|0|0|28|
|3|26|6|2|8|25|
|4|28|4|8|12|28|
|5|24|6|1|7|27|
|6|27|12|10|22|17|
|7|28|10|10|20|25|
|8|24|8|5|13|27|
|9|25|7|6|13|19|
|10|29|7|12|19|26|

## Method

One snapshot per second for 150 seconds. Start scoring after infection with at least 25 living zombies, after the first 12 samples. All runs reached 32. Stop before eight or more simultaneous position changes over 550 units. A personal jump that large clears climb credit in progress. Count a lower attachment below Z 1000, subsequent heights 1000, 1450, 1780 and 2140 in order on that side, then a later walk sample on the upper deck. WAIT bypasses do not qualify. Totals count unique bots per run. Short transitions between samples can be missed.

Early resets count repeated returns over 550 units to X below -900 before the first ladder area or bypass, through sample 100. They are a proxy for falls and may include other teleports. Baseline averaged 35.5 resets, last pair 22.5. The lower bridge still accounted for 16 and 14 in the final two runs. The bend hint did not demonstrate an isolated improvement there.

## Revisions and limitations

- 1–2 used the existing build. A warmup crash before trial 3 was excluded. Further testing used gradual bot admission after warmup.
- 3–4 tightened walk approaches and used forward climbing. Live route editing shifted point numbers. Trial 4 had 13 height crossings and 12 confirmed deck walks.
- 5–6 shortened mount probes and recovered lower attached ladders after falling.
- 7–8 addressed incidental ladder attachment on the final deck and shortened bridge probes.
- 9–10 added upper climb centering and lower bridge bend guidance. In trial 10 two bots reached STACK 199 around samples 60 and 61. Both resumed at sample 80 toward WAIT 243. No persistent group is created.

The live draft increased from 265 to 272 points, then point 199 changed type. Traffic, timing and route edits varied. These are observational results, not a controlled comparison. Remaining issues include the lower bridge and the last right-hand platform near point 16.
