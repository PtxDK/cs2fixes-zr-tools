# Placing zombie waypoints that bots can follow

Start with the [editor controls](../Routes/README.md). Switch to **Details** with `!zrroutearrows`. Follow one bot from the last point it passed comfortably through the first place it loses time. Inspect the arrows from the side as well as from above. A marker can look centred from above while sitting on a different floor.

The examples below come from live ZE trials. Point numbers describe the layouts we tested and can change after edits. Use the shape of the obstacle to recognise the same problem on another map.

## Find the first mistake

| What you see | Check first | Try one change |
| --- | --- | --- |
| Bots land, turn sideways and fall | Does the next arrow start on the surface where their feet actually land? | Move the landing to the middle of the usable top. |
| Bots mill around below a ladder | Is the approach inside the wall or on the wrong side? | Move it slightly toward the approaching player, keeping the correct face. |
| Bots climb but drift under the ceiling | Is the last rung below a clear part of the opening? | Align the rungs with that opening. Watch the climb again before changing the exit. |
| Bots duck too early or stay low after falling | Does the low ceiling start at the box or farther on? | Separate the takeoff, the low opening and the first place to stand. |
| Bots reach the dock but miss the vehicle | Can they see and reach the moving top from WAIT? | Verify the attachment through a full trip and shorten the boarding gap. |
| Bots ignore the path to chase a visible human through a wall | Does the wall block movement but allow sight? | Use LOCK through the detour and put its exit beyond the wall. |
| An entire group stops at a door | Has the CT actually triggered the corresponding action? | Check the CT playback before moving zombie points. |
| A bot follows an unexpected branch | Do the arrows join the intended segment on the same floor? | Select the segment and inspect both incoming and outgoing arrows before deleting anything. |

## Jumps and landings

**JUMP means take off here.** Stand where you would press jump, face the landing and check the outgoing arrow. Leave a straight approach so the bot can build forward speed. A turn at the edge can carry it sideways. A second JUMP is useful only if the landing is also the next takeoff.

On BoatEscape the old #94 was on the lower floor beyond a raised surface. Samples showed the bots landing about 48 units higher. Moving #94 about 68 units back onto that top and making it the next takeoff reduced returns from #94 to #87 from 25 to 2 on the same build. Check the next obstacle separately. Avoiding that fall did not guarantee a seat on the boat or an exit from the helicopter.

On Naruto, turning three ordinary points into JUMPs made the final climb slower. The bots had to line up for each takeoff. Start with WALK where a player can traverse normally. Add a single JUMP only after observing a missed takeoff, then compare the time needed to clear the whole sequence.

## Ladders, pipes and breakables

* **Face the climb.** Place an approach on the floor, then the ladder point along the climb on the accessible side. Aim at the useful part of the ladder, away from trim. Watch for an actual mount. An arrow that touches the ladder from inside a wall can leave no room for a player body.
* **Verify the contact.** The Jurassic Park fence intentionally kills zombies while active. Watch a crossing after the hazard clears before diagnosing an approach problem. Keep the intended hazard in play. A climbable face alone does not establish a safe route. The first ladder layout produced no logged mounts. Moving the targets 13 units toward the approach allowed mounts on the next build. That distance was specific to this gate. Use `!zrrouteprobe` to inspect a questionable surface and `!zrrouteladder` to force a ladder point when appropriate.
* **Aim for an exit with floor.** For a normal climb put the first WALK beyond the lip on supported ground. For a Raccoon-style ladder into a pipe, make the first exit point CROUTCH. Continue low through bends and return to WALK where a player can stand. Watch a failed approach as well as a successful one. A bot crouching on the floor below a box may need a clearer run-up.
* **Aim attacks at the part that opens.** A frame, moving floor or nearby player can hide the actual target. Mark a reachable surface at knife height. Check that the exit arrow passes through the part that breaks first. For several panels, give each useful panel an approach with room for a swing. See [attack points](attack-points.md) and [crouch points](crouch-points.md).

## Vehicles, lifts and temporary routes

Put WAIT on safe ground, clear of the shaft. Aim at the moving top to attach RIDE and watch the label travel with it. To repair an existing attachment, aim at the correct deck and use `!zrride <number>`. Place the following WALK on the far landing, clear of the vehicle. Watch one complete boarding, ride and exit. On a moving staircase the best time to jump off may occur before the final stop.

The earlier BoatEscape helicopter WAIT was about 199 units from its docked target, beyond the 164-unit boarding check. A gap of about 99 worked on the same side. These are horizontal distances. A clear path and a reachable height still matter. STACK only synchronises departures for 20 seconds. It cannot tell when a lift has arrived.

Use TRY where a route can be closed in some rounds. Preserve the alternate path. Check both choices with the same CT timing. Count Moria lift users separately from ladder climbers and check the ladder exits before the catch-up transfer.

**Where will their feet be when they leave?** On BoatEscape, the two points after the boat ride led along the deck. Riders could stay on it as the dock passed. Placing the first WALK on the dock itself and the next one farther inland gave them a visible way off. The dock is also a step up. On the build that could jump that step, all 25 observed boat riders reached the dock over two rounds. Only 11 reached WIN. Check the last ladder before moving the boat markers again.

## When a different passage opens each round

Place TRY at the last fork a player can walk back to. Put one WALK on each approach and another on the far side of the possible blockage. Check the arrows in both round variants. Keep the route reversible until the bot has passed the obstruction. A merge, a jump or another split before the obstruction can end the trial too early.

Use WAIT for a gate that everyone must wait for. Use TRY where another exit is genuinely available. On POTC, six recorded rounds showed returns through both sides of #62. A bot stopping there can be making the right decision. Check whether it walks back to the fork and takes the other exit. See [TRY behaviour](../Routes/README.md) for the timing and log messages.

## Verify the edit

1. Save a copy of the old layout. Record the Workshop version, point number, approach and first failure. Keep the zombie WIN and CT timing fixed.
2. Change one thing. If an append accidentally merges two routes, click the same point again within three seconds before making any other edit.
3. Start a fresh round. The overlay changes immediately, but bots can still be following their previous graph.
4. Count attempts, crossings, falls and time lost at the obstacle. Then compare WIN arrivals, average arrival time among finishers and the number arriving without detected transfers. A faster mean can just mean the slower bots failed.
5. Check the [trial review](../Trials/README.md#reading-a-waypoint-review) and run again. A low grade can identify a queue at a scripted door, a missed CT action or a late map transfer. Confirm the cause before deleting a point. If several bots plant their feet at the same correct marker or drift off the same clear ladder, keep the example for a movement fix.
