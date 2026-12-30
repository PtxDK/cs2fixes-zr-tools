using Nvm.ZRTools;

WaypointVersionTests.Run(Check);
var followTrail = new BotNav.FollowTrail(12, "test");
followTrail.Observe(new(50, 0, 0), true);
followTrail.Observe(new(55, 0, 0), true);
followTrail.Observe(new(90, 0, 75), false);
followTrail.Observe(new(100, 0, 0), true);
Check(followTrail.Count == 2, "follow keeps spaced grounded positions only");
Check(followTrail.Next(new(50, 0, 90))?.X == 50, "follow does not consume a different floor");
Check(followTrail.Next(new(50, 0, 0))?.X == 100, "follow advances around a corner");
followTrail.SkipPassed(new(120, 0, 0), new(200, 0, 0));
Check(followTrail.Count == 0, "follow drops old targets after cutting a corner");
for (int i = 0; i < 50; i++)
    followTrail.Observe(new(50 * i, 0, 0), true);
Check(followTrail.Count == 24, "follow history stays bounded");
followTrail.Observe(new(0, 0, 10), false);
Check(followTrail.Count == 0, "leader teleport discards stale steps");
Check(
    !BotNav.FollowTrail.Close(35, 100) && BotNav.FollowTrail.Close(50, 4),
    "hold near leader on same floor only"
);
Check(BotNav.FollowTrail.StopRadius(30) < 35, "follow keeps walking through the last uphill stride");
var followers = new Dictionary<uint, uint>();
Check(BotFollowers.Toggle(followers, 11, 42) && followers[11] == 42, "aimed bot follows the caller");
Check(BotFollowers.Toggle(followers, 12, 42) && followers.Count == 2, "independent bot orders");
Check(
    !BotFollowers.Toggle(followers, 11, 42) && !followers.ContainsKey(11),
    "repeat releases only the aimed bot"
);
Check(BotFollowers.Toggle(followers, 12, 43) && followers[12] == 43, "other admin can take over");
BotFollowers.Toggle(followers, 13, 42);
BotFollowers.Toggle(followers, 14, 43);
BotFollowers.Prune(followers, [12, 13, 43, 42 + 32768]);
Check(followers.Count == 1 && followers[12] == 43, "remove dead bots and leaders even if a slot was reused");
var state = new ImmunityState();
Check(AutoBotPopulation.TrialFillQuota(4, 4, 2, 2) == 6, "fill compensates for two counted humans");
Check(AutoBotPopulation.TrialFillQuota(4, 4, 4, 2) == 4, "fill ignores spectators if engine excludes them");
Check(AutoBotPopulation.TrialFillQuota(31, 32, 31, 2) == 32, "fill preserves one counted human");
Check(AutoBotPopulation.TrialFillQuota(31, 33, 32, 1) == 32, "fill lowers quota after observer leaves");
Check(AutoBotPopulation.TrialFillQuota(4, 4, 0, 6) == 4, "fill does not inflate empty stage");
Check(AutoBotPopulation.TrialFillQuota(31, 31, 22, 2) == 31, "fill cannot compensate for team cap");
Check(Nvm.Routes.RouteMarkerSelection.CanView(123, false, 123), "guest sees shared markers");
Check(!Nvm.Routes.RouteMarkerSelection.CanView(456, false, 123), "replacement player cannot inherit markers");
Check(!Nvm.Routes.RouteMarkerSelection.CanView(0, false, 0), "unauthenticated slots cannot see markers");
Check(Nvm.Routes.RouteMarkerSelection.CanView(123, true, 0), "admins can still opt in independently");
Check(!Nvm.Routes.RouteMarkerSelection.CanView(123, false, 0), "revoked guest cannot see markers");
void Check(bool ok, string name)
{
    if (!ok)
        throw new Exception(name);
    Console.WriteLine("PASS " + name);
}
Check(
    KnifePolicy.Block(2, 3, true)
        && !KnifePolicy.Block(2, 3, false)
        && !KnifePolicy.Block(3, 3, true)
        && !KnifePolicy.Block(2, 2, true),
    "knife immunity requires zombie attacker and immune human"
);
Check(
    KnifePolicy.Friendly(3, 3) && !KnifePolicy.Friendly(2, 3) && !KnifePolicy.Friendly(3, 2),
    "friendly knife audio only for humans"
);
Check(
    CtStep.UseCtEditor(false, false, false) && !CtStep.UseCtEditor(false, false, true),
    "CT bind places on empty ground and deletes isolated zombie points"
);
Check(
    CtStep.UseCtEditor(false, true, false)
        && CtStep.UseCtEditor(false, true, true)
        && CtStep.UseCtEditor(true, false, true),
    "CT bind repeat and button protect nearby zombie points"
);
var midair = new CtStep(0, 0, 136, 0, 0, "PICKUP", 0, Arrival: 10, SourceClass: "item_pickup");
var trialPickup = midair with { Output = "pickup" };
Check(
    trialPickup.OptionalPickup(true)
        && !trialPickup.OptionalPickup(false)
        && !(trialPickup with { Action = "USE" }).OptionalPickup(true)
        && !(trialPickup with { Arrival = null }).OptionalPickup(true)
        && !(trialPickup with { SourceClass = "" }).OptionalPickup(true),
    "only opted-in unattended tests may continue after a recorded pickup attempt"
);
Check(
    midair.CanLandForPickup(64, 1) && !midair.CanLandForPickup(32, 1) && !midair.CanLandForPickup(64, .2f),
    "recorded pickup permits short level landing only"
);
Check(
    !(midair with { Action = "TOUCH" }).CanLandForPickup(64, 1)
        && !(midair with { Arrival = null }).CanLandForPickup(64, 1)
        && !(midair with { SourceClass = "trigger_once" }).CanLandForPickup(64, 1),
    "pickup landing never relaxes other marker types or manual edits"
);
var winGoal = new ZombieFinish(0, 0, 0);
Check(new FinishSample(1, 80, 0, 0).Entered(winGoal, new(.5f, 180, 0, 0)), "count walking into win area");
Check(
    !new FinishSample(1, 0, 0, 0).Entered(winGoal, new(.5f, 1400, 0, 0)),
    "ignore teleport directly into finish"
);
Check(
    !winGoal.Contains(0, 0, -80) && !winGoal.Contains(130, 0, 0),
    "exclude lower deck and outside win radius"
);
var lever = CtStep.Button(386.43f, -5519.47f, 1698, 346.03f, -5535.10f, 1733.21f);
Check(
    lever.Action == "USE"
        && lever.Pitch is > 32 and < 35
        && lever.Yaw is > -160 and < -158
        && lever.MatchesButton(346, -5536, 1718)
        && !lever.MatchesButton(400, -5536, 1718),
    "CT lever Moria facing and repeat selection"
);
Check(
    !CtStep.CanStartRecording(true) && !CtStep.CanStartRecording(null) && CtStep.CanStartRecording(false),
    "CT recorder waits through warmup and unavailable rules for a live round"
);
var sample = new CtStep(10, 20, 30, 0, 90, "TOUCH", 0, Arrival: 15.625f, SourceIndex: 42);
Check(
    sample.Due(100, 110, 0, 0, 0) == 115.625f && sample.DuplicateOf(sample with { Arrival = 15.7f }),
    "recording uses absolute round time and coalesces touch/trigger"
);
Check(
    !sample.DuplicateOf(sample with { SourceIndex = 43 })
        && !sample.DuplicateOf(sample with { Arrival = 16 })
        && !(sample with { Arrival = float.NaN }).Valid,
    "distinct triggers and repeat arrivals survive"
);
var unlabeled = sample with { SourceClass = "trigger_once" };
Check(CtLabels.Title(unlabeled) == "trigger_once #42", "technical fallback keeps the entity index");
var labelSteps = new List<CtStep> { unlabeled };
CtLabels.Annotate(labelSteps, 16, "[All Chat][Console (0)]: ***GATE OPENING IN 10 SECONDS***");
Check(
    CtLabels.Title(labelSteps[0]) == "Gate opening in 10 seconds" && labelSteps[0].Arrival == sample.Arrival,
    "map announcement labels a nearby trigger without changing timing"
);
Check(
    CtLabels.Announcement("[All Chat][Player (1)]: [All Chat][Console (0)]: hi") == null
        && CtLabels.Announcement("[All Chat][Console (0)]: ***5***") == null,
    "ignore chat and countdown noise"
);
Check(
    CtLabels.Title(CtLabels.Describe(unlabeled, "NUKE IN 10 SECONDS")).StartsWith("Review ending"),
    "flag possible ending"
);
Check(
    CtLabels.Title(unlabeled with { Action = "PICKUP", SourceName = "weapon_ak47" }) == "Pick up ak47"
        && CtLabels.Clock(sample with { Arrival = 68.625f }) == "1:08.63",
    "readable item and time"
);
var ambiguous = new List<CtStep> { unlabeled, unlabeled with { Arrival = 16 } };
CtLabels.Annotate(ambiguous, 16.1f, "[All Chat][Console (0)]: door opens");
CtLabels.Annotate(ambiguous, 20, "[All Chat][Console (0)]: train leaves");
Check(ambiguous.All(x => x.Purpose == null), "do not assign ambiguous or late announcements");
var ctDraft = new[] { sample, sample with { Arrival = 20 }, sample with { Arrival = 42 } };
var shortened = CtStep.EditMarker(ctDraft, ctDraft, 1, true);
Check(
    shortened.SequenceEqual(new[] { ctDraft[0], ctDraft[2] }) && ctDraft.Length == 3,
    "CT editor deletes one draft step without changing arrival times or source"
);
Check(
    CtStep.EditMarker(ctDraft, ctDraft, 1, false)[1] == (ctDraft[1] with { Action = "PICKUP" }),
    "CT editor cycles action and preserves timing"
);
Check(
    CtStep.EditMarker(new[] { sample }, new[] { sample }, 0, true).Count == 0,
    "CT editor deletes last marker"
);
bool staleCt = false;
try
{
    CtStep.EditMarker(shortened, ctDraft, 1, true);
}
catch (InvalidOperationException)
{
    staleCt = true;
}
Check(staleCt, "CT editor rejects stale selection after renumbering");
var ctTest = new CtStep(300, 400, 0, 0, 0, "TOUCH", 1.25f);
Check(
    ctTest.Valid && ctTest.SecondsFrom(0, 0, 0) == 3.25f && !(ctTest with { Delay = -1 }).Valid,
    "CT marker travel and delay"
);
Check(
    CtStep.Next("TOUCH") == "PICKUP"
        && CtStep.Next("PICKUP") == "USE"
        && CtStep.Next("USE") == "HOLD"
        && CtStep.Next("HOLD") == "TOUCH",
    "CT marker cycle"
);
WaypointReviewTests.Run(Check);
BotRespawnTests.Run(Check);
LadderPlacementMarkerTests.Run(Check);
BulletDamageTests.Run(Check);
RouteSnapshotTests.Run(Check);
InsertionDeletionTests.Run(Check);
Check(!state.Enabled(1, true, false), "off by default");
state.Set(1, true);
Check(state.Enabled(1, true, false), "session opt-in");
Check(!state.Enabled(2, true, false), "does not grant another player immunity");
Check(!state.Enabled(1, false, false), "permission removal revokes active immunity");
state.ResetMap();
Check(!state.Enabled(1, true, false), "map restores OFF default");
Check(state.Enabled(1, true, true), "explicit admin default ON");
state.Set(1, false);
Check(!state.Enabled(1, true, true), "temporary OFF overrides ON default");
state.ResetMap();
Check(state.Enabled(1, true, true), "map restores configured ON default");
Check(!state.Enabled(1, false, true), "ON default never bypasses eligibility");

if (args.Length == 2)
{
    var symbols = ElfSymbols.Read(File.ReadAllBytes(args[0]));
    using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(args[1]));
    foreach (var fn in json.RootElement.GetProperty("functions").EnumerateObject())
    {
        var symbol = fn.Value.GetProperty("symbol").GetString()!;
        Check(
            symbols[symbol] == fn.Value.GetProperty("offset").GetInt64(),
            "ELF resolves " + fn.Name + " independently of reference fingerprint"
        );
    }
}
try
{
    ElfSymbols.Read(new byte[64]);
    throw new Exception("Invalid ELF accepted");
}
catch (InvalidDataException)
{
    Console.WriteLine("PASS invalid ELF rejected");
}
var guard = new DebugWinGuard();
Check(!guard.IsActive, "normal gameplay win checks enabled");
guard.Run(() =>
{
    Check(guard.IsActive, "debug conversion owns win guard");
    guard.Run(() => Check(guard.IsActive, "nested conversion retains guard"));
    Check(guard.IsActive, "nested exit preserves outer guard");
});
Check(!guard.IsActive, "conversion exit restores normal win checks");
try
{
    guard.Run(() => throw new InvalidOperationException("test"));
}
catch (InvalidOperationException) { }
Check(!guard.IsActive, "exception restores normal win checks");

Check(
    InitialInfectionPlan.HumanSlots(2, 3, 7, 1, 1) == 0,
    "two players and three bots reserve first infection for bots"
);
Check(InitialInfectionPlan.HumanSlots(1, 1, 7, 1, 2) == 0, "one zombie bot fills one infection slot");
Check(InitialInfectionPlan.HumanSlots(3, 1, 7, 2, 2) == 1, "two required: one bot and one human");
Check(InitialInfectionPlan.HumanSlots(3, 2, 7, 2, 2) == 0, "two bots fill both infection slots");
Check(InitialInfectionPlan.HumanSlots(20, 1, 7, 1, 2) == 2, "ratio-derived quota subtracts existing bot");
Check(InitialInfectionPlan.HumanSlots(1, 1, 7, 3, 2) == 1, "human remainder limited to eligible humans");
Check(InitialInfectionPlan.HumanSlots(1, 1, 7, 2, 3) == 0, "minimum population still applies");

// Exercise the same graph as live bots, including a branch where file order is wrong.
var linearGraph = new Nvm.Routes.RouteGraph(
    Enumerable.Range(0, 4).Select(n => new Nvm.Routes.GraphPoint(n * 200, 0, 0)).ToArray(),
    new[] { new[] { 0, 1, 2, 3 } }
);
var cursor = new Nvm.Routes.GraphCursor(linearGraph, 0);
cursor.Observe(0, 0, 0, 50, 32, 40);
Check(
    cursor.Observe(200, 0, 0, 50, 32, 40) is { Backward: false } && cursor.Stage == 2,
    "route advances at reached point"
);
cursor.Observe(400, 0, 0, 50, 32, 40);
Check(cursor.Stage == 3, "route reaches later point");
Check(
    cursor.Observe(200, 0, 0, 50, 32, 40) is { Backward: true } && cursor.Stage == 2,
    "return to earlier point resets forward cursor"
);
Check(
    cursor.Observe(200, 0, 0, 50, 32, 40) == null && cursor.Stage == 2,
    "remaining near prior point does not repeatedly rewind"
);
Check(
    cursor.Observe(600, 0, 0, 50, 32, 40) is { Completed: true } && cursor.Finished,
    "later forward point still skips intermediate points"
);
Check(
    cursor.Observe(400, 0, 0, 50, 32, 40) is { Backward: true } && !cursor.Finished && cursor.Stage == 3,
    "completed route resumes after falling back to earlier point"
);
var heightCursor = new Nvm.Routes.GraphCursor(linearGraph, 1);
Check(
    heightCursor.Observe(200, 0, -200, 50, 32, 40) == null && heightCursor.Stage == 1,
    "pool below waypoint does not falsely count as arrival"
);
Check(!heightCursor.RecoverAt(-1), "negative node cannot become a recovery target");
Check(!heightCursor.RecoverAt(4), "out of range node cannot become a recovery target");
Check(
    heightCursor.RecoverAt(0) && heightCursor.TargetIndex == 0,
    "explicit recovery targets the selected ancestor"
);
Check(
    heightCursor.Observe(0, 0, 0, 50, 32, 40) != null && heightCursor.RecoveryAnchor == -1,
    "arrival clears recovery"
);
var reordered = new Nvm.Routes.RouteGraph(linearGraph.Points, new[] { new[] { 0, 3, 1 }, new[] { 2, 1 } });
var splitCursor = new Nvm.Routes.GraphCursor(reordered, 0);
splitCursor.Observe(0, 0, 0, 50, 32, 40);
Check(splitCursor.TargetIndex == 3, "graph follows the authored link rather than storage order");
Check(!splitCursor.RecoverAt(2), "a disconnected approach is not a rewind target");

foreach (
    var (humans, expected) in new[] { (0, 0), (1, 1), (2, 1), (3, 2), (7, 6), (13, 12), (14, 13), (64, 63) }
)
    Check(
        AutoBotPopulation.DesiredBots(humans) == expected,
        $"auto bots: {humans} humans -> {expected} bots"
    );
for (int humans = 0; humans <= 64; humans++)
{
    int bots = AutoBotPopulation.DesiredBots(humans);
    Check(bots == (humans == 0 ? 0 : Math.Max(1, humans - 1)), $"uncapped auto bot formula at {humans}");
}
Check(
    AutoBotPopulation.WithManual(1, 0, offset: 1, adjustment: -1) == 1,
    "menu removes one of two automatic bots"
);
Check(AutoBotPopulation.WithManual(1, 0, adjustment: -1) == 0, "menu can remove the minimum bot");
Check(AutoBotPopulation.WithManual(3, 0, adjustment: -1) == 1, "menu adjustment keeps automatic scaling");
Check(AutoBotPopulation.WithManual(1, 0, adjustment: 1) == 2, "menu adds one above the minimum");
Check(
    AutoBotPopulation.WithManual(1, 1, maximum: 1, adjustment: 1) == 2,
    "menu respects cap and manual extras"
);
Check(
    AutoBotPopulation.WithManual(2, 0, totalLimit: 3, adjustment: 1) == 1,
    "menu respects total population cap"
);
Check(AutoBotPopulation.WithManual(0, 0, adjustment: 1) == 0, "menu never adds unattended bots");
Check(AutoBotPopulation.DesiredBots(-1) == 0, "negative population cannot spawn bots");

Check(AutoBotPopulation.Enabled(true, false, 1, null), "one route point enables auto bots");
Check(!AutoBotPopulation.Enabled(true, true, 0, null), "empty route disables auto bots");
Check(AutoBotPopulation.Enabled(true, false, 0, true), "manual enable overrides empty route");
Check(!AutoBotPopulation.Enabled(true, true, 5, false), "manual disable overrides populated route");
Check(!AutoBotPopulation.Enabled(false, false, 5, null), "configured false overrides route default");
Check(AutoBotPopulation.Enabled(false, true, 0, null), "configured true enables empty route");
var arrow = RouteArrow.Lines(0, 0, 0, 100, 0, 0);
Check(
    arrow.Length == 2 && arrow.All(l => l.X2 == 18 && l.Y2 == 0 && l.X1 == -18 && l.Z == 12),
    "V tip points forward along X"
);
Check(arrow[0].Y1 == -arrow[1].Y1, "V arms are symmetric");
var north = RouteArrow.Lines(0, 0, 0, 0, 100, 0);
Check(north.All(l => l.X2 == 0 && l.Y2 == 18), "V tip points forward along Y");
var fallback = RouteArrow.Lines(0, 0, 0, 0, 0, float.NaN);
Check(
    fallback.All(l => float.IsFinite(l.X1) && float.IsFinite(l.Y1) && l.X2 == 18),
    "duplicate or vertical points have finite fallback"
);
Check(RouteArrow.Lines(0, 0, 0, null, null, 0).Length == 2, "terminal point has X marker");

var gp = new[]
{
    new Nvm.Routes.GraphPoint(0, 0, 0),
    new Nvm.Routes.GraphPoint(200, 0, 0),
    new Nvm.Routes.GraphPoint(400, 200, 0),
    new Nvm.Routes.GraphPoint(400, -200, 0),
    new Nvm.Routes.GraphPoint(600, 0, 0),
    new Nvm.Routes.GraphPoint(800, 0, 0),
};
var gr = new Nvm.Routes.RouteGraph(gp, new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 3, 4 } });
Check(
    gr.Next[1].SequenceEqual(new[] { 2, 3 }) && gr.Next[4].SequenceEqual(new[] { 5 }),
    "split and merge preserve directed edges"
);
Check(gr.Percent[1].SequenceEqual(new[] { 50d, 50d }), "two exits default 50/50");
Check(gr.Nearest(400, -190, 0) == 3, "spawn selects nearest point across all routes");
var gc = new Nvm.Routes.GraphCursor(gr, 1, () => .49999);
gc.Observe(200, 0, 0, 20, 20, 20);
Check(gc.Stage == 2, "first half chooses first branch");
Check(gc.Observe(200, 0, 0, 20, 20, 20) == null && gc.Stage == 2, "remaining at junction does not reroll");
var gc2 = new Nvm.Routes.GraphCursor(gr, 1, () => .5);
gc2.Observe(200, 0, 0, 20, 20, 20);
Check(gc2.Stage == 3, "second half chooses second branch");
gc2.Observe(400, -200, 0, 20, 20, 20);
Check(gc2.Stage == 4, "branch reaches merge");
gc2.Observe(600, 0, 0, 20, 20, 20);
Check(gc2.Stage == 5, "merged bot follows other route onward");
gc2.Observe(800, 0, 0, 20, 20, 20);
Check(gc2.Finished, "terminal node completes route");
var weighted = new Nvm.Routes.RouteGraph(
    gp,
    new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 3, 4 } },
    new[] { (1, 2, 1d), (1, 3, 99d) }
);
int rare = 0;
for (int roll = 0; roll < 10000; roll++)
{
    double value = roll / 10000d;
    var c = new Nvm.Routes.GraphCursor(weighted, 1, () => value);
    c.Observe(200, 0, 0, 20, 20, 20);
    if (c.Stage == 2)
        rare++;
}
Check(rare == 100, "1 percent branch occupies exactly one percent of roll range");
var redistribute = Nvm.Routes.GraphCursor.Redistribute(new[] { 50d, 50d }, 0, 1);
Check(redistribute.SequenceEqual(new[] { 1d, 99d }), "setting one percent gives other exit 99 percent");
var three = Nvm.Routes.GraphCursor.Redistribute(new[] { 100d / 3, 100d / 3, 100d / 3 }, 1, 1);
Check(
    Math.Abs(three.Sum() - 100) < .00001 && three[1] == 1 && three.All(v => v >= 1),
    "three-way weights remain normalized with one percent floor"
);
var maximum = Nvm.Routes.GraphCursor.Redistribute(new[] { 30d, 30d, 40d }, 0, 98);
Check(maximum.SequenceEqual(new[] { 98d, 1d, 1d }), "maximum leaves one percent for other exits");
bool badWeights = false;
try
{
    new Nvm.Routes.RouteGraph(
        gp,
        new[] { new[] { 0, 1, 2 }, new[] { 1, 3 } },
        new[] { (1, 2, 1d), (1, 3, 98d) }
    );
}
catch (InvalidOperationException)
{
    badWeights = true;
}
Check(badWeights, "invalid percentage total rejected");
bool badReference = false;
try
{
    new Nvm.Routes.RouteGraph(gp, new[] { new[] { 0, 99 } });
}
catch (InvalidOperationException)
{
    badReference = true;
}
Check(badReference, "dangling merge rejected");
var loop = new Nvm.Routes.RouteGraph(gp, new[] { new[] { 0, 1, 2, 0 } });
var loopCursor = new Nvm.Routes.GraphCursor(loop, 0, () => 0);
loopCursor.Observe(0, 0, 0, 20, 20, 20);
loopCursor.Observe(200, 0, 0, 20, 20, 20);
loopCursor.Observe(400, 200, 0, 20, 20, 20);
Check(!loopCursor.Finished && loopCursor.Stage == 0, "route loops remain traversable");
var rejoin = new Nvm.Routes.GraphCursor(gr, 0);
rejoin.Observe(0, 0, 0, 20, 20, 20);
rejoin.Observe(600, 0, 0, 20, 20, 20);
Check(rejoin.Stage == 5, "pursuit can rejoin a later shared point");
var vertical = new Nvm.Routes.GraphCursor(gr, 0);
Check(vertical.Observe(0, 0, -200, 20, 20, 20) == null, "point on different floor is not reached");
string legacy =
    "{\"version\":1,\"map\":\"test\",\"points\":[{\"x\":0,\"y\":0,\"z\":0},{\"x\":200,\"y\":0,\"z\":0}]}";
Check(
    Nvm.Routes.RouteGraph.Parse(legacy, "test").Next[0].SequenceEqual(new[] { 1 }),
    "legacy route loads unchanged"
);
string v2 =
    "{\"version\":2,\"map\":\"test\",\"points\":[{\"x\":0,\"y\":0,\"z\":0},{\"x\":200,\"y\":0,\"z\":0},{\"x\":0,\"y\":200,\"z\":0}],\"routes\":[{\"id\":\"main\",\"points\":[0,1]},{\"id\":\"branch\",\"points\":[0,2]}],\"weights\":[{\"from\":0,\"to\":1,\"percent\":1},{\"from\":0,\"to\":2,\"percent\":99}]}";
Check(
    Nvm.Routes.RouteGraph.Parse(v2, "test").Percent[0].SequenceEqual(new[] { 1d, 99d }),
    "version two graph and weights round trip"
);

bool missingCoordinateRejected = false;
try
{
    Nvm.Routes.RouteGraph.Parse(legacy.Replace("\"x\":0,", ""), "test");
}
catch (System.Text.Json.JsonException)
{
    missingCoordinateRejected = true;
}
Check(missingCoordinateRejected, "missing coordinates cannot silently turn into origin points");

var straightDelete = new Nvm.Routes.RouteGraph(gp, new[] { new[] { 0, 1, 2 } });
var straightPlan = Nvm.Routes.RouteDeletion.Plan(straightDelete, new[] { new[] { 0, 1, 2 } }, 1);
Check(
    straightPlan.Routes[0].SequenceEqual(new[] { 0, 1 }) && straightPlan.Connections.Length == 0,
    "delete middle point reconnects route without extra paths"
);
var forkRoutes = new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 3, 4 } };
var forkDelete = Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 1);
var contracted = new Nvm.Routes.RouteGraph(
    forkDelete.KeptPoints.Select(i => gp[i]).ToArray(),
    forkDelete.Routes.Concat(forkDelete.Connections)
);
Check(
    contracted.Next[0].SequenceEqual(new[] { 1, 2 }),
    "delete shared split preserves every outgoing direction"
);
Check(forkDelete.ChangedSources.SequenceEqual(new[] { 0 }), "only changed predecessor weights reset");
var mergeDelete = Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 4);
var mergeGraph = new Nvm.Routes.RouteGraph(
    mergeDelete.KeptPoints.Select(i => gp[i]).ToArray(),
    mergeDelete.Routes.Concat(mergeDelete.Connections)
);
Check(
    mergeGraph.Next[2].SequenceEqual(new[] { 4 }) && mergeGraph.Next[3].SequenceEqual(new[] { 4 }),
    "delete shared merge reconnects both incoming routes"
);
var detachedMerge = Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 4, new[] { false, true });
var detachedGraph = new Nvm.Routes.RouteGraph(
    detachedMerge.KeptPoints.Select(i => gp[i]).ToArray(),
    detachedMerge.Routes.Concat(detachedMerge.Connections)
);
Check(
    detachedGraph.Next[2].SequenceEqual(new[] { 4 })
        && detachedGraph.Next[3].Length == 0
        && detachedMerge.Connections.Length == 0,
    "closed branch ends when its merge into a through path is deleted"
);
Check(
    Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 4, new[] { true, false }).Connections.Length == 1,
    "open incoming fragment retains original continuation"
);
Check(
    Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 1, new[] { true, true }).Connections.Length
        == forkDelete.Connections.Length,
    "closed split still uses original contraction"
);
var junctionRoutes = new[] { new[] { 0, 1, 2 }, new[] { 3, 1, 4, 5 } };
var junctionGraph = new Nvm.Routes.RouteGraph(gp, junctionRoutes);
var junctionPlan = Nvm.Routes.RouteDeletion.Plan(junctionGraph, junctionRoutes, 1);
var bypassGraph = new Nvm.Routes.RouteGraph(
    junctionPlan.KeptPoints.Select(i => gp[i]).ToArray(),
    junctionPlan.Routes.Concat(junctionPlan.Connections)
);
Check(
    bypassGraph.Next[0].SequenceEqual(new[] { 1, 3 }) && bypassGraph.Next[2].SequenceEqual(new[] { 1, 3 }),
    "delete shared junction preserves cross-route combinations"
);
var repeatedPlan = Nvm.Routes.RouteDeletion.Plan(loop, new[] { new[] { 0, 1, 2, 0 } }, 1);
Check(repeatedPlan.Routes[0].SequenceEqual(new[] { 0, 1, 0 }), "delete point preserves remaining loop");
var selfLoop = new Nvm.Routes.RouteGraph(gp, new[] { new[] { 0, 1, 0 } });
var selfPlan = Nvm.Routes.RouteDeletion.Plan(selfLoop, new[] { new[] { 0, 1, 0 } }, 1);
Check(selfPlan.Routes[0].SequenceEqual(new[] { 0 }), "delete removes collapsed self-links");
var startPlan = Nvm.Routes.RouteDeletion.Plan(straightDelete, new[] { new[] { 0, 1, 2 } }, 0);
Check(startPlan.Routes[0].SequenceEqual(new[] { 0, 1 }), "delete first point preserves remaining route");
var endPlan = Nvm.Routes.RouteDeletion.Plan(straightDelete, new[] { new[] { 0, 1, 2 } }, 2);
Check(endPlan.Routes[0].SequenceEqual(new[] { 0, 1 }), "delete final point preserves remaining route");
var singleGraph = new Nvm.Routes.RouteGraph(new[] { gp[0] }, new[] { new[] { 0 } });
var singlePlan = Nvm.Routes.RouteDeletion.Plan(singleGraph, new[] { new[] { 0 } }, 0);
Check(
    singlePlan.KeptPoints.Length == 0 && singlePlan.Routes[0].Length == 0,
    "delete last point yields valid empty graph"
);
bool badDelete = false;
try
{
    Nvm.Routes.RouteDeletion.Plan(gr, forkRoutes, 99);
}
catch (ArgumentOutOfRangeException)
{
    badDelete = true;
}
Check(badDelete, "invalid delete leaves source graph unchanged");
Check(
    gr.Points.Length == 6 && forkRoutes[0].SequenceEqual(new[] { 0, 1, 2, 4, 5 }),
    "deletion planning never mutates source route snapshots"
);

var storageRoot = System.Text.Json.Nodes.JsonNode.Parse(v2)!.AsObject();
storageRoot["routes"]!
    .AsArray()
    .Add(System.Text.Json.Nodes.JsonNode.Parse("{\"id\":\"unused\",\"points\":[],\"closed\":false}"));
string withEmpty = storageRoot.ToJsonString();
string normalized = Nvm.Routes.RouteDraftStorage.Normalize(withEmpty, "test");
var stored = System.Text.Json.Nodes.JsonNode.Parse(normalized)!;
Check(stored["routes"]!.AsArray().Count == 2, "storage drops zero-point routes");
Check(
    System.Text.Json.Nodes.JsonNode.DeepEquals(stored["points"], storageRoot["points"])
        && System.Text.Json.Nodes.JsonNode.DeepEquals(stored["weights"], storageRoot["weights"]),
    "empty-route cleanup preserves points and percentages"
);
Check(
    Nvm.Routes.RouteDraftStorage.Normalize(normalized, "test") == normalized,
    "empty-route normalization is idempotent"
);
string emptyDraft =
    "{\"version\":2,\"map\":\"test\",\"points\":[],\"routes\":[{\"id\":\"empty1\",\"points\":[]},{\"id\":\"empty2\",\"points\":[]}],\"weights\":[]}";
var emptyStored = System.Text.Json.Nodes.JsonNode.Parse(
    Nvm.Routes.RouteDraftStorage.Normalize(emptyDraft, "test")
)!;
Check(emptyStored["routes"]!.AsArray().Count == 0, "removing final points leaves no saved routes");
string onePoint =
    "{\"version\":2,\"map\":\"test\",\"points\":[{\"x\":0,\"y\":0,\"z\":0}],\"routes\":[{\"id\":\"first\",\"points\":[0]}],\"weights\":[]}";
Check(
    System.Text.Json.Nodes.JsonNode.Parse(Nvm.Routes.RouteDraftStorage.Normalize(onePoint, "test"))![
        "routes"
    ]!
        .AsArray()
        .Count == 1,
    "one-point routes are saved"
);
string storageDirectory = Path.Combine(Path.GetTempPath(), "zr-storage-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(storageDirectory);
try
{
    string file = Path.Combine(storageDirectory, "test.draft.json");
    Nvm.Routes.RouteDraftStorage.Save(file, onePoint, "test");
    var first = Nvm.Routes.RouteGraph.Parse(File.ReadAllText(file), "test");
    Check(
        first.Points.Length == 1 && first.Next[0].Length == 0 && !File.Exists(file + ".tmp"),
        "first waypoint on an unseen map persists as a one-point route"
    );
    Nvm.Routes.RouteDraftStorage.Save(file, withEmpty, "test");
    Check(
        System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["routes"]!.AsArray().Count == 2
            && !File.Exists(file + ".tmp"),
        "atomic save persists only nonempty routes"
    );
    string beforeInvalid = File.ReadAllText(file);
    bool refused = false;
    try
    {
        Nvm.Routes.RouteDraftStorage.Save(file, withEmpty, "wrong-map");
    }
    catch (InvalidOperationException)
    {
        refused = true;
    }
    Check(
        refused && File.ReadAllText(file) == beforeInvalid && !File.Exists(file + ".tmp"),
        "invalid save preserves existing route file"
    );
    Nvm.Routes.RouteDraftStorage.Save(file, emptyDraft, "test");
    Check(
        System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["routes"]!.AsArray().Count == 0,
        "saving last-point removal removes empty routes on disk"
    );
}
finally
{
    Directory.Delete(storageDirectory, true);
}

Check(
    BotNav.ObstacleKnifePulse.CanStart(0, -100, "weapon_knife"),
    "confirmed obstacle may schedule first knife swing"
);
Check(
    !BotNav.ObstacleKnifePulse.CanStart(5.99f, 0, "weapon_knife"),
    "obstacle knife swing waits six seconds"
);
Check(
    BotNav.ObstacleKnifePulse.CanStart(6, 0, "weapon_knife_t"),
    "obstacle knife swing allowed after cooldown"
);
Check(!BotNav.ObstacleKnifePulse.CanStart(10, 0, "weapon_ak47"), "obstacle recovery never triggers gunfire");
Check(!BotNav.ObstacleKnifePulse.CanStart(10, 0, null), "missing active weapon cannot trigger attack");
Check(
    BotNav.ObstacleKnifePulse.IsKnife("weapon_bayonet")
        && BotNav.ObstacleKnifePulse.IsKnife("weapon_knife_karambit"),
    "knife variants supported"
);
Check(!BotNav.ObstacleKnifePulse.Hold(.9f, 1), "knife pulse does not press attack before scheduled time");
Check(
    BotNav.ObstacleKnifePulse.Hold(1, 1) && BotNav.ObstacleKnifePulse.Hold(1.1f, 1),
    "knife attack held briefly during forward recovery"
);
Check(!BotNav.ObstacleKnifePulse.Hold(1.21f, 1), "knife attack releases after pulse window");
Check(
    !BotNav.ObstacleKnifePulse.CanStart(float.NaN, 0, "weapon_knife")
        && !BotNav.ObstacleKnifePulse.Hold(float.NaN, 1),
    "invalid timing does not hold attack"
);

Nvm.Routes.PlacementSupport PlacementFloor(
    Nvm.Routes.PlacementPoint start,
    Nvm.Routes.PlacementPoint end,
    float height,
    float normal = 1
) => new(height <= start.Z && height >= end.Z, false, new(start.X, start.Y, height), normal);
Nvm.Routes.PlacementResult SampleFloor(float aimed, float supported) =>
    Nvm.Routes.RoutePlacementSearch.Find(
        new(0, 0, aimed),
        p => p.Z > supported,
        (a, b) => PlacementFloor(a, b, supported),
        p => true
    );
Check(
    SampleFloor(0, 0) is { Success: true, Position.Z: 2 },
    "flat ground keeps original two-unit placement margin"
);
foreach (
    var (aimed, supported) in new[]
    {
        (371.80f, 377.67f),
        (380.29f, 387.62f),
        (604f, 609.96f),
        (229.91f, 239.09f),
        (324.29f, 332.94f),
        (570.50f, 584.50f),
        (598.28f, 602.28f),
        (270.97f, 282.44f),
    }
)
{
    var placed = SampleFloor(aimed, supported);
    Check(
        placed.Success && Math.Abs(placed.Position.Z - supported - 2) < .01f,
        $"recorded Moria support {aimed} -> {supported}"
    );
}
var slopePlace = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.Z > .4f * p.X + .2f * p.Y + 9.6f,
    (a, b) => PlacementFloor(a, b, .4f * a.X + .2f * a.Y + 9.6f, .87f),
    p => true
);
Check(
    slopePlace.Success && Math.Abs(slopePlace.Position.Z - 11.6f) < .01f,
    "sloped floor uses highest ground under full standing hull"
);
var lowCeiling = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.Z > 0 && p.Z + 72 <= 75,
    (a, b) => PlacementFloor(a, b, 0),
    p => true
);
Check(
    lowCeiling.Success && lowCeiling.Position.Z == 2,
    "valid low ceiling does not require full maximum lift"
);
var tooLow = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.Z > 10 && p.Z + 72 <= 80,
    (a, b) => PlacementFloor(a, b, 10),
    p => true
);
Check(!tooLow.Success, "standing-height clearance is never relaxed under low ceilings");
var blockedPlace = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => false,
    (a, b) => PlacementFloor(a, b, 0),
    p => true
);
Check(
    !blockedPlace.Success && blockedPlace.Probes <= 119,
    "fully blocked placement terminates within fixed search bounds"
);
var noSupport = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => true,
    (a, b) => new(false, false, b, 1),
    p => true
);
Check(!noSupport.Success, "clear air without supporting ground is rejected");
var embeddedSupport = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => true,
    (a, b) => new(true, true, new(a.X, a.Y, 0), 1),
    p => true
);
Check(!embeddedSupport.Success, "embedded downward sweep cannot be accepted");
var steepSupport = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => true,
    (a, b) => PlacementFloor(a, b, 0, .4f),
    p => true
);
Check(!steepSupport.Success, "nonwalkable support is rejected");
var besideWall = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.X >= 7.9f && p.Z > 0,
    (a, b) => PlacementFloor(a, b, 0),
    p => true
);
Check(
    besideWall.Success && besideWall.Position.X == 8 && besideWall.Position.Y == 0,
    "small sideways adjustment can clear a nearby obstruction"
);
var throughWall = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.X >= 7.9f && p.Z > 0,
    (a, b) => PlacementFloor(a, b, 0),
    p => false
);
Check(!throughWall.Success, "sideways search cannot place through occluding walls");
var tooFar = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => p.X > 20 && p.Z > 0,
    (a, b) => PlacementFloor(a, b, 0),
    p => true
);
Check(!tooFar.Success, "placement never moves more than sixteen units sideways");
Check(!SampleFloor(0, 40).Success, "placement cannot jump onto a distant upper surface");
var beyondDrop = Nvm.Routes.RoutePlacementSearch.Find(
    new(0, 0, 0),
    p => true,
    (a, b) => new(true, false, new(a.X, a.Y, -30), 1),
    p => true
);
Check(!beyondDrop.Success, "placement cannot drop to a distant lower floor");
Check(!SampleFloor(float.NaN, 0).Success, "invalid placement coordinates are rejected");

var selectedA = Nvm.Routes.RouteMarkerSelection.Edges(new[] { 0, 1, 2, 4, 5 }, gr.Next);
var selectedB = Nvm.Routes.RouteMarkerSelection.Edges(new[] { 1, 3, 4 }, gr.Next);
Check(
    selectedA.Contains(new(1, 2)) && !selectedA.Contains(new(1, 3)),
    "selected route highlights only its junction direction"
);
Check(
    selectedB.Contains(new(1, 3)) && !selectedB.Contains(new(1, 2)),
    "another admin can highlight a different route independently"
);
Check(
    selectedA.Contains(new(5, -1)) && !selectedB.Contains(new(4, -1)),
    "terminal marker belongs only to a selected terminal node"
);
var sharedSelected = Nvm.Routes.RouteMarkerSelection.Edges(new[] { 2, 4, 5 }, gr.Next);
Check(
    sharedSelected.Contains(new(2, 4)) && selectedA.Contains(new(2, 4)),
    "shared selected segments are active for both editors"
);
Check(
    Nvm.Routes.RouteMarkerSelection.Edges(Array.Empty<int>(), gr.Next).Count == 0,
    "pending route has no falsely highlighted directions"
);
Check(
    !Nvm.Routes.RouteMarkerSelection.Visible(false, false, false)
        && !Nvm.Routes.RouteMarkerSelection.Visible(false, true, true),
    "route marker overlays remain hidden from nonviewers"
);
Check(
    Nvm.Routes.RouteMarkerSelection.Visible(true, true, true)
        && !Nvm.Routes.RouteMarkerSelection.Visible(true, true, false),
    "selected segments transmit green overlay only"
);
Check(
    Nvm.Routes.RouteMarkerSelection.Visible(true, false, false)
        && !Nvm.Routes.RouteMarkerSelection.Visible(true, false, true),
    "unselected segments transmit blue overlay only"
);

Check(
    Nvm.Routes.RouteCameraSelection.Choose(true, true, false, false) == Nvm.Routes.RouteCameraMode.Live,
    "controlled alive pawn supplies normal route camera"
);
Check(
    Nvm.Routes.RouteCameraSelection.Choose(false, false, true, true) == Nvm.Routes.RouteCameraMode.FreeFly,
    "controlled roaming observer supplies spectator camera"
);
Check(
    Nvm.Routes.RouteCameraSelection.Choose(true, true, true, true) == Nvm.Routes.RouteCameraMode.FreeFly,
    "observer camera takes precedence over stale alive pawn"
);
Check(
    Nvm.Routes.RouteCameraSelection.Choose(true, true, true, false) == Nvm.Routes.RouteCameraMode.Unavailable,
    "follow camera cannot fall back to stale player viewpoint"
);
Check(
    Nvm.Routes.RouteCameraSelection.Choose(true, false, false, false)
        == Nvm.Routes.RouteCameraMode.Unavailable,
    "dead pawn cannot supply a live placement camera"
);
Check(
    Nvm.Routes.RouteCameraSelection.Choose(false, false, false, true)
        == Nvm.Routes.RouteCameraMode.Unavailable,
    "uncontrolled observer pawn cannot supply camera"
);

var insertionRoutes = new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 3, 4 } };
var insertedPlan = Nvm.Routes.RouteInsertion.Plan(insertionRoutes, 0, 1, 6);
Check(
    insertedPlan.Routes[0].SequenceEqual(new[] { 0, 1, 6, 2, 4, 5 }),
    "insert point keeps original suffix connected"
);
Check(
    insertionRoutes[0].SequenceEqual(new[] { 0, 1, 2, 4, 5 }),
    "insertion does not mutate snapshot used for undo"
);
Check(
    insertedPlan.Routes[1].SequenceEqual(insertionRoutes[1]),
    "insertion leaves other route sequences unchanged"
);
var twiceInserted = Nvm.Routes.RouteInsertion.Plan(insertedPlan.Routes, 0, 2, 7);
Check(
    twiceInserted.Routes[0].SequenceEqual(new[] { 0, 1, 6, 7, 2, 4, 5 }),
    "successive insertions stay before original successor"
);
Check(
    !insertedPlan.OldEdgeRemains && insertedPlan.Previous == 1 && insertedPlan.Next == 2,
    "unshared original edge is replaced by inserted leg"
);
var sharedInsert = Nvm.Routes.RouteInsertion.Plan(
    new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 2, 3 } },
    0,
    1,
    6
);
Check(sharedInsert.OldEdgeRemains, "other route may retain shared original edge");
var repeatedInsert = Nvm.Routes.RouteInsertion.Plan(new[] { new[] { 0, 1, 2, 1, 3 } }, 0, 3, 4);
Check(
    repeatedInsert.Routes[0].SequenceEqual(new[] { 0, 1, 2, 1, 4, 3 }),
    "repeated point insertion uses selected occurrence"
);
var loopInsert = Nvm.Routes.RouteInsertion.Plan(new[] { new[] { 0, 1, 2, 0 } }, 0, 2, 3);
Check(loopInsert.Routes[0].SequenceEqual(new[] { 0, 1, 2, 3, 0 }), "insertion preserves loop closure");
bool noSuccessor = false;
try
{
    Nvm.Routes.RouteInsertion.Plan(insertionRoutes, 0, 4, 6);
}
catch (ArgumentException)
{
    noSuccessor = true;
}
Check(noSuccessor, "insertion rejects a terminal occurrence without successor");
bool sameNeighbor = false;
try
{
    Nvm.Routes.RouteInsertion.Plan(insertionRoutes, 0, 1, 2);
}
catch (ArgumentException)
{
    sameNeighbor = true;
}
Check(sameNeighbor, "insertion cannot create duplicate neighboring points");
var originalInsertWeights = new[] { (From: 1, To: 2, Percent: 1d), (From: 1, To: 3, Percent: 99d) };
var transferredWeights = Nvm.Routes.RouteInsertion.Weights(originalInsertWeights, insertedPlan, 6, false);
Check(
    transferredWeights.Any(w => w.From == 1 && w.To == 6 && w.Percent == 1)
        && transferredWeights.Any(w => w.From == 1 && w.To == 3 && w.Percent == 99),
    "insertion transfers one-percent choice to replacement leg"
);
var insertedGraph = new Nvm.Routes.RouteGraph(
    gp.Concat(new[] { new Nvm.Routes.GraphPoint(300, 100, 0) }).ToArray(),
    insertedPlan.Routes,
    transferredWeights
);
Check(insertedGraph.Next[6].SequenceEqual(new[] { 2 }), "inserted leg rejoins original successor");
Check(insertedGraph.Percent[1].Sum() == 100, "insertion keeps junction percentages normalized");
var resetSharedWeights = Nvm.Routes.RouteInsertion.Weights(
    originalInsertWeights.Concat(new[] { (From: 4, To: 5, Percent: 100d) }),
    sharedInsert,
    6,
    false
);
Check(
    !resetSharedWeights.Any(w => w.From == 1) && resetSharedWeights.Any(w => w.From == 4 && w.Percent == 100),
    "new choice beside shared edge resets only changed junction"
);
var duplicateEdgePlan = Nvm.Routes.RouteInsertion.Plan(
    new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 3, 4 } },
    0,
    1,
    3
);
var combinedWeights = Nvm.Routes.RouteInsertion.Weights(originalInsertWeights, duplicateEdgePlan, 3, false);
Check(
    combinedWeights.Count(w => w.From == 1) == 1 && combinedWeights.Single(w => w.From == 1).Percent == 100,
    "replacing edge with existing direction combines its probability"
);
var retainedEdgePlan = Nvm.Routes.RouteInsertion.Plan(
    new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 1, 2, 3 }, new[] { 1, 3 } },
    0,
    1,
    3
);
Check(
    retainedEdgePlan.OldEdgeRemains && retainedEdgePlan.NewEdgeExisted,
    "plan recognizes unchanged global outgoing choices"
);
Check(
    Nvm.Routes.RouteInsertion.Weights(originalInsertWeights, retainedEdgePlan, 3, true)
        .SequenceEqual(originalInsertWeights),
    "unchanged outgoing choices retain custom weights"
);
var expandedNodeWeights = Nvm.Routes.RouteInsertion.Weights(
    originalInsertWeights.Concat(new[] { (From: 3, To: 4, Percent: 100d) }),
    duplicateEdgePlan,
    3,
    false
);
Check(
    !expandedNodeWeights.Any(w => w.From == 3),
    "new continuation resets inserted existing node's changed exits"
);

var inferredUnique = Nvm.Routes.RouteInsertion.Candidates(insertionRoutes, 3);
Check(
    inferredUnique.Length == 1
        && inferredUnique[0].Route == 1
        && inferredUnique[0].After == 1
        && inferredUnique[0].Next == 4,
    "aimed unique point infers route without prior selection"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(insertionRoutes, 1).Length == 2,
    "shared junction offers matching route segments"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(insertionRoutes, 1, 0).Single().Route == 0,
    "matching active route resolves shared point preference"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(insertionRoutes, 0, 1).Single().Route == 0,
    "aiming at another route overrides nonmatching selection"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(insertionRoutes, 5).Length == 0,
    "terminal point cannot infer nonexistent successor"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(new[] { new[] { 0, 1, 2, 1, 3 } }, 1).Length == 2,
    "repeated occurrences offer explicit insertion segments"
);
Check(
    Nvm.Routes.RouteInsertion.Candidates(new[] { new[] { 0, 1 }, new[] { 1, 2 } }, 1, 0).Single().Route == 1,
    "merged endpoint infers continuing route when selected route ends there"
);
