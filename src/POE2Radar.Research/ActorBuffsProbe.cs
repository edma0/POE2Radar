using POE2Radar.Core;
using POE2Radar.Core.Game;

namespace POE2Radar.Research;

/// <summary>
/// Live validation probe for <see cref="Poe2Live.ReadAutomationState"/> — verifies hotbar skills,
/// keybind labels, cooldown states, player buffs, pause/chat blockers, and targetable monsters.
/// </summary>
internal static class ActorBuffsProbe
{
    public static int Run(ProcessHandle proc, MemoryReader reader)
    {
        nint slot = 0;
        foreach (var pat in AobPatterns.GameStateRefs)
            foreach (var s in AobScanner.ScanForResolvedAddresses(proc, reader, pat).Distinct())
                if (new Poe2Live(reader, s).TryResolve(out _, out _, out _)) { slot = s; break; }
        if (slot == 0) { Console.WriteLine("Could not resolve GameState slot."); return 1; }
        var live = new Poe2Live(reader, slot);
        if (!live.TryResolve(out var igs, out var ai, out var lp)) { Console.WriteLine("Not in game."); return 1; }

        Console.WriteLine($"Area: '{live.AreaName(ai)}' ({live.AreaCode(ai)})");
        var snap = live.ReadAutomationState(igs, ai, lp);
        Console.WriteLine($"Blockers: Paused={snap.IsGamePaused}  ChatOpen={snap.IsChatOpen}  InHideoutOrTown={snap.IsInHideoutOrTown}");

        Console.WriteLine($"\nHotbar Skills ({snap.HotbarSkills.Count}):");
        foreach (var sk in snap.HotbarSkills)
            Console.WriteLine($"  slot[{sk.SlotIndex,2}] key={sk.KeyLabel,-7} \"{sk.DisplayName}\" ({sk.InternalName}) id=0x{sk.SkillId:X8} canUse={sk.CanBeUsed} cd={sk.IsOnCooldown} uses={sk.RemainingUses}/{sk.MaxUses} cdMs={sk.CooldownMs}");

        Console.WriteLine($"\nPlayer Buffs ({snap.Buffs.Count} unique):");
        foreach (var b in snap.Buffs)
            Console.WriteLine($"  \"{b.Name}\" charges={b.Charges} {(b.IsInfinite ? "perm" : $"{b.Timer:0.1}s/{b.MaxTime:0.1}s")}");

        var ents = live.Entities(ai, lp);
        var monsters = ents.Where(e => e.Category == Poe2Live.EntityCategory.Monster && !e.IsFriendly && e.IsAlive).ToList();
        var targetable = monsters.Count(m => m.IsTargetable);
        Console.WriteLine($"\nHostile Alive Monsters: {monsters.Count} (Targetable: {targetable})");
        return 0;
    }
}
