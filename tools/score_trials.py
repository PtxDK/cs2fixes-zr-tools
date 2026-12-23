"""Score archived ZR Tools trials offline. Never sends commands to the game."""
import argparse
import csv
import json
import math
import statistics
from collections import Counter, defaultdict
from pathlib import Path


def mean(values):
    values = list(values)
    return round(statistics.fmean(values), 2) if values else None


def transfer_groups(jumps, cutoff, references=()):
    """Infer simultaneous transfers from half-second position samples."""
    previous = -math.inf
    for t, group in sorted(jumps.items()):
        if t > cutoff or t - previous <= 1.05:
            continue
        if t != cutoff and len(group) < 15 and not any(
            sum(math.dist(a, b) <= 192 for b in group.values()) >= 5
            for a in group.values()
        ):
            # A faster group can leave only one or two stragglers at a
            # catch-up trigger. Confirm by time and landing in two other
            # passes, using only large events for those references.
            matches = {run for run, u, p in references if abs(t-u) <= 3
                       and any(math.dist(q, p) <= 192 for q in group.values())}
            if len(matches) < 2:
                continue
        previous = t
        yield t, {bot for u, landed in jumps.items() if abs(t - u) <= .55 for bot in landed}


def continuous(trail, stamp):
    near = [(t, p) for t, p in trail if -1.15 <= t - stamp <= .65]
    return (len(near) >= 3 and near[0][0] < stamp - .25 and near[-1][0] > stamp + .25
            and all(u-t <= .75 and math.dist(v, p) <= 480
                    for (t, p), (u, v) in zip(near, near[1:])))


def score(folder, stop_at_transfer=False, zone=None, references=(), learn=False):
    tracks = defaultdict(list)
    jumps = defaultdict(dict)
    wins = {}
    holds, misses = [], []
    early = False
    resets = 0
    for line in (folder / "observations.log").read_text(encoding="utf-8").splitlines():
        if line.startswith("[ZRCT] Z "):
            t, bot, x, y, z, speed = line.split()[2:8]
            t = float(t)
            p = tuple(map(float, (x, y, z)))
            trail = tracks[bot]
            if trail and t - trail[-1][0] <= 1.05 and math.dist(p, trail[-1][1]) > 640:
                jumps[t][bot] = p
            trail.append((t, p))
        elif line.startswith("[ZRCT] WIN zombie="):
            bot = line.split("zombie=")[1].split()[0]
            wins.setdefault(bot, float(line.split("elapsed=")[1].split()[0]))
        elif line.startswith("[ZRCT] HOLD"):
            holds.append(line[7:])
        elif line.startswith("[ZRCT] MISS"):
            misses.append(line[7:])
        elif "Reserved a CT after all bots spawned T" in line:
            early = True
        elif "Initial infection bot priority:" in line:
            resets += 1

    cutoff = math.inf
    if zone:
        # Some maps have an earlier optional lift. Use the catch-up landing,
        # even when fewer than half of the bots still need the transfer.
        x, y, z, radius = zone
        cutoff = next((t for t, group in sorted(jumps.items())
                       if any(math.dist(p, (x, y, z)) <= radius for p in group.values())), math.inf)
    elif stop_at_transfer:
        for t in sorted(jumps):
            moved = {k for u, crew in jumps.items() if 0 <= u-t <= 1.05 for k in crew}
            if len(moved) >= 15:
                cutoff = t
                break
    if learn:
        # Use a member of the densest landing cluster as the reference.
        return [(folder.parent.name, t, max(jumps[t].values(),
                 key=lambda p: sum(math.dist(p, q) <= 192 for q in jumps[t].values())))
                for t, _ in transfer_groups(jumps, cutoff) if len(jumps[t]) >= 5]
    groups = list(transfer_groups(jumps, cutoff, references))
    raw = sorted(wins.values())
    per_bot = []
    for bot, trail in sorted(tracks.items(), key=lambda pair: int(pair[0])):
        outcomes = ["carried" if bot in crew else "avoided" if continuous(trail, t)
                    else "unknown" for t, crew in groups]
        counts = Counter(outcomes)
        if not groups:
            category = "no_event"
        elif counts["avoided"] == len(groups):
            category = "all_avoided"
        elif counts["avoided"]:
            category = "some_avoided"
        elif counts["carried"] == len(groups):
            category = "all_carried"
        else:
            category = "unknown"
        finish = wins.get(bot, math.inf)
        scored = finish < cutoff
        clean = scored and not any(bot in crew and u <= finish for u, crew in jumps.items())
        per_bot.append(dict(
            run=int(folder.parent.name), map=folder.name, bot=int(bot), category=category,
            avoided=counts["avoided"], carried=counts["carried"], unknown=counts["unknown"],
            first_sample=trail[0][0], raw_win=wins.get(bot), win=finish if scored else None,
            from_first_sample=round(finish-trail[0][0], 2) if scored else None,
            no_detected_jump=clean, events=" ".join(outcomes)
        ))

    bins = Counter(row["category"] for row in per_bot)
    completed = [row for row in per_bot if row["win"] is not None]
    clean_times = [row["win"] for row in completed if row["no_detected_jump"]]
    result = json.loads((folder / "summary.json").read_text(encoding="utf-8"))
    builds = json.loads((folder / "build.json").read_text(encoding="utf-8"))
    assert len(tracks) == result["bots"] == 30 and len(raw) == result["wins"]
    result = dict(run=int(folder.parent.name), map=folder.name, bots=len(tracks),
                  sampled_s=result["seconds"], raw_wins=len(raw), raw_mean=mean(raw),
                  wins=len(completed), mean=mean(row["win"] for row in completed),
                  from_first_sample=mean(row["from_first_sample"] for row in completed),
                  clean=len(clean_times), clean_mean=mean(clean_times),
                  cutoff=cutoff if math.isfinite(cutoff) else None,
                  events=" ".join(str(t) for t, _ in groups),
                  positive=bins["all_avoided"]+bins["some_avoided"] if groups else None,
                  all_avoided=bins["all_avoided"], some_avoided=bins["some_avoided"],
                  all_carried=bins["all_carried"], unknown=bins["unknown"],
                  no_event=bins["no_event"], credits=sum(row["avoided"] for row in per_bot),
                  missed_pickups=len(misses), hold=" | ".join(holds),
                  abnormal_start=early or min(t[0][0] for t in tracks.values())<3,
                  infection_logs_including_setup=resets, core=builds[0][:12], navigation=builds[1][:12])
    return result, per_bot


def write_csv(path, rows):
    with path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path, help="Contains pass-number/map-name trial directories")
    parser.add_argument("out", type=Path)
    parser.add_argument("--stop-at-transfer", action="append", default=[], metavar="MAP")
    parser.add_argument("--cutoff-zone", action="append", nargs=5, default=[],
                        metavar=("MAP", "X", "Y", "Z", "RADIUS"))
    args = parser.parse_args()
    zones = {m: tuple(map(float, coords)) for m, *coords in args.cutoff_zone}
    runs, bots = [], []
    trials = sorted(args.archive.glob("[0-9]*/*/summary.json"))
    refs = defaultdict(list)
    for file in trials:
        name = file.parent.name
        refs[name].extend(score(file.parent, name in args.stop_at_transfer, zones.get(name), learn=True))
    for file in trials:
        name = file.parent.name
        others = [v for v in refs[name] if v[0] != file.parent.parent.name]
        result, rows = score(file.parent, name in args.stop_at_transfer, zones.get(name), others)
        runs.append(result)
        bots.extend(rows)
    if not runs:
        parser.error("No completed trials found")
    args.out.mkdir(exist_ok=True, parents=True)
    write_csv(args.out / "runs.csv", runs)
    write_csv(args.out / "bots.csv", bots)
    print(f"Scored {len(runs)} rounds, {len(bots)} zombie records")


if __name__ == "__main__":
    main()
