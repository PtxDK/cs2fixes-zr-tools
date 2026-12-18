# Side-slide and drop test review

Recording 20261213T223407Z is stopped. Archive: local temporary file zr-raccoon-side-drop-test.tar.gz; server source /var/tmp/zr-raccoon-observation/20261213T223407Z. No movement changes were made during capture. This report is local only.

## Findings

- Ten distinct bots were observed attached to the first pipe ladder. Nine subsequently appeared walking at pipe-surface height within two seconds of ladder contact, with intervening large position discontinuities excluded. The nine were Orlo, Gustov, Firwood, Comb, Akutan, Faultline, Sal, Boxcar and Kadeem. Hogarth's exit was not confirmed. This is a sampled local transition result, not a controlled completion benchmark or a whole-map success rate. Two guided side-slide completions were explicitly logged; other physical exits also occurred.
- DROP BEGIN: 18; DROP FALLBACK: 8; DROP LANDED: 10. Several bots caught the ladder on their first approach and later landed after retry/fallback. Ten landings are events, not ten unique bots.
- Twenty-five POSITION REANCHOR events were logged. The old-target failure is being addressed on observed external jumps, but this count does not prove every teleport or reset case is correct. The recorder flagged 37 position discontinuities, including round/reset-related movements; none are counted as successful traversal.
- The final low passage around X=-213, Y=-8461, Z=896 remains a major blocker: six bots, maximum 35.88 seconds in the recorded local cluster, loaded target 353. These target numbers belong to bot route snapshots and can differ from a subsequently edited draft.
- The earlier box approach around X=62, Y=-7898, Z=896 also still stalls: five bots, up to 26 seconds. Getting onto a box and continuing afterward must be assessed separately.
- A single crawl ALIGN event was recorded elsewhere. The existing short two-leg alignment has not resolved the final low passage.

## Recommended next work

Prioritize the final low passage: inspect full crouch-hull clearance across the actual entry, the required lateral alignment and the cached movement goal. Then inspect box landing/continuation. Improve drop alignment to reduce first-attempt ladder catches after those blockers. Preserve the successful lateral pipe exit while changing the other controllers.

Method: nominal half-second snapshots, five-second/48-unit stall candidates, separate interaction/combat waits, and large position-jump flags. New cluster IDs are per recording and must not be confused with the original S07/S11 labels. No new code changes or deployments were performed as part of this review.
