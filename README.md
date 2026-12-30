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

**Automatic bot population** — Choose **Add one bot** or **Remove one bot**. Automatic scaling keeps your adjustment for this map. Choose **Use map default** to reset it.

**Follow me** — While alive, aim at a bot and choose **Toggle follow me at crosshair** in Zombie Escape tools. Repeat on the same bot to release it. Each selected bot follows you instead of its route until either player dies, leaves play or the round changes. This does not grant immunity or change teams. Bot tests disable manual following.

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

**30 December 2026 · v0.25.0 LAN comparison**

The first pass across seven full courses improved from **172/210 to 184/210** zombie WIN arrivals. Rooftop accounted for most of that gain. Mines of Moria has a separate ladder test because a timed transfer can carry bots past the problem area.

Each row compares the earlier full LAN sweep with the candidate using the same route, CT recording and safety stops. Each run used 30 zombies and a protected CT. Helm’s Deep and Moria each got a second run on both builds. Seconds are the mean arrival time among finishers, weighted by finish count. Counts below include both runs for Helm’s Deep.

| Map | WIN, earlier → candidate | Seconds | Uninterrupted WIN | Avoided a group transfer |
| --- | ---: | ---: | ---: | ---: |
| BoatEscape | 25 → 24 | 290.9 → 288.7 | 15 → 16 | 22 → 20 |
| Helm’s Deep (60 bots) | 52 → 54 | 428.5 → 460.9 | 25 → 21 | No group detected |
| Jurassic Park | 30 → 29 | 208.4 → 207.9 | 0 → 0 | 0 → 0 |
| Naruto | 24 → 24 | 302.0 → 304.3 | 4 → 8 | 18 → 27 |
| Pirates of the Caribbean | 27 → 28 | 367.7 → 360.9 | 0 → 0 | 16 → 26 |
| Raccoon Facility | 29 → 27 | 224.1 → 220.6 | 12 → 17 | 13 → 16 |
| Rooftop Runaway | 11 → 26 | 195.2 → 197.1 | 0 → 0 | 0 → 0 |

The [scorer](tools/score_trials.py) flags a position change over 640 units between samples at most 1.05 seconds apart. Uninterrupted finishes have no such change anywhere before WIN. Fast launches can trip this check. Avoidance gives separate credit to any bot with continuous movement through at least one group transfer, including bots that never finished.

- **Rooftop.** The earlier build scored 11, 19 and 22 in separate runs. The intermediate jump build scored 27, 25 and 26. The release pair matched that latter average. All 26 bots sampled within 96 units of #259 reached WIN. Median #250–251 time was 3.75 seconds, up from 2–2.5 seconds on the jump build.
- **BoatEscape.** The jump build scored 21 and 22. With passenger detection and steering on exit, 14/14 helicopter passengers and 10/12 boat passengers finished the release run. Four missed both transports. The preceding navigation-only checks scored 25, 26 and 25.
- **Helm’s Deep.** Earlier runs took 417.8 and 439.1 seconds on average. Candidate runs took 412.6 and 505.7. All three door contacts saw attacks. Abrupt movements around 101 seconds affected both builds. Uninterrupted finishes varied from 21 to 4 on the earlier build and from 8 to 13 on the candidate. The slower second run warrants another check.
- **Raccoon and Naruto.** Raccoon lost two finishes but gained five uninterrupted arrivals. The panel test logged no false exits. Naruto bots attacked the alternate window route. Both runs continued after two optional pickup timeouts of three seconds each.
- **Playback limits.** The CT stayed parked at unsupported marker #2 on Rooftop and #16 on Pirates in both builds. Zombies kept running. Dark Souls and Mount Doom have no timed CT recordings. They were excluded, along with an initial Raccoon check using the older core.

### Moria before the catch-up transfer

Count a climb only after sampling the lower approach, the ascending route and the upper deck before the first catch-up landing around 110 seconds. Exclude bots seen at the elevator WAIT. Post-transfer WIN arrivals have no bearing on the ladder score.

| Two runs per build | Earlier | Candidate |
| --- | ---: | ---: |
| Deck exits / ladder entrants | 14/14 and 9/12 | 9/15 and 13/14 |
| Left and right exits | 15/15 and 8/11 | 10/15 and 12/14 |
| Exits among bots entering by 80 seconds | 23/24 | 22/24 |
| Mean deck arrival among successful climbs | 78.8 s | 82.8 s |
| Elevator approach / other unclassified | 31 / 3 | 30 / 1 |
| Avoided at least one group transfer before or at cutoff | 39/60 | 48/60 |

The overall exit rate fell from 23/26 to 22/29. Seven candidate entrants arrived after 80 seconds, compared with two previously. The left route lost five exits in the first candidate run and cleared all five attempts on the repeat. This remains a timing and approach concern.

This is a small comparison against archived lab builds on identical layouts. Other server versions and non-trial admin controls were outside the sweep. The [navigation guide](navigation/README.md) explains the generic movement rules.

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
