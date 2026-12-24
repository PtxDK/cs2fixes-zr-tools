# Plugin startup and compatibility

The core entry point is `ZRTools.cs` at the repository root. Start there for plugin load, native hook registration and teardown. The files here handle ELF symbol lookup, native calls, shared chat formatting and the temporary round-end guard.

A CS2Fixes build fingerprint mismatch produces a warning. The required native functions and layouts must still resolve. Check `css_zrtools_status` after updates. See [deployment](../docs/deployment.md) for rollback.

Both plugins run in one server process. The trial flags and the protected CT handle live in `AppDomain.CurrentDomain` so neither assembly needs to load the other. The core owns full trials and automatic population. Navigation owns the solo run. Only one test may own the quota at a time.

Configuration paths start at `game/csgo/addons/counterstrikesharp/configs/plugins/`.

| File | Owner |
| --- | --- |
| [ZRTools/ZRTools.json](../config-examples/ZRTools.json) | Permissions, population and ammo |
| [ZRTools/map-audio.json](../config-examples/map-audio.json) | Optional sound limits |
| [ZRToolsNavigation/ZRToolsNavigation.json](../config-examples/ZRToolsNavigation.json) | Movement and recovery |
| `ZRTools/routes/<map>.draft.json` | Zombie editor |
| `ZRTools/ct-tests/<map>.json` | Active CT actions |
