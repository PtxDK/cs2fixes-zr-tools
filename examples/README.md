# Saved map layouts

The [quality checkpoint](../docs/experiments/2026-12-25-quality/README.md) explains the per-point grades. Use the [review guide](../Trials/README.md#reading-a-waypoint-review) to interpret missing evidence.

The ten ZE layouts preserve route topology, weights, movement instructions and editor metadata. CT test actions are stored separately from zombie routes.

| Map | Points | Routes | CT markers |
| --- | ---: | ---: | ---: |
| [BoatEscape](routes/ze_boatescape101_p.draft.json) | 312 | 22 | [5](ct-tests/ze_boatescape101_p.json) |
| [Dark Souls](routes/ze_dark_souls.draft.json) | 250 | 6 | 0 |
| [Helm’s Deep](routes/ze_lotr_helms_deep_p.draft.json) | 341 | 19 | [74](ct-tests/ze_lotr_helms_deep_p.json) |
| [Jurassic Park](routes/ze_jurassicpark_p.draft.json) | 235 | 11 | [6](ct-tests/ze_jurassicpark_p.json) |
| [Mines of Moria](routes/ze_lotr_mines_of_moria_p.draft.json) | 329 | 17 | [40](ct-tests/ze_lotr_mines_of_moria_p.json) |
| [Mount Doom](routes/ze_lotr_mount_doom_p.draft.json) | 320 | 5 | 0 |
| [Naruto](routes/ze_naruto_z.draft.json) | 199 | 18 | [18](ct-tests/ze_naruto_z.json) |
| [Pirates of the Caribbean](routes/ze_potc_p.draft.json) | 389 | 17 | [24](ct-tests/ze_potc_p.json) |
| [Raccoon Facility](routes/ze_raccoon_facility_p.draft.json) | 357 | 39 | [9](ct-tests/ze_raccoon_facility_p.json) |
| [Rooftop Runaway](routes/ze_rooftop_runaway1_p.draft.json) | 313 | 18 | [4](ct-tests/ze_rooftop_runaway1_p.json) |

[Snapshot timestamps and checksums](routes/live-snapshot.json) identify the exact export. Route editing continues live. Retrieve a new snapshot before publishing later work. Existing live drafts are preserved by Ansible.

Copy only the desired `routes/<map>.draft.json` and `ct-tests/<map>.json` under `addons/counterstrikesharp/configs/plugins/ZRTools/`. Back up active edits first. Review each [CT action](../Trials/README.md) before playback.
