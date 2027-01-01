using System.Text.RegularExpressions;
using POE2Radar.Core;
using POE2Radar.Core.Game;

namespace POE2Radar.Research;

/// <summary>
/// Live discovery and validation for character stats, Stats.dat mapping, player XP/level, AreaLevel, and Gold.
/// </summary>
internal static class CharStatsProbe
{
    private static nint Ptr(MemoryReader r, nint a)
        => r.TryReadStruct<nint>(a, out var p) && p >= 0x10000 && p < 0x7FFFFFFFFFFF ? p : 0;

    public static int Run(ProcessHandle process, MemoryReader reader, long? goldNeedle, bool dumpAll, int watchSecs)
    {
        nint gsSlot = 0;
        foreach (var pat in AobPatterns.GameStateRefs)
            foreach (var s in AobScanner.ScanForResolvedAddresses(process, reader, pat).Distinct())
                if (new Poe2Live(reader, s).TryResolve(out _, out _, out _)) { gsSlot = s; break; }
        if (gsSlot == 0) { Console.Error.WriteLine("Could not resolve GameState chain."); return 1; }

        var live = new Poe2Live(reader, gsSlot);
        if (!live.TryResolve(out var igs, out var ai, out var lp))
        {
            Console.Error.WriteLine("Not in game.");
            return 1;
        }

        Console.WriteLine($"InGameState 0x{igs:X}  AreaInstance 0x{ai:X}  LocalPlayer 0x{lp:X}");
        Console.WriteLine($"Area: '{live.AreaName(ai)}' ({live.AreaCode(ai)})  AreaLvl@0xCC={ReadByte(reader, ai + 0xCC)}  AreaLvl@0xD0={ReadByte(reader, ai + 0xD0)}");

        var comps = ReadComponents(reader, lp);
        var playerComp = comps.GetValueOrDefault("Player");
        var statsComp = comps.GetValueOrDefault("Stats");
        var lifeComp = comps.GetValueOrDefault("Life");
        var invComp = comps.GetValueOrDefault("Inventories");

        if (playerComp != 0)
        {
            var name = ReadStdWString(reader, playerComp + Poe2.PlayerComponent.Name);
            reader.TryReadStruct<uint>(playerComp + 0x1E0, out var xp1E0);
            reader.TryReadStruct<byte>(playerComp + 0x20C, out var lvl20C);
            Console.WriteLine($"Player @ 0x{playerComp:X}: Name=\"{name}\"  Level@+0x20C={lvl20C}  XP@+0x1E0={xp1E0:N0}");
        }
        if (lifeComp != 0 && reader.TryReadStruct<VitalStruct>(lifeComp + Poe2.Life.Health, out var hp)
            && reader.TryReadStruct<VitalStruct>(lifeComp + Poe2.Life.Mana, out var mp)
            && reader.TryReadStruct<VitalStruct>(lifeComp + Poe2.Life.EnergyShield, out var es))
        {
            Console.WriteLine($"Life: HP={hp.Current}/{hp.Max}  Mana={mp.Current}/{mp.Max}  ES={es.Current}/{es.Max}");
        }

        var serverData = Ptr(reader, ai + Poe2.AreaInstance.ServerDataPtr);
        nint sds = 0;
        if (serverData != 0 && reader.TryReadStruct<StdVector>(serverData + Poe2.ServerData.PlayerServerDataVec, out var sdsVec) && sdsVec.First != 0)
            sds = Ptr(reader, (nint)sdsVec.First);

        // ── 1. Load Stats.dat & print exact IDs for max res, block, etc. ──
        var (statsDatFile, statsDatRows, statsDatStride, statsDatCount) = FindStatsDat(reader, igs, ai, statsComp, sds);
        Dictionary<int, string> statNames = new();
        if (statsDatRows != 0 && statsDatStride > 0 && statsDatCount > 0)
        {
            for (var i = 0; i < statsDatCount; i++)
            {
                var p = Ptr(reader, statsDatRows + i * statsDatStride);
                if (p == 0) continue;
                var s = reader.ReadStringUtf16(p, 96);
                if (s.Length > 0) statNames[i + 1] = s;
            }
            Console.WriteLine($"\nStats.dat ({statNames.Count} names) — exact lookup for target stat IDs:");
            var exactQueries = new[]
            {
                "fire_damage_resistance_%", "cold_damage_resistance_%", "lightning_damage_resistance_%", "chaos_damage_resistance_%",
                "uncapped_fire_damage_resistance_%", "uncapped_cold_damage_resistance_%", "uncapped_lightning_damage_resistance_%", "uncapped_chaos_damage_resistance_%",
                "maximum_fire_damage_resistance_%", "maximum_cold_damage_resistance_%", "maximum_lightning_damage_resistance_%", "maximum_chaos_damage_resistance_%",
                "base_maximum_fire_damage_resistance_%", "base_maximum_cold_damage_resistance_%", "base_maximum_lightning_damage_resistance_%", "base_maximum_chaos_damage_resistance_%",
                "armour", "physical_damage_reduction_rating", "display_estimated_physical_damage_reduction_%",
                "evasion_rating", "chance_to_evade_%_estimate", "effective_chance_to_evade_%_estimate",
                "block_%", "attack_block_%", "spell_block_%", "base_block_%", "maximum_block_%", "display_block_%",
                "life_recovery_per_minute", "energy_shield_recovery_per_minute", "mana_recovery_per_minute",
                "character_kill_count", "level", "maximum_life", "maximum_mana", "maximum_energy_shield",
                "spirit", "spirit_reserved", "spirit_unreserved",
                "strength", "dexterity", "intelligence", "movement_velocity_+permyriad",
                "chance_to_deflect_%", "deflection_rating", "display_estimated_chance_to_deflect_%"
            };
            var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, n) in statNames) byName.TryAdd(n, id);
            foreach (var q in exactQueries)
                Console.WriteLine($"  {q,-50} => {(byName.TryGetValue(q, out var id) ? id.ToString() : "NOT FOUND")}");

            Console.WriteLine("\n  Stats.dat entries containing 'block_%' or 'maximum_' + 'resistance_%':");
            foreach (var (id, n) in statNames)
            {
                if ((n.Contains("block_%") && n.Length <= 36) ||
                    (n.Contains("maximum_") && n.EndsWith("_resistance_%") && !n.Contains("minion") && !n.Contains("monster") && !n.Contains("ally") && n.Length <= 46) ||
                    (n.Contains("deflect") && n.Length <= 36))
                    Console.WriteLine($"    [{id,5}] {n}");
            }
        }

        // ── 2. Direct 1-hop verification of Stats+0x160 and Stats+0x1C8 ──
        if (statsComp != 0)
        {
            Console.WriteLine($"\nDirect 1-hop check on Stats @ 0x{statsComp:X}:");
            for (var off = 0x100; off <= 0x220; off += 8)
            {
                var sub = Ptr(reader, statsComp + off);
                if (sub == 0) continue;
                var mF8 = ReadStatVec(reader, sub + 0xF8);
                var m108 = ReadStatVec(reader, sub + 0x108);
                if (mF8.Count > 0)
                    Console.WriteLine($"  Stats+0x{off:X3} -> 0x{sub:X} +0xF8:  {mF8.Count,4} entries  [240]={mF8.GetValueOrDefault(240)} [241]={mF8.GetValueOrDefault(241)} [242]={mF8.GetValueOrDefault(242)} [299]={mF8.GetValueOrDefault(299)} [300]={mF8.GetValueOrDefault(300)} [301]={mF8.GetValueOrDefault(301)} [302]={mF8.GetValueOrDefault(302)} [15017]={mF8.GetValueOrDefault(15017)}");
                if (m108.Count > 0)
                    Console.WriteLine($"  Stats+0x{off:X3} -> 0x{sub:X} +0x108: {m108.Count,4} entries  [240]={m108.GetValueOrDefault(240)} [241]={m108.GetValueOrDefault(241)} [242]={m108.GetValueOrDefault(242)} [299]={m108.GetValueOrDefault(299)} [300]={m108.GetValueOrDefault(300)} [301]={m108.GetValueOrDefault(301)} [302]={m108.GetValueOrDefault(302)} [15017]={m108.GetValueOrDefault(15017)}");
            }
        }

        // ── 3. Validate Gold pointer chain: *(ServerData + 0x38) + 0x3CD8 ──
        var goldHolder = serverData != 0 ? Ptr(reader, serverData + 0x38) : 0;
        var goldHolderSds = sds != 0 ? Ptr(reader, sds + 0x1B0) : 0;
        reader.TryReadStruct<int>(goldHolder != 0 ? goldHolder + 0x3CD8 : 0, out var memGold);
        var gameUi = Ptr(reader, igs + Poe2.InGameState.UiRoot);
        var uiGold = FindGoldFromUi(reader, gameUi);
        Console.WriteLine($"\nGold validation:");
        Console.WriteLine($"  *(ServerData+0x38) = 0x{goldHolder:X}  (*(SDS+0x1B0) = 0x{goldHolderSds:X}, match={goldHolder == goldHolderSds})");
        Console.WriteLine($"  Gold @ +0x3CD8     = {memGold:N0}   (UI Gold = {uiGold?.ToString("N0") ?? "n/a"})");

        if (live.ReadCharacterStats(ai, lp) is { } cs)
        {
            Console.WriteLine("\nPoe2Live.ReadCharacterStats() live snapshot:");
            var areaLvl = live.AreaLevel(ai);
            Console.WriteLine($"  Level {cs.Level} ({PlayerExperience.ProgressPercent(cs.Level, cs.Xp):0.00}%)  XP={cs.Xp:N0}  AreaLvl={areaLvl} (Diff={cs.Level - areaLvl:+#;-#;0})  Kills={cs.Kills:N0}  Gold={cs.Gold?.ToString("N0") ?? "null"}");
            Console.WriteLine($"  Armour:  {cs.Armour:N0} ({cs.PhysReductionPct}%)");
            Console.WriteLine($"  Evasion: {cs.Evasion:N0} ({cs.EvadePct}%)");
            Console.WriteLine($"  Block:   {cs.BlockPct}%  Deflect: {cs.DeflectPct}%");
            Console.WriteLine($"  Fire:    {cs.FireRes}% (uncap={cs.FireUncapped}, max={cs.FireMax}, diff={PlayerExperience.ResistanceDifference(cs.FireRes, cs.FireUncapped, cs.FireMax):+#;-#;0})");
            Console.WriteLine($"  Cold:    {cs.ColdRes}% (uncap={cs.ColdUncapped}, max={cs.ColdMax}, diff={PlayerExperience.ResistanceDifference(cs.ColdRes, cs.ColdUncapped, cs.ColdMax):+#;-#;0})");
            Console.WriteLine($"  Light:   {cs.LightningRes}% (uncap={cs.LightningUncapped}, max={cs.LightningMax}, diff={PlayerExperience.ResistanceDifference(cs.LightningRes, cs.LightningUncapped, cs.LightningMax):+#;-#;0})");
            Console.WriteLine($"  Chaos:   {cs.ChaosRes}% (uncap={cs.ChaosUncapped}, max={cs.ChaosMax}, diff={PlayerExperience.ResistanceDifference(cs.ChaosRes, cs.ChaosUncapped, cs.ChaosMax):+#;-#;0})");
            Console.WriteLine($"  Regen:   Life={cs.LifeRegen:0.0}/s  ES={cs.EsRegen:0.0}/s  Mana={cs.ManaRegen:0.0}/s");
        }
        if (goldNeedle is { } g && g > 0)
        {
            Console.WriteLine($"\n=== Searching memory for Gold = {g:N0} ===");
            SearchGoldValue(reader, serverData, sds, playerComp, invComp, ai, igs, g);
        }

        if (watchSecs > 0)
            WatchForGold(reader, serverData, sds, playerComp, invComp, watchSecs);

        return 0;
    }

    public static int RunPanels(ProcessHandle proc, MemoryReader reader)
    {
        nint slot = 0;
        foreach (var pat in AobPatterns.GameStateRefs)
            foreach (var s in AobScanner.ScanForResolvedAddresses(proc, reader, pat).Distinct())
                if (new Poe2Live(reader, s).TryResolve(out _, out _, out _)) { slot = s; break; }
        if (slot == 0) { Console.WriteLine("Could not resolve GameState slot."); return 1; }
        var live = new Poe2Live(reader, slot);
        if (!live.TryResolve(out var igs, out var ai, out _)) { Console.WriteLine("Not in game."); return 1; }
        var open = live.DetectOpenPanels(igs, ai, 2560f, 1440f);
        Console.WriteLine($"Area: '{live.AreaName(ai)}' ({live.AreaCode(ai)})  DetectOpenPanels(2560x1440) = {open}");
        var root = Ptr(reader, igs + Poe2.InGameState.UiRoot);
        if (root != 0 && reader.TryReadStruct<StdVector>(root + Poe2.UiElement.Children, out var ch) && ch.First != 0)
        {
            var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 256);
            for (var i = 0; i < n; i++)
            {
                var el = Ptr(reader, (nint)ch.First + i * 8);
                if (el == 0) continue;
                var vis = live.IsVisible(el);
                live.TryUiElementRect(el, 2560f, 1440f, out var x, out var y, out var w, out var h);
                var texts = new List<string>();
                CollectAllTexts(reader, el, 4, texts);
                if (!vis && texts.Count == 0) continue;
                var preview = string.Join(" | ", texts.Take(8));
                Console.WriteLine($"  UiRoot[{i,3}] {(vis ? "VIS" : "hid")} rect=({x:0},{y:0} {w:0}x{h:0}) texts=[{preview}]");
            }
        }
        return 0;
    }

    private static void CollectAllTexts(MemoryReader reader, nint el, int depth, List<string> dst)
    {
        if (el == 0 || dst.Count >= 12) return;
        var t = ReadStdWString(reader, el + Poe2.UiElement.Text).Trim();
        if (t.Length > 0 && t.Length <= 60) dst.Add(t);
        if (depth <= 0) return;
        if (!reader.TryReadStruct<StdVector>(el + Poe2.UiElement.Children, out var ch) || ch.First == 0) return;
        var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 24);
        for (var i = 0; i < n && dst.Count < 12; i++)
        {
            var c = Ptr(reader, (nint)ch.First + i * 8);
            if (c != 0) CollectAllTexts(reader, c, depth - 1, dst);
        }
    }

    public static int RunSkills(ProcessHandle proc, MemoryReader reader)
    {
        nint slot = 0;
        foreach (var pat in AobPatterns.GameStateRefs)
            foreach (var s in AobScanner.ScanForResolvedAddresses(proc, reader, pat).Distinct())
                if (new Poe2Live(reader, s).TryResolve(out _, out _, out _)) { slot = s; break; }
        if (slot == 0) { Console.WriteLine("Could not resolve GameState slot."); return 1; }
        var live = new Poe2Live(reader, slot);
        if (!live.TryResolve(out var igs, out var ai, out _)) { Console.WriteLine("Not in game."); return 1; }

        var root = Ptr(reader, igs + Poe2.InGameState.UiRoot);
        if (root != 0 && reader.TryReadStruct<StdVector>(root + Poe2.UiElement.Children, out var ch) && ch.First != 0)
        {
            var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 256);
            for (var i = 0; i < n; i++)
            {
                var el = Ptr(reader, (nint)ch.First + i * 8);
                if (el == 0) continue;
                var head = new List<string>();
                CollectAllTexts(reader, el, 3, head);
                if (!head.Any(t => t.Equals("Skills", StringComparison.OrdinalIgnoreCase))) continue;
                Console.WriteLine($"\n=== UiRoot[{i}] (vis={live.IsVisible(el)}) skill rows ===");
                // Walk down to every element whose child[5] or [6] has "Level:" — those are the skill rows!
                var rows = new List<(string path, bool vis, string name, float y)>();
                FindSkillRows(reader, live, el, $"{i}", 8, rows);
                foreach (var (p, v, nm, ry) in rows)
                    Console.WriteLine($"  {(v ? "VIS" : "hid")} y={ry,7:0.0} [{p}] \"{nm}\"");
            }
        }
        Console.WriteLine("\nPoe2Live.ReadSkillSlotOrder() live result:");
        var ordered = live.ReadSkillSlotOrder(igs, ai);
        for (var idx = 0; idx < ordered.Count; idx++)
            Console.WriteLine($"  [{idx,2}] \"{ordered[idx]}\"");
        return 0;
    }

    private static void FindSkillRows(MemoryReader reader, Poe2Live live, nint el, string path, int depth, List<(string, bool, string, float)> dst)
    {
        if (el == 0 || depth < 0 || dst.Count >= 200) return;
        if (!reader.TryReadStruct<StdVector>(el + Poe2.UiElement.Children, out var ch) || ch.First == 0) return;
        var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 256);
        if (n >= 7)
        {
            var c5 = Ptr(reader, (nint)ch.First + 5 * 8);
            var c6 = Ptr(reader, (nint)ch.First + 6 * 8);
            if (c6 != 0 && ReadStdWString(reader, c6 + Poe2.UiElement.Text).Trim() == "Level:")
            {
                var nm = c5 != 0 ? ReadStdWString(reader, c5 + Poe2.UiElement.Text).Trim() : "";
                if (nm.Length > 0)
                {
                    live.TryUiElementRect(el, 2560f, 1440f, out _, out var ry, out _, out _);
                    dst.Add((path, live.IsVisible(el), nm, ry));
                }
                return;
            }
        }
        for (var i = 0; i < n; i++)
        {
            var c = Ptr(reader, (nint)ch.First + i * 8);
            if (c != 0) FindSkillRows(reader, live, c, $"{path}.{i}", depth - 1, dst);
        }
    }

    private static long? FindGoldFromUi(MemoryReader reader, nint gameUi)
    {
        if (gameUi == 0) return null;
        if (!reader.TryReadStruct<StdVector>(gameUi + Poe2.UiElement.Children, out var ch) || ch.First == 0) return null;
        var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 256);
        Console.WriteLine($"\nScanning {n} UiRoot children (incl. hidden) for Inventory / Gold text:");
        long? bestGold = null;
        for (var i = 0; i < n; i++)
        {
            var child = Ptr(reader, (nint)ch.First + i * 8);
            if (child == 0) continue;
            var texts = new List<(string Path, string Text)>();
            CollectTexts(reader, child, $"{i}", 0, 8, texts, 200);
            var isInv = texts.Any(t => t.Text.Equals("Inventory", StringComparison.OrdinalIgnoreCase)
                                    || t.Text.Contains("Gold", StringComparison.OrdinalIgnoreCase));
            if (!isInv) continue;
            Console.WriteLine($"  UiRoot[{i}] ({texts.Count} text nodes):");
            for (var ti = 0; ti < texts.Count; ti++)
            {
                var (p, t) = texts[ti];
                if (t.Equals("Your Gold:", StringComparison.OrdinalIgnoreCase) && ti + 1 < texts.Count)
                {
                    var next = texts[ti + 1].Text.Replace(",", "").Trim();
                    Console.WriteLine($"    [{p}] \"{t}\" -> [{texts[ti + 1].Path}] \"{texts[ti + 1].Text}\"");
                    if (long.TryParse(next, out var gv) && gv > 0) bestGold = gv;
                }
            }
        }
        return bestGold;
    }

    private static void CollectTexts(MemoryReader reader, nint el, string path, int depth, int maxDepth, List<(string, string)> outList, int cap)
    {
        if (el == 0 || depth > maxDepth || outList.Count >= cap) return;
        var t = ReadStdWString(reader, el + Poe2.UiElement.Text).Trim();
        if (t.Length > 0) outList.Add((path, t));
        if (!reader.TryReadStruct<StdVector>(el + Poe2.UiElement.Children, out var ch) || ch.First == 0) return;
        var span = (long)ch.Last - (long)ch.First;
        if (span <= 0 || span > 0x1000) return;
        var count = (int)(span / 8);
        for (var i = 0; i < count && outList.Count < cap; i++)
            CollectTexts(reader, Ptr(reader, (nint)ch.First + i * 8), $"{path}.{i}", depth + 1, maxDepth, outList, cap);
    }

    private static byte ReadByte(MemoryReader reader, nint addr)
        => reader.TryReadStruct<byte>(addr, out var b) ? b : (byte)0;

    private static (nint File, nint Rows, int Stride, int Count) FindStatsDat(
        MemoryReader reader, nint igs, nint ai, nint statsComp, nint sds)
    {
        var seen = new HashSet<nint>();
        nint CheckHolder(nint cand)
        {
            if (cand == 0 || !seen.Add(cand)) return 0;
            var fnPtr = Ptr(reader, cand + Poe2.AreaInfo.FileName);
            if (fnPtr == 0) return 0;
            var fn = reader.ReadStringUtf16(fnPtr, 80);
            return fn.EndsWith("Stats.dat", StringComparison.OrdinalIgnoreCase) ? cand : 0;
        }

        nint fileHolder = 0;
        if (sds != 0 && reader.TryReadStruct<StdVector>(sds + Poe2.ServerData.PlayerInventoriesVec, out var invs))
        {
            var span = (long)invs.Last - (long)invs.First;
            if (invs.First != 0 && span > 0 && span < 0x10000)
            {
                var nInv = (int)(span / Poe2.ServerData.InvArrayStride);
                for (var i = 0; i < nInv && fileHolder == 0; i++)
                {
                    var invPtr = Ptr(reader, (nint)invs.First + i * Poe2.ServerData.InvArrayStride + Poe2.ServerData.InvArrayPtr);
                    if (invPtr == 0 || !reader.TryReadStruct<StdVector>(invPtr + Poe2.Inventory.ItemListVec, out var items)) continue;
                    var ispan = (long)items.Last - (long)items.First;
                    if (items.First == 0 || ispan <= 0 || ispan > 0x4000) continue;
                    var nIt = (int)(ispan / 8);
                    for (var j = 0; j < nIt && fileHolder == 0; j++)
                    {
                        var ii = Ptr(reader, (nint)items.First + j * 8);
                        var itemEnt = ii != 0 ? Ptr(reader, ii + Poe2.InventoryItem.Item) : 0;
                        if (itemEnt == 0) continue;
                        var mods = ReadComponents(reader, itemEnt).GetValueOrDefault("Mods");
                        if (mods == 0) continue;
                        foreach (var moff in new[] { Poe2.ModsComponent.ExplicitMods, Poe2.ModsComponent.ImplicitMods })
                        {
                            if (!reader.TryReadStruct<StdVector>(mods + moff, out var mv)) continue;
                            var mspan = (long)mv.Last - (long)mv.First;
                            if (mv.First == 0 || mspan <= 0 || mspan > 0x1000) continue;
                            var row = Ptr(reader, (nint)mv.First + Poe2.ModsComponent.ModRecordPtr);
                            if (row == 0) continue;
                            var rbuf = new byte[0x180];
                            var rg = reader.TryReadBytes(row, rbuf);
                            for (var ro = 0; ro + 8 <= rg; ro++)
                            {
                                var qp = (nint)BitConverter.ToInt64(rbuf, ro);
                                if (qp < 0x10000 || qp >= 0x7FFFFFFFFFFF) continue;
                                fileHolder = CheckHolder(qp);
                                if (fileHolder != 0) break;
                            }
                            if (fileHolder != 0) break;
                        }
                    }
                }
            }
        }
        if (fileHolder == 0) return (0, 0, 0, 0);
        var table = Ptr(reader, fileHolder + Poe2.AreaInfo.Table);
        if (table == 0 || !reader.TryReadStruct<StdVector>(table, out var rows) || rows.First == 0)
            return (fileHolder, 0, 0, 0);
        var bytes = (long)rows.Last - (long)rows.First;
        for (var stride = 0x10; stride <= 0x200; stride++)
        {
            if (bytes % stride != 0) continue;
            var count = (int)(bytes / stride);
            if (count < 5000 || count > 60000) continue;
            var ok = 0;
            for (var i = 0; i < 12; i++)
            {
                var p = Ptr(reader, (nint)rows.First + i * stride);
                if (p == 0) break;
                var s = reader.ReadStringUtf16(p, 64);
                if (s.Length >= 3 && s.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or '%' or '+' or '-'))
                    ok++;
            }
            if (ok >= 10) return (fileHolder, (nint)rows.First, stride, count);
        }
        return (fileHolder, (nint)rows.First, 0, 0);
    }

    private static Dictionary<int, int> ReadStatVec(MemoryReader reader, nint vecAddr)
    {
        var d = new Dictionary<int, int>();
        if (vecAddr == 0 || !reader.TryReadStruct<StdVector>(vecAddr, out var v) || v.First == 0) return d;
        var span = (long)v.Last - (long)v.First;
        if (span <= 0 || span > 0x40000 || span % 8 != 0) return d;
        var buf = new byte[span];
        if (reader.TryReadBytes((nint)v.First, buf) != buf.Length) return d;
        var n = (int)(span / 8);
        var prev = -1;
        for (var i = 0; i < n; i++)
        {
            var k = BitConverter.ToInt32(buf, i * 8);
            var val = BitConverter.ToInt32(buf, i * 8 + 4);
            if (k <= prev || k > 40000) return new Dictionary<int, int>();
            prev = k;
            d[k] = val;
        }
        return d;
    }

    private static void SearchGoldValue(
        MemoryReader reader, nint serverData, nint sds, nint playerComp, nint invComp, nint ai, nint igs, long needle)
    {
        var targets = new (string Name, nint Base, int Len)[]
        {
            ("ServerData", serverData, 0x20000),
            ("ServerDataStructure", sds, 0x8000),
            ("PlayerComp", playerComp, 0x800),
            ("InventoriesComp", invComp, 0x800),
            ("AreaInstance", ai, 0x2000),
            ("InGameState", igs, 0x2000),
        };
        foreach (var (name, addr, len) in targets)
        {
            if (addr == 0) continue;
            var buf = new byte[len];
            var got = reader.TryReadBytes(addr, buf);
            for (var off = 0; off + 4 <= got; off += 4)
            {
                if (BitConverter.ToInt32(buf, off) == needle)
                    Console.WriteLine($"  MATCH i32 {name}+0x{off:X4} = {needle:N0}");
            }
        }
        // Also scan 1-hop sub-objects of ServerDataStructure and ServerData (up to 0x1000 each)
        if (sds != 0)
        {
            var sbuf = new byte[0x1000];
            var sgot = reader.TryReadBytes(sds, sbuf);
            var seen = new HashSet<nint>();
            for (var off = 0; off + 8 <= sgot; off += 8)
            {
                var p = (nint)BitConverter.ToInt64(sbuf, off);
                if (p < 0x10000 || p >= 0x7FFFFFFFFFFF || !seen.Add(p)) continue;
                var sub = new byte[0x800];
                var got = reader.TryReadBytes(p, sub);
                for (var o2 = 0; o2 + 4 <= got; o2 += 4)
                    if (BitConverter.ToInt32(sub, o2) == needle)
                        Console.WriteLine($"  MATCH i32 SDS+0x{off:X3} -> +0x{o2:X3} = {needle:N0}");
            }
        }
        // Also check 1-hop pointers inside ServerData (0..0x8000) and full private heap scan
        if (serverData != 0)
        {
            var sdbuf = new byte[0x8000];
            var sdgot = reader.TryReadBytes(serverData, sdbuf);
            var seen = new HashSet<nint>();
            for (var off = 0; off + 8 <= sdgot; off += 8)
            {
                var p = (nint)BitConverter.ToInt64(sdbuf, off);
                if (p < 0x10000 || p >= 0x7FFFFFFFFFFF || !seen.Add(p)) continue;
                var sub = new byte[0x400];
                var got = reader.TryReadBytes(p, sub);
                for (var o2 = 0; o2 + 4 <= got; o2 += 4)
                    if (BitConverter.ToInt32(sub, o2) == needle)
                        Console.WriteLine($"  MATCH i32 ServerData+0x{off:X4} -> +0x{o2:X3} = {needle:N0}");
            }
        }
        // Full private heap scan for exact int32 == needle, plus anchor distance check
        var anchors = new (string Name, nint Addr)[]
        {
            ("ServerData", serverData), ("SDS", sds), ("AreaInstance", ai),
            ("InGameState", igs), ("PlayerComp", playerComp), ("InvComp", invComp)
        };
        var hits = new List<nint>();
        var regions = reader.Process.EnumerateReadableRegions(privateOnly: true).ToArray();
        var chunk = new byte[1024 * 1024];
        foreach (var (rBase, rSize) in regions)
        {
            long off = 0;
            while (off < rSize && hits.Count < 40)
            {
                var toRead = (int)Math.Min(chunk.Length, rSize - off);
                var got = reader.TryReadBytes(rBase + (nint)off, chunk.AsSpan(0, toRead));
                if (got <= 0) break;
                for (var i = 0; i + 4 <= got; i += 4)
                {
                    if (BitConverter.ToInt32(chunk, i) == needle)
                    {
                        var addr = rBase + (nint)(off + i);
                        hits.Add(addr);
                        var near = anchors.Where(a => a.Addr != 0 && Math.Abs((long)addr - (long)a.Addr) < 0x100000)
                            .Select(a => $"{a.Name}{(long)addr - (long)a.Addr:+#X;-#X;+0}").ToArray();
                        Console.WriteLine($"  HEAP HIT 0x{addr:X}  {(near.Length > 0 ? string.Join(", ", near) : "")}");
                    }
                }
                off += got;
            }
        }
        Console.WriteLine($"  Total heap hits for {needle:N0}: {hits.Count}");
        // If we got heap hits, check if any pointer in ServerData/SDS/AreaInstance/InGameState/PlayerComp/InvComp points near a hit
        if (hits.Count > 0)
        {
            foreach (var (name, addr, len) in targets)
            {
                if (addr == 0) continue;
                var buf = new byte[len];
                var got = reader.TryReadBytes(addr, buf);
                for (var off = 0; off + 8 <= got; off += 8)
                {
                    var p = (nint)BitConverter.ToInt64(buf, off);
                    if (p < 0x10000 || p >= 0x7FFFFFFFFFFF) continue;
                    foreach (var h in hits)
                    {
                        var d = (long)h - (long)p;
                        if (d is >= 0 and < 0x10000)
                            Console.WriteLine($"  BACKREF {name}+0x{off:X4} -> 0x{p:X} + 0x{d:X4} == 0x{h:X}");
                    }
                }
            }
        }
        // Also scan PlayerInventories
        if (sds != 0 && reader.TryReadStruct<StdVector>(sds + Poe2.ServerData.PlayerInventoriesVec, out var invs))
        {
            var span = (long)invs.Last - (long)invs.First;
            if (invs.First != 0 && span > 0 && span < 0x10000)
            {
                var count = (int)(span / Poe2.ServerData.InvArrayStride);
                for (var i = 0; i < count; i++)
                {
                    var entry = (nint)invs.First + i * Poe2.ServerData.InvArrayStride;
                    reader.TryReadStruct<int>(entry + Poe2.ServerData.InvArrayId, out var id);
                    var invPtr = Ptr(reader, entry + Poe2.ServerData.InvArrayPtr);
                    if (invPtr == 0) continue;
                    var ibuf = new byte[0x400];
                    var igot = reader.TryReadBytes(invPtr, ibuf);
                    for (var off = 0; off + 4 <= igot; off += 4)
                        if (BitConverter.ToInt32(ibuf, off) == needle)
                            Console.WriteLine($"  MATCH i32 Inv[{i}](id={id})+0x{off:X3} = {needle:N0}");
                }
            }
        }
    }

    private static void WatchForGold(
        MemoryReader reader, nint serverData, nint sds, nint playerComp, nint invComp, int secs)
    {
        Console.WriteLine($"\n=== Watching for {secs}s ===");
        var targets = new (string Name, nint Base, int Len)[]
        {
            ("ServerData", serverData, 0x20000),
            ("SDS", sds, 0x8000),
            ("Player", playerComp, 0x600),
            ("InvComp", invComp, 0x600),
        };
        var baseSnaps = new Dictionary<string, byte[]>();
        foreach (var (name, addr, len) in targets)
        {
            if (addr == 0) continue;
            var buf = new byte[len];
            var got = reader.TryReadBytes(addr, buf);
            Array.Resize(ref buf, got);
            baseSnaps[name] = buf;
        }
        Thread.Sleep(secs * 1000);
        foreach (var (name, addr, _) in targets)
        {
            if (!baseSnaps.TryGetValue(name, out var before)) continue;
            var after = new byte[before.Length];
            var got = reader.TryReadBytes(addr, after);
            var n = Math.Min(got, before.Length);
            for (var off = 0; off + 4 <= n; off += 4)
            {
                var a = BitConverter.ToInt32(before, off);
                var b = BitConverter.ToInt32(after, off);
                if (a == b) continue;
                var delta = (long)b - a;
                if (a >= 0 && b >= 0 && a <= 500_000_000 && b <= 500_000_000 && Math.Abs(delta) is >= 1 and <= 100_000)
                    Console.WriteLine($"  DIFF {name}+0x{off:X4}: {a:N0} -> {b:N0}  ({delta:+#,##0;-#,##0})");
            }
        }
    }

    private static Dictionary<string, nint> ReadComponents(MemoryReader reader, nint entity)
    {
        var result = new Dictionary<string, nint>(StringComparer.Ordinal);
        var details = Ptr(reader, entity + Poe2.Entity.EntityDetailsPtr);
        if (details == 0) return result;
        var lookup = Ptr(reader, details + Poe2.EntityDetails.ComponentLookUpPtr);
        if (lookup == 0) return result;
        if (!reader.TryReadStruct<StdVector>(entity + Poe2.Entity.ComponentList, out var cl)) return result;
        if (!reader.TryReadStruct<StdVector>(lookup + Poe2.ComponentLookUp.NameAndIndexBucket, out var bucket)) return result;
        var compCount = (int)(((long)cl.Last - (long)cl.First) / 8);
        var bSpan = (long)bucket.Last - (long)bucket.First;
        if (bucket.First == 0 || bSpan <= 0 || bSpan > 0x10000) return result;
        var bCount = (int)(bSpan / Poe2.ComponentLookUp.EntryStride);
        for (var i = 0; i < bCount; i++)
        {
            var e = (nint)bucket.First + i * Poe2.ComponentLookUp.EntryStride;
            var np = Ptr(reader, e);
            if (np == 0) continue;
            if (!reader.TryReadStruct<int>(e + 8, out var idx) || idx < 0 || idx >= compCount) continue;
            var name = reader.ReadStringUtf8(np, 64);
            if (string.IsNullOrEmpty(name)) continue;
            var comp = Ptr(reader, (nint)cl.First + idx * 8);
            if (comp != 0) result[name] = comp;
        }
        return result;
    }

    private static string ReadStdWString(MemoryReader reader, nint addr)
    {
        if (!reader.TryReadStruct<long>(addr + 0x10, out var len) || len <= 0 || len > 256) return "";
        if (!reader.TryReadStruct<long>(addr + 0x18, out var cap) || cap < len || cap > 4096) return "";
        var src = cap >= 8 ? Ptr(reader, addr) : addr;
        if (src == 0) return "";
        var buf = new byte[len * 2];
        return reader.TryReadBytes(src, buf) == buf.Length ? System.Text.Encoding.Unicode.GetString(buf) : "";
    }
}
