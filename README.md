# CS2Fixes ZR Tools

ZR Tools lets admins edit zombie routes, record human interactions and test a Zombie Escape map with bots. It runs alongside [CS2Fixes Zombie Reborn](https://github.com/Source2ZE/CS2Fixes) on Linux x64.

## Contributions welcome

**We welcome pull requests for both code changes and zombie waypoints for new maps.** You can contribute a route without writing any code.

- **Waypoints** â€” Use the [in-game editor](#in-game-quick-start). Copy `<map>.draft.json` from `addons/counterstrikesharp/configs/plugins/ZRTools/routes/` into `examples/routes/`. Include any reviewed [CT actions](Trials/README.md) in `examples/ct-tests/`. Check the files for editor identifiers before sharing them publicly.
- **Navigation meshes** â€” If the map needs a mesh, follow the [new-map NAV guide](docs/nav-generation.md) and submit the NAV with its metadata.
- **Code** â€” See the [build and test guide](tools/README.md). Keep bot behavior shared across maps and include a regression test for fixes where practical.

For map contributions, include the Workshop link, the sections you tested and any unfinished areas. [Open a pull request](https://github.com/PtxDK/cs2fixes-zr-tools/compare).

## Install

1. Enable Zombie Reborn and install CounterStrikeSharp with .NET 10 and the CS2-SimpleAdmin API.
2. Download `ZRTools-linux-x64.zip` and `SHA256SUMS` from [Releases](https://github.com/PtxDK/cs2fixes-zr-tools/releases). Verify the checksum and extract the ZIP into `game/csgo`.
3. Start the server. Check `css_zrtools_status` and `css_zrnavstatus` in the server console. Look for `ready=True`, `move_to=True` and `paths=True`.
4. Open **Admin → Zombie Escape tools**. Choose **Cycle markers (Off / On / Details)** and open the **Zombie Route Editor** or **CT Marker Editor**.

The package installs `ZRTools` for administration and recording, and `ZRToolsNavigation` for movement. Bots need a usable [navigation mesh](docs/nav-generation.md) and at least two connected waypoints. [Example layouts](examples/README.md) stay separate from active server files.

## In-game quick start

Open `!admin` → **Zombie Escape tools**. Choose **Cycle markers (Off / On / Details)** once for red zombie routes and blue CT actions, twice for waypoint numbers and Workshop versions, and a third time to hide them. The detailed view prints the installed map revision privately in chat. You can edit while playing or in free-fly Spectator.

### Bind your keys

Paste these lines into the **CS2 client console**. Pick unused keys to avoid replacing existing binds.

```cfg
bind "F7" "css_zr_zombie_waypoint"
bind "F8" "css_zr_human_waypoint"
bind "F9" "css_zr_route_undo"
```

| Aim at | F7 Â· Zombie | F8 Â· Human |
| --- | --- | --- |
| Empty ground | Start or extend a route | Place a CT action |
| Red zombie point | Select, cycle or merge | **Delete the zombie point** |
| Blue CT marker | **Delete the CT marker** | Cycle its action |

F9 removes the last point on the selected route or the latest insertion. It cannot restore a deleted waypoint.

1. **Build a route.** Press F7 on the floor, then place the next point along the path. Press F7 again on the selected point to cycle its movement. To merge an open route, click a point on another route. Click it again within three seconds to cancel the merge and switch routes.
2. **Mark the finish.** Aim at a red waypoint and type `!zrwin`. This designates the zombie finish without changing the waypoint's movement. Existing bots normally pick up route edits on their next spawn or round.
3. **Record the human actions.** Type `!zrctrecord start`, then play the next live round as a human. Use switches and pick up required items at normal speed. Type `!zrctrecord stop` before the human victory trigger. A completed, nonempty recording also activates automatically at round end. Review the blue markers before testing.
4. **Test on an isolated server.** Join Spectator and choose **Run / stop bot test → Start**. This replaces the bot roster and restarts the round with 30 zombies and one protected CT. Use `!zrctrecord score` for arrivals and **Stop test and restore settings** to finish.

### Admin chat commands

Type these in chat. The [admin guide](Admin/README.md) explains permissions. `!zrbinds` repeats the two waypoint binds.

| Chat | Action |
| --- | --- |
| `!zrtools_status` Â· `!zrnavstatus` | Check plugin readiness, immunity and navigation. |
| `!zrimmunity` | Toggle your infection and zombie knife protection for this map. |
| `!zrroutearrows` | Cycle off, markers, and markers with numbers and versions. Console command `css_zr_route_arrows`. |
| `!zrzombiewaypoint` Â· `!zrhumanwaypoint` | Perform the F7 or F8 action without a bind. |
| `!zrride <number>` | Reattach an existing RIDE to the platform top under your crosshair. The normal zombie waypoint bind also places attached RIDE markers. |
| `!zrroutenew` Â· `!zrroutebranch` | Start a separate route or branch from the aimed point. |
| `!zrrouteinsert` Â· `!zrrouteinsertstop` | Insert after the aimed point or return to appending. |
| `!zrrouteundo` Â· `!zrroutedeleteall` | Undo the last addition or cut a point and all its connections. |
| `!zrroutejump` Â· `!zrroutecrouch` Â· `!zrrouteladder` | Cycle the point type, mark a crawl or place a ladder point. |
| `!zrrouteattack` Â· `!zrrouteattackclear` Â· `!zrrouteprobe` | Mark an attack target, clear it or inspect placement. |
| `!zrwin` | Toggle WIN on the aimed zombie waypoint. |
| `!zrctrecord` | Open the recorder. Use `start`, `status`, `stop`, `cancel`, `review` or `score`. |
| `!zrnavroute` Â· `!zrnavstop` Â· `!zrnavjump` | Start or stop a one-bot trial, or test a jump with one zombie. |
| `!zrjumpcapture` Â· `!zrmovecapture` | Record a demonstration with `start`, `status` or `stop`. |
| `!zrautobots auto` | Use the route default. Use `1` to enable or `0` to disable and remove bots. [Population settings](Bots/README.md) |
| `!zrautoinfiniteammo 10` | Enable no-reload ammo at ten living zombies per living human. Use `0` to disable the rule. |
| `!infiniteammo 1` | Enable no reload server-wide and turn off the automatic rule. Use `0` for normal ammo. |
| `!damagemultiplier 2.5` Â· `!damagemultiplier_all 2.5` | Scale bullet damage for yourself or all current players. Use `1` to reset. |

### Server-console waypoint comparison

On an empty server, `css_zr_ct_test compare <seconds> <hold_before> [optional_pickups]` runs a baseline and, if a safe move is proposed, a second trial. `css_zr_ct_test candidate <seconds> <hold_before> [optional_pickups]` runs just the saved proposal. Use `css_zr_ct_test stop` to cancel. Review the [CT safety holds and comparison instructions](Trials/README.md#testing-a-proposed-move) first. These tests leave the active route file unchanged.

## Latest progression and regression results

**28 December 2026 · v0.23.0 movement trials · 59 completed rounds on ZE**

The final navigation build tested in the sweep reached WIN on **188 of 210 starts** in its first complete run on each map. **41** of those finishers had no detected large move or sampling gap. Jurassic Park, Moria and Raccoon finished 30/30. Rooftop and BoatEscape remain the largest losses. The live tests used the installed core and a temporary navigation build. The TRY and deferred waypoint editor changes came after this sweep. The editor was loaded separately on ZE and passed a fresh-draft storage test. The complete release has not had a seven-map retest.

**Pending live comparison.** The later TRY barrier check is covered by local tests only. In six archived POTC rounds, 52 returns came via #64 and 31 via #323. Ten of 176 successful passages on these two edges took at least two seconds, so elapsed time alone is insufficient. None of the live scores below include the new check.

### Final sweep

The table uses T14, with T15 for Rooftop because T14 stopped sending samples. The second complete Rooftop run, T16, scored 19/30 in 195.5 seconds on average. Using it instead would give 185/210. Jurassic Park had up to 270 seconds. At the old 225-second cutoff it scored 23/30 and the sweep stood at 181/210.

| Map | WIN /30 | Mean s | Clean | Avoided | Last WIN s |
| --- | ---: | ---: | ---: | ---: | ---: |
| Jurassic Park | 30 | 213.6 | 0 | 27 | 257.3 |
| POTC | 29 | 368.0 | 0 | 27 | 401.0 |
| BoatEscape | 21 | 289.9 | 13 | 19 | 304.4 |
| Moria | 30 | 324.8 | 4 | 30 | 343.9 |
| Naruto | 26 | 302.1 | 6 | 28 | 311.6 |
| Raccoon | 30 | 223.2 | 18 | 18 | 234.2 |
| Rooftop | 22 | 196.5 | 0 | 0 | 200.8 |

The last build carries a verified drop input between floor checks for at most 450 ms. On Rooftop, none of 39 observed approaches near #134 took three seconds in T15 and T16. Three of 31 took at least ten seconds in T8 and T9. Those are sampled durations within 105 units, near the height of the lip. The glass ladder and raised boxes still cost time. On BoatEscape, eight of 12 boat riders and 13 of 15 helicopter riders finished. On POTC one bot spent roughly 40 seconds below #257. Moria recorded 13/14 early ladder exits, 16 lift users, 14 staircase returns and nine late catch-ups. Naruto had six late transfers. Raccoon finished with 18 clean arrivals.

### Paired comparison before the last drop change

T8 and T9 cover all seven maps. For BoatEscape this comparison substitutes T12 and T13, the two checks of the chosen dock and rung layout. The earlier BoatEscape T8 and T9 scored 16 and 14. With those runs the unmodified sweep was 353/420. With the new layout and raised dock handling the pair totals rose from the December 26 baseline of **318/420 to 365/420**. Clean finishes went from 67 to 70. Avoidance went from 273 to 311.

The three maps with layout edits improved from 102/180 to 150/180. On the four maps with unchanged paths the total fell from 216/240 to 215/240 and clean arrivals fell from 44 to 35. The trials do not isolate the effect of camera steering.

Pooling finishers gives 278.2 → 273.9 seconds. Giving each map equal weight gives 270.3 → 271.2 seconds. More finishers on short maps account for part of the pooled improvement. Speed gains varied by map.

| Map | WIN /30 | Mean s | Clean /60 | Avoided /60 |
| --- | ---: | ---: | ---: | ---: |
| Jurassic Park | 11, 14 → 26, 25 | 194.4 → 200.9 | 0 → 1 | 30 → 58 |
| POTC | 25, 30 → 25, 29 | 364.2 → 363.2 | 0 → 0 | 53 → 57 |
| BoatEscape | 20, 14 → 19, 23 | 287.4 → 288.9 | 13 → 22 | 44 → 40 |
| Moria | 30, 30 → 30, 30 | 326.1 → 323.0 | 5 → 3 | 60 → 60 |
| Naruto | 22, 21 → 27, 30 | 303.9 → 305.0 | 10 → 12 | 42 → 58 |
| Raccoon | 27, 29 → 26, 30 | 220.1 → 221.6 | 39 → 32 | 41 → 36 |
| Rooftop | 21, 24 → 22, 23 | 196.3 → 196.0 | 0 → 0 | 3 → 2 |

Each round used 30 zombies, one protected CT and the existing zombie WIN marker. No change to the WIN position, radius or CT timing. Times start at the playback clock, and the mean includes only finishers. Slower bots joining the finishers can raise that mean. Each arrow compares the two published December 26 trials with two December 28 trials. Results on edited layouts measure the combination of movement and placement changes.

**Clean** counts finishers with no observed displacement over 640 units in at most 1.05 seconds before WIN. Gaps can conceal a transfer, and knockback can look like one. **Avoided** counts any starter with continuous movement through at least one inferred group transfer, even if they took another or missed WIN. The [offline scorer](tools/score_trials.py) detects simultaneous moves or a landing cluster. Smaller events require matching time and place in two other rounds. These are separate measures. Never add them to WIN.

### What changed

* **Where to look.** While steering a walk, the bot turns toward its goal at a bounded speed and levels its view. Sideways braking changes its movement independently. This preserves the intended line through a corner. The tests verify steering math. Spectator smoothness still needs a player review.
* **When to retry.** A grounded bot stalled at a reachable step can try a new approach after one second, subject to clearance and the existing cooldown. A bot running toward a ladder jumps without waiting for perfect alignment. Climbers correct large sideways drift before returning to diagonal movement. A swimmer who loses an upper rung can retry a reachable lower rung on that same ladder.
* **How to leave a moving deck.** A clear, supported WALK just above the deck can now trigger a jump toward the dock. A WAIT still requires the correct vehicle at boarding. No change to CT playback, branch weights, velocity or finish scoring.

See [navigation](navigation/README.md#steering-and-recovery) for the limits and [waypoint placement](docs/waypoint-placement.md) for examples. The controller uses route geometry and player state. The map names and waypoint numbers below identify trial evidence only.

### What the runs showed

* **Jurassic Park.** The fence was deliberately enabled to kill zombies. Count confirmed fence deaths separately from failed climbs. The 30/30 results measure eventual arrivals and do not establish how many bots crossed alive on their first attempt. The current 235-point layout scored 12/30 before edits. An early movement experiment fell to 2/30. Extra JUMPs gave 6/30. Neither survived review. Setting #68 and #189 on the ladder collision boundary gave no logged mounts and 0/30. Moving them 13 units toward the approach with revised steering yielded 22, then 26. T8 and T9 reached 30/30 at 244.4 and 251.3 seconds. The table keeps the old 225-second cutoff. CT held before #6. Most bots still took an early group transfer.
* **Naruto.** Three extra JUMPs slowed the finishers and reduced WIN from 22 to 18 on the same build. We reverted them. CROUTCH at #115 reduced repeated retreats on the 167-point route. Late transfers near #56 fell to three in T8 and one in T9. Both rounds missed the two optional pickups and held before #18. The earlier group transfer remains.
* **BoatEscape.** Moving #94 onto the raised landing and marking the next takeoff reduced recorded returns to #87 from 25 to two between T4 and T5. Four failed approaches to a ladder in T6 had delayed takeoff. T7 allowed running takeoffs and reached 22. In T8 and T9 the exit points still led along the deck. Moving #99 and #100 onto the dock with the raised exit jump let 25/25 boat riders reach the dock in T10 and T11. Only 11 of those riders finished. Another 31 finishes came by helicopter. Moving the two last rungs toward the clear opening gave 14/20 boat finishes in T12 and T13. The totals stayed at 42/60 because fewer bots caught a ride. CT held before #5.
* **Moria.** T8 and T9 had 35 lift users, excluded from ladder scoring. Early ladder exits fell from 24/26 to 21/25. Staircase returns fell from 29 to 22 and late catch-ups from 15 to eight. Some apparent large moves near #45 follow a continuous knockback arc. Both trials scored 30/30 with assistance.
* **POTC.** T7 scored 23, with four misses near a submerged ladder. The next two rounds retried the climb from #260 toward #262 five times each. One bot still missed WIN near #386 in T9. CT held at unsupported #16. The small gain in time came with one fewer finish across the pair.
* **Raccoon Facility.** The finish total held but clean arrivals fell. The CT cleared #6 at about 138 seconds both times. Median arrival at #290 differed by nine seconds. Three misses in T8 were near #291. T9 finished 30/30 with 22 clean.
* **Rooftop Runaway.** The glass ladder stall fell from roughly 67 bot-seconds in T1 to 15.5 and 12.5 in T8 and T9. The transfer near #80 still carried most of the pack. CT held at unsupported #2. The drop after #134 took four bots at least ten seconds each in T10.

### Reading the trial log

The first seven rows tagged R are archived control runs from December 26. The pair comparison above uses both published runs for each map. Today's T numbers identify batches, so several maps can share a number. The table shows the actual stop time or reason, including Jurassic Park overtime. Build and layout are short SHA-256 prefixes of the navigation DLL and captured draft. The live core stayed unchanged. A new layout hash can reflect an automatic Workshop version stamp after 30/30. The exports also include existing edits on the live server, particularly on Naruto and Jurassic Park.

* T1 used the original installation. T2–T3 tested extra ledge and lift steering. T4–T5 narrowed that experiment. T6 removed the extra probing after mixed results and retained the view change and ladder centering. T7 added the faster obstacle retry and running takeoff. T8–T9 added the swimming retry. T10–T13 added the raised dock exit. T14–T16 kept steering through verified drops.
* Large moves count observed displacements over 640 units through each bot's first WIN or the last sample, including nonfinishers. Gaps count intervals longer than 1.05 seconds over the same period. Neither column is a count of confirmed map teleports.
* Rooftop T4 and T14 lost samples after 261.6 seconds with 23 and 22 provisional arrivals. Both are excluded. The next two runs used 250 seconds instead of 290. All recorded Rooftop arrivals were before 202 seconds. Earlier startup and edit guards that prevented a round from starting have no score.
* Dark Souls and Mount Doom have zombie routes but lack CT playback and WIN markers. Their routes were checked only for structure. Neither received a completion score.

[Previous results in the README commit history](https://github.com/PtxDK/cs2fixes-zr-tools/commits/main/README.md)

<details>
<summary>Trial log for seven reference rounds and 59 completed tests</summary>

| Trial | Map | Build | Layout | WIN | Mean s | Clean | Avoided | Large moves | Gaps | First–last s | End |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| R113 | POTC | 3d6364 | f6d631 | 30 | 365.6 | 0 | 28 | 95 | 7 | 353.7–396.2 | all arrived |
| R113 | Rooftop | 3d6364 | 5d3b47 | 24 | 196.5 | 0 | 2 | 30 | 2 | 192.8–201.4 | limit 290 s |
| R108 | Jurassic Park | 3d6364 | f79f5b | 14 | 195.0 | 0 | 18 | 38 | 62 | 174.8–213.0 | limit 225 s |
| R109 | Naruto | 3d6364 | 5f5795 | 21 | 303.5 | 8 | 24 | 28 | 10 | 290.1–312.9 | limit 350 s |
| R111 | BoatEscape | 3d6364 | fa4fad | 14 | 285.0 | 7 | 23 | 39 | 3 | 283.7–286.3 | limit 370 s |
| R108 | Raccoon | 3d6364 | c233be | 29 | 221.8 | 20 | 20 | 12 | 3 | 191.7–234.2 | round ended |
| R108 | Moria | 3d6364 | 38e8f7 | 30 | 324.4 | 0 | 30 | 158 | 2 | 312.4–347.4 | all arrived |
| T1 | Jurassic Park | 3d6364 | e58212 | 12 | 198.6 | 1 | 17 | 42 | 39 | 178.1–213.1 | limit 225 s |
| T1 | BoatEscape | 3d6364 | fa4fad | 18 | 285.3 | 9 | 21 | 36 | 2 | 283.5–293.6 | limit 370 s |
| T1 | Rooftop | 3d6364 | 5d3b47 | 19 | 195.8 | 0 | 1 | 30 | 0 | 192.1–201.1 | limit 290 s |
| T2 | Jurassic Park | c9cf2c | e58212 | 2 | 197.6 | 0 | 12 | 49 | 67 | 187.1–208.1 | limit 225 s |
| T2 | Naruto | c9cf2c | 5f5795 | 21 | 303.6 | 7 | 20 | 33 | 10 | 290.1–312.6 | limit 350 s |
| T2 | BoatEscape | c9cf2c | fa4fad | 17 | 285.0 | 6 | 18 | 40 | 3 | 283.9–286.4 | limit 370 s |
| T2 | Rooftop | c9cf2c | 5d3b47 | 24 | 196.7 | 0 | 30 | 31 | 1 | 191.2–201.2 | limit 290 s |
| T3 | Jurassic Park | c9cf2c | 1e94c5 | 6 | 200.3 | 0 | 16 | 46 | 46 | 183.1–219.2 | limit 225 s |
| T4 | Jurassic Park | 43b746 | 1e94c5 | 14 | 210.0 | 0 | 23 | 34 | 28 | 190.1–225.6 | limit 225 s |
| T4 | Naruto | 43b746 | 5f5795 | 22 | 306.6 | 9 | 22 | 29 | 9 | 292.4–315.0 | limit 350 s |
| T4 | BoatEscape | 43b746 | fa4fad | 17 | 286.4 | 8 | 20 | 41 | 4 | 284.1–295.6 | limit 370 s |
| T5 | Jurassic Park | 43b746 | db7f2f | 0 | – | 0 | 0 | 28 | 12 | – | limit 225 s |
| T5 | Naruto | 43b746 | d5b707 | 18 | 313.8 | 8 | 23 | 28 | 12 | 299.3–322.4 | limit 350 s |
| T5 | BoatEscape | 43b746 | f28c4d | 18 | 287.7 | 13 | 22 | 18 | 5 | 283.9–297.4 | limit 370 s |
| T5 | Rooftop | 43b746 | 5d3b47 | 21 | 195.2 | 0 | 0 | 31 | 2 | 191.7–201.3 | limit 290 s |
| T4 | Raccoon | 43b746 | c233be | 30 | 220.7 | 11 | 8 | 19 | 3 | 188.2–234.3 | all arrived |
| T4 | POTC | 43b746 | 076ff6 | 29 | 366.9 | 0 | 26 | 132 | 30 | 346.9–400.5 | limit 400 s |
| T4 | Moria | 43b746 | 38e8f7 | 30 | 325.5 | 1 | 30 | 137 | 1 | 311.8–343.3 | all arrived |
| T6 | Jurassic Park | d087c0 | 735fbb | 22 | 202.6 | 0 | 27 | 30 | 11 | 184.1–223.6 | limit 225 s |
| T6 | Naruto | d087c0 | bc9e81 | 17 | 305.2 | 9 | 28 | 20 | 2 | 289.9–310.9 | limit 350 s |
| T6 | BoatEscape | d087c0 | f28c4d | 14 | 286.0 | 10 | 24 | 20 | 5 | 283.5–296.0 | limit 370 s |
| T6 | Rooftop | d087c0 | 5d3b47 | 22 | 196.0 | 0 | 0 | 30 | 0 | 191.3–200.3 | limit 290 s |
| T6 | Raccoon | d087c0 | c233be | 28 | 221.3 | 19 | 20 | 14 | 2 | 189.8–235.3 | round ended |
| T6 | POTC | d087c0 | 076ff6 | 28 | 366.8 | 0 | 21 | 114 | 23 | 352.9–388.4 | limit 400 s |
| T6 | Moria | d087c0 | 38e8f7 | 30 | 321.5 | 1 | 30 | 132 | 5 | 312.4–347.4 | all arrived |
| T7 | BoatEscape | 8d5b80 | f28c4d | 22 | 290.8 | 13 | 29 | 22 | 12 | 283.6–308.6 | limit 370 s |
| T7 | Naruto | 8d5b80 | bc9e81 | 23 | 303.2 | 10 | 29 | 19 | 3 | 289.9–312.0 | limit 350 s |
| T7 | Jurassic Park | 8d5b80 | 735fbb | 26 | 201.0 | 0 | 29 | 31 | 18 | 191.6–219.7 | limit 225 s |
| T7 | Rooftop | 8d5b80 | 5d3b47 | 25 | 196.2 | 0 | 0 | 32 | 1 | 191.7–201.2 | limit 290 s |
| T7 | Raccoon | 8d5b80 | c233be | 28 | 224.5 | 14 | 17 | 15 | 3 | 194.7–235.3 | round ended |
| T7 | POTC | 8d5b80 | 076ff6 | 23 | 361.0 | 0 | 27 | 123 | 32 | 350.9–390.4 | limit 400 s |
| T7 | Moria | 8d5b80 | 38e8f7 | 30 | 323.1 | 1 | 30 | 156 | 5 | 314.8–342.8 | all arrived |
| T8 | POTC | 9c208d | 076ff6 | 25 | 361.4 | 0 | 27 | 98 | 18 | 350.1–387.6 | limit 400 s |
| T8 | Jurassic Park | 9c208d | 735fbb | 30 | 203.9 | 1 | 29 | 31 | 16 | 170.1–244.4 | all arrived |
| T8 | BoatEscape | 9c208d | f28c4d | 16 | 289.4 | 12 | 20 | 29 | 4 | 283.6–321.1 | limit 370 s |
| T8 | Naruto | 9c208d | bc9e81 | 27 | 305.1 | 3 | 28 | 29 | 3 | 293.1–315.7 | limit 350 s |
| T8 | Raccoon | 9c208d | c233be | 26 | 225.6 | 10 | 14 | 17 | 3 | 196.6–235.7 | round ended |
| T8 | Rooftop | 9c208d | 5d3b47 | 22 | 195.7 | 0 | 2 | 29 | 1 | 191.3–201.3 | limit 290 s |
| T8 | Moria | 9c208d | 38e8f7 | 30 | 324.1 | 3 | 30 | 101 | 5 | 311.3–343.4 | all arrived |
| T9 | BoatEscape | 9c208d | 8d0b71 | 14 | 288.0 | 6 | 19 | 23 | 4 | 284.4–298.4 | limit 370 s |
| T9 | POTC | 9c208d | 076ff6 | 29 | 364.7 | 0 | 30 | 122 | 22 | 349.4–388.9 | limit 400 s |
| T9 | Raccoon | 9c208d | c233be | 30 | 218.2 | 22 | 22 | 8 | 1 | 185.8–232.8 | round ended |
| T9 | Naruto | 9c208d | bc9e81 | 30 | 305.0 | 9 | 30 | 21 | 1 | 294.3–316.3 | all arrived |
| T9 | Jurassic Park | 9c208d | c30dce | 30 | 208.3 | 0 | 29 | 31 | 7 | 186.2–251.3 | all arrived |
| T9 | Rooftop | 9c208d | 5d3b47 | 23 | 196.2 | 0 | 0 | 30 | 2 | 191.7–201.2 | limit 290 s |
| T9 | Moria | 9c208d | 38e8f7 | 30 | 321.9 | 0 | 30 | 134 | 3 | 311.8–342.4 | all arrived |
| T10 | BoatEscape | f819f4 | f7b3a4 | 20 | 287.2 | 11 | 20 | 22 | 3 | 284.1–296.6 | limit 370 s |
| T11 | BoatEscape | f819f4 | f7b3a4 | 22 | 289.0 | 11 | 20 | 20 | 3 | 283.6–311.7 | limit 370 s |
| T10 | Rooftop | f819f4 | 5d3b47 | 19 | 195.6 | 0 | 0 | 30 | 1 | 190.1–198.2 | limit 290 s |
| T12 | BoatEscape | f819f4 | 8b238b | 19 | 289.2 | 7 | 21 | 24 | 4 | 283.4–304.5 | limit 370 s |
| T13 | BoatEscape | f819f4 | 8b238b | 23 | 288.6 | 15 | 19 | 20 | 7 | 283.6–299.1 | limit 370 s |
| T15 | Rooftop | 972b48 | 5d3b47 | 22 | 196.5 | 0 | 0 | 30 | 0 | 193.2–200.8 | limit 250 s |
| T16 | Rooftop | 972b48 | 5d3b47 | 19 | 195.4 | 0 | 0 | 30 | 1 | 192.8–199.8 | limit 250 s |
| T14 | BoatEscape | 972b48 | 8b238b | 21 | 289.9 | 13 | 19 | 20 | 1 | 283.8–304.4 | limit 370 s |
| T14 | Naruto | 972b48 | f43660 | 26 | 302.1 | 6 | 28 | 24 | 7 | 290.1–311.6 | limit 350 s |
| T14 | Jurassic Park | 972b48 | c30dce | 30 | 213.6 | 0 | 27 | 32 | 18 | 190.7–257.3 | all arrived |
| T14 | POTC | 972b48 | 076ff6 | 29 | 368.0 | 0 | 27 | 107 | 24 | 353.9–401.0 | limit 400 s |
| T14 | Raccoon | 972b48 | c233be | 30 | 223.2 | 18 | 18 | 12 | 0 | 196.7–234.2 | round ended |
| T14 | Moria | 972b48 | 38e8f7 | 30 | 324.8 | 4 | 30 | 90 | 0 | 313.8–343.9 | all arrived |

</details>

## Find a guide

| I want toâ€¦ | Start here |
| --- | --- |
| Grant permissions, change roles or adjust damage and audio | [Admin controls](Admin/README.md) |
| Configure population, infection and automatic ammo | [Bots](Bots/README.md) |
| Diagnose missed jumps, stuck climbs and missed rides | [Waypoint placement guide](docs/waypoint-placement.md) |
| Bind keys, place waypoints and edit junctions | [Zombie routes](Routes/README.md) |
| Record a CT, run a test and score finishes | [Trials](Trials/README.md) |
| Understand movement, recovery and navigation settings | [Navigation](navigation/README.md) |
| Check obstacle recovery results, finish times and teleport counts | [Latest trial results](#latest-progression-and-regression-results) |
| Check compatibility or upgrade a server | [Core](Core/README.md) Â· [Deployment](docs/deployment.md) |

## Develop

From the repository root with Python 3.10+ and the .NET 10 SDK, run `python tools/build.py --fast` to compile both plugins. Run `python tools/build.py` for the full test suite and release ZIP.

[Build and format](tools/README.md) Â· [Test evidence](TESTING.md) Â· [Changes](CHANGELOG.md) Â· [Third-party notices](THIRD_PARTY_NOTICES.md)
