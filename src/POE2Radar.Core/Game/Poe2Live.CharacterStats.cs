using System.Runtime.InteropServices;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    /// <summary>Live character snapshot read from the local player's Player/Stats components and ServerData.</summary>
    public readonly record struct CharacterStatsSnapshot(
        int Level,
        long Xp,
        int? Gold,
        int Kills,
        int FireRes, int FireUncapped, int FireMax,
        int ColdRes, int ColdUncapped, int ColdMax,
        int LightningRes, int LightningUncapped, int LightningMax,
        int ChaosRes, int ChaosUncapped, int ChaosMax,
        int Armour, int PhysReductionPct,
        int Evasion, int EvadePct,
        int BlockPct, int DeflectPct,
        float LifeRegen, float EsRegen, float ManaRegen);

    private nint _plStats, _plStatsFor;
    private byte[] _statItemBuf = Array.Empty<byte>();
    private byte[] _statBuffBuf = Array.Empty<byte>();

    private nint StatsComp(nint localPlayer)
    {
        if (localPlayer != _plStatsFor)
        {
            _plStatsFor = localPlayer;
            _plStats = ResolveComponent(localPlayer, "Stats");
        }
        return _plStats;
    }

    /// <summary>Local character experience (uint32 @ Player+0x1E0, returned as non-negative long).</summary>
    public long PlayerXp(nint localPlayer)
    {
        var c = PlayerComp(localPlayer);
        return c != 0 && _reader.TryReadStruct<uint>(c + Poe2.PlayerComponent.XP, out var xp) ? xp : 0L;
    }

    /// <summary>Current Gold count from ServerData → GoldHolder (+0x38) → +0x3CD8. Returns null if unreadable.</summary>
    public int? PlayerGold(nint areaInstance)
    {
        if (areaInstance == 0) return null;
        var serverData = Ptr(areaInstance + Poe2.AreaInstance.ServerDataPtr);
        if (serverData == 0) return null;
        var holder = Ptr(serverData + Poe2.ServerData.GoldHolderPtr);
        if (holder == 0) return null;
        return _reader.TryReadStruct<int>(holder + Poe2.ServerData.Gold, out var gold) && gold >= 0 ? gold : null;
    }

    /// <summary>
    /// Read the local character's aggregated stats (resistances, armour, evasion, block, regen, kills),
    /// experience, level, and Gold. Merges active buff overrides (+0x160) on top of base+gear stats (+0x1C8).
    /// </summary>
    public CharacterStatsSnapshot? ReadCharacterStats(nint areaInstance, nint localPlayer)
    {
        if (areaInstance == 0 || localPlayer == 0) return null;
        var stats = StatsComp(localPlayer);
        if (stats == 0) return null;

        var itemCount = ReadStatBuffer(Ptr(stats + Poe2.StatsComponent.StatsChangedByItemsPtr), ref _statItemBuf);
        var buffCount = ReadStatBuffer(Ptr(stats + Poe2.StatsComponent.StatsChangedByBuffsPtr), ref _statBuffBuf);
        if (itemCount == 0 && buffCount == 0) return null;

        bool TryStat(int id, out int value)
        {
            if (buffCount > 0 && TryBinarySearchStat(_statBuffBuf, buffCount, id, out value)) return true;
            if (itemCount > 0 && TryBinarySearchStat(_statItemBuf, itemCount, id, out value)) return true;
            value = 0;
            return false;
        }

        int Stat(int id) => TryStat(id, out var v) ? v : 0;

        (int Cap, int Uncap, int Max) ReadRes(int capId, int uncapId, int maxId)
        {
            var cap = Stat(capId);
            var uncap = TryStat(uncapId, out var u) ? u : cap;
            var max = TryStat(maxId, out var m) && m != 0 ? m : 75;
            return (cap, uncap, max);
        }

        var level = PlayerLevel(localPlayer);
        if (level <= 0) level = Stat(Poe2.GameStatId.Level);
        var xp = PlayerXp(localPlayer);
        var gold = PlayerGold(areaInstance);
        var kills = Stat(Poe2.GameStatId.CharacterKillCount);

        var fire = ReadRes(Poe2.GameStatId.FireResistance, Poe2.GameStatId.UncappedFireResistance, Poe2.GameStatId.MaxFireResistance);
        var cold = ReadRes(Poe2.GameStatId.ColdResistance, Poe2.GameStatId.UncappedColdResistance, Poe2.GameStatId.MaxColdResistance);
        var light = ReadRes(Poe2.GameStatId.LightningResistance, Poe2.GameStatId.UncappedLightningResistance, Poe2.GameStatId.MaxLightningResistance);
        var chaos = ReadRes(Poe2.GameStatId.ChaosResistance, Poe2.GameStatId.UncappedChaosResistance, Poe2.GameStatId.MaxChaosResistance);

        var armour = Stat(Poe2.GameStatId.Armour);
        var physRed = Stat(Poe2.GameStatId.EstimatedPhysReductionPct);
        var evasion = Stat(Poe2.GameStatId.EvasionRating);
        var evadePct = TryStat(Poe2.GameStatId.EffectiveEvadePct, out var effEvade) && effEvade > 0
            ? effEvade
            : Stat(Poe2.GameStatId.EstimatedEvadePct);
        var blockPct = TryStat(Poe2.GameStatId.DisplayEffectiveBlockPct, out var dispBlock) && dispBlock > 0
            ? dispBlock
            : Stat(Poe2.GameStatId.BlockPct);
        var deflectPct = Stat(Poe2.GameStatId.EstimatedDeflectPct);

        var lifeRegen = Stat(Poe2.GameStatId.LifeRecoveryPerMinute) / 60f;
        var esRegen = Stat(Poe2.GameStatId.EsRecoveryPerMinute) / 60f;
        var manaRegen = Stat(Poe2.GameStatId.ManaRecoveryPerMinute) / 60f;

        return new CharacterStatsSnapshot(
            level, xp, gold, kills,
            fire.Cap, fire.Uncap, fire.Max,
            cold.Cap, cold.Uncap, cold.Max,
            light.Cap, light.Uncap, light.Max,
            chaos.Cap, chaos.Uncap, chaos.Max,
            armour, physRed,
            evasion, evadePct,
            blockPct, deflectPct,
            lifeRegen, esRegen, manaRegen);
    }

    private int ReadStatBuffer(nint statsInternal, ref byte[] scratch)
    {
        if (statsInternal == 0) return 0;
        if (!_reader.TryReadStruct<StdVector>(statsInternal + Poe2.StatsComponent.StatsStructStatsVec, out var vec)) return 0;
        if (vec.First == 0 || vec.Last <= vec.First) return 0;
        var bytes = (long)vec.Last - (long)vec.First;
        if (bytes <= 0 || bytes > 0x40000 || (bytes % Poe2.StatsComponent.StatArrayStride) != 0) return 0;
        var len = (int)bytes;
        if (scratch.Length < len) scratch = new byte[Math.Max(len, 4096)];
        if (_reader.TryReadBytes((nint)vec.First, scratch.AsSpan(0, len)) != len) return 0;
        return len / Poe2.StatsComponent.StatArrayStride;
    }

    private static bool TryBinarySearchStat(byte[] buf, int count, int statId, out int value)
    {
        var ints = MemoryMarshal.Cast<byte, int>(buf.AsSpan(0, count * 8));
        int lo = 0, hi = count - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >>> 1;
            var k = ints[mid * 2];
            if (k == statId)
            {
                value = ints[mid * 2 + 1];
                return true;
            }
            if (k < statId) lo = mid + 1;
            else hi = mid - 1;
        }
        value = 0;
        return false;
    }
}
