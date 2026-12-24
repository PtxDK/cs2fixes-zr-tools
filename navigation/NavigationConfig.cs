using CounterStrikeSharp.API.Core;

namespace BotNav;

public sealed class NavigationConfig : BasePluginConfig
{
    public bool ForceBotRunning { get; set; } = true;
    public bool EnforceZombieForwardGoals { get; set; } = true;
    public float GoalCorrectionIntervalSeconds { get; set; } = 1;
    public float PursuitMeleeDistance { get; set; } = 96;
    public bool EnableAutomaticSavedRoutes { get; set; } = true;
    public bool EnableAutomaticJumpRecovery { get; set; } = true;
    public string AdminPermission { get; set; } = "@css/slay";
    public float WaypointRadius { get; set; } = 128;
    public float WaypointHeightTolerance { get; set; } = 64;
    public float StuckSeconds { get; set; } = .9f;
    public float ProgressDistance { get; set; } = 24;
    public float RecoveryCooldownSeconds { get; set; } = 2.5f;
    public int RecoveryAttemptsBeforeRest { get; set; } = 3;
    public float RecoveryRestSeconds { get; set; } = 4;
    public float SideSpeed { get; set; } = 140;
    public float ForwardSpeed { get; set; } = 220;
    public float SideFirstSeconds { get; set; } = .18f;
    public float SideOppositeSeconds { get; set; } = .36f;
    public float SideReturnSeconds { get; set; } = .18f;
    public float PreJumpSeconds { get; set; } = .33f;
    public float JumpPressSeconds { get; set; } = .35f;
    public float ForwardAfterJumpSeconds { get; set; } = 1;
    public float DuckAfterJumpSeconds { get; set; } = .9f;
    public float WaypointTimeoutSeconds { get; set; } = 60;
    public float RouteTimeoutSeconds { get; set; } = 600;
    public bool RemoveRouteBotOnFinish { get; set; } = true;
}

public partial class BotNavPlugin
{
    public NavigationConfig Config { get; set; } = new();

    public void OnConfigParsed(NavigationConfig config)
    {
        static void VerifyRange(string field, float value, float min, float max)
        {
            if (!float.IsFinite(value) || value < min || value > max)
                throw new InvalidOperationException($"{field} must be between {min} and {max}.");
        }
        VerifyRange(
            nameof(config.GoalCorrectionIntervalSeconds),
            config.GoalCorrectionIntervalSeconds,
            .5f,
            5
        );
        VerifyRange(nameof(config.PursuitMeleeDistance), config.PursuitMeleeDistance, 48, 192);
        VerifyRange(nameof(config.WaypointRadius), config.WaypointRadius, 32, 512);
        VerifyRange(nameof(config.WaypointHeightTolerance), config.WaypointHeightTolerance, 16, 128);
        VerifyRange(nameof(config.StuckSeconds), config.StuckSeconds, .2f, 10);
        VerifyRange(nameof(config.ProgressDistance), config.ProgressDistance, 4, 128);
        VerifyRange(nameof(config.RecoveryCooldownSeconds), config.RecoveryCooldownSeconds, 1, 30);
        VerifyRange(nameof(config.RecoveryAttemptsBeforeRest), config.RecoveryAttemptsBeforeRest, 1, 10);
        VerifyRange(nameof(config.RecoveryRestSeconds), config.RecoveryRestSeconds, 0, 60);
        VerifyRange(nameof(config.SideSpeed), config.SideSpeed, 20, 300);
        VerifyRange(nameof(config.ForwardSpeed), config.ForwardSpeed, 20, 300);
        VerifyRange(nameof(config.SideFirstSeconds), config.SideFirstSeconds, .05f, 1);
        VerifyRange(nameof(config.SideOppositeSeconds), config.SideOppositeSeconds, .05f, 1);
        VerifyRange(nameof(config.SideReturnSeconds), config.SideReturnSeconds, .05f, 1);
        VerifyRange(nameof(config.PreJumpSeconds), config.PreJumpSeconds, 0, 1);
        VerifyRange(nameof(config.JumpPressSeconds), config.JumpPressSeconds, .05f, .5f);
        VerifyRange(nameof(config.ForwardAfterJumpSeconds), config.ForwardAfterJumpSeconds, .3f, 2);
        VerifyRange(nameof(config.DuckAfterJumpSeconds), config.DuckAfterJumpSeconds, .3f, 2);
        VerifyRange(nameof(config.WaypointTimeoutSeconds), config.WaypointTimeoutSeconds, 10, 600);
        VerifyRange(nameof(config.RouteTimeoutSeconds), config.RouteTimeoutSeconds, 30, 3600);
        if (!config.AdminPermission.StartsWith("@css/"))
            throw new InvalidOperationException("AdminPermission must start with @css/.");
        Config = config;
    }
}
