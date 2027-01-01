using System.Reflection;
using System.Runtime.InteropServices;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using Vortice.WIC;

namespace POE2Radar.Overlay;

/// <summary>
/// Decodes the embedded PoE2 minion skill-icon PNGs once into premultiplied-BGRA pixels (via WIC),
/// and lazily materializes an <see cref="ID2D1Bitmap"/> per icon key on the overlay render target.
/// Also resolves live minion entity metadata + display names to the matching in-game skill icon key.
/// </summary>
public sealed class MinionIconCache : IDisposable
{
    private readonly record struct Decoded(byte[] Bgra, int W, int H);

    private readonly Dictionary<string, Decoded> _decoded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ID2D1Bitmap?> _bitmaps = new(StringComparer.OrdinalIgnoreCase);

    public MinionIconCache() => LoadEmbedded();

    public int Count => _decoded.Count;

    private void LoadEmbedded()
    {
        try
        {
            using var factory = new IWICImagingFactory();
            var asm = Assembly.GetExecutingAssembly();
            const string marker = ".MinionIcons.";
            foreach (var res in asm.GetManifestResourceNames())
            {
                var idx = res.IndexOf(marker, StringComparison.Ordinal);
                if (idx < 0 || !res.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var key = res[(idx + marker.Length)..^4];
                using var s = asm.GetManifestResourceStream(res);
                if (s == null) continue;
                if (DecodePng(factory, s) is { } d) _decoded[key] = d;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"MinionIconCache load failed: {ex.Message}");
        }
    }

    private static Decoded? DecodePng(IWICImagingFactory factory, Stream s)
    {
        try
        {
            using var decoder = factory.CreateDecoderFromStream(s, DecodeOptions.CacheOnLoad);
            using var frame = decoder.GetFrame(0);
            using var conv = factory.CreateFormatConverter();
            conv.Initialize(frame, Vortice.WIC.PixelFormat.Format32bppPBGRA);
            conv.GetSize(out var uw, out var uh);
            int w = (int)uw, h = (int)uh;
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) return null;
            var stride = (uint)(w * 4);
            var buf = new byte[stride * h];
            var pinned = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try { conv.CopyPixels(new RectI(0, 0, w, h), stride, (uint)buf.Length, pinned.AddrOfPinnedObject()); }
            finally { pinned.Free(); }
            return new Decoded(buf, w, h);
        }
        catch
        {
            return null;
        }
    }

    public ID2D1Bitmap? Get(ID2D1RenderTarget rt, string? key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (_bitmaps.TryGetValue(key, out var cached)) return cached;
        if (!_decoded.TryGetValue(key, out var d)) { _bitmaps[key] = null; return null; }

        ID2D1Bitmap? bmp = null;
        var props = new BitmapProperties(new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied));
        var pinned = GCHandle.Alloc(d.Bgra, GCHandleType.Pinned);
        try { bmp = rt.CreateBitmap(new SizeI(d.W, d.H), pinned.AddrOfPinnedObject(), (uint)(d.W * 4), props); }
        catch { bmp = null; }
        finally { pinned.Free(); }
        _bitmaps[key] = bmp;
        return bmp;
    }

    /// <summary>Map a minion entity's metadata path + display name to an embedded PoE2 minion icon key.</summary>
    public static string ResolveKey(string metadata, string displayName)
    {
        var specific = ResolveSpecificKey(metadata ?? "", displayName ?? "");
        if (specific.Length > 0) return specific;

        // Generic companion vs bound monster (Spectre)
        if ((metadata ?? "").Contains("/Companions/", StringComparison.OrdinalIgnoreCase)) return "companion";
        return "spectre";
    }

    /// <summary>
    /// Map a Skills-panel row name (e.g. "Demon Magus", "Spectre: Bladelash Transcendent", "Skeletal Cleric")
    /// to a minion icon key, or empty string for non-minion skills like "Punch" / "Vulnerability".
    /// </summary>
    public static string ResolveSkillSlotKey(string skillName)
    {
        var s = skillName ?? "";
        if (s.Length == 0) return "";
        if (s.StartsWith("Spectre:", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Summon Spectre", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Bind Spectre", StringComparison.OrdinalIgnoreCase))
            return "spectre";
        if (s.StartsWith("Companion:", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Tame Beast", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Summon Companion", StringComparison.OrdinalIgnoreCase))
            return "companion";
        return ResolveSpecificKey("", s);
    }

    /// <summary>
    /// Find the index of the Skills-panel slot corresponding to a minion row, or <see cref="int.MaxValue"/>
    /// if the minion does not belong to any equipped skill slot (so unmatched minions sort to the bottom).
    /// </summary>
    public static int MatchSkillSlotIndex(string minionName, string iconKey, IReadOnlyList<string> skillSlots)
    {
        if (skillSlots.Count == 0) return int.MaxValue;
        var normMinion = NormalizeName(minionName);

        // Pass 1: exact / prefixed / singular-plural name match (distinguishes multiple distinct Spectres/Companions).
        for (var i = 0; i < skillSlots.Count; i++)
        {
            var slot = skillSlots[i];
            if (string.IsNullOrWhiteSpace(slot)) continue;
            var normSlot = NormalizeName(slot);
            if (normSlot == normMinion) return i;
            if (slot.StartsWith("Spectre:", StringComparison.OrdinalIgnoreCase)
                && NormalizeName(slot["Spectre:".Length..]) == normMinion)
                return i;
            if (slot.StartsWith("Companion:", StringComparison.OrdinalIgnoreCase)
                && NormalizeName(slot["Companion:".Length..]) == normMinion)
                return i;
            if (normMinion.Length > 3 && (normSlot == normMinion + "s" || normMinion == normSlot + "s"))
                return i;
        }

        // Pass 2: icon-key match (handles skill name != minion name, e.g. Unearth → Bone Construct,
        // Raise Zombie → Raised Zombie, or Spectre metadata name → "Spectre: ...").
        if (!string.IsNullOrEmpty(iconKey))
        {
            for (var i = 0; i < skillSlots.Count; i++)
            {
                if (ResolveSkillSlotKey(skillSlots[i]).Equals(iconKey, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return int.MaxValue;
    }

    private static string NormalizeName(string s) =>
        s.Trim().ToLowerInvariant().Replace("skeletal ", "skeleton ");

    private static string ResolveSpecificKey(string m, string n)
    {
        static bool Has(string s, string token) => s.Contains(token, StringComparison.OrdinalIgnoreCase);

        // Skeletal summons
        if (Has(m, "SkeletonWarrior") || Has(n, "Skeletal Warrior") || Has(n, "Skeleton Warrior")) return "skeleton_warrior";
        if (Has(m, "SkeletonReaver") || Has(n, "Skeletal Reaver") || Has(n, "Skeleton Reaver")) return "skeleton_reaver";
        if (Has(m, "SkeletonBrute") || Has(n, "Skeletal Brute") || Has(n, "Skeleton Brute")) return "skeleton_brute";
        if (Has(m, "SkeletonSniper") || Has(m, "SkeletonArcher") || Has(n, "Skeletal Sniper") || Has(n, "Skeleton Sniper")) return "skeleton_sniper";
        if (Has(m, "SkeletonFrostMage") || Has(n, "Skeletal Frost Mage") || Has(n, "Frost Mage")) return "skeleton_frost_mage";
        if (Has(m, "SkeletonStormMage") || Has(n, "Skeletal Storm Mage") || Has(n, "Storm Mage")) return "skeleton_storm_mage";
        if (Has(m, "SkeletonArsonist") || Has(n, "Skeletal Arsonist") || Has(n, "Arsonist")) return "skeleton_arsonist";
        if (Has(m, "SkeletonCleric") || Has(n, "Skeletal Cleric") || Has(n, "Cleric")) return "skeleton_cleric";

        // Occult / Witch / Infernalist summons
        if (Has(m, "DemonMagus") || Has(n, "Demon Magus")) return "demon_magus";
        if (Has(m, "InfernalHound") || Has(m, "InfernalFamiliar") || Has(m, "Hellhound") || Has(n, "Infernal Hound")) return "infernal_hound";
        if (Has(m, "RaisedZombie") || Has(m, "ZombiePlayerSummoned") || Has(n, "Zombie")) return "zombie";
        if (Has(m, "RaiseHusk") || Has(m, "HuskPlayerSummoned") || Has(n, "Husk")) return "husk";
        if (Has(m, "BoneConstruct") || Has(m, "Unearth") || Has(n, "Bone Construct") || Has(n, "Unearth")) return "unearth";
        if (Has(m, "RagingSpirit") || Has(m, "SummonedSkull") || Has(n, "Raging Spirit")) return "raging_spirit";
        if (Has(m, "RavenousSwarm") || Has(n, "Ravenous Swarm")) return "ravenous_swarm";

        // Companions, mounts, beasts, spirits, ascendancy & league minions
        if (Has(m, "RhoaMount") || Has(n, "Rhoa Mount")) return "rhoa_mount";
        if (Has(m, "Werewolf") || Has(n, "Werewolf")) return "werewolf";
        if (Has(m, "AzmerianWolf") || Has(n, "Azmerian Wolf")) return "azmerian_wolf";
        if (Has(m, "SummonedWolf") || Has(m, "WolfPlayerSummoned") || Has(n, "Wolf Pack") || Has(n, "Wolf")) return "wolf";
        if (Has(m, "MistRaven") || Has(n, "Mist Raven")) return "mist_raven";
        if (Has(m, "WildProtector") || Has(m, "WildspeakerBear") || Has(n, "Wild Protector")) return "wild_protector";
        if (Has(m, "WaterDjinn") || Has(n, "Navira")) return "water_djinn";
        if (Has(m, "FireDjinn") || Has(n, "Ruzhan")) return "fire_djinn";
        if (Has(m, "SandDjinn") || Has(n, "Kelari")) return "sand_djinn";
        if (Has(m, "AncestralSpirit") || Has(m, "WarbringerDefender") || Has(n, "Ancestral Spirit")) return "ancestral_spirit";
        if (Has(m, "ManifestWeapon") || Has(m, "AnimatedWeapon") || Has(n, "Manifest Weapon")) return "manifest_weapon";
        if (Has(m, "SummonSquire") || Has(m, "KnightSquire") || Has(n, "Squire")) return "squire";
        if (Has(m, "KeeperOfTheFlame") || Has(n, "Keeper of the Flame")) return "keeper_of_the_flame";
        if (Has(m, "LightlessStalker") || Has(n, "Lightless Stalker")) return "lightless_stalker";
        if (Has(m, "Wardforged") || Has(n, "Eternal March")) return "eternal_march";
        if (Has(m, "Wardbound") || Has(n, "Wardbound")) return "wardbound_minion";
        if (Has(m, "VerisiumManifest") || Has(n, "Verisium")) return "verisium_manifestation";
        if (Has(m, "SkitteringStone") || Has(n, "Skittering Stone")) return "skittering_stone";
        if (Has(m, "CacklingCompanion") || Has(n, "Cackling")) return "cackling_companion";
        if (Has(m, "Solerai") || Has(n, "Solerai")) return "spirits_of_solerai";
        if (Has(m, "Ngamahu") || Has(n, "Ngamahu")) return "spirit_of_ngamahu";
        if (Has(m, "DeadRinger") || Has(n, "Dead Ringer")) return "dead_ringer";
        if (Has(m, "Dominate") || Has(n, "Dominated")) return "dominate";

        return "";
    }

    public void Dispose()
    {
        foreach (var b in _bitmaps.Values) b?.Dispose();
        _bitmaps.Clear();
    }
}
