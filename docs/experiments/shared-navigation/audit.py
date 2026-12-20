"""Audit one ZE trial directory. Route coordinates here are for scoring only."""
from collections import defaultdict
from pathlib import Path
import json
import math


def audit(folder, reference=None, checkpoints=()):
    markers = json.loads((folder / "ct.json").read_text())
    route = json.loads((reference or (folder / "route.json")).read_text())
    goals = [route["points"][n - 1] for n in checkpoints] + [markers[-1]]
    goals = [tuple(p[a] for a in "xyz") for p in goals]
    samples = defaultdict(dict)
    moves = defaultdict(dict)
    t = 0
    state = "no CT actions"
    with (folder / "observations.log").open(errors="replace") as log:
        for line in log:
            if line.startswith("[ZRCT] Z "):
                parts = line.split()
                t = float(parts[2])
                samples[t][int(parts[3])] = tuple(map(float, parts[4:7]))
            elif line.startswith("[ZRRunSnapshot] {"):
                try:
                    row = json.loads(line[16:])
                except ValueError:
                    continue
                for bot in row["bots"]:
                    if bot["team"] == 2 and bot["alive"]:
                        moves[t][bot["userid"]] = bot
            elif line.startswith(("[ZRCT] requested", "[ZRCT] HOLD", "[ZRCT] ABORT")):
                state = line.strip()
    previous = {}
    seen, warped, attached, tops = set(), set(), set(), set()
    hits = [{} for _ in goals]
    cutoff = None
    moria = "moria" in route["map"]
    for t, frame in sorted(samples.items()):
        jumps = {k for k, pos in frame.items()
                 if k in previous and math.dist(previous[k], pos) > 570}
        if moria and len(jumps) >= 8:
            cutoff = t
            break
        seen.update(frame)
        warped.update(jumps)
        attached.difference_update(jumps)
        previous.update(frame)
        for k, pos in frame.items():
            if k not in warped:
                for goal, hit in zip(goals, hits):
                    if math.dist(pos, goal) < 125:
                        hit.setdefault(k, t)
            if moria and k in moves[t]:
                bot = moves[t][k]
                x, y, z = bot["pos"]
                if -3650 < y < -2650 and (1550 < x < 1880 or 2310 < x < 2600):
                    if bot["move"] == "MOVETYPE_LADDER" and z < 1000:
                        attached.add(k)
                    if k in attached and bot["move"] == "MOVETYPE_WALK" and z > 2135 and y < -3500:
                        tops.add(k)
    return dict(trial=folder.name, zombies=len(seen), cutoff=cutoff,
                duration=max(samples, default=0), warped=len(warped), ct=state,
                climbs=len(tops) if moria else None,
                proximity=[dict(point=n, count=len(h), first=min(h.values(), default=None),
                                last=max(h.values(), default=None))
                           for n, h in zip([*checkpoints, "last CT"], hits)])


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--reference", type=Path)
    parser.add_argument("--points", type=int, nargs="*", default=[])
    args = parser.parse_args()
    print(json.dumps(audit(args.directory, args.reference, args.points), indent=2))
