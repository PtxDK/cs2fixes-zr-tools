using Nvm.ZRTools;

public static class BulletDamageTests
{
    public static void Run(Action<bool, string> check)
    {
        MapAudioTests.Run(check);
        AttackPointTests.Run(check);
        StuckAndAimTests.Run(check);
        BoundedRecoveryTests.Run(check);
        check(AutoBotPopulation.WithManual(1, 1) == 2, "manual bot survives alongside one automatic bot");
        check(
            AutoBotPopulation.WithManual(3, 2) == 4,
            "manual bots add to automatic target rather than disabling it"
        );
        check(
            AutoBotPopulation.WithManual(1, 1, automatic: false) == 1,
            "spectator-only manual test works with automatic population disabled"
        );
        check(AutoBotPopulation.WithManual(0, 3) == 0, "manual bots do not keep empty server populated");
        check(
            AutoBotPopulation.WithManual(12, 5) == 16 && AutoBotPopulation.WithManual(13, 5) == 17,
            "manual extras and automatic bots no longer stop at thirteen players"
        );
        check(
            AutoBotPopulation.WithManual(1, int.MaxValue) == int.MaxValue,
            "large manual count cannot overflow quota"
        );

        check(
            AutoBotPopulation.DesiredBots(20) == 19 && AutoBotPopulation.DesiredBots(64) == 63,
            "default automatic population keeps scaling above thirteen players"
        );
        check(
            AutoBotPopulation.DesiredBots(3, 2, 0, 0) == 6,
            "per-player multiplier and offset customize automatic population"
        );
        check(AutoBotPopulation.DesiredBots(3, .5, 0, 0) == 2, "fractional bot ratios round upward");
        check(
            AutoBotPopulation.DesiredBots(20, 1, -1, 1, 4) == 4
                && AutoBotPopulation.WithManual(20, 10, 1, -1, 1, 4) == 14,
            "optional maximum caps automatic bots only, not manual extras"
        );
        check(
            AutoBotPopulation.DesiredBots(3, 0, 0, 0) == 0 && AutoBotPopulation.DesiredBots(1, 0, 0, 3) == 3,
            "minimum and zero automatic population can be configured"
        );
        check(
            AutoBotPopulation.DesiredBots(8, totalLimit: 13) == 5
                && AutoBotPopulation.DesiredBots(13, totalLimit: 13) == 0
                && AutoBotPopulation.WithManual(13, 5, totalLimit: 13) == 5,
            "optional total population limit recreates old automatic behavior without capping manual extras"
        );
        check(
            !AutoBotPopulation.Valid(double.NaN, 0, 0, 0) && !AutoBotPopulation.Valid(1, -65, 0, 0),
            "invalid population commands cannot produce non-finite or out-of-range settings"
        );
        check(
            !AutoInfiniteAmmoPolicy.Enabled(0, 1, 100) && !AutoInfiniteAmmoPolicy.Enabled(65, 1, 100),
            "automatic ammo is disabled at zero and rejects unsupported thresholds"
        );
        check(
            !AutoInfiniteAmmoPolicy.Enabled(10, 1, 9) && AutoInfiniteAmmoPolicy.Enabled(10, 1, 10),
            "one living human enables ammo exactly at ten zombies"
        );
        check(
            !AutoInfiniteAmmoPolicy.Enabled(10, 2, 19) && AutoInfiniteAmmoPolicy.Enabled(10, 2, 20),
            "two living humans need twenty zombies"
        );
        check(
            !AutoInfiniteAmmoPolicy.Enabled(10, 0, 20) && !AutoInfiniteAmmoPolicy.Enabled(10, 1, 0),
            "no living humans or zombies cannot activate ratio ammo"
        );
        check(
            AutoInfiniteAmmoPolicy.Enabled(64, 1, 64)
                && !AutoInfiniteAmmoPolicy.Enabled(64, int.MaxValue, int.MaxValue),
            "upper ammo threshold and overflow-safe ratio math work"
        );
        var state = new BulletDamageState();
        check(state.Multiplier(1, true) == 1, "bullet multiplier defaults to one");
        state.SetSelf(1, 2.5);
        check(
            state.Multiplier(1, true) == 2.5 && state.Multiplier(2, true) == 1,
            "self fractional multiplier does not affect other players"
        );
        check(
            state.Multiplier(1, false) == 1 && state.Multiplier(1, true) == 1,
            "permission removal revokes self multiplier"
        );
        state.SetAll(new nint[] { 1, 2 }, 7.25);
        check(
            state.Multiplier(1, false) == 7.25 && state.Multiplier(2, false) == 7.25,
            "all-player grant stores numeric multiplier for connected nonadmins"
        );
        check(state.Multiplier(3, true) == 1, "all-player command excludes future connections");
        state.SetSelf(1, 1);
        check(
            state.Multiplier(1, true) == 1 && state.Multiplier(2, false) == 7.25,
            "personal restore removes own all-player grant"
        );
        state.SetSelf(2, 3);
        check(state.Multiplier(2, true) == 3, "personal numeric setting overrides own all-player grant");
        state.Remove(2);
        check(state.Multiplier(2, true) == 1, "disconnect clears multiplier before slot reuse");
        state.SetSelf(1, 5);
        state.SetAll(new nint[] { 2 }, 9);
        state.SetAll(Array.Empty<nint>(), 1);
        check(!state.Any, "restore all clears every numeric grant");
        state.SetAll(new nint[] { 1, 2 }, 1000);
        state.Reset();
        check(!state.Any, "map reset restores normal bullet damage");
        check(BulletDamageState.Scale(32, 2, 1000) == 32000, "legacy 1000x remains supported");
        check(BulletDamageState.Scale(32, 2, 2.5) == 80, "fractional multiplier is applied arithmetically");
        check(BulletDamageState.Scale(32, 2, .25) == 8, "multipliers below one reduce bullet damage");
        state.SetSelf(1, 0);
        check(
            state.Any && state.Multiplier(1, true) == 0 && BulletDamageState.Scale(32, 2, 0) == 0,
            "zero multiplier is retained and suppresses bullet damage"
        );
        check(
            BulletDamageState.Scale(10, 0x800, 3) == 30 && BulletDamageState.Scale(32, 0x80002, 2) == 64,
            "pellets and headshots support numeric multipliers"
        );
        check(BulletDamageState.Scale(32, 2, 1) == 32, "normal multiplier keeps original damage");
        check(
            BulletDamageState.Scale(32, 0x40, 5) == 32
                && BulletDamageState.Scale(32, 4, 5) == 32
                && BulletDamageState.Scale(32, 8, 5) == 32,
            "grenade knife and fire damage remain unchanged"
        );
        check(
            BulletDamageState.TryMultiplier("2.5", out var fraction)
                && fraction == 2.5
                && BulletDamageState.TryMultiplier("25000", out var large)
                && large == 25000,
            "numeric command parser accepts decimals and arbitrary magnitudes"
        );
        check(
            BulletDamageState.TryMultiplier("1e300", out var huge)
                && huge == 1e300
                && BulletDamageState.Scale(32, 2, huge) == 1_000_000_000,
            "large finite multiplier avoids native damage overflow"
        );
        check(
            !BulletDamageState.TryMultiplier("-1", out _)
                && !BulletDamageState.TryMultiplier("NaN", out _)
                && !BulletDamageState.TryMultiplier("Infinity", out _)
                && !BulletDamageState.TryMultiplier("abc", out _),
            "negative nonfinite and nonnumeric input is rejected"
        );
        check(
            BulletDamageState.Scale(0, 2, 2) == 0 && BulletDamageState.Scale(-10, 2, 2) == -10,
            "nonpositive original damage is preserved"
        );
        bool invalid = false;
        try
        {
            state.SetAll(new nint[] { 1 }, double.NaN);
        }
        catch (ArgumentOutOfRangeException)
        {
            invalid = true;
        }
        check(invalid, "invalid grant cannot corrupt multiplier state");
    }
}
