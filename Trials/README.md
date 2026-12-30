# CT actions and zombie tests

Record the path a human could actually take. Review it before playback. Stop before any action that kills all zombies or awards a map win. A separate zombie WIN waypoint measures arrival.

## Record one human

Use `!zrctrecord` in chat or `css_zr_ct_record` in the player console. Both open the recorder without arguments. Add `start` to arm the next live round, `stop` to cancel before the round or save during it, `status` for counts, or `review` to open the recorder. The compact console alias is `css_zrctrecord`. On maps without active CT markers, admins with the menu and player management permissions get one private reminder per map load.

Arming during warmup waits through warmup resets. Timing starts at the first live round_start after arming, including freeze time. Markers store the player's position, aim, elapsed server seconds, entity class, name, index and output. Standard trigger touches, button presses and post-freeze item pickups are candidates. Script-only events and outputs with another activator can be missed. Repeated outputs for the same action and entity within 250 ms coalesce.

Stop before the victory zone or let the round end. At round end or manual stop, a complete nonempty recording automatically replaces active markers and leaves your marker display setting unchanged. The previous layout is backed up alongside the recording. Interrupted, truncated and empty sessions leave active markers unchanged. Check for incidental pickups, dangerous teleports and victory triggers. Recording never starts playback. Recordings remain in `configs/plugins/ZRTools/ct-tests/recordings/<map>/` after a map change. A truncated run over 256 steps cannot be activated. The server console command `css_zr_ct_record_status` shows session and marker counts.

Playback uses recorded arrival times relative to round start plus individual delay adjustments. Manual markers still use travel estimates. Blocked destinations and pickup checks can delay playback.

Under **Admin > Zombie Escape tools**, choose **Zombie Route Editor > Activate route...** to choose an existing route. **Place / cycle zombie waypoint** runs the same action as the zombie bind. For human markers, use **CT Marker Editor > Place / cycle human waypoint**.

- **Edit active markers** lists live CT steps. Select a numbered step to inspect, change its action or delete it immediately.
- **Saved recordings** lets you restore a previous recording after confirmation.
- Under **Record CT triggers / review**, cancel an armed recording before round start or use **Cancel current recording** to discard an in-progress run. Chat `!zrctrecord cancel` and console `css_zr_ct_record cancel` also support these actions. **Stop and save** activates the recorded markers.
- **Cancel most recent recording** archives the newest recording on this map after confirmation. This is map-wide, regardless of who recorded it. Removing the last saved marker also archives that file. Archived recordings remain under `recordings/<map>/cancelled/`. Neither operation removes active markers.

### Automatic marker descriptions

New recordings show the marker number, round time and a short description in the CT Marker Editor. On LinuxGSM servers, ZR Tools checks the local console log for map announcements shortly after a touch or button press. For example, a gate countdown beside a single touch can label that marker. Select the entry to inspect the original announcement, position and trigger details.

These labels describe timing correlations. They do not prove that the interaction caused the announcement. If several interactions overlap, the message arrives late, or the LinuxGSM log is unavailable, the menu uses the source name or entity type and ID. Check possible endings before activation. A radio prompt alone never becomes a USE marker. Older drafts work without descriptions.

## Edit actions

Use **CT Marker Editor** or the [human waypoint bind](../Routes/README.md). Active actions are stored in `configs/plugins/ZRTools/ct-tests/<map>.json` separately from the zombie route. The blue numbers in the detailed marker view show playback order.

* TOUCH teleports onto a floor trigger.
* PICKUP teleports onto a weapon and pulses Use. Playback pauses if no new inventory handle appears within three seconds.
* USE pulses E. For buttons use **Record USE here facing my aim** while standing within reach. Verify the resulting door or relay in game.
* HOLD stops before visiting this marker. Never include a human win or zombie kill trigger as a destination. End on a safe observation spot.

Use `css_zr_ct_delay 1.5` while aiming at a marker to add 1.5 seconds before it, or adjust in the menu. The minimum interval is the larger of 0.5 seconds and straight-line distance / 250, rounded up to the test timer. Include intermediate positions around walls and add real traversal and gate delays. This is a timing estimate, not proof of reachability.

## Run a trial

Under **Zombie Escape tools > Run / stop bot test**, spectate on the current map and choose Start. This ends warmup, replaces the bot population in stages, arms one protected CT, parks it immediately and restarts the round with 30 zombies. Stop from the same menu. With exactly one spectating route admin, the server console can invoke the same setup with `css_zr_ct_test start` and stop it with `css_zr_ct_test stop`. Round end, leaving spectate or leaving the server also stops the test. The previous quota settings and automatic mode are restored. Existing individual bots are replaced. Use a HOLD before victory actions. Stop manually if a marker cannot run.

During a bot test, a zombie stuck for 20 seconds stays alive and logs `TEST STALL` with its target and position. Ordinary rounds retain stuck recovery. Damage and map hazards still apply.

During setup and playback the test owns bot population. Automatic population pauses, and the normal spawn, kick and population controls in the admin menu cannot change the roster. A server-wide `bot_kick` stops the test. Use **Stop test and restore settings** to return to the previous population policy.

The test uses `bot_quota_mode fill`, `bot_join_team any` and `bot_join_after_player 0`. It waits for the same connected bots on playing teams in two consecutive samples at 4, 12, 22 and 31 bots before advancing. If the engine counts observers toward the quota, the test compensates for the observed difference. ZR handles infection and one bot stays protected. Use `css_zr_ct_test status` in the server console to see the current stage, bot target, quota and elapsed game time. Look for `[ZRCT] roster`, `[ZRCT] departure` and `[ZRCT] ABORT` in the console log to diagnose startup failures.

During a menu test, server console `css_zr_ct_test hold N` parks the CT before action N for the rest of that trial. Zombie scoring continues until round end or `css_zr_ct_test stop`.

On an empty server use `css_zr_ct_test unattended` for the same staged setup without a spectating admin. The immune CT parks outside the route between actions. Use `css_zr_ct_test status` to check progress and `css_zr_ct_test stop` to restore the previous policy.

For unattended diagnostics, `css_zr_ct_test unattended optional_pickups` tries each automatically recorded item pickup for three seconds. If no new weapon appears it logs a MISS and continues without the item. Ordinary playback and manual pickups still hold. An obstructed recorded TOUCH is retried once a second after 20 seconds during a bot trial. The CT stays parked until the original location passes the normal clearance and support checks. No weapon, teleport through a solid, or win is granted by a retry.

For an independently prepared roster, `css_zr_ct_test arm` reserves one CT for the next round. This requires a ready server, saved actions, automatic population off, no active human players and no other trial. Manage that roster manually.

## Zombie test finish

On maps with zombie waypoints but no WIN, waypoint admins receive a chat reminder after joining, even when CT actions are already recorded.

In **Zombie Route Editor** choose **Toggle WIN on aimed zombie waypoint** or type `!zrwin` (console `css_zr_zombie_win`). WIN is stored as `win: true` on a zombie waypoint. It keeps its movement type and connections. Select another waypoint to move WIN or repeat on the same one to clear it. CT recording and playback are independent.

The server counts the first arrival of each finishing zombie. The average excludes nonfinishers. Earlier map transfers can inflate the count. Keep uninterrupted arrivals separate from arrivals after a transfer.

`[ZRCT] Z` logs elapsed seconds, user ID, XYZ and horizontal speed twice per second. Compare continuous zombie checkpoint arrivals and times. Exclude teleports, deaths and map wins from completion evidence.

[Six-pass results and scoring instructions](../docs/experiments/2026-12-23-six-pass/README.md) show finish times, transfer credits and the limits of each measure. The offline scorer reads archived trial logs without connecting to a server.

## Diagnostics

Use `css_zr_debug_mark owner label x y z` to show a temporary diagnostic position. Clear those markers with `css_zr_debug_mark_clear`. These server commands do not change the route.

`CtRecording.cs` captures timed actions. `CtMarkerEditor.cs` manages individual steps. `BotTrial.cs` owns roster setup and cleanup. `CtTools.cs` drives playback and win checks.

## Reading a waypoint review

After a staged CT test, look for `configs/plugins/ZRTools/reviews/<map>.draft.json`. The console lists the lowest scores with at least five measured departures. The review runs once on a worker using the existing zombie samples. It skips a draft edited during playback. A review is a separate copy. Opening the admin editor still uses the active layout. Saving an edit clears outdated review data from that active draft.

Each point has a `quality` object. A high score means the point has few warning signs. Check the sample counts before trusting it. Use the score to prioritize review.

| Field | How to read it |
| --- | --- |
| `score` | 0–100, starting at 100. Lower scores deserve inspection first. |
| `visits` | Bot tracks observed near the point. Each bot contributes at most once per round per point. |
| `exits` | Visits followed by observation at a connected successor before a gap or discontinuity. Any chosen branch counts. |
| `slow` | Subset of exits taking over 3 seconds plus leg length divided by 180 units/s. |
| `blocked` | No observed exit even after 7 seconds plus longest leg length divided by 110 units/s. Doors, crowds and sampling can also cause this. |
| `bypassed` | The single next point was missed but its sole successor was observed further along. Review short or redundant legs manually. |
| `reasons` | Geometry warnings, weak evidence or the observed problem. An unobserved point has a geometry estimate only. |

A good walking point gives the bot room to turn, a reachable next height and a clear, repeatable departure. Close spacing under 30 units costs 15 points, a walk over 900 units costs 10, a rise over 64 units and 45% of leg length costs 20, and a tight turn costs 5. An isolated non-goal without a deliberate action costs 45. Geometry cannot detect walls or confirm safe floor.

The measured penalty is the sum of two rounded terms, `80 × blocked / (exits + blocked + 4)` and `45 × slow / (exits + blocked + 4)`. Four prior successes damp rare failures. Fewer than five measured attempts have weak support. Interrupted attempts with too little time and deliberate holds, rides, attacks and stacks are excluded from delay penalties. Very short edges get a spacing warning instead of a timing penalty. A low score can describe an obstruction between points, so inspect both ends.

The spatial index uses 192-unit cells and a 96-unit search radius with double weight on height. The nearest point in range receives the visit. A sample gap over 0.85 s, a clock reset, or displacement over `700 × seconds + 24` starts a new track segment. The finish scorer has its own stricter reporting rules. See [offline scoring](../tools/README.md#waypoint-review) for replays and time cutoffs.

## Testing a proposed move

The trial reviewer also writes `reviews/<map>.proposals.json`. It can suggest one new XY position at a time. It keeps Z, route connections, weights, CT actions and WIN unchanged. The editor continues to display the original layout during the test.

1. Check the recorded CT actions for the current difficulty. Choose a safe marker to hold **before** any victory trigger. Keep the empty server awake for the full comparison.
2. On the empty server, use `css_zr_ct_test compare 350 18 optional_pickups` for two staged rounds of up to 350 seconds each, parked before marker 18. Replace both numbers for your map. Baseline completion schedules one candidate pass after ten seconds when the review is ready, a proposal exists and the session is still eligible. Omit `optional_pickups` to require all pickups. The second pass keeps the existing bot population and starts a new round on the current map after two stable roster checks. Difficulty or gates can change.
3. For an independent replay after a map reload, use `css_zr_ct_test candidate 350 18 optional_pickups`. A candidate-only replay accepts 0 for no additional hold **only on a verified route with no victory action**. Automatic comparisons require a positive hold number.
4. `css_zr_ct_test stop` cancels a trial or its queued second pass. Changing maps, unloading, an edited layout, changed CT file or missing review also prevent the automatic replay. The proposal is rechecked against the current graph before use.
5. Compare WIN, finish times, transfer counts and the changed point in `reviews/<map>.draft.json` and `reviews/<map>.candidate.draft.json`. No move becomes permanent. Repeat a promising result before changing the active layout.

The solver considers ordinary walk points between two walks, with one predecessor and one successor. It leaves branches, merges, action points and the finish alone. A candidate needs a grade under 80, five measured departures and at least three slow or missed exits. It uses continuous samples that passed all three points in order, within 12 vertical units of the original point. It picks an observed XY with at least three samples within 32 units among the fastest twelve qualifying crossings. Displacement must be 12–64 units. The point must remain between its neighbors along their common axis, at least 48 units from each. Moving terrain can change the available clearance. When successful crossings are absent the tool leaves the point for manual inspection.

## Workshop verification

A staged test verifies the active zombie and CT waypoints when all 30 original zombie bots cross the zombie WIN marker in one round. The protected CT is excluded. The normal WIN entry check rejects direct teleports into the finish. Substitutions, partial results, candidate layouts and edits during the run cannot verify the files.

ZR Tools writes `mapVersion.verified` for a newer installed manifest of the same Workshop item and keeps `mapVersion.placed` intact. A point with no version history can receive its first verification this way. An unknown or changed installation skips the update. A successful run validates the layout as a whole, including alternate branches that individual bots may have skipped. It does not apply suggested moves or change CT timings.
