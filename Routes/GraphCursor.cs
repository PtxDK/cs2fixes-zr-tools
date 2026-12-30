#nullable enable
namespace Nvm.Routes;

public readonly record struct GraphArrival(int Point, bool Backward, bool Completed);

public sealed class GraphCursor
{
    private readonly RouteGraph graph;
    private readonly Func<double> random;
    private readonly HashSet<int> contacts = new(),
        passedAttackApproach = new();
    private readonly List<int> history = new();
    public const int BackwardPointLimit = 8;
    private readonly HashSet<int> forwardWindow = new(),
        backwardWindow = new();
    private int progressTarget,
        lastReached = -1;
    public int LastReached => lastReached;

    // A TRY is scoped to one bot and the stretch between a split and the next
    // merge, split or deliberate interaction. Only retrace actually visited nodes.
    private const int TrialWaypointLimit = 20;

    private sealed class Trial(int fork)
    {
        public readonly int Fork = fork;
        public readonly List<int> Trail = new() { fork };
        public readonly HashSet<int> Failed = new();
        public int Exit,
            Reverse = -1,
            Sampled = -1;
        public float Since,
            Best,
            NextProbe;
        public bool Blocked;
    }

    private Trial? trial;
    public bool Returning => trial is { Reverse: >= 0 };
    public int TrialFork => trial?.Fork ?? -1;
    public bool ReturningFromBlockage => Returning && trial!.Blocked;

    public bool CheckTrial(float now, float x, float y, float z, bool paused, Func<bool>? blockedAhead = null)
    {
        var t = trial;
        if (t == null || Finished)
            return false;
        if (paused)
        {
            t.Sampled = -1;
            return false;
        }
        var goal = graph.Points[TargetIndex];
        float distance = MathF.Sqrt(
            (goal.X - x) * (goal.X - x) + (goal.Y - y) * (goal.Y - y) + (goal.Z - z) * (goal.Z - z)
        );
        if (t.Sampled != TargetIndex || distance <= t.Best - 20)
        {
            t.Sampled = TargetIndex;
            t.Best = distance;
            t.Since = now;
            t.NextProbe = now + 1.5f;
            t.Blocked = false;
            return false;
        }
        if (now - t.Since < 6)
        {
            // Confirm a broad barrier twice on this leg. Keep the ordinary
            // timeout for open ground, special actions and the walk back.
            if (Returning || goal.Movement != "walk" || blockedAhead == null || now < t.NextProbe)
                return false;
            bool recentHit = t.Blocked && now <= t.NextProbe + .25f;
            t.NextProbe = now + .5f;
            t.Blocked = blockedAhead();
            if (!recentHit || !t.Blocked)
                return false;
        }
        else
            t.Blocked = false;
        if (Returning)
        {
            trial = null;
            return false;
        } // A blocked way back falls through to ordinary recovery.
        t.Failed.Add(t.Exit);
        t.Reverse = t.Trail.Count - 1;
        t.Sampled = -1;
        RecoveryAnchor = -1;
        Stage = progressTarget = t.Trail[t.Reverse];
        RefreshRecoveryWindow();
        return true;
    }

    private int TrialExit(Trial t)
    {
        var exits = graph.Next[t.Fork];
        var weights = graph.Percent[t.Fork];
        if (t.Failed.Count == exits.Length)
            t.Failed.Clear();
        double total = 0;
        for (int i = 0; i < exits.Length; i++)
            if (!t.Failed.Contains(exits[i]))
                total += weights[i];
        double roll = Math.Clamp(random(), 0, 1) * total;
        int chosen = -1;
        for (int i = 0; i < exits.Length; i++)
        {
            if (t.Failed.Contains(exits[i]))
                continue;
            chosen = exits[i];
            roll -= weights[i];
            if (roll < 0)
                break;
        }
        t.Exit = chosen;
        t.Sampled = -1;
        return chosen;
    }

    public bool RouteLocked =>
        !Finished
        && (
            Returning
            || graph.Points[TargetIndex].Movement == "lock"
            || lastReached >= 0 && graph.Points[lastReached].Movement == "lock"
        );
    public int ProgressTarget => progressTarget;
    public IReadOnlyCollection<int> BackwardWindow => backwardWindow;

    // Search all reachable successors, but cap the reverse search at eight
    // edges. During a temporary detour the original progress target stays put.
    private void RefreshRecoveryWindow()
    {
        forwardWindow.Clear();
        backwardWindow.Clear();
        var queue = new Queue<(int Node, int Depth)>();
        queue.Enqueue((progressTarget, 0));
        while (queue.Count > 0)
        {
            var item = queue.Dequeue();
            if (!forwardWindow.Add(item.Node))
                continue;
            foreach (int next in graph.Next[item.Node])
                queue.Enqueue((next, item.Depth + 1));
        }
        queue.Enqueue((progressTarget, 0));
        while (queue.Count > 0)
        {
            var item = queue.Dequeue();
            if (!backwardWindow.Add(item.Node) || item.Depth >= BackwardPointLimit)
                continue;
            foreach (int prior in graph.Previous[item.Node])
                queue.Enqueue((prior, item.Depth + 1));
        }
    }

    public bool CanRejoin(int point)
    {
        if (point < 0 || point >= graph.Points.Length)
            return false;
        if (point == TargetIndex || point == Stage)
            return true;
        if (trial != null)
            return false;
        int visited = history.LastIndexOf(point);
        if (visited >= 0)
            return visited >= Math.Max(0, history.Count - BackwardPointLimit)
                && backwardWindow.Contains(point);
        return forwardWindow.Contains(point) || backwardWindow.Contains(point);
    }

    public bool RecoverAt(int point)
    {
        if (!CanRejoin(point))
            return false;
        RecoveryAnchor = point;
        Finished = false;
        return true;
    }

    // Stage follows the chosen branch. A recovery anchor temporarily steers
    // the bot to another point without counting that point as reached.
    public int Stage { get; private set; }
    public int TargetIndex => RecoveryAnchor >= 0 ? RecoveryAnchor : Stage;
    public int RecoveryAnchor { get; private set; } = -1;
    public bool Finished { get; private set; }

    public GraphCursor(RouteGraph graph, int start, Func<double>? random = null)
    {
        if (start < 0 || start >= graph.Points.Length)
            throw new ArgumentException("Invalid route start.");
        this.graph = graph;
        Stage = start;
        progressTarget = start;
        this.random = random ?? (() => Random.Shared.NextDouble());
        RefreshRecoveryWindow();
    }

    public bool IsVerticalBoarding(int point) =>
        graph.Points[point].Movement == "walk"
        && graph
            .Next[point]
            .Any(next =>
                graph.Points[next].Movement == "walk"
                && Math.Abs(graph.Points[next].Z - graph.Points[point].Z) > 96
                && Math.Pow(graph.Points[next].X - graph.Points[point].X, 2)
                    + Math.Pow(graph.Points[next].Y - graph.Points[point].Y, 2)
                    <= 64 * 64
            );

    private bool Near(int index, float x, float y, float z, float radius, float height)
    {
        var point = graph.Points[index];
        bool leavingCrawl =
            index == TargetIndex && lastReached >= 0 && graph.Points[lastReached].Movement == "crouch";
        if (IsVerticalBoarding(index) || graph.TightCorners[index] || leavingCrawl)
        {
            radius = Math.Min(radius, 24);
            height = Math.Min(height, 24);
        }
        // Intersect these limits with the corner constraint. Ladders in particular
        // need a tighter height check to avoid advancing past a mount.
        (float widthLimit, float heightLimit) = point.Movement switch
        {
            _ when Returning => (24, 24),
            "try" or "crouch" or "wait" or "stack" or "ride" => (24, 24),
            "jump" => (28, 24),
            "walk" when RouteCrouch.IsBoxLanding(graph, index) => (48, 18),
            "walk" when RouteCrouch.IsUpperStep(graph, index) => (radius, 18),
            "ladder" => (32, 16),
            _ when graph.Next[index].Any(next => graph.Points[next].Movement == "ladder") => (24, 32),
            _ => (radius, height),
        };
        radius = Math.Min(radius, widthLimit);
        height = Math.Min(height, heightLimit);
        return Math.Pow(point.X - x, 2) + Math.Pow(point.Y - y, 2) <= radius * radius
            && Math.Abs(point.Z - z) <= height;
    }

    // A runner can travel farther than a tight corner's diameter between
    // samples. Check the actual segment without widening the corner radius.
    private bool CrossedTurn((float X, float Y, float Z) previous, float x, float y, float z)
    {
        var p = graph.Points[TargetIndex];
        if (
            !graph.TightCorners[TargetIndex]
            || p.Movement != "walk"
            || IsVerticalBoarding(TargetIndex)
            || Math.Abs(p.Z - previous.Z) > 18
            || Math.Abs(p.Z - z) > 18
        )
            return false;
        float dx = x - previous.X,
            dy = y - previous.Y;
        float length2 = dx * dx + dy * dy;
        if (length2 is < 1 or > 96 * 96)
            return false;
        float t = ((p.X - previous.X) * dx + (p.Y - previous.Y) * dy) / length2;
        return t is > 0 and < 1 && Near(TargetIndex, previous.X + t * dx, previous.Y + t * dy, z, 24, 18);
    }

    public GraphArrival? Observe(
        float x,
        float y,
        float z,
        float radius,
        float height,
        float rejoin,
        bool climbing = false,
        Func<int, bool>? accessible = null,
        (float X, float Y, float Z)? previous = null
    )
    {
        if (!Finished && graph.Points[TargetIndex].Movement is "attack" or "wait" or "stack" or "ride")
            return null;
        var entered = new List<int>();
        for (int i = 0; i < graph.Points.Length; i++)
        {
            if (contacts.Contains(i))
            {
                if (!Near(i, x, y, z, rejoin * 1.5f, height * 1.5f))
                    contacts.Remove(i);
            }
            else if (Near(i, x, y, z, rejoin, height))
            {
                contacts.Add(i);
                entered.Add(i);
            }
        }
        bool nearTarget =
            Near(TargetIndex, x, y, z, radius, height)
            || previous is { } sample && CrossedTurn(sample, x, y, z);
        bool blockedTarget = nearTarget && !(accessible?.Invoke(TargetIndex) ?? true);
        int reached = nearTarget && !Finished && !blockedTarget ? TargetIndex : -1;
        // A 250 ms sample can skip a narrow height band; accept passed climb markers on this ladder's corridor.
        if (
            !Finished
            && (climbing || graph.DescendingLadders[TargetIndex])
            && graph.Points[TargetIndex].Movement == "ladder"
        )
        {
            var target = graph.Points[TargetIndex];
            if (
                Math.Pow(target.X - x, 2) + Math.Pow(target.Y - y, 2) <= 64 * 64
                && (graph.DescendingLadders[TargetIndex] ? z <= target.Z + 16 : z >= target.Z - 16)
            )
                reached = TargetIndex;
        }
        var corner = graph.Points[TargetIndex];
        bool approachingCorner =
            graph.TightCorners[TargetIndex]
            && Math.Pow(corner.X - x, 2) + Math.Pow(corner.Y - y, 2) <= 256 * 256
            && Math.Abs(corner.Z - z) <= 64;
        if (
            reached < 0
            && trial == null
            && graph.Points[TargetIndex].Movement != "try"
            && !blockedTarget
            && !approachingCorner
            && !IsVerticalBoarding(TargetIndex)
            && graph.Points[TargetIndex].Movement is not ("ladder" or "jump" or "crouch")
        )
        {
            double best = double.MaxValue;
            foreach (int i in entered)
            {
                if (
                    !CanRejoin(i)
                    || graph.Points[i].Movement is "attack" or "wait" or "stack" or "ride"
                    || RecoveryAnchor < 0 && passedAttackApproach.Contains(i)
                )
                    continue;
                if (!(accessible?.Invoke(i) ?? true))
                    continue;
                var p = graph.Points[i];
                double d = Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2);
                if (d < best)
                {
                    reached = i;
                    best = d;
                }
            }
        }
        if (reached < 0)
            return null;
        return Arrive(reached);
    }

    public void SealAttackPassage()
    {
        foreach (int i in history)
            passedAttackApproach.Add(i);
    }

    // Native movement can clear both steps before a marked jump fires.
    // Accept only the actual upper landing on an unbranched flight.
    public GraphArrival? ObserveStepExit(float x, float y, float z, Func<int, bool> accessible)
    {
        int start = TargetIndex;
        if (
            Finished
            || trial != null
            || graph.Points[start].Movement != "jump"
            || graph.Next[start] is not [var next]
        )
            return null;
        if (RouteJump.RaisedStep(graph.Points[start], graph.Points[next]))
        {
            if (graph.Next[next] is not [var landing])
                return null;
            next = landing;
        }
        return
            Near(next, x, y, z, 24, 8)
            && RouteJump.StepExit(graph, next)
            && CanRejoin(next)
            && accessible(next)
            ? Arrive(next)
            : null;
    }

    public bool FollowConnectedClimb(float x, float y, float z)
    {
        int i = TargetIndex;
        if (Finished || graph.Points[i].Movement != "walk" || graph.Next[i].Length != 1)
            return false;
        // A short walk between ladders can end exactly at the next mount.
        // Once attached at that foot, dismounting to revisit it pushes us off.
        var foot = graph.Points[i];
        bool atMount =
            graph.Previous[i] is [var prior]
            && graph.Points[prior].Movement == "walk"
            && Math.Abs(z - foot.Z) <= 16
            && Math.Pow(foot.X - x, 2) + Math.Pow(foot.Y - y, 2) <= 24 * 24;
        if (!atMount && z < foot.Z + 20)
            return false;
        int next = graph.Next[i][0];
        var n = graph.Points[next];
        if (
            n.Movement != "ladder"
            || graph.DescendingLadders[next]
            || Math.Pow(n.X - x, 2) + Math.Pow(n.Y - y, 2) > 64 * 64
        )
            return false;
        Arrive(i);
        return true;
    }

    // Rejoin a nearby approach after falling below a marked takeoff. Follow only
    // the connected walk prefix. Never cross a junction or a mandatory action.
    // After falling off a stack of boxes, retry the lower launch. Only
    // retrace the same chain, never skip an action on the way forward.
    public int LowerBoxRunUp(float x, float y, float z, Func<int, bool> accessible)
    {
        int current = TargetIndex;
        if (
            Finished
            || trial != null
            || graph.Points[current].Movement != "jump"
            || graph.Points[current].Z - z < 88
        )
            return -1;
        bool box = false;
        for (int step = 0; step < BackwardPointLimit; step++)
        {
            if (
                graph.Previous[current] is not [var prior]
                || graph.Next[prior].Length != 1
                || passedAttackApproach.Contains(prior)
            )
                break;
            var p = graph.Points[prior];
            if (p.Movement == "crouch")
            {
                if (
                    graph.Previous[prior] is not [var start]
                    || graph.Points[start].Movement != "jump"
                    || !RouteJump.RaisedCrouch(p.Z - graph.Points[start].Z)
                )
                    break;
                box = true;
            }
            else if (p.Movement is not ("walk" or "jump"))
                break;
            current = prior;
            if (!box || p.Movement == "crouch" || !CanRejoin(current) || Math.Abs(p.Z - z) > 18)
                continue;
            if (Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) <= 512 * 512 && accessible(current))
                return current;
        }
        return -1;
    }

    public int LowerTakeoffApproach(float x, float y, float z, Func<int, bool> accessible)
    {
        int current = TargetIndex;
        if (
            Finished
            || trial != null
            || graph.Points[current].Movement != "jump"
            || graph.Points[current].Z - z < 96
        )
            return -1;
        int best = -1;
        double distance = 160 * 160;
        for (int step = 0; step < BackwardPointLimit; step++)
        {
            if (graph.Previous[current].Length != 1)
                break;
            current = graph.Previous[current][0];
            var p = graph.Points[current];
            if (
                p.Movement is not ("walk" or "jump")
                || graph.Next[current].Length != 1
                || passedAttackApproach.Contains(current)
            )
                break;
            if (p.Movement == "jump")
                continue;
            if (!CanRejoin(current) || Math.Abs(p.Z - z) > 32)
                continue;
            double d = Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) + 4 * Math.Pow(p.Z - z, 2);
            if (d < distance && accessible(current))
            {
                distance = d;
                best = current;
            }
        }
        return best;
    }

    // A lost landing is not an arrival. Select a connected goal without
    // consuming it, rolling a junction or advancing through required actions.
    public bool RedirectMissingLanding(Func<int, bool> missing, Func<int, bool> reachable)
    {
        if (Finished || trial != null || RecoveryAnchor >= 0 && RecoveryAnchor != lastReached)
            return false;
        int i = Stage;
        if (
            graph.Points[i].Movement != "jump"
            && (lastReached < 0 || graph.Points[lastReached].Movement != "jump")
        )
            return false;
        // Only a direct jump landing can lose its crouch requirement.
        // Never skip an ordinary crawl, a ladder exit, a fork or a ride.
        bool box =
            graph.Points[i].Movement == "crouch"
            && lastReached >= 0
            && graph.Points[lastReached].Movement == "jump"
            && graph.Next[lastReached] is [var landing]
            && landing == i;
        for (int step = 0; step < (box ? 2 : 4); step++)
        {
            if (
                (!(box && step == 0) && graph.Points[i].Movement is not ("walk" or "jump"))
                || graph.Next[i].Length != 1
                || graph.Previous[i].Length > 1
                || !missing(i)
            )
                return false;
            i = graph.Next[i][0];
            if (i == Stage || i == lastReached || graph.Points[i].Movement is not ("walk" or "jump"))
                return false;
            if (!reachable(i))
                continue;
            RecoveryAnchor = -1;
            Stage = progressTarget = i;
            RefreshRecoveryWindow();
            return true;
        }
        return false;
    }

    public int LowerClimb(float x, float y, float z)
    {
        if (Finished || graph.Points[TargetIndex].Z - z < 96)
            return -1;
        int best = -1;
        double distance = double.MaxValue;
        foreach (int i in backwardWindow)
        {
            var p = graph.Points[i];
            float dz = p.Z - z;
            if (!CanRejoin(i) || p.Movement != "ladder" || graph.DescendingLadders[i] || dz < -16 || dz > 180)
                continue;
            double xy = Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2);
            if (xy > 64 * 64 || xy + dz * dz >= distance)
                continue;
            best = i;
            distance = xy + dz * dz;
        }
        return best;
    }

    // A short landing can pass between route samples. Count it on contact.
    // A sideways crawl can land a hull width short of the marker.
    public bool AcceptLadderLanding(float x, float y, float z)
    {
        if (Finished || Returning)
            return false;
        // A rejoin at the landing may still have the previous approach as
        // its last recorded point. Only accept an unambiguous ladder exit.
        bool recoveredLanding =
            RecoveryAnchor >= 0
            && graph.Previous[TargetIndex] is [var prior]
            && graph.Points[prior].Movement == "ladder"
            && graph.Points[TargetIndex].Movement == "walk";
        if (!recoveredLanding && (lastReached < 0 || graph.Points[lastReached].Movement != "ladder"))
            return false;
        var point = graph.Points[TargetIndex];
        if (point.Movement is not ("walk" or "crouch"))
            return false;
        int radius = point.Movement == "crouch" ? 40 : 24;
        if (
            Math.Abs(point.Z - z) > 8
            || Math.Pow(point.X - x, 2) + Math.Pow(point.Y - y, 2) > radius * radius
        )
            return false;
        Arrive(TargetIndex);
        return true;
    }

    public void LeaveDeck(int ride, bool jumpingPastExit = false)
    {
        if (Finished || Returning || ride < 0 || RouteWait.DescendingRide(graph, TargetIndex) != ride)
            throw new InvalidOperationException("No descending ride on this leg.");
        Arrive(ride);
        // A jump to verified floor beyond a missing step must not steer
        // back towards that step when the jump pulse ends.
        if (jumpingPastExit && graph.Next[Stage] is [var next] && graph.Points[next].Movement == "walk")
            Arrive(Stage);
    }

    public GraphArrival CompleteWaitPoint()
    {
        if (Finished || graph.Points[TargetIndex].Movement is not ("wait" or "stack" or "ride"))
            throw new InvalidOperationException("No wait point is targeted.");
        return Arrive(TargetIndex);
    }

    public GraphArrival CompleteAttackPoint()
    {
        if (Finished || graph.Points[TargetIndex].Movement != "attack")
            throw new InvalidOperationException("No attack point is targeted.");
        return Arrive(TargetIndex);
    }

    private GraphArrival Arrive(int reached)
    {
        if (trial is { Reverse: >= 0 } back)
        {
            lastReached = reached;
            RecoveryAnchor = -1;
            Stage = --back.Reverse >= 0 ? back.Trail[back.Reverse] : TrialExit(back);
            if (back.Reverse < 0)
                back.Trail.RemoveRange(1, back.Trail.Count - 1);
            progressTarget = Stage;
            RefreshRecoveryWindow();
            return new(reached, true, false);
        }
        bool rejoined = reached != Stage || Finished;
        int visited = history.LastIndexOf(reached);
        bool advances =
            visited < 0 && forwardWindow.Contains(reached)
            || visited >= 0
                && visited < Math.Max(0, history.Count - BackwardPointLimit)
                && reached == Stage
                && RecoveryAnchor < 0;
        RecoveryAnchor = -1;
        lastReached = reached;
        if (advances)
        {
            history.Add(reached);
            if (history.Count > 128)
                history.RemoveAt(0);
        }
        var exits = graph.Next[reached];
        Finished = exits.Length == 0;
        bool wasTrying = trial != null;
        if (trial != null)
        {
            // Trail includes the fork, but not the waypoint just reached.
            if (
                trial.Trail.Count > TrialWaypointLimit
                || graph.Previous[reached].Length > 1
                || exits.Length != 1
                || trial.Trail.Contains(reached)
                || graph.Points[reached].Movement is not ("walk" or "lock" or "slow" or "try")
            )
                trial = null;
            else
                trial.Trail.Add(reached);
        }
        if (graph.Points[reached].Movement == "try" && exits.Length > 1)
        {
            trial = new Trial(reached);
            Stage = TrialExit(trial);
        }
        else
            Stage = Finished ? reached : ChooseExit(reached);
        if (advances || wasTrying || trial != null)
        {
            progressTarget = Stage;
            RefreshRecoveryWindow();
        }
        return new(reached, rejoined, Finished);
    }

    private int ChooseExit(int point)
    {
        double roll = Math.Clamp(random(), 0, 1) * 100,
            sum = 0;
        for (int i = 0; i < graph.Next[point].Length; i++)
        {
            sum += graph.Percent[point][i];
            if (roll < sum)
                return graph.Next[point][i];
        }
        return graph.Next[point][^1];
    }

    public static double[] Redistribute(double[] current, int selected, double percent)
    {
        if (
            current.Length < 2
            || selected < 0
            || selected >= current.Length
            || !double.IsFinite(percent)
            || percent < 1
            || percent > 101 - current.Length
        )
            throw new ArgumentException("Leave at least 1% for each other exit.");
        var result = new double[current.Length];
        result[selected] = percent;
        double remainder = 100 - percent - (current.Length - 1),
            total = current.Where((_, i) => i != selected).Sum(v => Math.Max(0, v - 1));
        for (int i = 0; i < result.Length; i++)
            if (i != selected)
                result[i] =
                    1
                    + remainder
                        * (total > 0 ? Math.Max(0, current[i] - 1) / total : 1.0 / (current.Length - 1));
        return result;
    }
}
