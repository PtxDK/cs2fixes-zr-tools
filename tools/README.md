# Build, check and package

Every push and pull request runs [Build ZR Tools](https://github.com/PtxDK/cs2fixes-zr-tools/actions/workflows/build.yml) on a clean GitHub-hosted Linux worker. You can also use **Actions > Build ZR Tools > Run workflow**. Download the run artifact and unpack it to get `ZRTools-linux-x64.zip` and `SHA256SUMS`. Builds do not publish releases or deploy to a game server.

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
