# Build, release and deployment

Build the core with .NET 10 and references to installed CounterStrikeSharp.API.dll and CS2-SimpleAdminApi.dll. Build navigation/ZRToolsNavigation.csproj with CounterStrikeSharpApiPath and LoggingAbstractionsPath. Reference assemblies are not copied into release plugins. Run tests/StateTests.csproj with the installed CS2Fixes binary and compatibility.json, then package:

```text
python tools/package-release.py --build-dir dist --nav-build-dir navigation/dist --output-dir artifacts
```

The release ZIP contains five plugin runtime files, documentation, configuration examples, and both component license texts. It does not overwrite live configuration or route drafts when manually extracted into game/csgo. Config examples are outside addons/configs. The navigation component includes AGPL-3.0 upstream code; see THIRD_PARTY_NOTICES.md and navigation/LICENSE.

For upgrades from the research setup, stop routes, unload BotNavInvestigation and ZRTools, archive the temporary helper folder outside serverfiles, then install/load ZRToolsNavigation and ZRTools. Do not run both navigation helpers simultaneously because they own overlapping commands/input behavior. This is a one-time operator cleanup, not a recurring Ansible deletion rule. Leave unrelated plugins alone.

The IaC ZE role discovers the latest published GitHub release on each playbook run through `/releases/latest` and verifies the published SHA-256 asset digest. It copies only expected runtime files, enforces directory 0755/file 0644 and cs2server ownership, and seeds configuration/drafts only if absent. This preserves ongoing in-game edits. Sync the latest draft back into IaC explicitly before expecting it on a newly provisioned server. Other CS2 roles do not include the installer.

Verify css_zrtools_status and css_zrnavstatus, test the admin menu, spawn one bot, record/undo a point, and check a route run. Keep rollback copies outside serverfiles so LinuxGSM ownership checks are unaffected. A component reload resets temporary immunity according to configured defaults.

Audio is outside ZR Tools: the IaC repo uses StripperCS2 map entity adjustments. Custom DarkSoulsSpawnAudio and HelmsDeepMusicVolume plugins are retired. Dark Souls point-sound music/narration/teleport cues retain 0.2 gain through Stripper; direct moving-door/rotating-door sounds return to authored volume because they do not expose the same GUID output. Helms Deep selected music uses 0.6 gain. These map adjustments must be audited separately from bot code.

## Startup ordering (v0.4.1)

CS2Fixes can load after CounterStrikeSharp discovers ZR Tools. The core now waits on the game thread until the native module is mapped, then resolves and validates symbols before installing hooks. It retries the SimpleAdmin menu registration while its API is unavailable. Invalid symbols or hook failures leave the tools inactive with an error log. A restart is not required to recover a previous failed load: reload ZRTools after CS2Fixes is ready.

## v0.5.0: bot rounds and custom NAV

Round-start bots remain uninfected until native initial infection. The prioritized cohort fills mother-zombie slots from bots first, then eligible humans, while restoring temporary selection cvars and candidate eligibility synchronously. Remaining bots become ordinary zombies after the draw. Bots joining after first infection are infected immediately. Automatic route sessions reset on round/team changes, begin for living zombies, retain human pursuit priority, and keep bots on route completion. Navigation selects a valid loose maps/<map>.nav at map start and resource precache; absent or invalid files use packaged/default navigation. Do not override nav_ignore_vpk_navdata unconditionally in gamemode configs. Published in v0.5.0.

## v0.9.0 release contents

Both components are version 0.9.0. The archive includes 31 validated NAV meshes and three live route snapshots (508 points total), under examples/routes; it never replaces existing live drafts. The Fun menu requires the bundled CS2-SimpleAdmin Fun Commands category and a CounterStrikeSharp API supporting OnEntityTakeDamagePre. Bullet boosts reset on component reload. Route selection/insertion and marker visibility also reset on core reload, so finish editing before upgrading and reopen the editor afterward. Ladder and recovery features remain map-dependent; see TESTING.md and the Asylum Demon counter limitation in README.

## v0.11.3 release contents

Core is 0.11.2; navigation is 0.11.3. The release includes the exact audited live DLLs, all recent jump/swim/manual-bot/breakable features, 31 validated NAV meshes, and five current live route snapshots (793 points, 17 routes). Source for each runtime component is compared with its tested live-build input before packaging. The pause-only backtracking experiment is excluded. No live server configuration, admin files or credentials are bundled.

IaC still resolves /releases/latest with SHA-256 verification. Updated route seeds also live in IaC, with force:false preserving current in-game edits. Snapshot examples in the ZIP do not overwrite existing drafts. Manual bot reservations and other temporary editor/gameplay settings are runtime state and reset on core reload or server restart. Build caches belong on disk-backed storage, not a live container's RAM-backed /tmp.
