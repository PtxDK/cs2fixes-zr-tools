# Bounded backward recovery and cutting junctions

Backward recovery is limited to eight graph edges behind the farthest progress target. The window does not move backward when a bot retreats or replays recent points. Previously visited candidates must also belong to the last eight forward visits. Forward points can still be picked up when pursuit or map movement carries the bot farther along. Bounds follow graph connections, not numeric point IDs, and preserve weighted exits.

Both proximity rejoin and ground recovery use the same cursor eligibility. Ground recovery keeps the existing cursor/history instead of creating a fresh cursor that forgets its limit. Explicit lookback requests are clamped to eight as well. Active attack routines that become remote (over 768 horizontal units or 256 vertical units from their station) release their old slot/input and seek a nearby eligible continuation. If none exists, they wait for a valid local rejoin or the stuck watchdog rather than issuing the old cross-map return goal. The bounded window applies to attack-group retries too.

Server console `css_zr_route_recovery_status` shows each bot's target, progress target, eight-point cap and eligible backward graph nodes. `ATTACK RETURN ABANDONED` logs stale attack handoffs.

## Delete a point and all junction connections

Zombie Route Editor → **Delete aimed point + all connections**. Console bind `css_zr_route_delete_all`; chat `!zrroutedeleteall`.

This removes the aimed saved point from every route and cuts all incoming/outgoing connections through it. Remaining path sections are saved as separate routes, retaining their other points and edges. No replacement links are created. Only affected incoming weight groups are reset. Cut ends reopen for editing, and active insertion sessions end safely.

The ordinary **Delete aimed point (reconnect path)** action and `css_zr_human_waypoint` retain their existing reconnecting behavior. Both support floating markers and prefer the active route when overlapping saved copies exist.

The former Unpin junction option has been removed from the percentages submenu. This deployment does not delete or rewrite any existing map points automatically; the new destructive edit runs only when an admin selects it.
