using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>R163 mower-loss row protection: the shared Board::PickRowForNewZombie path
/// used by Zombie::BossSpawnAttack, plus the boss-fireball SquishMower exception.
/// Source: Board.cpp 2572-2621, PvzpCommon.cpp 177-240, Zombie.cpp 9813 and 10152-10161,
/// LawnMower.cpp 384-417.</summary>
public sealed partial class LevelRuntime
{
    /// <summary>
    /// Board::PickRowForNewZombie(theZombieType) (Board.cpp 2572-2621) for a summoner
    /// component. Zombie::BossSpawnAttack (Zombie.cpp 9813) calls it with ZOMBIE_NORMAL:
    /// it goes through the SAME six-row mRowPickingArray / mWaveRowGotLawnMowered state as
    /// the normal wave spawner, including the smooth last/second counters and one 31-bit
    /// RandFloat draw. On a final Boss level the normal wave spawner is suppressed, so
    /// mCurrentWave stays 0: a mower lost on that row keeps raw weight 0.01 for the whole
    /// fight (delta never reaches 2 -> no 0.5 step), while surviving rows stay at 1.0.
    /// </summary>
    public int PickRowForNewZombie(string zombieActorId)
    {
        if (!string.IsNullOrEmpty(zombieActorId) &&
            Bridge.TryGetActorDefinition(zombieActorId, out var definition))
        {
            // Source Board.cpp 2574-2583: an ATTRACTING rake short-circuits BEFORE the weight
            // loop: it returns the rake row via PvzpUpdateSmoothArrayPick and draws no RNG.
            if (TryTakeRakeAttractedRow(definition, _waveIndex, out var rakeRow))
                return rakeRow;
        var row = _rowPicker.PickWithRowFilter(_rng, _waveIndex, WaveCount,
            candidate => RowCanHaveZombieType(definition, candidate, _waveIndex, IsSurvivalMode));
            if (CombatTrace.Enabled)
            {
                GD.Print($"LEVEL host row pick actor={zombieActorId} row={row} wave={_waveIndex}/{WaveCount} " +
                         $"mowerWave=[{MowerWaveSummary()}] raw=[{WeightSummary(_rowPicker.LastRawWeight)}] " +
                         $"smooth=[{WeightSummary(_rowPicker.LastSmoothWeight)}]");
            }
            return row;
        }
        // Malformed data: still consume exactly one row-pick draw like the original path.
        return _rowPicker.Pick(_rng, _waveIndex, WaveCount);
    }

    private string MowerWaveSummary()
    {
        var parts = new string[Plan.Rows];
        for (var r = 0; r < Plan.Rows; r++) parts[r] = _rowPicker.MowerWave(r).ToString();
        return string.Join(",", parts);
    }

    private string WeightSummary(Func<int, float> getter)
    {
        var parts = new string[Plan.Rows];
        for (var r = 0; r < Plan.Rows; r++) parts[r] = getter(r).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        return string.Join(",", parts);
    }

    /// <summary>
    /// Zombie::UpdateBossFireball (Zombie.cpp 10152-10161) mower sweep, run after the
    /// fireball moved and after SquishAllInSquare. Original gate: !mDead, state != MOWER_SQUISHED,
    /// mRow == mFireballRow, aPosX &lt; mPosX &lt; aPosX + 50 (strict). LawnMower::SquishMower
    /// (LawnMower.cpp 408-417) sets MOWER_SQUISHED + mSquishedCounter=500 and does NOT write
    /// mWaveRowGotLawnMowered. Only LawnMower::StartMower (line 403) writes that array, so
    /// this path must never call RecordMowerTriggered / StartMower.
    /// </summary>
    public int SquishMowersInBossFireball(int row, float fireballX)
    {
        var squished = 0;
        foreach (var mower in _mowers.Values)
        {
            // Source tests only !mDead && state != SQUISHED: READY and TRIGGERED both qualify,
            // including a mower that is already rolling. Finished is this port's mDead and
            // Hidden/Intro only exist before the battle. Hidden must never be hit.
            if (mower.Row != row || mower.Phase is not (MowerPhase.Idle or MowerPhase.Running))
                continue;
            if (!(mower.X > fireballX && mower.X < fireballX + 50f))
                continue;
            SquishMower(mower);
            squished++;
        }
        return squished;
    }

    /// <summary>LawnMower::SquishMower (LawnMower.cpp 408-417): OverrideScale(.85,.22),
    /// SetPosition(-11,65), mMowerState=MOWER_SQUISHED, mSquishedCounter=500, FOLEY_SQUISH.
    /// NO mWaveRowGotLawnMowered assignment and no mTriggeredLawnMowers increment.</summary>
    private void SquishMower(MowerRuntime mower)
    {
        mower.Phase = MowerPhase.Squished;
        mower.SquishedTicks = 500;
        mower.SquishAnimFrame = mower.AnimFrame;
        mower.SquishAnimTime = mower.AnimTime;
        Audio.PlayCue("squish");
        GD.Print($"LEVEL mower squished row={mower.Row} x={mower.X:F1} tick={BattleTick} " +
                 $"waveIndex={_waveIndex} mowerWave={_rowPicker.MowerWave(mower.Row)} " +
                 "(SquishMower does not assign mWaveRowGotLawnMowered)");
    }
}
