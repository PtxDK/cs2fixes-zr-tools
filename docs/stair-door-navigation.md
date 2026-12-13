# Stair landings and doorway corners

The Raccoon test exposed early waypoint arrival: a bot at the stair landing near (-8, -1679, 346) consumed the doorway turn at (-1, -1553, 346), about 126 units away, because the ordinary arrival radius was 128. It then aimed diagonally toward (-405, -1528, 346). Native NAV chose a roughly 70-node route back through the stairwell instead of continuing through the doorway.

The graph now precomputes turns of 45 degrees or more between horizontal legs at least 32 units long. Those corners require arrival within 24 units horizontally and vertically. A bot approaching such a corner does not rejoin another nearby route point before reaching it; distant route rejoins remain available. Straight legs retain their normal configured arrival tolerance.

Within 160 units of an ordinary walk corner, cached direct forward steering is allowed only with clear upper-body passage, supported foot-sized samples, and at most an 18-unit step. Footprint hulls allow small floor seams instead of treating a missing center ray as a full-width hole. Closed doors, blocked bodies, missing support, large drops, ladder/attack/crouch/swim/jump states and enemy pursuit are not overridden. Ground/obstacle recovery does not fight this validated short approach. Collision decisions remain on the existing 250 ms route update; per-tick work only writes cached input.

This changes general route traversal, not the saved points or the map NAV file.


## Visible point approaches and open elevator entrances

The checked direct steering path can apply to any nearby WALK target within 256 units after the bot spends two seconds within a 24-unit area without changing targets. Native navigation gets the first attempt; leaving the area or changing targets resets that delay. Existing sharp-corner steering keeps its prior immediate behavior. It requires direct sight, standing upper-body clearance and supported floor samples every 32 units, with step changes no greater than 18 units and no unsupported shaft crossings. Closed doors, blocked bodies, missing platforms and large height differences reject direct steering. Native route refresh and goal correction yield while a checked direct approach is active. Collision and sight checks run on the existing 250 ms route update; ticks only apply cached input and stop forward motion near the goal.

A WALK point followed by another WALK point over 96 units vertically away and within 64 units horizontally is treated as a boarding waypoint. It requires close contact within 24 units, preventing the ordinary 128-unit arrival radius from accepting an elevator point while the bot is still outside. This does not add a full moving-platform ride controller. Map teleports never count as successful boarding or traversal.
