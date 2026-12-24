using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

public partial class BotNavPlugin
{
    // Two short, rising jump legs with a walkable foothold between them.
    private enum HillPhase
    {
        Align,
        RunUp,
        FirstJump,
        Foothold,
        SecondJump,
    }

    private sealed class HillRun(int start, int mid, int end, Vector back, float started)
    {
        public readonly Vector Back = back;
        public readonly float Started = started;
        public HillPhase Phase;
        public int Start = start,
            Mid = mid,
            End = end;
        public float Since,
            Updated;
    }

    private bool GuideHill(AutomaticRoute r, CCSPlayerPawn pawn, float now)
    {
        if (
            pawn.AbsOrigin is not { } o
            || r.Pursuing
            || r.Finished
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || jumpSequences.ContainsKey(pawn.Handle)
        )
        {
            r.Hill = null;
            return false;
        }
        int i = r.Cursor.TargetIndex;
        if (r.Hill == null)
        {
            if (r.Graph.Next[i].Length != 1 || r.Traversal[i].Movement != "jump")
                return false;
            int j = r.Graph.Next[i][0];
            if (r.Traversal[j].Movement != "jump" || r.Graph.Next[j].Length != 1)
                return false;
            int k = r.Graph.Next[j][0];
            if (
                r.Points[j].Z - r.Points[i].Z is < 35 or > 85
                || r.Points[k].Z - r.Points[j].Z is < 30 or > 85
            )
                return false;
            if (Dist(o, r.Points[i]) > 205 || Math.Abs(o.Z - r.Points[i].Z) > 65)
                return false;
            var a = r.Points[i];
            var b = r.Points[j];
            var c = r.Points[k];
            float length = Dist(a, b);
            if (length is < 60 or > 155 || Dist(b, c) is < 60 or > 155 || r.Traversal[k].Movement != "walk")
                return false;
            var back = new Vector(a.X - (b.X - a.X) * 105 / length, a.Y - (b.Y - a.Y) * 105 / length, a.Z);
            r.Hill = new(i, j, k, back, now) { Since = now };
        }
        var h = r.Hill;
        if (
            Dist(o, r.Points[h.Start]) > 420
            || now - h.Started > 12
            || Math.Abs(o.Z - r.Points[h.Start].Z) > 200
        )
        {
            r.Hill = null;
            return false;
        }
        if (o.Z >= r.Points[h.End].Z - 22 && (pawn.Flags & 1) != 0 && Dist(o, r.Points[h.End]) < 85)
        {
            r.Cursor.RecoverAt(h.End);
            r.Hill = null;
            r.LastIssue = -100;
            return false;
        }
        cornerInputs.Remove(pawn.Handle);
        h.Updated = now;
        return true;
    }

    private static float Dist(Vector a, Vector b) =>
        MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private void DriveHills()
    {
        if (automaticMapEnding)
            return;
        float now = Server.CurrentTime;
        foreach (var r in automaticRoutes.Values)
        {
            if (
                r.Hill is not { } h
                || now - h.Updated > .5f
                || !r.Bot.IsValid
                || r.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot is not { } bot
                || pawn.AbsOrigin is not { } o
                || pawn.MovementServices is not { } move
            )
                continue;
            var a = r.Points[h.Start];
            var b = r.Points[h.Mid];
            var c = r.Points[h.End];
            bool grounded = (pawn.Flags & 1) != 0;
            float len = Math.Max(1, Dist(a, b)),
                ux = (b.X - a.X) / len,
                uy = (b.Y - a.Y) / len;
            float along = (o.X - a.X) * ux + (o.Y - a.Y) * uy;
            float off = (o.Y - a.Y) * ux - (o.X - a.X) * uy;
            var back = h.Back;
            if (
                grounded
                && o.Z > b.Z - 18
                && Dist(o, b) < 42
                && h.Phase is HillPhase.Align or HillPhase.RunUp
            )
            {
                h.Phase = HillPhase.Foothold;
                h.Since = now;
            }
            if (h.Phase == HillPhase.Align && Dist(o, back) < 45)
                h.Phase = HillPhase.RunUp;
            if (h.Phase == HillPhase.RunUp && grounded && along >= -17 && Math.Abs(off) < 22)
            {
                h.Phase = HillPhase.FirstJump;
                h.Since = now;
            }
            if (h.Phase == HillPhase.RunUp && along > 18)
                h.Phase = HillPhase.Align;
            if (h.Phase == HillPhase.FirstJump && grounded && now - h.Since > .32f)
            {
                h.Phase = o.Z > b.Z - 23 ? HillPhase.Foothold : HillPhase.Align;
                h.Since = now;
            }
            if (h.Phase == HillPhase.Foothold && grounded && o.Z < b.Z - 30)
                h.Phase = HillPhase.Align;
            if (h.Phase == HillPhase.Foothold && grounded && now - h.Since > .22f)
            {
                h.Phase = HillPhase.SecondJump;
                h.Since = now;
            }
            if (h.Phase == HillPhase.SecondJump && grounded && now - h.Since > .6f && o.Z < c.Z - 24)
            {
                h.Phase = o.Z > b.Z - 18 ? HillPhase.Foothold : HillPhase.Align;
                h.Since = now;
            }
            Vector goal =
                h.Phase == HillPhase.Align ? back
                : (int)h.Phase <= 2 && along < len - 18 ? b
                : c;
            float yaw = MathF.Atan2(goal.Y - o.Y, goal.X - o.X) * 180 / MathF.PI;
            bot.LookYaw = yaw;
            bot.LookPitch = 0;
            pawn.EyeAngles.Y = yaw;
            pawn.V_angle.Y = yaw;
            bool jumping = h.Phase is HillPhase.FirstJump or HillPhase.SecondJump;
            ulong mask = MoveMask | DuckMask | JumpMask;
            ulong keys =
                8
                | (jumping && now - h.Since < .12f ? JumpMask : 0UL)
                | (jumping && now - h.Since < .39f ? DuckMask : 0UL);
            bot.IsRunning = true;
            bot.IsCrouching = (keys & DuckMask) != 0;
            bot.ForwardSpeed = Config.ForwardSpeed;
            bot.LeftSpeed = 0;
            move.CmdForwardMove = 1;
            move.CmdLeftMove = 0;
            bot.ButtonFlags = (bot.ButtonFlags & ~mask) | keys;
            move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~mask) | keys;
            move.QueuedButtonChangeMask |= mask;
        }
    }
}
