using NumVec2 = System.Numerics.Vector2;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Input;

namespace POE2Radar.Overlay.Automation;

/// <summary>
/// Evaluates user-defined hotbar skill automation rules against live vitals, hotbar skill
/// usability/cooldowns, active player buffs, and nearby targetable enemies.
/// Runs on the render thread (zero RPM calls — consumes pre-read vitals + world snapshot)
/// and dispatches opt-in scancode input via <see cref="SendInputNative"/> only when every
/// safety gate passes.
/// </summary>
internal sealed class AutomationEngine
{
    public sealed record RuleTelemetry(
        string Id,
        string Status,
        bool OnHotbar,
        string ResolvedKey,
        bool CanBeUsed,
        int RemainingUses,
        int MaxUses,
        double? LastUsedSec,
        int FireCount);

    public sealed record FireEvent(
        string TimeUtc,
        string RuleName,
        string SkillName,
        string Key,
        string Reason);

    public sealed record HotbarSkillTelemetry(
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
        double? LastUsedSec);

    public sealed record SeenBuffTelemetry(
        string Name,
        bool Active,
        bool IsInfinite,
        float Timer,
        int Charges,
        double LastActivatedSecAgo);

    public sealed record SeenSkillTelemetry(
        string InternalName,
        string DisplayName,
        bool OnHotbar,
        string KeyLabel,
        double? LastUsedSec);

    public sealed record Telemetry(
        bool InGame,
        bool InputEnabled,
        bool KillSwitchTripped,
        bool Enabled,
        string GlobalStatus,
        bool IsGamePaused,
        bool IsChatOpen,
        bool IsInHideoutOrTown,
        bool AnyPanelOpen,
        IReadOnlyList<HotbarSkillTelemetry> HotbarSkills,
        IReadOnlyList<Poe2Live.PlayerBuff> Buffs,
        IReadOnlyList<RuleTelemetry> Rules,
        IReadOnlyList<FireEvent> RecentFires,
        IReadOnlyList<SeenBuffTelemetry>? SeenBuffs = null,
        IReadOnlyList<SeenSkillTelemetry>? SeenSkills = null,
        string? CharacterName = null,
        string? ActiveProfileId = null)
    {
        public static readonly Telemetry Empty = new(
            false, false, false, false, "not in game", false, false, false, false,
            Array.Empty<HotbarSkillTelemetry>(), Array.Empty<Poe2Live.PlayerBuff>(),
            Array.Empty<RuleTelemetry>(), Array.Empty<FireEvent>(),
            Array.Empty<SeenBuffTelemetry>(), Array.Empty<SeenSkillTelemetry>(), "", "");
    }

    private sealed class SeenBuffState
    {
        public DateTime LastActivatedUtc;
        public DateTime LastSeenUtc;
        public float LastTimer;
        public bool WasInfinite;
        public bool CurrentlyActive;
    }

    private sealed class SeenSkillState
    {
        public string DisplayName = "";
        public DateTime LastActivityUtc;
    }

    private readonly Dictionary<string, DateTime> _skillLastUsedUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _prevActiveCooldown = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SeenBuffState> _seenBuffs = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _currBuffNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SeenSkillState> _seenSkills = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _ruleLastFiredUtc = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ruleFireCounts = new(StringComparer.Ordinal);
    private readonly Queue<FireEvent> _recentFires = new(16);
    private DateTime _lastGlobalFireUtc = DateTime.MinValue;
    private DateTime _lastTelemetryPublishUtc = DateTime.MinValue;
    private volatile Telemetry _telemetry = Telemetry.Empty;

    public Telemetry Snapshot => _telemetry;
    public string StatusNote => _telemetry.GlobalStatus;

    public void PublishNotInGame(bool inputEnabled, bool killSwitchTripped, AutomationSettings cfg)
    {
        var now = DateTime.UtcNow;
        if ((now - _lastTelemetryPublishUtc).TotalMilliseconds < 200) return;
        _lastTelemetryPublishUtc = now;
        _telemetry = new Telemetry(
            false, inputEnabled, killSwitchTripped, cfg.Enabled,
            !inputEnabled ? "OFF (research mode)"
            : killSwitchTripped ? "KILLED (F8)"
            : !cfg.Enabled ? "OFF"
            : "waiting (not in game)",
            false, false, false, false,
            Array.Empty<HotbarSkillTelemetry>(),
            Array.Empty<Poe2Live.PlayerBuff>(),
            Array.Empty<RuleTelemetry>(),
            _recentFires.Reverse().ToArray(),
            BuildSeenBuffs(now, Array.Empty<Poe2Live.PlayerBuff>()),
            BuildSeenSkills(now, Array.Empty<Poe2Live.HotbarSkill>()),
            "",
            cfg.ActiveProfile?.Id ?? "");
    }

    public void Tick(
        AutomationSettings cfg,
        bool inputEnabled,
        bool killSwitchTripped,
        bool isForeground,
        Poe2Live.Vitals? vitals,
        NumVec2 playerGrid,
        Poe2Live.OpenPanels openPanels,
        Poe2Live.AutomationSnapshot game,
        IReadOnlyList<Poe2Live.EntityDot> entities,
        string? characterName = null)
    {
        var now = DateTime.UtcNow;

        // Track manual cooldown activations & session-seen skills so "Time Since Used" and
        // the skill history reflect every skill bound/used since the HUD started.
        foreach (var sk in game.HotbarSkills)
        {
            if (string.IsNullOrEmpty(sk.InternalName)) continue;
            var castDetected = _prevActiveCooldown.TryGetValue(sk.InternalName, out var prevCd)
                               && sk.ActiveCooldownCount > prevCd;
            if (castDetected)
                _skillLastUsedUtc[sk.InternalName] = now;
            _prevActiveCooldown[sk.InternalName] = sk.ActiveCooldownCount;

            if (!_seenSkills.TryGetValue(sk.InternalName, out var ss))
                _seenSkills[sk.InternalName] = new SeenSkillState { DisplayName = sk.DisplayName, LastActivityUtc = now };
            else
            {
                if (!string.IsNullOrEmpty(sk.DisplayName)) ss.DisplayName = sk.DisplayName;
                if (castDetected) ss.LastActivityUtc = now;
            }
        }

        // Track session-seen buffs: bump LastActivatedUtc whenever a buff appears fresh
        // (absent -> present) OR its timer refreshes upward, so newly triggered temporary buffs
        // jump to the very top of the buff picker above permanent auras/reservations.
        _currBuffNames.Clear();
        for (var i = 0; i < game.Buffs.Count; i++)
        {
            var b = game.Buffs[i];
            if (string.IsNullOrEmpty(b.Name)) continue;
            _currBuffNames.Add(b.Name);
            if (!_seenBuffs.TryGetValue(b.Name, out var sb))
            {
                _seenBuffs[b.Name] = new SeenBuffState
                {
                    LastActivatedUtc = now,
                    LastSeenUtc = now,
                    LastTimer = b.Timer,
                    WasInfinite = b.IsInfinite,
                    CurrentlyActive = true,
                };
            }
            else
            {
                var refreshed = !sb.CurrentlyActive || (!b.IsInfinite && b.Timer > sb.LastTimer + 0.35f);
                if (refreshed) sb.LastActivatedUtc = now;
                sb.LastSeenUtc = now;
                sb.LastTimer = b.Timer;
                sb.WasInfinite = b.IsInfinite;
                sb.CurrentlyActive = true;
            }
        }
        foreach (var (bName, sb) in _seenBuffs)
            if (sb.CurrentlyActive && !_currBuffNames.Contains(bName))
                sb.CurrentlyActive = false;

        var anyPanelOpen = openPanels != Poe2Live.OpenPanels.None;

        var activeProfile = cfg.ActiveProfile;
        var rules = activeProfile?.Rules ?? (IReadOnlyList<AutomationRule>)Array.Empty<AutomationRule>();

        // Determine global safety gate status.
        string? blocker = null;
        if (!inputEnabled) blocker = "OFF (research mode)";
        else if (killSwitchTripped) blocker = "KILLED (F8)";
        else if (!cfg.Enabled) blocker = "OFF";
        else if (activeProfile is null) blocker = "paused (no profile selected)";
        else if (vitals is null) blocker = "paused (vitals unreadable)";
        else if (vitals.Value.HpCur <= 0) blocker = "paused (dead)";
        else if (!isForeground) blocker = "paused (PoE2 not focused)";
        else if (game.IsGamePaused) blocker = "paused (game paused)";
        else if (game.IsChatOpen) blocker = "paused (chat open)";
        else if (cfg.PauseWhenPanelsOpen && anyPanelOpen) blocker = "paused (panel open)";
        else if (!cfg.AllowInHideoutOrTown && game.IsInHideoutOrTown) blocker = "paused (hideout/town)";

        var globalStatus = blocker ?? "armed";
        var canDispatch = blocker is null && (now - _lastGlobalFireUtc).TotalMilliseconds >= cfg.GlobalMinSpacingMs;

        var firedThisTick = false;
        var shouldPublish = (now - _lastTelemetryPublishUtc).TotalMilliseconds >= 180;
        List<RuleTelemetry>? ruleTelemetry = shouldPublish ? new List<RuleTelemetry>(rules.Count) : null;

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            var skill = FindHotbarSkill(game.HotbarSkills, rule);
            var onHotbar = skill is not null;
            var key = !string.IsNullOrWhiteSpace(rule.KeyOverride)
                ? rule.KeyOverride.Trim()
                : (skill?.KeyLabel ?? "");
            var skillKey = skill?.InternalName is { Length: > 0 } sn ? sn : rule.SkillInternalName;
            double? lastUsedSec = !string.IsNullOrEmpty(skillKey) && _skillLastUsedUtc.TryGetValue(skillKey, out var lu)
                ? Math.Round((now - lu).TotalSeconds, 1)
                : null;
            var fireCount = _ruleFireCounts.GetValueOrDefault(rule.Id);

            string ruleStatus;
            if (!rule.Enabled)
            {
                ruleStatus = "disabled";
            }
            else if (!onHotbar || skill is null)
            {
                // User requirement: if the rule's skill isn't on the hotbar, pause / don't fire.
                ruleStatus = "paused (not on hotbar)";
            }
            else if (!SendInputNative.CanParseKeyLabel(key))
            {
                ruleStatus = $"paused (unsupported key '{key}')";
            }
            else if (rule.RequireCanBeUsed && !skill.CanBeUsed)
            {
                ruleStatus = "on cooldown";
            }
            else if (_ruleLastFiredUtc.TryGetValue(rule.Id, out var lf)
                     && (now - lf).TotalMilliseconds < rule.CooldownMs)
            {
                var rem = (rule.CooldownMs - (now - lf).TotalMilliseconds) / 1000.0;
                ruleStatus = $"rule cd ({rem:0.1}s)";
            }
            else if (blocker is not null)
            {
                ruleStatus = blocker;
            }
            else if (vitals is { } v && EvaluateRule(rule, skill, v, playerGrid, game.Buffs, entities, now, out var reason))
            {
                if (canDispatch && !firedThisTick)
                {
                    var ok = SendInputNative.TryTapKeyLabel(key);
                    if (ok)
                    {
                        firedThisTick = true;
                        _lastGlobalFireUtc = now;
                        _ruleLastFiredUtc[rule.Id] = now;
                        if (!string.IsNullOrEmpty(skillKey))
                        {
                            _skillLastUsedUtc[skillKey] = now;
                            if (_seenSkills.TryGetValue(skillKey, out var ss)) ss.LastActivityUtc = now;
                        }
                        fireCount++;
                        _ruleFireCounts[rule.Id] = fireCount;
                        lastUsedSec = 0;

                        var label = !string.IsNullOrWhiteSpace(rule.Name) ? rule.Name : skill.DisplayName;
                        _recentFires.Enqueue(new FireEvent(
                            now.ToString("HH:mm:ss"),
                            label,
                            skill.DisplayName,
                            key,
                            reason));
                        while (_recentFires.Count > 16) _recentFires.Dequeue();

                        ruleStatus = $"fired ({reason})";
                        globalStatus = $"fired {skill.DisplayName} [{key}]";
                        shouldPublish = true;
                    }
                    else
                    {
                        ruleStatus = $"input failed ({key})";
                    }
                }
                else
                {
                    ruleStatus = "waiting (spacing)";
                }
            }
            else
            {
                ruleStatus = "armed";
            }

            if (ruleTelemetry is not null)
            {
                ruleTelemetry.Add(new RuleTelemetry(
                    rule.Id,
                    ruleStatus,
                    onHotbar,
                    key,
                    skill?.CanBeUsed ?? false,
                    skill?.RemainingUses ?? 0,
                    skill?.MaxUses ?? 0,
                    lastUsedSec,
                    fireCount));
            }
        }

        if (shouldPublish)
        {
            // If we fired mid-loop on a non-publish tick, rebuild the full rule telemetry cleanly.
            if (ruleTelemetry is null)
            {
                ruleTelemetry = new List<RuleTelemetry>(rules.Count);
                foreach (var rule in rules)
                {
                    var skill = FindHotbarSkill(game.HotbarSkills, rule);
                    var key = !string.IsNullOrWhiteSpace(rule.KeyOverride)
                        ? rule.KeyOverride.Trim()
                        : (skill?.KeyLabel ?? "");
                    var skKey = skill?.InternalName is { Length: > 0 } sn ? sn : rule.SkillInternalName;
                    double? luSec = !string.IsNullOrEmpty(skKey) && _skillLastUsedUtc.TryGetValue(skKey, out var lu)
                        ? Math.Round((now - lu).TotalSeconds, 1) : null;
                    var st = !rule.Enabled ? "disabled"
                        : skill is null ? "paused (not on hotbar)"
                        : rule.RequireCanBeUsed && !skill.CanBeUsed ? "on cooldown"
                        : blocker ?? "armed";
                    ruleTelemetry.Add(new RuleTelemetry(
                        rule.Id, st, skill is not null, key,
                        skill?.CanBeUsed ?? false, skill?.RemainingUses ?? 0, skill?.MaxUses ?? 0,
                        luSec, _ruleFireCounts.GetValueOrDefault(rule.Id)));
                }
            }

            var hotbarTel = new List<HotbarSkillTelemetry>(game.HotbarSkills.Count);
            foreach (var sk in game.HotbarSkills)
            {
                double? luSec = !string.IsNullOrEmpty(sk.InternalName) && _skillLastUsedUtc.TryGetValue(sk.InternalName, out var lu)
                    ? Math.Round((now - lu).TotalSeconds, 1) : null;
                hotbarTel.Add(new HotbarSkillTelemetry(
                    sk.SlotIndex, sk.KeyLabel, sk.SkillId, sk.InternalName, sk.DisplayName,
                    sk.CanBeUsed, sk.IsOnCooldown, sk.RemainingUses, sk.MaxUses, sk.CooldownMs, luSec));
            }

            _lastTelemetryPublishUtc = now;
            _telemetry = new Telemetry(
                true, inputEnabled, killSwitchTripped, cfg.Enabled,
                globalStatus, game.IsGamePaused, game.IsChatOpen, game.IsInHideoutOrTown, anyPanelOpen,
                hotbarTel, game.Buffs, ruleTelemetry, _recentFires.Reverse().ToArray(),
                BuildSeenBuffs(now, game.Buffs), BuildSeenSkills(now, game.HotbarSkills),
                characterName ?? "", activeProfile?.Id ?? "");
        }
    }

    private List<SeenBuffTelemetry> BuildSeenBuffs(DateTime now, IReadOnlyList<Poe2Live.PlayerBuff> liveBuffs)
    {
        var liveMap = new Dictionary<string, Poe2Live.PlayerBuff>(liveBuffs.Count, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < liveBuffs.Count; i++)
            liveMap[liveBuffs[i].Name] = liveBuffs[i];

        var list = new List<SeenBuffTelemetry>(_seenBuffs.Count);
        foreach (var (name, sb) in _seenBuffs)
        {
            var hasLive = liveMap.TryGetValue(name, out var lb);
            list.Add(new SeenBuffTelemetry(
                name,
                hasLive,
                hasLive ? lb!.IsInfinite : sb.WasInfinite,
                hasLive ? lb!.Timer : 0f,
                hasLive ? lb!.Charges : 0,
                Math.Round((now - sb.LastActivatedUtc).TotalSeconds, 1)));
        }
        // Most recently activated/refreshed first; timed buffs before permanent auras on ties.
        list.Sort((a, b) =>
        {
            var cmp = a.LastActivatedSecAgo.CompareTo(b.LastActivatedSecAgo);
            if (cmp != 0) return cmp;
            cmp = a.IsInfinite.CompareTo(b.IsInfinite);
            if (cmp != 0) return cmp;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    private List<SeenSkillTelemetry> BuildSeenSkills(DateTime now, IReadOnlyList<Poe2Live.HotbarSkill> liveSkills)
    {
        var liveMap = new Dictionary<string, Poe2Live.HotbarSkill>(liveSkills.Count, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < liveSkills.Count; i++)
            liveMap[liveSkills[i].InternalName] = liveSkills[i];

        var ordered = _seenSkills
            .OrderByDescending(kv => _skillLastUsedUtc.TryGetValue(kv.Key, out var lu) ? lu : kv.Value.LastActivityUtc)
            .ThenBy(kv => kv.Value.DisplayName, StringComparer.OrdinalIgnoreCase);

        var list = new List<SeenSkillTelemetry>(_seenSkills.Count);
        foreach (var (iname, st) in ordered)
        {
            var onBar = liveMap.TryGetValue(iname, out var ls);
            double? luSec = _skillLastUsedUtc.TryGetValue(iname, out var lu)
                ? Math.Round((now - lu).TotalSeconds, 1) : null;
            list.Add(new SeenSkillTelemetry(
                iname,
                onBar && !string.IsNullOrEmpty(ls!.DisplayName) ? ls.DisplayName : st.DisplayName,
                onBar,
                onBar ? ls!.KeyLabel : "",
                luSec));
        }
        return list;
    }

    private static Poe2Live.HotbarSkill? FindHotbarSkill(IReadOnlyList<Poe2Live.HotbarSkill> skills, AutomationRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.SkillInternalName))
        {
            foreach (var s in skills)
                if (s.InternalName.Equals(rule.SkillInternalName, StringComparison.OrdinalIgnoreCase))
                    return s;
        }
        if (!string.IsNullOrWhiteSpace(rule.SkillDisplayName))
        {
            foreach (var s in skills)
                if (s.DisplayName.Equals(rule.SkillDisplayName, StringComparison.OrdinalIgnoreCase))
                    return s;
        }
        return null;
    }

    private bool EvaluateRule(
        AutomationRule rule,
        Poe2Live.HotbarSkill skill,
        Poe2Live.Vitals vitals,
        NumVec2 playerGrid,
        IReadOnlyList<Poe2Live.PlayerBuff> buffs,
        IReadOnlyList<Poe2Live.EntityDot> entities,
        DateTime now,
        out string reason)
    {
        reason = "";
        if (rule.Conditions.Count == 0)
        {
            reason = "ready";
            return true;
        }

        var matchAny = string.Equals(rule.MatchMode, "Any", StringComparison.OrdinalIgnoreCase);
        List<string>? matchedReasons = null;

        foreach (var cond in rule.Conditions)
        {
            var pass = EvaluateCondition(cond, skill, vitals, playerGrid, buffs, entities, now, out var desc);
            if (matchAny)
            {
                if (pass) { reason = desc; return true; }
            }
            else
            {
                if (!pass) return false;
                matchedReasons ??= new List<string>(rule.Conditions.Count);
                matchedReasons.Add(desc);
            }
        }

        if (matchAny) return false;
        reason = matchedReasons is { Count: > 0 } ? string.Join(" & ", matchedReasons) : "matched";
        return true;
    }

    private bool EvaluateCondition(
        AutomationCondition c,
        Poe2Live.HotbarSkill skill,
        Poe2Live.Vitals vitals,
        NumVec2 playerGrid,
        IReadOnlyList<Poe2Live.PlayerBuff> buffs,
        IReadOnlyList<Poe2Live.EntityDot> entities,
        DateTime now,
        out string desc)
    {
        desc = "";
        switch (c.Type)
        {
            case "LifePct":
                if (!Compare(vitals.HpPct, c.Op, c.Value)) return false;
                desc = $"Life {vitals.HpPct:F0}%";
                return true;

            case "EsPct":
                // Pure-life builds (no ES pool) must never misfire on "ES < 50%".
                if (!vitals.HasEs) return false;
                if (!Compare(vitals.EsPct, c.Op, c.Value)) return false;
                desc = $"ES {vitals.EsPct:F0}%";
                return true;

            case "ManaPct":
                if (!Compare(vitals.ManaPct, c.Op, c.Value)) return false;
                desc = $"Mana {vitals.ManaPct:F0}%";
                return true;

            case "TimeSinceUsedSec":
            {
                var elapsed = _skillLastUsedUtc.TryGetValue(skill.InternalName, out var lu)
                    ? (now - lu).TotalSeconds
                    : 99999.0; // never used yet → satisfies >= X
                var op = string.IsNullOrEmpty(c.Op) ? ">=" : c.Op;
                if (!Compare(elapsed, op, c.Value)) return false;
                desc = elapsed > 90000 ? "first use" : $"last used {elapsed:0.0}s ago";
                return true;
            }

            case "SkillCanBeUsed":
            {
                var wantReady = c.Value >= 0.5;
                if (skill.CanBeUsed != wantReady) return false;
                desc = wantReady ? "skill ready" : "skill on cd";
                return true;
            }

            case "NearbyEnemies":
            {
                var rangeSq = (float)(c.Range * c.Range);
                var minRarity = c.Rarity switch
                {
                    "Magic+" => Poe2Live.Rarity.Magic,
                    "Rare+"  => Poe2Live.Rarity.Rare,
                    "Unique" => Poe2Live.Rarity.Unique,
                    _        => Poe2Live.Rarity.Normal,
                };
                var count = 0;
                for (var i = 0; i < entities.Count; i++)
                {
                    var e = entities[i];
                    if (e.Category != Poe2Live.EntityCategory.Monster) continue;
                    if (e.IsFriendly || !e.IsAlive) continue;
                    if (c.TargetableOnly && !e.IsTargetable) continue;
                    if (e.Rarity < minRarity) continue;
                    if (NumVec2.DistanceSquared(playerGrid, e.Grid) <= rangeSq)
                    {
                        count++;
                        if (count >= c.MinCount) break;
                    }
                }
                if (count < c.MinCount) return false;
                desc = $"{count}+ {c.Rarity} <= {c.Range:0}g";
                return true;
            }

            case "MissingBuff":
            {
                if (string.IsNullOrWhiteSpace(c.Text)) return false;
                var present = FindBuff(buffs, c.Text) is not null;
                if (present) return false;
                desc = $"missing '{c.Text}'";
                return true;
            }

            case "HasBuff":
            {
                if (string.IsNullOrWhiteSpace(c.Text)) return false;
                var b = FindBuff(buffs, c.Text);
                if (b is null) return false;
                // Optional Value > 0 means "remaining timer <= Value seconds" (great for buff refresh!).
                if (c.Value > 0)
                {
                    if (b.IsInfinite || b.Timer > c.Value) return false;
                    desc = $"'{b.Name}' {b.Timer:0.1}s left";
                    return true;
                }
                desc = $"has '{b.Name}'";
                return true;
            }

            default:
                return false;
        }
    }

    private static Poe2Live.PlayerBuff? FindBuff(IReadOnlyList<Poe2Live.PlayerBuff> buffs, string needle)
    {
        for (var i = 0; i < buffs.Count; i++)
            if (buffs[i].Name.Equals(needle, StringComparison.OrdinalIgnoreCase))
                return buffs[i];
        for (var i = 0; i < buffs.Count; i++)
            if (buffs[i].Name.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return buffs[i];
        return null;
    }

    private static bool Compare(double actual, string op, double target) => op switch
    {
        "<"  => actual < target,
        "<=" => actual <= target,
        ">"  => actual > target,
        ">=" => actual >= target,
        "==" => Math.Abs(actual - target) < 0.001,
        _    => actual < target,
    };
}
