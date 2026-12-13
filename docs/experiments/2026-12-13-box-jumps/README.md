# Raccoon Facility human box-jump observations

13 completed landed jumps were captured: three individual sessions and ten jumps in a fourth session. The earlier empty recording is excluded. No bots participated.

All jumps started from the last recorded grounded feet height Z=896.03125. Eleven ended at Z=956.03125 (60 units higher); two ended at Z=950.03125 (54 units higher). Measure from the last grounded sample, not the takeoff-event sample: the latter is often already airborne and underreports height.

Median horizontal speed at detection was 177 units/s; twelve jumps were between 132 and 250 units/s. One almost stationary jump (4 units/s) is a separate near-edge case, not a useful general run-up target. Median continuous forward input before detection was 250 ms. Successful ordinary approaches used roughly 140–300 ms, with one longer 610 ms approach. Airborne input is not always forward: three captures use lateral steering, so button-only forward counts do not measure total propulsion.

Duck was already active or became active within the first approximately 50–65 ms after jump detection. Most peaks were about 65–66 units above the floor, leaving only 5–6 units above a 60-unit box. Most recorded peaks occurred 340–360 ms after detection. Sampling is nominally 50 ms, so do not treat these as exact input timings or proof of the minimum required values. Landing success means physical landing at the raised elevation; it does not prove subsequent route traversal.

## Bot code implications

- Keep the 300 ms forward preparation as an initial target; a longer run-up is not the first issue indicated by these captures.
- Trial earlier duck during box jumps. Current JumpRecovery.cs waits 120 ms after the scheduled jump; the human samples show substantially earlier duck. Evaluate with a controlled bot test before calling it fixed.
- CrouchRoutes.cs sets duck before checking whether a jump sequence owns the bot. Let jump sequences exclusively own duck during the jump rather than having two writers compete.
- Do not force a bot to crouch on the lower floor simply because a raised destination is a crouch point. Distinguish approach/jump from crawling on the top surface.
- On a failed jump, return to its connected takeoff approach and retry instead of remaining crouched below the elevated target.

Raw captures remain on ZE under configs/plugins/ZRTools/jump-demonstrations and in a local temporary archive. metrics.json contains the derived per-jump measurements without player identifiers.

## Implemented live-test candidate

Planned crouch jumps retain 300 ms forward preparation and now begin crouch 30 ms after scheduled takeoff. Generic obstacle recovery retains its previous 120 ms delay. Jump input owns crouch for the whole pulse, including run-up; the crawl controller does not overwrite it. A raised crouch destination 18–68 units above the bot can initiate a planned jump within 96 horizontal units when standing headroom is clear. Low ceilings retain normal crawling. Failed grounded landings more than 18 units below the target recover the connected last takeoff point through the existing eight-point recovery window. Retry logic does not teleport or change saved route geometry. Decisions and clearance traces run in the existing route update, not every tick; tick work only applies cached movement inputs. Live traversal success remains to be tested.

Validation: both Release builds succeeded without warnings/errors; 484 regression checks passed, including jump timing, reachable box heights, grounded failure detection and graph retry/reconnection.
