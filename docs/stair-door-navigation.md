# Stair landings and doorway corners

The Raccoon test exposed early waypoint arrival: a bot at the stair landing near (-8, -1679, 346) consumed the doorway turn at (-1, -1553, 346), about 126 units away, because the ordinary arrival radius was 128. It then aimed diagonally toward (-405, -1528, 346). Native NAV chose a roughly 70-node route back through the stairwell instead of continuing through the doorway.

The graph now precomputes turns of 45 degrees or more between horizontal legs at least 32 units long. Those corners require arrival within 24 units horizontally and vertically. A bot approaching such a corner does not rejoin another nearby route point before reaching it; distant route rejoins remain available. Straight legs retain their normal configured arrival tolerance.

Within 160 units of an ordinary walk corner, cached direct forward steering is allowed only with clear upper-body passage, supported foot-sized samples, and at most an 18-unit step. Footprint hulls allow small floor seams instead of treating a missing center ray as a full-width hole. Closed doors, blocked bodies, missing support, large drops, ladder/attack/crouch/swim/jump states and enemy pursuit are not overridden. Ground/obstacle recovery does not fight this validated short approach. Collision decisions remain on the existing 250 ms route update; per-tick work only writes cached input.

This changes general route traversal, not the saved points or the map NAV file.
