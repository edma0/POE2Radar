using POE2Radar.Core.Game;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace POE2Radar.Overlay;

public sealed partial class OverlayRenderer
{
    private IDWriteTextFormat? _tfCharStats;
    private float _charStatsFontSize;
    private float _charStatsCharW = 7.5f;
    private float _charStatsLineH = 16.5f;

    private void DisposeCharacterStatsText()
    {
        _tfCharStats?.Dispose();
        _tfCharStats = null;
    }

    /// <summary>
    /// Character stats HUD: left column shows level/XP/kills/area time; right column stacks Gold (+ area gain),
    /// defenses (Armour/Evade/Block), resistances (Fire/Cold/Light/Chaos with over/under cap), and optional regen.
    /// </summary>
    private void DrawCharacterStats(ID2D1RenderTarget rt, RenderContext ctx)
    {
        var cfg = ctx.CharacterStatsConfig;
        var data = ctx.CharacterStats;
        if (cfg is not { Enabled: true } || data is null) return;
        if (ctx.HideCharStatsForPanel) return;

        var font = Math.Clamp(cfg.FontSize, 9f, 32f);
        if (_tfCharStats is null || Math.Abs(_charStatsFontSize - font) > 0.1f)
        {
            _tfCharStats?.Dispose();
            _tfCharStats = _window.DWriteFactory.CreateTextFormat(
                "Consolas", null, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, font, "en-us");
            _tfCharStats.WordWrapping = WordWrapping.NoWrap;
            _tfCharStats.TextAlignment = TextAlignment.Leading;
            _tfCharStats.ParagraphAlignment = ParagraphAlignment.Near;
            using var lay = _window.DWriteFactory.CreateTextLayout("M", _tfCharStats, 200f, 100f);
            _charStatsCharW = Math.Max(1f, lay.Metrics.Width);
            _charStatsLineH = Math.Max(font * 1.24f, lay.Metrics.Height + 1f);
            _charStatsFontSize = font;
        }

        var leftLines = new List<(string Text, Color4 Color)>(8);
        var rightLines = new List<(string Text, Color4 Color)>(12);

        if (cfg.ShowLevel)
        {
            var col = ParseColor(cfg.LevelColor, 1f);
            var areaTime = data.AreaTimeSecs > 0 ? PlayerExperience.FormatTime(data.AreaTimeSecs) : "-";
            var ttl = data.TimeToLevelSecs.HasValue ? PlayerExperience.FormatTime(data.TimeToLevelSecs.Value) : "-";
            var rNext = data.RunsToNext.HasValue ? data.RunsToNext.Value.ToString("N0") : "-";
            var rTot = data.TotalRuns.HasValue ? data.TotalRuns.Value.ToString("N0") : "-";

            leftLines.Add(($"Level: {data.Level} ({data.ProgressPct:N2}%)", col));
            leftLines.Add(($"Gained XP: {data.XpGained:#,##0} ({data.LevelGainPct:N2}%)", col));
            leftLines.Add(($"XP/hr: {data.XpPerHour:#,##0}", col));
            leftLines.Add(($"Time to Level: {ttl}", col));
            leftLines.Add(($"Areas ETA: {rNext}/{rTot}", col));
            leftLines.Add(($"Area Dif: {data.AreaLevelDiff:+#;-#;0}", col));
            leftLines.Add(($"Kills: {data.KillsTotal:#,##0} ({data.KillsArea:+#,##0;-#,##0;0})", col));
            leftLines.Add(($"Area Time: {areaTime}", col));
        }

        if (cfg.ShowGold && data.HasGold)
        {
            var col = ParseColor(cfg.GoldColor, 1f);
            rightLines.Add(($"Gold: {data.GoldCurrent:#,##0} ({data.GoldGain:+#,##0;-#,##0;0})", col));
        }

        if (cfg.ShowDefenses)
        {
            rightLines.Add(($"{"Armor:",-8}{data.PhysReductionPct + "%",-5}({data.ArmourRating:#,##0})", ParseColor(cfg.ArmorColor, 1f)));
            rightLines.Add(($"{"Evade:",-8}{data.EvadePct + "%",-5}({data.EvasionRating:#,##0})", ParseColor(cfg.EvasionColor, 1f)));
            var blockLine = data.DeflectPct > 0
                ? $"{"Block:",-8}{data.BlockPct + "%",-5}Defl: {data.DeflectPct}%"
                : $"{"Block:",-8}{data.BlockPct}%";
            rightLines.Add((blockLine, ParseColor(cfg.BlockColor, 1f)));
        }

        if (cfg.ShowResistances)
        {
            rightLines.Add(($"{"Fire:",-8}{data.FireCap,-5}({data.FireDiff:+0;-0;0})", ParseColor(cfg.FireColor, 1f)));
            rightLines.Add(($"{"Cold:",-8}{data.ColdCap,-5}({data.ColdDiff:+0;-0;0})", ParseColor(cfg.ColdColor, 1f)));
            rightLines.Add(($"{"Light:",-8}{data.LightCap,-5}({data.LightDiff:+0;-0;0})", ParseColor(cfg.LightningColor, 1f)));
            rightLines.Add(($"{"Chaos:",-8}{data.ChaosCap,-5}({data.ChaosDiff:+0;-0;0})", ParseColor(cfg.ChaosColor, 1f)));
        }

        if (cfg.ShowRegen)
        {
            rightLines.Add(($"{"Life:",-6}{data.LifeRegen:#,##0.0}/s", ParseColor(cfg.LifeRegenColor, 1f)));
            rightLines.Add(($"{"ES:",-6}{data.EsRegen:#,##0.0}/s", ParseColor(cfg.EsRegenColor, 1f)));
            rightLines.Add(($"{"Mana:",-6}{data.ManaRegen:#,##0.0}/s", ParseColor(cfg.ManaRegenColor, 1f)));
        }

        if (leftLines.Count == 0 && rightLines.Count == 0) return;

        var padX = 10f;
        var padY = 5f;
        var maxLeftChars = 0;
        foreach (var (t, _) in leftLines) if (t.Length > maxLeftChars) maxLeftChars = t.Length;
        var maxRightChars = 0;
        foreach (var (t, _) in rightLines) if (t.Length > maxRightChars) maxRightChars = t.Length;

        var leftW = maxLeftChars * _charStatsCharW;
        var rightW = maxRightChars * _charStatsCharW;
        var colGap = (leftLines.Count > 0 && rightLines.Count > 0) ? cfg.ColumnGap : 0f;
        var totalLines = Math.Max(leftLines.Count, rightLines.Count);
        var panelW = padX * 2f + leftW + colGap + rightW;
        var panelH = padY * 2f + totalLines * _charStatsLineH;

        var left = Math.Clamp(cfg.PosX, 4f, Math.Max(4f, ctx.WindowWidth - panelW - 4f));
        var top = Math.Clamp(cfg.PosY, 4f, Math.Max(4f, ctx.WindowHeight - panelH - 4f));

        if (cfg.ShowBackground && cfg.BackgroundOpacity > 0.001f)
        {
            _bStyle!.Color = ParseColor(cfg.BackgroundColor, cfg.BackgroundOpacity);
            rt.FillRectangle(new RawRectF(left, top, left + panelW, top + panelH), _bStyle);
        }

        var shadowCol = new Color4(0f, 0f, 0f, 0.85f);

        void DrawColumn(List<(string Text, Color4 Color)> colLines, float x)
        {
            for (var i = 0; i < colLines.Count; i++)
            {
                var (text, col) = colLines[i];
                var y = top + padY + i * _charStatsLineH;
                if (cfg.TextShadow)
                {
                    _bStyle!.Color = shadowCol;
                    rt.DrawText(text, _tfCharStats!, new RawRectF(x + 1f, y + 1f, x + 600f, y + _charStatsLineH + 4f), _bStyle);
                }
                _bStyle!.Color = col;
                rt.DrawText(text, _tfCharStats!, new RawRectF(x, y, x + 600f, y + _charStatsLineH + 4f), _bStyle);
            }
        }

        if (leftLines.Count > 0)
            DrawColumn(leftLines, left + padX);
        if (rightLines.Count > 0)
            DrawColumn(rightLines, left + padX + leftW + colGap);
    }
}
