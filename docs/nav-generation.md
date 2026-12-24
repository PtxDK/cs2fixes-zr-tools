# Generate a navigation mesh for a new ZE map

A NAV mesh describes where bots can move. [Zombie waypoints](../Routes/README.md) tell them which route to take. Check `navmeshes/` in the [ZR Tools repository](https://github.com/PtxDK/cs2fixes-zr-tools/tree/main/navmeshes) first. If the map already has a working mesh, you can contribute waypoints independently.

## Prepare the Windows tools

Use Windows x64, PowerShell 7, Git, CS2 Workshop Tools including Hammer, Visual Studio 2022 C++ Build Tools, CMake, CTest and the Windows SDK. Keep the [generator](https://github.com/PtxDK/cs2-navmesh-generator) and ZR Tools checkouts next to each other. From the parent of an existing `cs2fixes-zr-tools` checkout, run these commands once.

```powershell
git clone https://github.com/PtxDK/cs2-navmesh-generator.git
Set-Location cs2-navmesh-generator
./tools/Initialize-Exporter.ps1 -Build
```

The initializer prepares the sibling [Hammer exporter](https://github.com/PtxDK/cs2-hammer-nav-exporter) at the revision in `exporter.lock.json`. The exporter pipeline can download Source2Viewer CLI. Keep the pinned revision and stop if validation fails.

## Describe the map

1. Download the Workshop item through Steam. Open `steamapps/workshop/content/730/<workshop-id>/` and identify the VPK. For split packages use the `_dir.vpk` file and leave its numbered parts alongside it.
2. Find the internal map name, for example `ze_naruto_z`, from the server map name or the map file in the VPK. The Workshop title can differ.
3. In the generator, add `maps/<map>.json`. Use an existing configuration if one already has this internal name. The following example matches [Naruto](https://github.com/PtxDK/cs2-navmesh-generator/blob/main/maps/naruto.json). Replace the name, item ID, archive and pattern for your map.

```json
{
  "name": "ze_naruto_z",
  "workshop_id": "3361027839",
  "archive": "3361027839_dir.vpk",
  "map_pattern": "[z]e_naruto_z.*",
  "walkable_seeds": []
}
```

`map_pattern` is a PowerShell wildcard. It must match one map. Keep the internal name consistent across the map config, queue, NAV and waypoint files.

## Generate one map

From the generator directory, add the internal name on its own line in `maps.txt` exactly once. `-MapNames` filters that queue. Replace the example name below before running the command.

**Close CS2 and Hammer first.** Generation launches a dedicated Hammer tools process and loads the exporter helper into it. Only use this workflow for offline map editing.

```powershell
./tools/Invoke-ZEGeneration.ps1 -MapNames ze_naruto_z -AllowInjection
```

The queue uses the default Windows Steam library and keeps disconnected islands for teleport-separated stages. `Run-NavMesh-Queue.cmd` starts or resumes the full queue. Check `generation-run/status.json` and `generation-run/<map>.log` for failures. The queue reuses existing results from `output/` or `nav-output/<map>/`. For a changed Workshop map, archive stale outputs and extracted geometry before regenerating.

### Custom Steam library or troubleshooting

The single-map workflow accepts explicit paths. Adjust the configuration file and both roots below. The first three commands let you inspect the planned extraction and validation before opening Hammer.

```powershell
$map = @{
    MapConfig = './maps/naruto.json'
    Cs2Root = 'D:\SteamLibrary\steamapps\common\Counter-Strike Global Offensive'
    WorkshopRoot = 'D:\SteamLibrary\steamapps\workshop\content\730'
}
./tools/Invoke-NavMesh.ps1 @map -Mode Plan
./tools/Invoke-NavMesh.ps1 @map -Mode Extract
./tools/Invoke-NavMesh.ps1 @map -Mode Validate
./tools/Invoke-NavMesh.ps1 @map -Mode Generate -KeepAllIslands -AllowInjection
```

Single-map generation writes to `nav-output/<map>/` and stages the validated files in ZR Tools. Use `-Mode Stage` with the same configuration to restage a prior result without reopening Hammer. The queue also keeps a copy in `output/`.

## Validate and contribute

The generator uses Source2Viewer to check the mesh independently and stages two files in `cs2fixes-zr-tools/navmeshes/`. From the ZR Tools root run the following checks.

```powershell
python tools/validate_navmeshes.py navmeshes
git status --short -- navmeshes
```

Submit `<map>.nav` and `<map>.nav.metadata.json` together in a pull request. Include the Workshop link, tested areas and known gaps. Submit generator configuration or queue changes to the generator repository. Keep VPKs, decompiled assets, executables and scratch output out of the PR.

## Verify on the server

The ZR Tools release places validated files under `maps/` in `ZRTools-linux-x64.zip`. The ZE Ansible role reads the latest published release and installs the meshes in `game/csgo/maps/`. Generating a mesh or pushing a commit alone does not deploy it.

Reload the map after replacing its NAV. Look for `[ZRNavigation] NAV SELECT` with the correct map and `custom=True`. Without a usable standalone mesh, the plugin falls back to packaged navigation. Avoid overriding `nav_ignore_vpk_navdata` in map or mode configs. Check `css_zrnavstatus` and [run a trial](../Trials/README.md). Verify ladders, doors and sections beyond teleports in play, even if the area count is positive.
