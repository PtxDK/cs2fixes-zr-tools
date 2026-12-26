---
name: zr-tools
description: Develop, review, document and test CS2Fixes ZR Tools (cs2fixes-zr-tools) for CS2 Zombie Escape. Use for its CounterStrikeSharp plugins, admin commands, waypoint and CT editors, bot movement, trial scoring and release packaging, including work started from the IaC repo. Skip unrelated CS2 servers and general Ansible tasks.
---

# ZR Tools development

Locate the checkout with `ZRTools.csproj` and `navigation/ZRToolsNavigation.csproj`. When starting from IaC, also check `~/Documents/Repos/cs2fixes-zr-tools`. Inspect the working tree and relevant feature guide before editing. The root README is the operator quick reference.

## Find the owner

- Start at `ZRTools.cs` for initialization, admin menu registration, permissions and infection hooks. See `Core/` and `Admin/` for supporting behavior, `Bots/` for population and ammo.
- For zombie editing, follow `Routes/RouteTools.cs` → `Routes/WaypointEditor.cs` and `Routes/WaypointCycle.cs`. Both assemblies share the saved document and graph. Keep editing metadata in `RouteDocument.cs`, topology in `RouteGraph.cs` and per-bot progress in `GraphCursor.cs`.
- For movement, read `navigation/AutomaticRoutes.cs` first. Trace the relevant early return in `UpdateBotRoute`, then the input order in `NavigationLifecycle.cs`. Keep searches, traces and file reads out of per-tick input application. Use the existing sampled update for decisions.
- For tests, `Trials/CtRecording.cs` captures timed actions, `CtTools.cs` plays them back, and `BotTrial.cs` manages the roster. See `Trials/README.md` for commands and safety holds.

## Make changes easy to review

Use [CS2Fixes](https://github.com/Source2ZE/CS2Fixes) as the readability reference. Prefer clear names and short decision paths. Keep one implementation for menu, chat and console actions. Explain non-obvious ordering or invariants near the code. Raise meaningful behavior or compatibility trade-offs with the user before removing working features.

Never hard-code map names, coordinates, waypoint IDs or per-map exceptions into bot behavior. Reproduce the problem with geometry, graph state or a general movement rule. Map-specific waypoints, meshes and scoring cutoffs belong in data. Preserve alternate branches, weights, CT arrival times and the independent zombie WIN marker. Respect live edits and take a snapshot before replacing any live data.

For new controls, check permissions and keep admin-only messages private via the existing chat helpers. Prefer compact chat names and underscore-separated console binds. Update the root quick reference for admin-facing controls and keep detailed guidance in the owning folder. Include linked guides in `tools/package-release.py`.

## Verify the requested work

- From the repo root, use `python tools/build.py --fast` for a compile check. For a full change run `dotnet tool restore`, `dotnet tool run csharpier check .` and `python tools/build.py`. The latter builds both assemblies, runs state and scorer tests and verifies the Linux ZIP. See `tools/README.md` for SDK selection.
- Exercise the actual graph or movement decision in `tests/`. Check previous behavior in Git history if a regression is suspected. Compare matching maps and layouts using the current README and its Git history. Keep raw logs, credentials and player identifiers out of reports.
- For authorized live trials, use ZE only. Leave the CS2 client to the user. Check current players, active trials and recording state. Preserve original plugins, map and settings. Verify the loaded build through observable behavior as well as file hashes. Standard trials use staged quota, 30 zombies and one protected CT parked between actions. Never trigger a human victory to finish a test. Respect requested holds and restore state after temporary tests.
- Report WIN arrivals, mean time among finishers and uninterrupted arrivals separately. Give transfer avoidance separate credit. On Moria, score ladder exits before the catch-up teleport and exclude WAIT users. Explain short runs, missed pickups and changes in map timing.
- A push runs CI. A published GitHub release supplies the ZE Ansible role. Treat a push, release and live install as separate actions and perform only those requested. Verify the resulting branch, release assets or loaded plugins as appropriate.

## Include progression and regression results in every GitHub push

Before every ZR Tools push, replace the entire "Latest progression and regression results" section in the root README.md with the current comparison. Keep a single current section. Do not append past results or substitute a commit message for the README update. Compare against a baseline with matching layouts and timing where possible. Summarize improvements, regressions, comparable results and untested areas. Include per-map WIN, finish times, uninterrupted finishes, transfer avoidance and relevant obstacle counts. Note interruptions and layout changes in that same README section. Use README.md Git history for earlier comparisons. Do not create or append separate historical reports. For changes without gameplay impact, list the checks performed and mark gameplay comparisons as not applicable or not run. Never count interrupted trials as completed.
