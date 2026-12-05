# CS2Fixes ZR Tools

A standalone CounterStrikeSharp addon for CS2Fixes Zombie Reborn. Provides self-service infection immunity and native human/zombie conversion controls, intended for live map debugging.

## Use

Admin -> Zombie Escape tools -> My infection immunity. Toggle ON/OFF or reset to the configured default. `!zrimmunity` toggles the same state. `!zrtools_status` reports your state; the server console can use `css_zrtools_status` to inspect native hook counters.

Everyone starts OFF. A temporary choice lasts only for the current map and is not written to any admin file. At map change choices are discarded and current permissions/defaults apply again. Reconnecting on the same map keeps your SteamID-based choice. Reloading this addon also discards temporary choices.

Grant `@css/zrimmunity` in CounterStrikeSharp `configs/admins.json` or an admin group to allow access. Root admins can use it through CounterStrikeSharp's normal root permission behavior. To explicitly default a particular eligible admin to ON, also grant `@css/zrimmunity_default`. Root alone does **not** imply that default flag. Both flags can be put in an admin's `flags` array, for example:

```json
"flags": ["@css/zrimmunity", "@css/zrimmunity_default"]
```

Plugin config `configs/plugins/ZRTools/ZRTools.json` exposes `Permission`, `DefaultEnabledPermission`, and `DefaultEnabled` (false). `DefaultEnabled=true` applies only to eligible players. Normal admin-file/group reload commands apply permission changes; changing maps clears session overrides, but does not itself reload files changed on disk.

The same admin category also offers **Make player human** and **Make player zombie**, each with a living-player selector. These require `PlayerManagementPermission` (default `@css/slay`) and respect CounterStrikeSharp admin targeting immunity. The admin category itself requires `@css/generic`; grant that alongside `@css/zrimmunity` for non-root admins who should access the self toggle through the admin menu. Human conversion calls native `ZR_Cure`; zombie conversion calls native `ZR_Infect` directly. Both are synchronous debug actions. During that call only, native `ZR_EndRound` is suppressed so converting the last human does not end the round. The optimized CS2Fixes build inlines its win-condition check into infection, so the guard hooks the actual round-end function rather than relying on that check remaining callable. The guard is restored in a `finally` block, including on exceptions. Normal infections, deaths, disconnects, map win triggers, and time limits keep their usual behavior. Debug zombie conversion uses the ordinary zombie class in either round phase; it does not manually trigger the initial mother-zombie draw. Infection-protected targets are disabled in the zombie selector: turn immunity OFF before deliberately making yourself a zombie. Dead/spectating players are not offered. Every action rechecks target validity and permissions, and is logged server-side.

Enabling while already a living zombie cures you through native ZR code. Disabling does not immediately infect you. Protection covers mother-zombie selection, knife infection, manual native infection and delayed infection on respawn. It does not grant godmode or protection from map damage.

## Prototype compatibility

Linux x64 only. Tested dependency target: CS2Fixes v2.2.1, CounterStrikeSharp 1.0.381 and CS2-SimpleAdmin API 1.9.1 on the ZE server. The plugin does not enforce a particular CS2Fixes version. `compatibility.json` records the verified CS2Fixes SHA-256, function symbols and reference entry bytes. A different binary logs a warning and continues by resolving the installed ELF symbols; it is not blocked for being a different version. Missing required symbols or invalid executable addresses stop loading because there is no usable hook target. Live entry differences also log a warning, since another native hook may already be installed. Unload ZRTools before updating/unloading CS2Fixes.

CounterStrikeSharp excludes addon modules from its built-in signature scanner. This addon reads the installed ELF symbol table and resolves ASLR-adjusted addresses from the loaded module mappings, then uses the public native function-wrapper/hook APIs.

The addon hooks the native `ZR_Infect`, `ZR_InfectMotherZombie`, the initial infection draw, and the scoped round-end function. It calls native `ZR_Cure` when needed to preserve ZR's infection state and human class, and restores damage disabled by the respawn path.

CS2Fixes exposes no supported infection eligibility API. For the audited initial draw, the addon temporarily masks the controller's team eligibility byte during that **single synchronous function call**, restoring it in the post-hook. It does not call SwitchTeam, change pawn team, emit team events, or mark network state dirty for that filter. This preserves the native draw and its recent-mother-zombie weighting while excluding protected players. This implementation is version-specific and experimental; the audited function must remain synchronous. A proper upstream eligibility API would be preferable for a broadly distributed release. No claim is made that arbitrary CS2Fixes builds are supported.

If all players are protected, no mother zombie is selected. If too few eligible humans remain, CS2Fixes' configured minimum-player threshold applies to those eligible players. Use immunity for debugging, not as a normal gameplay advantage.

License: GPL-3.0-or-later; see LICENSE.

Chat styling matches CS2Fixes ZR: green `[Zombie:Reborn]` prefix, default-colored body, green ON, red OFF/errors, and highlighted player names. Console logs retain the `[ZRTools]` identifier.

## Build and install

Download `ZRTools-linux-x64.zip` from the [GitHub releases](https://github.com/PtxDK/cs2fixes-zr-tools/releases) and verify its SHA-256 using the published `SHA256SUMS`. Extract into `game/csgo`. Existing plugin settings and unrelated plugins are not included in the archive.

To build from source, use .NET 10 and the API DLLs from the actual server:

```sh
dotnet build ZRTools.csproj -c Release -o dist \
  -p:CounterStrikeSharpApiPath=/path/to/counterstrikesharp/api/CounterStrikeSharp.API.dll \
  -p:SimpleAdminApiPath=/path/to/counterstrikesharp/shared/CS2-SimpleAdminApi/CS2-SimpleAdminApi.dll
dotnet run --project tests/StateTests.csproj -c Release -- /path/to/cs2fixes.so compatibility.json
```

Copy `ZRTools.dll`, `ZRTools.deps.json`, and `compatibility.json` to `addons/counterstrikesharp/plugins/ZRTools/`, owned by the game server user. Keep API assemblies in their existing API/shared folders. Load `css_plugins load ZRTools`; no game or map restart is required. Roll back with `css_plugins unload ZRTools` and move its plugin folder outside serverfiles. The IAC Zombie Escape role installs the published GitHub release. The other server roles do not install this addon.

To package a tested build, run `python tools/package-release.py --build-dir dist --output-dir artifacts`. This creates the Linux x64 ZIP and `SHA256SUMS`; API DLLs and server-specific configuration are deliberately excluded.

## Live test checklist

- Fresh load: status shows ready, self OFF, menu visible only to authorized users.
- Toggle ON: survive the initial draw and a zombie knife hit without infection.
- Die to map damage and respawn after first infection: become human with normal damage enabled.
- Toggle OFF: normal infection resumes.
- Convert the last human to zombie through the menu after first infection: the round continues; convert back to human. Normal gameplay infection still uses normal win conditions.
- Change map: session selection returns to configured default.
- An unauthorized player cannot toggle or gain immunity; root alone does not default to ON.

Automated state tests do not prove native hook correctness. See `TESTING.md` for checks actually completed.

## Bot tools (v0.3.0)

Admin -> Zombie Escape tools -> Spawn zombie bot at crosshair -> Spawn at my crosshair uses a native eye ray trace and a standing hull clearance check. Aim at open floor before selecting it; no shot or cheats are required. Bots remain until kicked or removed by normal server/map behavior. Kick bots offers individual bots and Kick all bots. Both features require PlayerManagementPermission (default @css/slay). Native ZR spawn and cure hooks keep bots zombies; the human-conversion menu excludes them. Spawning changes bot_quota_mode to normal for the current map. Bot tools do not generate navigation data or add route-following AI.
