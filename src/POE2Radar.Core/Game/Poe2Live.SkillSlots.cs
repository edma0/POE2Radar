namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    /// <summary>
    /// Reads the player's equipped skill names in exact Skills-panel slot order.
    /// Primary source: the Skills UI panel under UiRoot (preserves exact row order including
    /// ascendancy/weapon-granted skills like Demon Magus &amp; Skeletal Warrior and exact
    /// "Spectre: &lt;Name&gt;" labels, even while the panel is closed).
    /// Fallback: ServerData PlayerInventories Inv76 (granted skills) + Inv47 (skill gem slots),
    /// in case the Skills UI tree hasn't been populated yet since login.
    /// </summary>
    public List<string> ReadSkillSlotOrder(nint inGameState, nint areaInstance) =>
        ReadSkillSlotOrder(inGameState, areaInstance, out _);

    public List<string> ReadSkillSlotOrder(nint inGameState, nint areaInstance, out bool fromUi)
    {
        var result = new List<string>();
        fromUi = false;
        if (inGameState != 0)
            ReadSkillSlotsFromUi(inGameState, result);
        if (result.Count > 0)
        {
            fromUi = true;
            return result;
        }
        if (areaInstance != 0)
            ReadSkillSlotsFromInventories(areaInstance, result);
        return result;
    }

    private void ReadSkillSlotsFromUi(nint inGameState, List<string> dst)
    {
        var root = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (root == 0 || !ChildSpan(root, out var first, out var count)) return;

        for (long i = 0; i < count; i++)
        {
            var panel = Ptr(first + (nint)(i * 8));
            if (panel == 0) continue;
            // Fast filter: the Skills panel has a shallow child whose text is literally "Skills".
            if (!HasShallowText(panel, "Skills", 2)) continue;
            // Walk down to skill rows (elements with >= 7 children where child[6] == "Level:").
            CollectSkillRowNames(panel, 8, dst);
            if (dst.Count > 0) return;
        }
    }

    private bool HasShallowText(nint el, string target, int depth)
    {
        if (el == 0) return false;
        if (ReadStdWString(el + Poe2.UiElement.Text).Trim().Equals(target, StringComparison.OrdinalIgnoreCase))
            return true;
        if (depth <= 0 || !ChildSpan(el, out var first, out var count)) return false;
        var limit = Math.Min(count, 8);
        for (long i = 0; i < limit; i++)
        {
            var c = Ptr(first + (nint)(i * 8));
            if (c != 0 && HasShallowText(c, target, depth - 1)) return true;
        }
        return false;
    }

    private void CollectSkillRowNames(nint el, int depth, List<string> dst)
    {
        if (el == 0 || depth < 0 || dst.Count >= 128) return;
        if (!ChildSpan(el, out var first, out var count)) return;
        var n = Math.Min(count, 256);

        if (n >= 7)
        {
            var c6 = Ptr(first + 6 * 8);
            if (c6 != 0 && ReadStdWString(c6 + Poe2.UiElement.Text).Trim().Equals("Level:", StringComparison.Ordinal))
            {
                if (IsVisible(el))
                {
                    var c5 = Ptr(first + 5 * 8);
                    var name = c5 != 0 ? ReadStdWString(c5 + Poe2.UiElement.Text).Trim() : "";
                    if (name.Length > 0) dst.Add(name);
                }
                return;
            }
        }

        for (long i = 0; i < n; i++)
        {
            var c = Ptr(first + (nint)(i * 8));
            if (c != 0) CollectSkillRowNames(c, depth - 1, dst);
        }
    }

    private void ReadSkillSlotsFromInventories(nint areaInstance, List<string> dst)
    {
        var serverData = Ptr(areaInstance + Poe2.AreaInstance.ServerDataPtr);
        if (serverData == 0) return;
        if (!_reader.TryReadStruct<StdVector>(serverData + Poe2.ServerData.PlayerServerDataVec, out var psdVec) || psdVec.First == 0) return;
        var sds = Ptr((nint)psdVec.First);
        if (sds == 0) return;
        if (!_reader.TryReadStruct<StdVector>(sds + Poe2.ServerData.PlayerInventoriesVec, out var invVec) || invVec.First == 0) return;
        var invCount = ((long)invVec.Last - (long)invVec.First) / Poe2.ServerData.InvArrayStride;
        if (invCount is <= 0 or > 512) return;

        // Inv76 = granted/ascendancy skill gems (top of Skills panel), Inv47 = socketed skill gem slots (0..14).
        nint inv76 = 0, inv47 = 0;
        for (long i = 0; i < invCount; i++)
        {
            var entry = (nint)invVec.First + (nint)(i * Poe2.ServerData.InvArrayStride);
            if (!_reader.TryReadStruct<int>(entry + Poe2.ServerData.InvArrayId, out var id)) continue;
            if (id == 76) inv76 = Ptr(entry + Poe2.ServerData.InvArrayPtr);
            else if (id == 47) inv47 = Ptr(entry + Poe2.ServerData.InvArrayPtr);
        }

        if (inv76 != 0) AppendSkillInventory(inv76, dst);
        if (inv47 != 0) AppendSkillInventory(inv47, dst);
    }

    private void AppendSkillInventory(nint invPtr, List<string> dst)
    {
        if (!_reader.TryReadStruct<StdVector>(invPtr + Poe2.Inventory.ItemListVec, out var vec) || vec.First == 0) return;
        var n = Math.Min(((long)vec.Last - (long)vec.First) / 8, 64);
        var seen = new HashSet<nint>();
        var items = new List<(int SlotX, string Name)>();
        for (long i = 0; i < n; i++)
        {
            var slotPtr = Ptr((nint)vec.First + (nint)(i * 8));
            if (slotPtr == 0) continue;
            var item = Ptr(slotPtr + Poe2.InventoryItem.Item);
            if (item == 0 || !seen.Add(item)) continue;
            _reader.TryReadStruct<int>(slotPtr + Poe2.InventoryItem.SlotStartX, out var sx);
            var meta = ReadMetadata(item);
            if (string.IsNullOrEmpty(meta)) continue;
            var slash = meta.LastIndexOf('/');
            var leaf = slash >= 0 ? meta[(slash + 1)..] : meta;
            if (leaf.StartsWith("SkillGem", StringComparison.OrdinalIgnoreCase)) leaf = leaf["SkillGem".Length..];
            if (leaf.Length > 0) items.Add((sx, SplitCamelCase(leaf)));
        }
        items.Sort((a, b) => a.SlotX.CompareTo(b.SlotX));
        foreach (var (_, name) in items) dst.Add(name);
    }

    private static string SplitCamelCase(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length + 6);
        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (c == '_') { sb.Append(' '); continue; }
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(raw[i - 1]) && sb.Length > 0 && sb[^1] != ' ')
                sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}
