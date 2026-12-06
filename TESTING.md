# Validation and limits

Core: release builds, 22 automated immunity/default/native-symbol/round-guard checks, live admin menu and role conversion, operator-confirmed round continuation and chat colors. Zombie-only spawn/kick was confirmed live. Duplicate spawning was reproduced with bot_add_t; quota-based spawning produced one bot in subsequent logged tests.

Navigation: Naruto originally had an empty NAV and native path length zero. Generated NAV v36 was parsed independently (29,728 areas, 5 ladders). Loose NAV selection was confirmed through engine file-open logging after nav_ignore_vpk_navdata=1. A two-point route completed at 7.1/14.1 seconds with one MoveTo per leg. Continuous 0.1-second goal overrides and Hold performed poorly; the route runner uses neither.

Pursuit: logs showed native visible-human pursuit overriding route goals. Wider waypoint acceptance, forward skipping and pursuit-aware route resumption were added. The operator's final pursuit test followed them to the end of Naruto. This does not establish autonomous completion of the latest 55-point draft. The included route remains an example/draft, not a guaranteed finished map route.

Recovery: genuine jump input caused ~56-unit height gain on open floor. Pulse-only attempts failed at a recorded snag. Sustained movement, crouch preparation and alternating sidesteps subsequently crossed recorded obstacles. Recovery now runs on manually spawned zombie bots independently of route playback, with per-pawn state and path-based movement direction despite enemy-facing gaze. The operator confirmed improved traversal. Closed doors, arbitrary tall obstacles, all other ZE maps and long multi-bot load tests are not validated.

Windows exporter: its five upstream CTest checks passed; signature preflight and Naruto runtime generation succeeded. Export staging independently parses the NAV and checks its checksum/provenance before copying into IaC. Ansible checksums/config-preservation and ZE-only role behavior are checked separately during release deployment.
