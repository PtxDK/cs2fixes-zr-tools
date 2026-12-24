# Bot decision flow

Snapshot of the currently deployed ZR Tools code on 13 December 2026. This is the existing behavior, including its limitations; it does not describe the paused continuation proposal as implemented.

[Open the interactive flowcharts](bot-decision-flow/index.html). The HTML is self-contained and works offline. Click boxes for their precise conditions, switch tabs, or print all four diagrams. Standalone SVG exports are available for [overview](bot-decision-flow/overview.svg), [attack](bot-decision-flow/attack.svg), [movement](bot-decision-flow/movement.svg), and [recovery](bot-decision-flow/recovery.svg).

## Overview

```mermaid
flowchart TD
  A[Spawn, round/map reset, or infection team change] --> B{NAV and saved route ready?}
  B -->|No| C[Native bot behavior]
  B -->|Yes| D[Choose nearest point across all routes]
  D --> E{Attack point active or nearby?}
  E -->|Yes| F[Attack state machine owns movement]
  F --> E
  E -->|No| G{Zombie sees a human or pursuit grace active?}
  G -->|Yes| H[Enemy or last-seen position is movement goal]
  G -->|No| I[Saved waypoint is movement goal]
  H --> J[Update arrival and eligible route rejoin]
  I --> J
  J --> K{Junction reached?}
  K -->|Yes| L[Choose outgoing edge using saved weights]
  K -->|No| M[Apply walk, ladder, jump, crouch or swim control]
  L --> M
  M --> N[Correct missing or wrong native path]
  N --> O[Run eligible recovery checks]
  O --> E
```

The main route decision timer is 250 ms. Crouch updates run before planned attacks and again after ordinary arrivals. Planned attack handling returns early before normal pursuit/arrival, swimming and ground rejoin. The movement mode diagram expands parallel control; these modes are not a single exclusive switch.

## Attack routine

```mermaid
flowchart TD
  A[Enter attack point and store chosen continuation] --> B{Target removed or trace completely clear?}
  B -->|Yes| Z[Release attack state and resume ordinary route control]
  B -->|No| C{Reserved standing slot available?}
  C -->|No| Q[Queue, then retry slots]
  Q --> B
  C -->|Yes| D[Approach reserved slot]
  D --> E{Near slot, holding knife, clear target within reach?}
  E -->|No| D
  E -->|Yes| F[Tap Use once and hold primary knife attack]
  F --> G{10 cooldown advances or 12 clear attack seconds?}
  G -->|No| F
  G -->|Yes| H[Try the stored next point for up to 3 seconds]
  H --> I{Forward progress, crossed face and clear continuation?}
  I -->|Yes| Z
  I -->|No| J{Attempt failed for 3 seconds?}
  J -->|No| H
  J -->|Yes| K{Several connected attack points?}
  K -->|Yes| L[Cycle to the next attack point in the group]
  K -->|No| D
  L --> D
```

The one Use press is released on the next input application and rearmed for each fresh batch. The watchdog counts clear attack time, not time obscured by teammates. Swing counting currently follows weapon primary-attack cooldown advances rather than confirmed damage hits. Generic obstacle recovery is allowed during Probe, but suppressed during Approach, Attack and Return.

After successful passage, incidental route rejoin cannot select the consumed approach prefix on that cursor. This does not establish a dedicated committed forward-travel state. Native movement/avoidance can still influence the next leg.

Known gap: if a saved destructible panel is gone but its trace now hits a door or wall behind it, the current target-disappearance test can fail. The bot may remain in Approach. This differs from a bot physically trapped behind an opened door.

## Movement options

| Scenario | Current action |
| --- | --- |
| Ordinary travel | Native NAV MoveTo, running enforced; correct missing/wrong native goal. |
| Human visible to zombie | Pursue visible/last-seen human; ordinary route contacts still update. Active planned attacks and ladder handling have priority. |
| Route junction | Weighted random outgoing edge. Shared points merge the graph. |
| Nearby eligible route point | Rejoin the graph; may move forward or backward. Special instructions and consumed attack prefixes restrict this. |
| Ladder | Align with saved face, mount, climb, and leave toward next supported clear landing. Crouch landings use crouched exit clearance. |
| Jump point | Run forward 300 ms before jump; keep forward input through the jump sequence. |
| Crouch point | Crouch on approach and outgoing leg; use nearby clear cached forward steering; stand only after a normal point with standing clearance. |
| Water | Swim toward the selected waypoint/enemy goal; cancel jump/ladder input while swimming. |
| Unmarked damageable obstacle | Trace ahead, hold knife on a valid breakable, release when invalid/clear. This differs from a saved attack point. |
| Route endpoint | Mark route finished; eligible zombie enemy pursuit can still operate. |

## Recovery: deployed twenty-second watchdog

```mermaid
flowchart TD
  A[Alive zombie on saved route / attack task] --> B{Intentional bot hold or attack queue?}
  B -->|Yes| R[Reset stuck timer and wait]
  B -->|No| C{Confirmed recent damage / destruction?}
  C -->|Yes| R
  C -->|No| D{Displacement exceeds 24 units?}
  D -->|Yes| R
  D -->|No| E{Stationary for 20 continuous seconds?}
  E -->|No| F[Continue route / step / jump / ladder recovery]
  E -->|Yes| G[Revalidate zombie bot after initial infection]
  G --> H[Kill under scoped round-end guard]
  H --> I{Native respawn succeeds?}
  I -->|Yes| J[Reset route; choose nearest point]
  I -->|No, still dead after 6 seconds| K[Same bot / same map and round: guarded respawn]
  K --> J
```

The watchdog samples every 0.5 seconds and measures displacement rather than commanded input. Ladder/elevator height changes count as progress. It excludes humans, dead bots, intentional holds, map transitions and admin navigation tests. A productive attack is confirmed by health loss or removal of the damaged entity, rather than a held attack button. The previous narrow ten-second direct-respawn watchdog is replaced. See [stuck recovery](stuck-recovery.md) for all guards and diagnostics.

Ordinary obstacle/ground recovery still operates before a twenty-second stall: forward-only steps, side/forward/jump sequences, and eligible ground-route rejoin. The unpublished backtracking experiment remains inactive.

Sam was previously confirmed stationary, manually killed, then observed respawning and advancing through points 290–293. The newly deployed watchdog automates genuine stalls. Bots are now restored to humans before initial infection at each round start, including manual extras.

## Update frequencies and source

- Main route decisions, target traces, swimming decisions and crouch corridor checks: 250 ms.
- Generic obstacle recovery checks: 100 ms, with attempt cooldowns.
- Twenty-second stuck kill eligibility: 500 ms.
- Per-tick input application: running, knife/Use, jumps, swimming, crouching. Existing ladder guidance also performs its own mount/exit collision checks; therefore not all collision tracing in this code is limited to the route timer.
- Source: `navigation/AutomaticRoutes.cs`, `navigation/AttackPointRoutes.cs`, `Routes/RouteAttack.cs`, `Routes/RouteGraph.cs`, `navigation/ZombieGoalCorrection.cs`, `navigation/LadderGuidance.cs`, `navigation/JumpRecovery.cs`, `navigation/CrouchRoutes.cs`, `navigation/SwimmingMovement.cs`, `navigation/GroundRouteRecovery.cs`, `navigation/IdleRespawnRecovery.cs`, `navigation/StuckBotWatch.cs`, and `Bots/BotRespawnRecovery.cs`.

Sharp walk-route corners now require 24-unit arrival and use short supported forward steering when clear; see [stair and doorway navigation](stair-door-navigation.md). The stuck watchdog ignores airborne jump height alone, while preserving grounded, ladder, water and elevator height progress.
