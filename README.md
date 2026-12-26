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

**26 December 2026 · v0.22.0 verification**

Across seven maps, **318 of 420** zombie starts reached WIN. Moria finished 30/30 twice, including assisted transfers. BoatEscape gained four finishes and Raccoon gained ten uninterrupted finishes across two runs each. Rooftop lost one finish. POTC matched its pre-edit pair at 55/60 and averaged 3.6 seconds slower.

Each map had two scored rounds with 30 zombies and a protected CT. The previous column gives the preceding results on the same movement build. The release version bump changes no steering logic. These live trials used the movement code before the version bump. Route edits and small samples limit causal comparisons.

| Map | WIN per 30, previous → current | Mean finish (s) | Uninterrupted finishes | Avoided a group transfer |
| --- | --- | --- | --- | --- |
| BoatEscape | 18, 12 → 20, 14 | 285.7 → 287.4 | 13/60 → 13/60 | 36/60 → 44/60 |
| Rooftop Runaway | 22, 24 → 21, 24 | 195.4 → 196.3 | 1/60 → 0/60 | 1/60 → 3/60 |
| POTC | 28 → 25, 30 | 360.0 → 364.2 | 0/30 → 0/60 | 28/30 → 53/60 |
| Mines of Moria | 30 → 30, 30 | 328.5 → 326.1 | 1/30 → 5/60 | 30/30 → 60/60 |
| Raccoon Facility | 26, 29 → 27, 29 | 222.9 → 220.1 | 29/60 → 39/60 | 33/60 → 41/60 |
| Naruto | 20, 21 → 22, 21 | 306.0 → 303.9 | 10/60 → 10/60 | 43/60 → 42/60 |
| Jurassic Park | 8, 11 → 11, 14 | 191.1 → 194.4 | 0/60 → 0/60 | 18/60 → 30/60 |

**BoatEscape.** An initial run scored 11/30 on the previous layout. Moving WAIT to the opposite side left a 199-unit horizontal gap to the helicopter RIDE. The boarding jump requires the bot to be within 164 units of the docked target. Only three bots boarded in two runs (2 and 4 total finishes). Moving WAIT closer on that same side reduced the gap to 98.5 units. Position samples then showed 29 of 34 helicopter riders and 5 of 11 boat riders finishing. A jump point and a walking point earlier in the route changed between runs. Both kept the corrected WAIT, the same RIDE and the same WIN. CT playback stopped before nuclear trigger #5.

**Moria.** The ladder routes recorded 12/13 early exits in each run, up from 12/14 previously. All 32 lift riders transferred and were excluded from ladder scoring. Stair resets fell from 24 to 14 and 15. Late catch-ups fell from 12 bots to 7 and 8. Only five finishes were uninterrupted across both rounds.

**Other routes.** Before the latest edits, Rooftop scored 24 and 22 and POTC scored 29 and 26. The table uses the retested 313-point Rooftop and 389-point POTC layouts. Rooftop logged 31 exits for 32 glass ladder entries. CT playback held at unsupported marker #2 on Rooftop and #16 on POTC, as in the earlier runs. Raccoon retried touches #3 and #5 and reached normal round end both times.

**Trial limits.** Naruto and Jurassic Park changed between runs (147 to 167 and 217 to 216 points respectively). The comparison excludes one additional Naruto run with zero finishes because CT TOUCH #1 never cleared. Both successful CT playbacks missed optional pickups #3 and #4 and held before #18. Jurassic Park held before #6. Later edits outside the tested snapshots are unverified.

Times pool finishers only. Uninterrupted finishes have no detected large displacement before WIN. Avoidance credits a bot that missed at least one inferred group transfer, even if it took another. See the [movement guide](navigation/README.md) for placement and recovery rules.

[Previous results in the README commit history](https://github.com/PtxDK/cs2fixes-zr-tools/commits/main/README.md)

## Find a guide

| I want toâ€¦ | Start here |
| --- | --- |
| Grant permissions, change roles or adjust damage and audio | [Admin controls](Admin/README.md) |
| Configure population, infection and automatic ammo | [Bots](Bots/README.md) |
| Bind keys, place waypoints and edit junctions | [Zombie routes](Routes/README.md) |
| Record a CT, run a test and score finishes | [Trials](Trials/README.md) |
| Understand movement, recovery and navigation settings | [Navigation](navigation/README.md) |
| Check obstacle recovery results, finish times and teleport counts | [Latest trial results](#latest-progression-and-regression-results) |
| Check compatibility or upgrade a server | [Core](Core/README.md) Â· [Deployment](docs/deployment.md) |

## Develop

From the repository root with Python 3.10+ and the .NET 10 SDK, run `python tools/build.py --fast` to compile both plugins. Run `python tools/build.py` for the full test suite and release ZIP.

[Build and format](tools/README.md) Â· [Test evidence](TESTING.md) Â· [Changes](CHANGELOG.md) Â· [Third-party notices](THIRD_PARTY_NOTICES.md)
