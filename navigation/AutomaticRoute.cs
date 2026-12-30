using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed class AutomaticRoute
    {
        public readonly ObstacleRetry Retry = new();

        public void ResetLadder()
        {
            LadderActive = LadderAttached = LadderExiting = false;
        }

        public void Retarget(int target, float now)
        {
            Cursor = new GraphCursor(Graph, target);
            LastProgress = now;
            LastIssue = -100;
        }

        public float NextGapSearch,
            NextLowerApproach;
        public GapPlan? Passage;
        public HillRun? Hill;
        public TravelView View;
        public float LastViewAt = -100;
        public readonly DirectApproachWatch SwimStall = new();
        public Vector? BoxRunUp;
        public int BoxTakeoff = -1;
        public int RestTakeoff = -1;
        public float RestUntil;
        public float BoxRetryUntil,
            NextBoxRetry;
        public readonly DirectApproachWatch DirectApproach = new(),
            CrawlAlignmentWatch = new();
        public readonly PositionJumpWatch PositionWatch = new();
        public readonly FallLandingWatch FallWatch = new();
        public readonly FailedApproachWatch FailedApproach = new();
        public Vector? FailedApproachGoal;
        public int FailedApproachPoint = -1;
        public RouteGraph? JumpReanchorGraph;
        public bool JumpReanchorPending;
        public float LastCrawlAlignmentProbe = -100,
            CrawlAlignUntil;
        public int CrawlSideAttempt;
        public Vector? CrawlAlignmentGoal;
        public int CrawlAlignmentTarget = -1;
        public Vector? DropColumn;
        public float DropFloorZ,
            DropStarted,
            LastDropProbe = -100;

        public required bool[] Inclined;
        public bool NarrowLane;
        public float NextLevelProbe,
            NextLandingProbe,
            NextBypass,
            StackReleasedUntil,
            TakeoffApproachUntil,
            NextSwimRejoin;
        public required CCSPlayerController Bot;
        public required Vector[] Points;
        public required RouteGraph Graph;
        public int GroundTarget = -1;
        public float GroundBest = float.PositiveInfinity,
            GroundProgress,
            GroundRejoinAfter,
            LadderPeakZ;
        public GraphPoint[] Traversal => Graph.Points;
        public bool LadderActive,
            LadderAttached,
            LadderExiting;
        public float LastLadderMountProbe = -100,
            LastLadderExitProbe = -100,
            LadderExitStarted,
            LadderExitJumpAt = -100,
            LadderExitFloorZ,
            LadderExitSideX,
            LadderExitSideY,
            LadderExitStartX,
            LadderExitStartY;
        public bool LadderExitJumped;
        public int LadderDirection = 1;
        public float LadderYaw,
            LadderStarted,
            LadderRetryAfter,
            LadderExitYaw,
            LadderAimYaw,
            LastLadderAim;
        public required GraphCursor Cursor;
        public int Stage => Cursor.Stage;
        public bool Finished => Cursor.Finished;
        public float LastDeckLog = -100;
        public float LastVisible = -100,
            LastIssue,
            LastProgress;
        public bool Pursuing,
            RecoveryWaiting,
            SlowWalking,
            WaitingAtPoint;
        public int DockNode = -1;
        public float DockStarted,
            DockHeldUntil;
        public int WaitNode = -1;
        public float StackUntil;
        public float WaitProbeAt = -100;
        public uint RideGround;
        public float RideStarted;
        public float NextSegmentProbe,
            NextBoxProbe;
        public float OverheadAttackUntil;
        public float LipProbeAfter,
            LipUntil,
            LipX,
            LipY;
        public int LipIndex = -1;
        public float LastStandNote = -100;
        public float LiftHitAt = -100,
            LiftBaseZ,
            LastLiftNote = -100;
        public int LiftTarget = -1;
        public float EnemyX,
            EnemyY,
            EnemyZ,
            LastDiagnostic,
            LastDamage = -100;
        public bool HasEnemyPosition;
    }
}
