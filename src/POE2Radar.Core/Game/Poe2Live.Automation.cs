using System.Text;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    public sealed record HotbarSkill(
        int SlotIndex,
        string KeyLabel,
        uint SkillId,
        string InternalName,
        string DisplayName,
        bool CanBeUsed,
        bool IsOnCooldown,
        int RemainingUses,
        int MaxUses,
        int CooldownMs,
        int ActiveCooldownCount);

    public sealed record PlayerBuff(
        string Name,
        float Timer,
        float MaxTime,
        int Charges,
        bool IsInfinite);

    public sealed record AutomationSnapshot(
        IReadOnlyList<HotbarSkill> HotbarSkills,
        IReadOnlyList<PlayerBuff> Buffs,
        bool IsGamePaused,
        bool IsChatOpen,
        bool IsInHideoutOrTown)
    {
        public static readonly AutomationSnapshot Empty =
            new(Array.Empty<HotbarSkill>(), Array.Empty<PlayerBuff>(), false, false, false);
    }

    // Per-localPlayer caches (cleared whenever localPlayer changes on zone transition).
    private nint _autoPlayerKey;
    private nint _autoActorComp;
    private nint _autoBuffsComp;
    private readonly Dictionary<nint, (string InternalName, string DisplayName)> _skillNameCache = new();
    private readonly Dictionary<nint, string> _buffDefNameCache = new();

    private void EnsureAutomationPlayer(nint localPlayer)
    {
        if (localPlayer == _autoPlayerKey) return;
        _autoPlayerKey = localPlayer;
        _autoActorComp = localPlayer != 0 ? ResolveComponent(localPlayer, "Actor") : 0;
        _autoBuffsComp = localPlayer != 0 ? ResolveComponent(localPlayer, "Buffs") : 0;
        _skillNameCache.Clear();
    }

    /// <summary>
    /// Reads the live hotbar skills, cooldown states, player buffs, and UI pause/chat blockers
    /// for the Automation engine. Safe to call on the world thread (~30 Hz).
    /// </summary>
    public AutomationSnapshot ReadAutomationState(nint inGameState, nint areaInstance, nint localPlayer)
    {
        if (inGameState == 0 || localPlayer == 0) return AutomationSnapshot.Empty;
        EnsureAutomationPlayer(localPlayer);

        var (hud, chat) = ResolveHudAndChat(inGameState);
        var isPaused = false;
        var isChatOpen = false;
        if (hud != 0)
        {
            var leftCluster = GetUiChild(hud, Poe2.HotbarUi.LeftClusterChild);
            var pauseBanner = leftCluster != 0 ? GetUiChild(leftCluster, Poe2.HotbarUi.GamePausedChild) : 0;
            isPaused = pauseBanner != 0 && IsVisible(pauseBanner);
        }
        if (chat != 0)
        {
            var chatInput = GetUiChild(chat, Poe2.HotbarUi.ChatInputChild);
            var chatTabs = GetUiChild(chat, Poe2.HotbarUi.ChatTabsChild);
            isChatOpen = (chatInput != 0 && IsVisible(chatInput)) || (chatTabs != 0 && IsVisible(chatTabs));
        }

        var skills = ReadHotbarSkills(hud);
        var buffs = ReadPlayerBuffs();
        var code = areaInstance != 0 ? AreaCode(areaInstance) : "";
        var name = areaInstance != 0 ? AreaName(areaInstance) : "";
        var inTown = IsTownOrHideout(code, name);

        return new AutomationSnapshot(skills, buffs, isPaused, isChatOpen, inTown);
    }

    public static bool IsTownOrHideout(string areaCode, string areaName)
    {
        if (areaCode.Contains("Hideout", StringComparison.OrdinalIgnoreCase)
            || areaCode.Contains("Town", StringComparison.OrdinalIgnoreCase)
            || areaName.Contains("Hideout", StringComparison.OrdinalIgnoreCase)
            || areaName.Contains("Encampment", StringComparison.OrdinalIgnoreCase)
            || areaName.Contains("Caravan", StringComparison.OrdinalIgnoreCase)
            || areaName.Contains("Refuge", StringComparison.OrdinalIgnoreCase)
            || areaName.Equals("Kingsmarch", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private (nint hud, nint chat) ResolveHudAndChat(nint inGameState)
    {
        var root = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (root == 0 || !_reader.TryReadStruct<StdVector>(root + Poe2.UiElement.Children, out var ch) || ch.First == 0)
            return (0, 0);
        var count = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 256);

        nint hud = 0;
        // Prefer the validated index (102), then check ±2 in case league UI shifts UiRoot children.
        int[] candidates =
        [
            Poe2.HotbarUi.HudChildIndex,
            Poe2.HotbarUi.HudChildIndex + 1,
            Poe2.HotbarUi.HudChildIndex - 1,
            Poe2.HotbarUi.HudChildIndex + 2,
            Poe2.HotbarUi.HudChildIndex - 2,
        ];
        foreach (var idx in candidates)
        {
            if (idx < 0 || idx >= count) continue;
            var cand = Ptr((nint)ch.First + idx * 8);
            var right = GetUiChild(cand, Poe2.HotbarUi.RightClusterChild);
            var bar = right != 0 ? GetUiChild(right, Poe2.HotbarUi.SkillBarChild) : 0;
            if (bar != 0 && GetUiChildCount(bar) is >= 10 and <= 20)
            {
                hud = cand;
                break;
            }
        }

        var chat = Poe2.HotbarUi.ChatChildIndex < count
            ? Ptr((nint)ch.First + Poe2.HotbarUi.ChatChildIndex * 8)
            : 0;

        return (hud, chat);
    }

    private List<HotbarSkill> ReadHotbarSkills(nint hud)
    {
        var result = new List<HotbarSkill>(13);
        if (hud == 0) return result;
        var right = GetUiChild(hud, Poe2.HotbarUi.RightClusterChild);
        var bar = right != 0 ? GetUiChild(right, Poe2.HotbarUi.SkillBarChild) : 0;
        if (bar == 0 || !_reader.TryReadStruct<StdVector>(bar + Poe2.UiElement.Children, out var ch) || ch.First == 0)
            return result;

        // Read ActorCooldowns once so we can join by uint32 SkillId in O(1).
        var cooldowns = ReadActorCooldowns();

        var count = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 16);
        for (var i = 0; i < count; i++)
        {
            var slotEl = Ptr((nint)ch.First + i * 8);
            if (slotEl == 0) continue;
            var sk = Ptr(slotEl + Poe2.HotbarUi.SlotActorSkillPtr);
            if (sk == 0) continue; // slot unbound

            _reader.TryReadStruct<uint>(slotEl + Poe2.HotbarUi.SlotSkillId, out var skillId);
            if (skillId == 0) _reader.TryReadStruct<uint>(sk + Poe2.ActorSkill.SkillId, out skillId);
            _reader.TryReadStruct<int>(slotEl + Poe2.HotbarUi.SlotIndex, out var slotIdx);
            if (slotIdx < 0 || slotIdx > 15) slotIdx = i;

            var (internalName, displayName) = ResolveActorSkillNames(sk);
            if (internalName.Length == 0 && displayName.Length == 0) continue;

            var keyLabel = ReadHotbarSlotKeyLabel(slotEl, slotIdx);

            // Cooldown & usability state
            var maxUses = 1;
            var cooldownMs = 0;
            var activeCd = 0;
            if (skillId != 0 && cooldowns.TryGetValue(skillId, out var cd))
            {
                maxUses = cd.MaxUses > 0 ? cd.MaxUses : 1;
                cooldownMs = cd.CooldownMs;
                activeCd = cd.ActiveCount;
            }
            else if (_reader.TryReadStruct<int>(sk + Poe2.ActorSkill.HasCooldown, out var hasCd) && hasCd != 0)
            {
                _reader.TryReadStruct<int>(sk + Poe2.ActorSkill.CooldownMs, out cooldownMs);
            }

            var remainingUses = Math.Max(0, maxUses - activeCd);
            var isOnCooldown = cooldownMs > 0 && remainingUses <= 0;
            var canBeUsed = !isOnCooldown;

            result.Add(new HotbarSkill(
                slotIdx,
                keyLabel,
                skillId,
                internalName,
                displayName.Length > 0 ? displayName : internalName,
                canBeUsed,
                isOnCooldown,
                remainingUses,
                maxUses,
                cooldownMs,
                activeCd));
        }
        return result;
    }

    private readonly record struct CooldownEntry(int MaxUses, int CooldownMs, int ActiveCount);

    private Dictionary<uint, CooldownEntry> ReadActorCooldowns()
    {
        var map = new Dictionary<uint, CooldownEntry>(8);
        if (_autoActorComp == 0) return map;
        if (!_reader.TryReadStruct<StdVector>(_autoActorComp + Poe2.Actor.ActorCooldownsVec, out var vec) || vec.First == 0)
            return map;
        var bytes = (long)vec.Last - (long)vec.First;
        if (bytes <= 0 || bytes > 0x4000) return map;
        var count = (int)(bytes / Poe2.ActorCooldown.Stride);
        for (var i = 0; i < count; i++)
        {
            var e = (nint)vec.First + i * Poe2.ActorCooldown.Stride;
            if (!_reader.TryReadStruct<uint>(e + Poe2.ActorCooldown.SkillId, out var skId) || skId == 0) continue;
            _reader.TryReadStruct<int>(e + Poe2.ActorCooldown.MaxUses, out var maxUses);
            _reader.TryReadStruct<int>(e + Poe2.ActorCooldown.CooldownMs, out var cdMs);
            _reader.TryReadStruct<StdVector>(e + Poe2.ActorCooldown.TimersVec, out var tVec);
            var active = 0;
            if (tVec.First >= 0x10000 && tVec.Last > tVec.First && tVec.End >= tVec.Last)
            {
                var tBytes = (long)tVec.Last - (long)tVec.First;
                if (tBytes > 0 && tBytes < 0x1000)
                    active = Math.Max(1, (int)(tBytes / Poe2.ActorCooldown.TimerStride));
            }
            map[skId] = new CooldownEntry(maxUses, cdMs, active);
        }
        return map;
    }

    private (string InternalName, string DisplayName) ResolveActorSkillNames(nint sk)
    {
        if (_skillNameCache.TryGetValue(sk, out var cached)) return cached;
        var gepl = Ptr(sk + Poe2.ActorSkill.GrantedEffectsPerLevelPtr);
        var ge = gepl != 0 ? Ptr(gepl + Poe2.ActorSkill.GeplGrantedEffectPtr) : 0;
        var act = ge != 0 ? Ptr(ge + Poe2.ActorSkill.GrantedEffectActiveSkill) : 0;
        var iname = act != 0 ? ReadNullTerminatedUtf16(Ptr(act + Poe2.ActorSkill.ActiveSkillInternalName), 64) : "";
        var dname = act != 0 ? ReadNullTerminatedUtf16(Ptr(act + Poe2.ActorSkill.ActiveSkillDisplayName), 64) : "";
        if (iname.Length == 0 && ge != 0)
            iname = ReadNullTerminatedUtf16(Ptr(ge), 64);
        var pair = (iname, dname);
        if (iname.Length > 0 || dname.Length > 0)
            _skillNameCache[sk] = pair;
        return pair;
    }

    private string ReadHotbarSlotKeyLabel(nint slotEl, int slotIdx)
    {
        // Slots 0, 1, 2 are mouse buttons (LMB / MMB / RMB) and have icon art rather than text.
        var found = FindFirstShortText(slotEl, 4);
        if (found.Length > 0) return found;
        return slotIdx switch
        {
            0 => "LMB",
            1 => "MMB",
            2 => "RMB",
            _ => $"Slot{slotIdx}",
        };
    }

    private string FindFirstShortText(nint el, int depth)
    {
        if (el == 0) return "";
        var t = ReadStdWString(el + Poe2.UiElement.Text).Trim();
        if (t.Length is > 0 and <= 16) return t;
        if (depth <= 0) return "";
        if (!_reader.TryReadStruct<StdVector>(el + Poe2.UiElement.Children, out var ch) || ch.First == 0) return "";
        var n = (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 24);
        // Keybind label typically lives in the last child (ch[16]), so scan backwards first!
        for (var i = n - 1; i >= 0; i--)
        {
            var hit = FindFirstShortText(Ptr((nint)ch.First + i * 8), depth - 1);
            if (hit.Length > 0) return hit;
        }
        return "";
    }

    private List<PlayerBuff> ReadPlayerBuffs()
    {
        var list = new List<PlayerBuff>(16);
        if (_autoBuffsComp == 0) return list;
        if (!_reader.TryReadStruct<StdVector>(_autoBuffsComp + Poe2.BuffsComponent.BuffsVec, out var vec) || vec.First == 0)
            return list;
        var count = (int)Math.Min(((long)vec.Last - (long)vec.First) / 8, 128);
        if (count <= 0) return list;

        var merged = new Dictionary<string, (float timer, float maxTime, int charges, bool inf)>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < count; i++)
        {
            var bp = Ptr((nint)vec.First + i * 8);
            if (bp == 0) continue;
            var def = Ptr(bp + Poe2.Buff.DefinitionPtr);
            if (def == 0) continue;
            if (!_buffDefNameCache.TryGetValue(def, out var name))
            {
                name = ReadNullTerminatedUtf16(Ptr(def + Poe2.Buff.DefNamePtr), 80);
                if (name.Length > 0) _buffDefNameCache[def] = name;
            }
            if (name.Length == 0) continue;

            _reader.TryReadStruct<float>(bp + Poe2.Buff.MaxTime, out var maxTime);
            _reader.TryReadStruct<float>(bp + Poe2.Buff.Timer, out var timer);
            _reader.TryReadStruct<ushort>(bp + Poe2.Buff.Charges, out var charges);
            var isInf = float.IsInfinity(maxTime) || float.IsInfinity(timer) || float.IsNaN(timer) || maxTime <= 0f;
            if (isInf) { timer = 0f; maxTime = 0f; }
            var c = charges > 0 ? charges : 1;

            if (merged.TryGetValue(name, out var prev))
            {
                merged[name] = (
                    Math.Max(prev.timer, timer),
                    Math.Max(prev.maxTime, maxTime),
                    prev.charges + c,
                    prev.inf && isInf);
            }
            else
            {
                merged[name] = (timer, maxTime, c, isInf);
            }
        }

        foreach (var (name, v) in merged)
            list.Add(new PlayerBuff(name, v.timer, v.maxTime, v.charges, v.inf));
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private nint GetUiChild(nint parent, int index)
    {
        if (parent == 0 || index < 0) return 0;
        if (!_reader.TryReadStruct<StdVector>(parent + Poe2.UiElement.Children, out var ch) || ch.First == 0) return 0;
        var count = (long)ch.Last - (long)ch.First;
        if (index * 8L >= count) return 0;
        return Ptr((nint)ch.First + index * 8);
    }

    private int GetUiChildCount(nint parent)
    {
        if (parent == 0) return 0;
        if (!_reader.TryReadStruct<StdVector>(parent + Poe2.UiElement.Children, out var ch) || ch.First == 0 || ch.Last < ch.First)
            return 0;
        return (int)Math.Min(((long)ch.Last - (long)ch.First) / 8, 1024);
    }

    private string ReadNullTerminatedUtf16(nint ptr, int maxChars)
    {
        if (ptr < 0x10000 || ptr >= 0x7FFFFFFFFFFF) return "";
        var buf = new byte[maxChars * 2];
        var got = _reader.TryReadBytes(ptr, buf);
        if (got < 2) return "";
        var len = 0;
        for (var i = 0; i + 1 < got; i += 2)
        {
            var ch = (char)(buf[i] | (buf[i + 1] << 8));
            if (ch == '\0') break;
            if (ch < 0x20 || ch > 0x7E) return "";
            len++;
        }
        return len > 0 ? Encoding.Unicode.GetString(buf, 0, len * 2) : "";
    }
}
