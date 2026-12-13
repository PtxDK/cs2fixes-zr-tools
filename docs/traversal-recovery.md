# Pipe exits, crawl alignment and position-jump recovery

These are live-test candidates, not a measured guarantee of successful traversal.

## Ladder into a crouched pipe

When the first landing is a crouch point, the exit controller can use a directly connected walk/crouch continuation within 128 units and 18 units of landing height. It must extend away from the climbing face; the original landing remains the graph target. The usual body and supported-floor checks still authorize exit steering. This avoids turning sideways toward a marker immediately above the ladder while remaining attached. Diagnostics include `exit_point` so the checked continuation is identifiable. No saved route points move.

## Aligning with a low passage

Crawl legs use supported floor height rather than the saved marker's small upward offset. Full crouching body clearance is retained. If the straight leg is blocked and the bot remains locally stalled for two seconds, six bounded sideways candidates (24, 48 and 72 units to each side) are considered. Both the approach to the candidate and the continuation to the route point need clear crouch hulls and supported floor, with floor probes every 32 units and steps no greater than 18 units. This is a local two-leg alignment, not an unrestricted route search.

Candidate searches are capped at once per half-second per stalled bot and run only on the existing quarter-second route update. A cached alignment is rechecked and discarded when its route target changes. Tick work applies cached crouch and movement inputs. Nearby alignment targets stop forward input instead of letting the bot run beyond them. Physical player collision still applies even though geometry planning excludes player/NPC bodies.

## Recovering after external movement

A displacement greater than max(256 units, 650 units/second times elapsed time) between route samples up to two seconds apart triggers position-jump recovery. Ordinary movement and small jumps do not reset route progress. A reset clears old ladder guidance, attack/use, jump, crouch, swim, local steering and stale pursuit state, releases the old native goal, and loads the current draft once.

The bot selects the nearest walk/crouch/jump point within 256 horizontal units and 32 vertical units of its new position. If no such point exists yet, it waits to reanchor instead of issuing the distant old goal; this also accommodates an airborne arrival settling to a route height. The normal eight-point backward recovery cap remains in effect outside this explicit discontinuity reset.

`POSITION JUMP` and `POSITION REANCHOR` log events explicitly say `traversal_success=False`. Map catch-up teleports never count as successful ladder, pipe or map traversal. Respawn/round reset still initializes the route normally. No bot teleport is performed by these changes.

Validation: Release build without warnings/errors; 507 regression checks passed, including ordinary movement versus discontinuities, local-height selection, bounded crawl offsets and pipe continuation selection. Continuous physical traversal on the live map still needs testing.
