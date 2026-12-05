# Validation

2026-12-05:

- Release build against ZE's installed CounterStrikeSharp API and SimpleAdmin API: passed, zero warnings/errors.
- Nine state-policy tests: passed (OFF default, per-player opt-in, permission revocation, per-player isolation, map reset to OFF or explicit ON default).
- ELF function resolution: all four native functions resolved. The first corrected load verified original entry bytes. Later hot loads detect existing detours, log warnings, and continue at resolved symbols. Different binary versions also warn rather than block, as requested.
- Manually loaded on ZE without a map or server restart. Native status reports ready=True and pending_restore=0. CounterStrikeSharp lists CS2Fixes ZR Tools 0.1.2 loaded.
- No other servers deployed. The initial tests used manual deployment; GitHub release packaging and ZE-only Ansible integration were added afterward.
- Operator confirmed the admin menu appears and toggles immunity ON. Physical zombie knife contact, delayed respawn and actual map-transition tests remain pending.

The first load failed safely because CounterStrikeSharp's signature scanner excludes addon binaries. The corrected build resolves the installed module's addresses, verifies their entry bytes in memory, and uses the public native function-wrapper/hook APIs. A file-watcher reload loaded the corrected build; the final plugin status confirmed ready=True.

- Menu permission fixed to @css/zrimmunity, which is covered by @css/root. Final live status confirmed Ptx eligible=True, explicit_default=False, menu_registered=True.
- Operator enabled immunity; live status confirmed immunity=True.
- Native first infection draw excluded the protected player: candidates_excluded=1, pending_restore=0.
- Native c_infect Ptx attempt while opted in increased blocked from 0 to 1 without a team-switch/infection event.
- Physical knife contact, delayed respawn and a real map transition still need operator testing; map-default behavior is covered by policy tests.

- Final build passed with zero warnings/errors; all 14 checks passed (nine policy checks, four real-binary ELF symbol resolutions, invalid ELF rejection).


- v0.2.0 adds native human/zombie conversion menus, built with zero warnings/errors and loaded on ZE; all three menu registrations confirmed. Operator conversion test pending.

- Operator confirmed zombie conversion worked; it initially ended the round after first infection because the last human was converted. Human conversion was also observed in the live log.
- v0.2.1 scopes a native win-check bypass to synchronous menu conversions. Build passed with zero warnings/errors and all 21 checks passed (nine immunity-policy checks, five ELF symbol resolutions, invalid ELF rejection, six win-guard scope/cleanup checks). Loaded on ZE with debug_conversion_active=False. Operator retest pending.

- Final v0.2.3: operator confirmed human -> zombie -> human keeps the round running after first infection, and chat colors match ZR. The guard hooks ZR_EndRound because the optimized binary inlines ZR_CheckTeamWinConditions into infection. Build passed with zero warnings/errors; all 21 checks passed. Earlier win-check-only implementation failed the operator retest and was replaced.

- GitHub v0.2.3 release published with the live-tested plugin files, ZIP and SHA256SUMS. Public asset downloads matched GitHub SHA-256 digests. The ZE-only Ansible role passed syntax checking and release-install integration; the non-ZE branch skipped and existing plugin configuration was preserved.
