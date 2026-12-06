# Released standalone navigation meshes

This directory is the source of truth for generated NAV files. Each `<map>.nav` has a matching `<map>.nav.metadata.json` with source workshop ID, generation/source identity, independent area count, byte count and SHA-256. `cs2-navmesh-generator` independently parses and stages outputs here. Do not copy Workshop VPKs or extracted map assets into this repository.

The release packager validates every mesh and includes it under `maps/` in the Linux ZIP. Unpack into `game/csgo`, or use the ZE Ansible release installer. ZRToolsNavigation selects the current map's valid custom file synchronously before NAV loading; absent/invalid custom files retain packaged/default navigation. No per-map code or menu entry is required. Replacing an already-loaded mesh requires a map reload.

## Generated mesh catalog

These files passed independent parsing and checksum/provenance validation. This is not a guarantee of full stage, ladder or gameplay coverage.

| Map | Areas | Ladders |
| --- | ---: | ---: |
| ze_best_korea_p | 6,844 | 0 |
| ze_blackmesa_escape_p | 8,730 | 10 |
| ze_boatescape101_p | 6,196 | 10 |
| ze_colors_p | 651 | 0 |
| ze_dark_souls | 174,625 | 57 |
| ze_elevator_escape_p | 5,620 | 16 |
| ze_funny_runner | 8,063 | 10 |
| ze_icecap_escape_p | 15,172 | 13 |
| ze_jurassicpark_escape_p | 23,130 | 3 |
| ze_jurassicpark_p | 19,278 | 12 |
| ze_lotr_helms_deep_p | 53,253 | 0 |
| ze_lotr_minas_tiret_p | 15,836 | 4 |
| ze_lotr_minas_tirith_p | 110,310 | 46 |
| ze_lotr_mines_of_moria_p | 31,242 | 35 |
| ze_lotr_mount_doom_p | 96,706 | 6 |
| ze_mario_tower_p | 6,570 | 25 |
| ze_minecraft_sakura | 45,509 | 35 |
| ze_miside | 82,891 | 32 |
| ze_naruto_z | 29,728 | 5 |
| ze_ocean_base_escape_p | 21,746 | 21 |
| ze_potc_p | 78,556 | 2 |
| ze_quiver_p | 74,004 | 13 |
| ze_raccoon_facility_p | 3,867 | 5 |
| ze_rooftop_runaway1_p | 5,628 | 32 |
| ze_rooftop_runaway2_p | 4,453 | 21 |
| ze_samosbor | 7,045 | 1 |
| ze_squid_game | 10,497 | 0 |
| ze_surf_gypt_p | 10,498 | 4 |
| ze_the_last_chapter | 69,369 | 6 |
| ze_toggle_theory | 104,313 | 13 |
| ze_trainsanity | 8,649 | 0 |
