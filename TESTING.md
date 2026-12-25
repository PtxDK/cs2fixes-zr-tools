# Validation and limits

Run `python tools/build.py` for both plugin builds, the state tests, scorer tests and ZIP verification. See the [build guide](tools/README.md) and [live trial procedure](Trials/README.md). Historical notes below describe their respective builds. For measured performance see the [seven-map baseline](docs/experiments/2026-12-23-six-pass/README.md).

[Refactor benchmark and limitations](docs/experiments/2026-12-24-refactor/README.md) covers the seven-map comparison on 24 December.

[Raised landings and passage recovery](docs/experiments/2026-12-25-raccoon/README.md) separates reaching WIN, uninterrupted finishes and clearing the final obstacles.

## Early navigation experiments

Core: release builds, 22 automated immunity/default/native-symbol/round-guard checks, live admin menu and role conversion, operator-confirmed round continuation and chat colors. Zombie-only spawn/kick was confirmed live. Duplicate spawning was reproduced with bot_add_t; quota-based spawning produced one bot in subsequent logged tests.

Navigation: Naruto originally had an empty NAV and native path length zero. Generated NAV v36 was parsed independently (29,728 areas, 5 ladders). Loose NAV selection was confirmed through engine file-open logging after nav_ignore_vpk_navdata=1. A two-point route completed at 7.1/14.1 seconds with one MoveTo per leg. Continuous 0.1-second goal overrides and Hold performed poorly; the route runner uses neither.

Pursuit: logs showed native visible-human pursuit overriding route goals. Wider waypoint acceptance, forward skipping and pursuit-aware route resumption were added. The operator's final pursuit test followed them to the end of Naruto. This does not establish autonomous completion of the latest 55-point draft. The included route remains an example/draft, not a guaranteed finished map route.

Recovery: genuine jump input caused ~56-unit height gain on open floor. Pulse-only attempts failed at a recorded snag. Sustained movement, crouch preparation and alternating sidesteps subsequently crossed recorded obstacles. Recovery now runs on manually spawned zombie bots independently of route playback, with per-pawn state and path-based movement direction despite enemy-facing gaze. The operator confirmed improved traversal. Closed doors, arbitrary tall obstacles, all other ZE maps and long multi-bot load tests are not validated.

Windows exporter: its five upstream CTest checks passed; signature preflight and Naruto runtime generation succeeded. Export staging independently parses the NAV and checks its checksum/provenance before copying into IaC. Ansible checksums/config-preservation and ZE-only role behavior are checked separately during release deployment.

v0.5.0 live test (2026-12-06): builds pass with zero warnings and 28 core checks. A round-start bot remained uninfected until native mother-zombie selection, with Bird Man left human. Ratio/minimum slot arithmetic covers the one-bot/two-slot human remainder. Automatic NAV selection was tested on Dark Souls without a custom file (default/false) and Naruto with one. Starting Naruto from nav_ignore_vpk_navdata=0 logged NAV SELECT custom=True changed=True before the engine opened the absolute generated NAV; native bot paths became nonempty (33 nodes observed before first infection). Route state resets on bot team transitions. Published in v0.5.0.

Additional v0.5.0 observations: running=True, walk_button=False and 300 units/sec were measured on a zombie bot; automatic route arrivals passed point 20. Both pre-infection CT and T bots are enabled for routing/running/recovery, but extensive human-bot round testing remains limited. A bot later became trapped near the pool/ladder section; recovery to earlier waypoints is the next experiment, not part of this release. Damage-triggered hiding remains a hypothesis; AUTO HURT/CORRECT logging is available.

## v0.9.0 (2026-12-08)

Core/navigation release builds target the installed Linux .NET 10 / CounterStrikeSharp API. Regression coverage includes self/all-player bullet grant isolation and resets, bullet type filtering, 1000x arithmetic, live ladder collision classification, six-line marker geometry, private selection overlays, 3D graph link geometry, ladder yaw bounds, sampled height crossings, base-floor discovery, lateral centering, landing gating, nearest ground-route recovery, wall-obstructed arrival, the recorded 17-unit Dark Souls sill, idle cooldowns and stale START-node ladder metadata. All bundled route snapshots are validated through the runtime RouteGraph parser.

Live ZE evidence: the operator confirmed direct respawn restored native bot movement while the round continued; subsequent automatic attempts were logged. Bots progressed through the lower escape ladder and onto the upper route, and later reached the 1854-unit platform. Logs show confirmed LOW STEP activation, genuine ladder movement, checked exit/handoff, and ground rejoin after falls. Two real Dark Souls ladder faces had the Ladder collision flag; a non-ladder trace did not. Hooks and both Fun menu entries registered successfully.

Bullet tests logged 38 -> 38,000 damage on Asylum_Demon_Hitbox. Decompiled map entity wiring proved its real health is a separate counter with fixed Subtract 1 per health-change event; the current multiplier does not accelerate that counter. Do not claim instant kills for counter-driven bosses.

Limits: route examples are evolving drafts. Full autonomous completion of the three exported layouts, arbitrary ladder exits, blocked map-start doors and sustained multi-bot operation are not established. Visual marker appearance still benefits from operator review. The earlier unconnected pool/backtracking experiment is not included in this release. Temporary hardcoded map/boss probes and direct walking-input experiments are removed.

## v0.9.1

Regression tests combine the real deletion plan, cursor rebasing and insertion plan for A -> B -> C successor deletion and repeated subsequent inserts. Additional cases cover earlier-point renumbering, deleted anchors, terminal append, collapsed repeated occurrences, loop closures, unique merge continuations, split preservation, deletions on another route, repeated successor deletion and reopening only an actually deleted terminal endpoint. Live route files are not changed by the tests.

## v0.10.0

Numeric multiplier tests cover decimals, reductions below one, zero damage, arbitrary finite magnitudes, scientific notation, grant precedence, connected-player snapshots, permission/disconnect/map resets, typed damage filters, rejection of negative/nonfinite input and native-hit overflow protection. The no-reload control uses the engine's server-wide ConVar and is verified through a live set/read/restore cycle; actual firing remains available for operator confirmation. No `sv_cheats` setting or CS2Fixes reserve-ammo configuration is modified.

## v0.11.3 release review

The release packages the exact live core 0.11.2 and navigation 0.11.3 DLLs. Source comparison against the corresponding tested build inputs verifies all runtime C# files before packaging; release builds and regression checks run from a clean selected source archive. The five current live snapshots are parsed using the runtime RouteGraph parser and verified against their recorded SHA-256 values (793 points across 17 routes).

Coverage includes jump toggling and takeoff proximity, the 300 ms run-up, bounded airborne forward input, crouch alternation, swim-depth/freeze/ladder gates and normalized directional input, manual extras with automatic bots, spectators, empty-server cleanup and cap boundaries, and breakable classification, attack expiry and melee approach distance. Live evidence includes the operator confirming fence jumping, multiple manual bots alongside automatic population, swimmers reaching ladder guidance, detection of the 1,500-health Jurassic Park blocker and its health falling to 150 before bots advanced. This does not establish full autonomous completion of every map or every damage-filtered object.

The older unconnected backtracking prototype remains outside the release. Do not stage it inadvertently. On live hosts, avoid RAM-backed /tmp for source/build caches: accumulated caches previously exhausted memory headroom. Use disk-backed /var/tmp, disable shared compiler services, compile sequentially at low priority, inspect available memory, and remove obsolete task-owned caches. Prefer an isolated build host for future development.

## v0.11.4 audio control

The SoS packet tests cover the known door-event hash, explicit caps on implicit and high volume, preserving already quiet events, unknown fields and position vectors, malformed/truncated headers and payloads, duplicate volume fields, nonfinite values, invalid types, bounds and mute. Runtime hooks apply the same packet to all recipients; no SteamID or client-preference filter is involved. Live confirmation must include a door event after deployment, checking adjusted-message logs and listening from multiple clients. Builds remain on disk-backed /var/tmp with shared compiler services disabled.

## v0.11.5: initial-infection spawn return and bot speed

On 2026-12-12, a reversible empty-server Dark Souls test spawned three CT bots. The native initial draw selected one mother zombie; the other two remained ordinary zombies and each logged a return to a separate CT/T map spawn. The existing scoped debug guard suppressed the all-bot round win during conversion. All three reported a persistent velocity multiplier of 1.100 before and after infection; observed running speeds included 275 units/sec. The test bots were removed and hibernation, join settings, quota, and map-default automatic population were restored. Core and navigation builds had no warnings/errors; all 378 regression checks passed. Navigation remains the unchanged 0.11.3 binary. Multiplayer gameplay confirmation remains a separate check.
