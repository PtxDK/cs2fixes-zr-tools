# Pipe exits, crawl alignment and position-jump recovery

These are live-test candidates, not a measured guarantee of successful traversal.

## Ladder into a crouched pipe

For a crouched landing, the controller chooses the side of the ladder plane indicated by the next route point. At landing height it checks a short sideways exit with a full crouch hull and supported floor. It keeps looking toward the ladder, uses lateral movement while crouching, and sends no synthetic jump. After the pawn is walking, grounded near the exit floor and has moved at least twenty units sideways, ladder control releases so the route can turn along the new surface. This avoids turning away while attached, which can drive native ladder motion downward. Collision probes remain throttled to the existing quarter-second update.

This supersedes the earlier next-point turn-away and delayed jump-dismount attempts. The human demonstration motivating the candidate used a crouched sideways exit with no jump; physical bot success still needs live testing. The downstairs demonstration supplies the fast-drop behavior below, rather than a requirement to stay attached to the ladder.

## Aligning with a low passage

Crawl legs use supported floor height rather than the saved marker's small upward offset. Full crouching body clearance is retained. If the straight leg is blocked and the bot remains locally stalled for two seconds, six bounded sideways candidates (24, 48 and 72 units to each side) are considered. Both the approach to the candidate and the continuation to the route point need clear crouch hulls and supported floor, with floor probes every 32 units and steps no greater than 18 units. This is a local two-leg alignment, not an unrestricted route search.

Candidate searches are capped at once per half-second per stalled bot and run only on the existing quarter-second route update. A cached alignment is rechecked and discarded when its route target changes. Tick work applies cached crouch and movement inputs. Nearby alignment targets stop forward input instead of letting the bot run beyond them. Physical player collision still applies even though geometry planning excludes player/NPC bodies.

## Recovering after external movement

A displacement greater than max(256 units, 650 units/second times elapsed time) between route samples up to two seconds apart triggers position-jump recovery. Ordinary movement and small jumps do not reset route progress. A reset clears old ladder guidance, attack/use, jump, crouch, swim, local steering and stale pursuit state, releases the old native goal, and loads the current draft once.

The bot selects the nearest walk/crouch/jump point within 256 horizontal units and 32 vertical units of its new position. If no such point exists yet, it waits to reanchor instead of issuing the distant old goal; this also accommodates an airborne arrival settling to a route height. The normal eight-point backward recovery cap remains in effect outside this explicit discontinuity reset.

`POSITION JUMP` and `POSITION REANCHOR` log events explicitly say `traversal_success=False`. Map catch-up teleports never count as successful ladder, pipe or map traversal. Respawn/round reset still initializes the route normally. No bot teleport is performed by these changes.

Validation: Release build without warnings/errors; 513 regression checks passed, including ordinary movement versus discontinuities, local-height selection, bounded crawl offsets and lateral exit direction and grounded surface handoff. Continuous physical traversal on the live map still needs testing.

## Fast downward openings

Descending ladder segments can use a gravity-driven drop instead of mounting the ladder. Near the upper opening, the controller samples a small bounded set of columns near the saved rung, checks a standing-body-sized clear shaft and approach, and verifies a lower supported floor matching the connected walking point. The current candidate handles drops of 32–256 units and looks within 128 units of the rung. Probes run at most once per half-second; ticks apply only cached movement.

When validated, the bot approaches the open column and reduces horizontal input near its center so gravity carries it down. Brief ladder contact near the bottom can be exited toward the lower walking point. If it catches the ladder high above the landing, the attempt times out or the opening is obstructed, normal ladder navigation remains the fallback. No jump, teleport, gravity change or synthetic landing is introduced. Map trigger hazards and fall damage remain authoritative; clearance geometry is not proof that a map trigger is harmless.

`DROP BEGIN`, `DROP LANDED` and `DROP FALLBACK` report actual state transitions for live testing. The candidate passed the same 513-check build as the sideways pipe exit; actual descent success still needs observation.

## Failed low-passage and box approaches

After six seconds without moving beyond a 24-unit area during grounded crouch traversal, the bot can back off to a recent connected approach and retry. Candidates stay within eight predecessor steps, 256 horizontal units and 24 vertical units, and must be at least 32 units away. Each retreat needs the same supported full-crouch-body corridor checks. The graph cursor waits until the bot physically reaches the retreat goal before resuming forward traversal, avoiding immediate broad-radius acceptance of the backoff point.

Ladder/drop control, airborne attempts, pursuit, attack interactions and swimming do not trigger this retry. Physical progress resets its timer. If no checked retreat exists, the ordinary twenty-second stuck watchdog remains the fallback; no teleport or forced graph jump is introduced. External position jumps clear the cached retreat. This is a live-test candidate, not proof the final passage is solved.
