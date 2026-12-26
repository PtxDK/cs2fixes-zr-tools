# Build, check and package

Every push and pull request runs [Build ZR Tools](https://github.com/PtxDK/cs2fixes-zr-tools/actions/workflows/build.yml) on a clean GitHub-hosted Linux worker. You can also use **Actions > Build ZR Tools > Run workflow**. Download the run artifact and unpack it to get `ZRTools-linux-x64.zip` and `SHA256SUMS`. Builds do not publish releases or deploy to a game server.

Before every push, replace the [latest progression and regression results](../README.md#latest-progression-and-regression-results) in the root README. Keep one current comparison. Use the README's Git history for previous results. Do not create separate dated reports. Report regressions and untested areas alongside improvements. For documentation-only changes, list checks performed and mark gameplay as not applicable.

For local development install Python 3.10+ and the .NET 10 SDK. Run from the repository root.

```sh
python tools/build.py --fast
python tools/build.py
```

The first command compiles both plugins incrementally into `bin/Release/net10.0` and `navigation/bin/Release/net10.0`. The second also runs the state tests and writes the release ZIP and checksums to `artifacts/`. Set `DOTNET_EXE` to the SDK executable if it is outside PATH.

The first build downloads pinned public CounterStrikeSharp and SimpleAdmin archives. The script verifies SHA-256 for each archive and reference DLL, then caches the DLLs in `obj/api-cache/`. To upgrade, update the URLs and digests in `tools/build.py` together. No server credentials are needed.

## Format C# and project files

From the repository root, restore the formatter pinned in `.config/dotnet-tools.json`. Run the same check as CI or format changed files locally.

```sh
dotnet tool restore
dotnet tool run csharpier check .
dotnet tool run csharpier format .
```

## Other tools

| File | Purpose |
| --- | --- |
| `package-release.py` | Bundle tested assemblies, guides, examples and validated meshes. Run via `build.py` for a fresh build. |
| `validate_navmeshes.py` | Check mesh identity, area count, size and digest before packaging. |
| `fingerprint.py` | Inspect the server binary for compatibility checks. |
| `score_trials.py` | [Score archived bot trials](../docs/experiments/2026-12-23-six-pass/README.md) offline. |

## Waypoint review

The CLI and server use the same [waypoint review](../Trials/README.md#reading-a-waypoint-review). The CLI needs the .NET 10 SDK and no game installation. Run it at the repository root.

```sh
dotnet run --project tools/WaypointReview -c Release -- examples/routes/<map>.draft.json reviewed/<map>.draft.json <trial-folder> [<another-trial-folder> ...]
```

Omit trial folders to grade geometry only. Each folder needs a matching `route.json` snapshot and an `observations.log` containing the trial's `[ZRCT] Z` records. A trial ends at the optional exclusive time in `review-until.txt`, expressed in seconds on the replay clock. This keeps post-transfer samples out of a section test. Use one folder per round. Pool only trials with unchanged routes. The CLI ignores editor identity, creation time and previous grades when matching layouts. Bot and editor IDs in raw archives should stay private.

The reviewer also writes `<output>.proposals.json` and, for one supported change, `<output>.candidate.json`. Use a fresh output destination for each experiment. The plan includes a layout fingerprint. The [server test](../Trials/README.md#testing-a-proposed-move) validates it again before using that one move. Keep the original route available for comparisons.
