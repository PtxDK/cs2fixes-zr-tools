# Human movement demonstrations

Use `!zrmovecapture start` and `!zrmovecapture stop` (console `css_zr_move_capture`). Server console may append a connected admin name or SteamID. `status` reports elapsed time and sample count. Each capture is separate and stops after three minutes, map end, disconnect or plugin unload.

This observational recorder samples walking and ladder movement at 20 Hz: position, velocity, camera pitch/yaw, button flags, crouch amount and grounded state. It does not change player physics or bot behavior and performs no collision traces. Noclip and other movement modes are excluded. Captures are saved server-side under `configs/plugins/ZRTools/movement-demonstrations`. They contain player identity and live coordinates and are not automatically published.

Use this recorder for ladder transitions; the ten-jump recorder intentionally ignores ladders. Capture the approach, attachment, crouch transition, exit surface and subsequent turn. A drop into an opening is distinct from a controlled ladder descent. Sampling is nominally 50 ms, so timings should be treated as approximate.
