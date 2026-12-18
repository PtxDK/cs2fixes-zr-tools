# 31 zombies and one protected CT

Three runs per routed map. Each row counts distinct zombies sampled within 125 units of the listed markers, in the same order as the counts. Parentheses show counts excluding a bot after a displacement over 570 units between samples. These are proximity checks, not map clears. The last column is a separate physical measurement for Raccoon and Moria only.

| Run | Map | Radius | Early steering | Checkpoints | Arrivals (continuous) | Lift rides or ladder climbs |
|---|---|---:|---|---|---|---:|
| 1 | ze_dark_souls | 64 | 1 | 67, 70, 77, 82, 250 | 5, 0, 0, 0, 0 (3, 0, 0, 0, 0) | – |
| 2 | ze_dark_souls | 50 | 1 | 67, 70, 77, 82, 250 | 2, 2, 0, 0, 0 (2, 2, 0, 0, 0) | – |
| 3 | ze_dark_souls | 84 | 1 | 67, 70, 77, 82, 250 | 8, 8, 0, 0, 0 (2, 2, 0, 0, 0) | – |
| 4 | ze_naruto_z | 86 | 1 | 23, 31, 55, 61, 92 | 31, 0, 0, 0, 0 (31, 0, 0, 0, 0) | – |
| 5 | ze_naruto_z | 48 | 1 | 23, 31, 55, 61, 92 | 31, 0, 0, 0, 0 (31, 0, 0, 0, 0) | – |
| 6 | ze_naruto_z | 84 | 1 | 23, 31, 55, 61, 92 | 31, 0, 15, 0, 0 (31, 0, 9, 0, 0) | – |
| 7 | ze_boatescape101_p | 68 | 1 | 17, 35, 50, 70 | 27, 28, 0, 0 (27, 28, 0, 0) | – |
| 8 | ze_boatescape101_p | 48 | 1 | 17, 35, 50, 70 | 23, 18, 0, 0 (23, 18, 0, 0) | – |
| 9 | ze_boatescape101_p | 84 | 1 | 17, 35, 50, 70 | 27, 21, 0, 0 (27, 21, 0, 0) | – |
| 10 | ze_jurassicpark_p | 65 | 1 | 17, 23, 50, 123 | 30, 14, 7, 0 (27, 0, 0, 0) | – |
| 11 | ze_jurassicpark_p | 48 | 1 | 17, 23, 50, 123 | 31, 7, 5, 0 (29, 3, 1, 0) | – |
| 12 | ze_jurassicpark_p | 84 | 1 | 17, 23, 50, 123 | 31, 12, 8, 0 (29, 1, 0, 0) | – |
| 13 | ze_raccoon_facility_p | 52 | 1 | 99, 107, 126, 147, 334 | 17, 17, 1, 0, 0 (17, 17, 1, 0, 0) | 1 |
| 14 | ze_raccoon_facility_p | 48 | 1 | 99, 107, 126, 147, 334 | 16, 17, 3, 0, 0 (16, 17, 1, 0, 0) | 1 |
| 15 | ze_raccoon_facility_p | 84 | 1 | 99, 107, 126, 147, 334 | 16, 13, 3, 0, 0 (16, 13, 1, 0, 0) | 1 |
| 16 | ze_lotr_mines_of_moria_p | 128 | 0 | 18, 75, 137 | 14, 7, 0 (0, 6, 0) | 13 |
| 17 | ze_lotr_mines_of_moria_p | 48 | 1 | 18, 75, 137 | 16, 11, 0 (1, 9, 0) | 16 |
| 18 | ze_lotr_mines_of_moria_p | 84 | 1 | 18, 75, 137 | 21, 11, 0 (1, 10, 0) | 20 |

A temporary helper switched one bot after initial infection, disabled damage and reasserted CT every quarter second. This is a team guard, not native ZR immunity. The CT was moved ahead to assist triggers. Some CT placements fell below the route. No deliberate zombie teleportation. Map teleports and respawns still occurred. Rounds have unequal observation windows and branch choices. The split field counts samples with 31 live zombies and one live CT.

Dark Souls used simulated counter inputs after CT arena entry. The boss hitbox disappeared, but the zombies did not cross the Ember gate. Test the human vote trigger near (-5252, -8228, 2093) before entering the arena next time. Run 1's initial CT placement was below the floor before it moved to the arena. The invalid ladder configuration was excluded and rerun. Naruto uses an alternate branch that skips marker 31. Raccoon rides require cabin occupancy low then high. Moria requires attachment low on a ladder followed by walking on the upper deck, excluding bypasses and stopping at the first simultaneous jump by eight bots.

Results store route differences from the server backups as research notes. Point numbers are one-based. Route index arrays are zero-based. Do not deploy the report as a route. Raw snapshots are in /var/backups/zombie-escape/route-trials-20/ct31 on ZE.
