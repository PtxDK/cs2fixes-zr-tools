# Windows navigation-mesh generation

The separate, currently unpublished local repository is named **cs2-navmesh-generator**, normally a sibling under the user's Repos folder. It contains orchestration scripts, map configurations, exporter revision locking and investigation notes. It is not a CounterStrikeSharp plugin, and no public GitHub URL exists for it yet.

It uses [Kroytz/cs2-hammer-nav-exporter](https://github.com/Kroytz/cs2-hammer-nav-exporter) as an external sibling checkout. The exporter decompiles Workshop VPK input with [Source2Viewer CLI](https://github.com/ValveResourceFormat/ValveResourceFormat), stages editable geometry and walkable seeds, launches Hammer, and uses an injected helper to export the official Source 2 NAV serializer output. The original Workshop package is not edited. This is separate from normal CS2 gameplay; close game/tools processes before generation. The operator retains control of launching it.

Requirements: Windows x64, CS2 Workshop Tools including Hammer, PowerShell 7, Git, Visual Studio 2022 C++ Build Tools, CMake and Windows SDK. Enable Workshop Tools in CS2's Steam Library properties -> DLC (`steam://gameproperties/730`). Build prerequisites can be installed with the workflow's Install-BuildPrerequisites.ps1. Generate-Naruto.cmd finds the PowerShell WindowsApps alias or MSI installation and uses a process-only execution-policy override.

From that repository:

```powershell
./tools/Build-Exporter.ps1
./tools/Invoke-NavMesh.ps1 -Mode Plan
./tools/Invoke-NavMesh.ps1 -Mode Extract
./tools/Invoke-NavMesh.ps1 -Mode Validate
./tools/Invoke-NavMesh.ps1 -Mode Generate -AllowInjection -IacRoot <your-iac-checkout>
# Stage an existing successful result without reopening Hammer:
./tools/Invoke-NavMesh.ps1 -Mode Stage -IacRoot <your-iac-checkout>
```

Generation automatically stages the validated NAV into `ansible/configure/hosts/zombie-escape/files/serverfiles/game/csgo/maps/<map>.nav`, with `<map>.nav.metadata.json` containing checksum, version, area count and provenance. `-SkipIacStage` leaves output local. Staging requires the correct header, a nonempty independent Source2Viewer parse and agreement with the generation summary hash. It does not push Git or deploy the server. Review and commit IaC changes separately.

Final meshes and their provenance live in this repository's `navmeshes/` directory. The generator stages there, the release packager validates and includes them under `maps/`, and Ansible installs the release's meshes after checking provenance and SHA-256. The v0.5.0 navigation build selects valid loose NAV files synchronously at map start and resource precache; maps without one use packaged/default navigation. Do not set `nav_ignore_vpk_navdata` unconditionally in gamemode configs: the old default of 0 overrode standalone selection. Engine file-open reporting verified that the selector enables custom NAV even from a disabled starting state and opens the generated absolute path. Reload a map after replacing its loaded mesh.

Naruto: workshop item 3361027839, actual map ze_naruto_z, NAV v36, 29,728 areas, 5 ladders, 3,163,899 bytes. SHA256: fe5cf3aae78319de35f004feaed20cb156b0f21b16f8d5e7efe23efabf772a58. It was generated with 64 player-spawn-derived walkable seeds, no explicit seeds. Teleport-separated stages may need additional seeds. Geometry, ladders and dynamic doors still require playtesting.

The checked exporter profile resolved all three required signatures uniquely despite different installed module hashes; runtime validation then succeeded. Do not bypass failed signature/layout checks. Five upstream exporter tests passed. Keep extracted Workshop assets, downloaded executables and scratch output ignored by Git; commit reviewed NAV deployment artifacts only to the intended IaC repository.
