using System;
using System.Collections.Generic;
using System.Text;

namespace PVZGodotZP.Core;

/// <summary>Original Crazy Dave Foley families (12 shipped crazy dave*.ogg files).</summary>
public enum DaveVoiceFamily
{
    Short = 0,
    Long = 1,
    ExtraLong = 2,
    Crazy = 3,
    Scream = 4,
    Scream2 = 5,
}

/// <summary>Presentation-relevant result of LawnApp::CrazyDaveTalkMessage for one resolved message.</summary>
public sealed record DaveLineStyle(
    string Animation,
    bool Handing,
    string HandProp,
    bool Shake,
    DaveVoiceFamily? Voice,
    bool NoClick,
    bool NoSound,
    bool Scream);

/// <summary>
/// Pure Crazy Dave rules mirrored from the local 1.0.0.1051 evidence (r65-src-dave §4.4)
/// and the PvZ-Portable reference LawnApp.cpp::CrazyDaveTalkMessage.
/// No Godot types: Core tests and the Godot runtime share this file.
/// </summary>
public static class DaveRules
{
    /// <summary>Original FONT_BRIANNETOD16 wrapped bubble text rect relative to the bubble.</summary>
    public const int BubbleX = 285;
    public const int BubbleY = 20;
    public const int BubbleTextRelX = 25;
    public const int BubbleTextRelY = 6;
    public const int BubbleTextWidth = 233;
    public const int BubbleTextHeight = 144;
    public const int ClickPromptRelX = 139;
    public const int ClickPromptRelY = 140;

    /// <summary>Early Dave enter/talk timeline of CutScene::AnimateBoard (100Hz ticks == ms).</summary>
    public const int EnterTick = 2000;
    public const int TalkTick = 2750;
    public const int EarlyLeaveEndTick = 4000;

    public static readonly string[] ShortVoices = { "crazydaveshort1.ogg", "crazydaveshort2.ogg", "crazydaveshort3.ogg" };
    public static readonly string[] LongVoices = { "crazydavelong1.ogg", "crazydavelong2.ogg", "crazydavelong3.ogg" };
    public static readonly string[] ExtraLongVoices = { "crazydaveextralong1.ogg", "crazydaveextralong2.ogg", "crazydaveextralong3.ogg" };
    public const string CrazyVoice = "crazydavecrazy.ogg";
    public const string ScreamVoice = "crazydavescream.ogg";
    public const string Scream2Voice = "crazydavescream2.ogg";

    public static IReadOnlyList<string> VoiceFiles(DaveVoiceFamily family) => family switch
    {
        DaveVoiceFamily.Short => ShortVoices,
        DaveVoiceFamily.Long => LongVoices,
        DaveVoiceFamily.ExtraLong => ExtraLongVoices,
        DaveVoiceFamily.Crazy => new[] { CrazyVoice },
        DaveVoiceFamily.Scream => new[] { ScreamVoice },
        DaveVoiceFamily.Scream2 => new[] { Scream2Voice },
        _ => Array.Empty<string>(),
    };

    /// <summary>True when the family is one of the four stop-on-next-line/leave families.</summary>
    public static bool IsStoppableVoice(DaveVoiceFamily family) =>
        family is DaveVoiceFamily.Short or DaveVoiceFamily.Long or DaveVoiceFamily.ExtraLong or DaveVoiceFamily.Crazy;

    public static bool HasTag(string message, string tag) =>
        !string.IsNullOrEmpty(message) && message.Contains(tag, StringComparison.Ordinal);

    /// <summary>
    /// Byte count of visible text outside {control words}, using the original message encoding.
    /// EN/CN LawnStrings are hosted in UTF-8 JSON in this project, so the original GBK/ANSI
    /// byte length is reconstructed: CP936 (one hanzi = 2 bytes) for Chinese, CP1252/Latin1 for EN.
    /// </summary>
    public static int VisibleByteCount(string message, bool chinese)
    {
        if (string.IsNullOrEmpty(message))
            return 0;
        var count = 0;
        var inControl = false;
        var buffer = new StringBuilder();
        foreach (var ch in message)
        {
            if (ch == '{') { inControl = true; continue; }
            if (ch == '}') { inControl = false; continue; }
            if (!inControl) buffer.Append(ch);
        }
        foreach (var rune in buffer.ToString().EnumerateRunes())
        {
            if (rune.Value < 0x80) count += 1;
            else if (chinese) count += rune.Value <= 0xFFFF ? 2 : 4; // GBK/CP936: one hanzi = 2 bytes
            else count += Encoding.UTF8.GetByteCount(rune.ToString());
        }
        return count;
    }

    /// <summary>
    /// LawnApp::CrazyDaveTalkMessage selection: SHOW/handing first (doHanding), then SHAKE,
    /// SCREAM, SCREAM2, SHOW_WALLNUT, SHOW_HAMMER, then the byte-length buckets.
    /// The runtime only implements the level-intro subset (Wallnut + Hammer hand props).
    /// </summary>
    public static DaveLineStyle Classify(string message, bool chinese, bool ignoreNoSound = false)
    {
        // r139: store hover lines ship with {NO_SOUND} in both LawnStrings languages; the
        // original store is therefore silent on every hover. The user asked for audible store
        // barks, so StoreScreenOverlay calls this with ignoreNoSound:true (store-scoped product
        // divergence). All other callers keep the source's NO_SOUND semantics (default false).
        var handing = HasTag(message, "{SHOW_WALLNUT}") || HasTag(message, "{SHOW_HAMMER}") || HasTag(message, "{HANDING}");
        if (HasTag(message, "{SHAKE}"))
        {
            return new DaveLineStyle("anim_crazy", handing, HandPropFor(message), true,
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound ? null : DaveVoiceFamily.Crazy, HasTag(message, "{NO_CLICK}"),
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound, false);
        }
        if (HasTag(message, "{SCREAM}"))
        {
            // NOTE: {SCREAM} must be tested before {SCREAM2} (it is also a prefix of not the token,
            // but the original order is SCREAM then SCREAM2 and SCREAM2 has its own token).
            return new DaveLineStyle("anim_smalltalk", handing, HandPropFor(message), false,
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound ? null : DaveVoiceFamily.Scream, HasTag(message, "{NO_CLICK}"),
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound, true);
        }
        if (HasTag(message, "{SCREAM2}"))
        {
            return new DaveLineStyle("anim_mediumtalk", handing, HandPropFor(message), false,
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound ? null : DaveVoiceFamily.Scream2, HasTag(message, "{NO_CLICK}"),
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound, false);
        }
        if (HasTag(message, "{SHOW_WALLNUT}"))
        {
            return new DaveLineStyle("anim_talk_handing", true, "wallnut", false,
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound ? null : DaveVoiceFamily.Scream2, HasTag(message, "{NO_CLICK}"),
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound, false);
        }
        if (HasTag(message, "{SHOW_HAMMER}"))
        {
            return new DaveLineStyle("anim_talk_handing", true, "hammer", false,
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound ? null : DaveVoiceFamily.Long, HasTag(message, "{NO_CLICK}"),
                HasTag(message, "{NO_SOUND}") && !ignoreNoSound, false);
        }
        var bytes = VisibleByteCount(message, chinese);
        var noSound = HasTag(message, "{NO_SOUND}") && !ignoreNoSound;
        if (bytes < 23)
            return new DaveLineStyle("anim_smalltalk", handing, HandPropFor(message), false,
                noSound ? null : DaveVoiceFamily.Short, HasTag(message, "{NO_CLICK}"), noSound, false);
        if (bytes < 52)
            return new DaveLineStyle("anim_mediumtalk", handing, HandPropFor(message), false,
                noSound ? null : DaveVoiceFamily.Long, HasTag(message, "{NO_CLICK}"), noSound, false);
        return new DaveLineStyle("anim_blahblah", handing, HandPropFor(message), false,
            noSound ? null : DaveVoiceFamily.ExtraLong, HasTag(message, "{NO_CLICK}"), noSound, false);
    }

    private static string HandPropFor(string message) =>
        HasTag(message, "{SHOW_WALLNUT}") ? "wallnut" : HasTag(message, "{SHOW_HAMMER}") ? "hammer" : string.Empty;

    /// <summary>CrazyDave idle mouth override (UpdateCrazyDave, only while IDLING/HANDING_IDLING).</summary>
    public static string MouthSymbol(string message)
    {
        if (HasTag(message, "{MOUTH_BIG_SMILE}")) return "IMAGE_REANIM_CRAZYDAVE_MOUTH1";
        if (HasTag(message, "{MOUTH_SMALL_SMILE}")) return "IMAGE_REANIM_CRAZYDAVE_MOUTH5";
        if (HasTag(message, "{MOUTH_BIG_OH}")) return "IMAGE_REANIM_CRAZYDAVE_MOUTH4";
        if (HasTag(message, "{MOUTH_SMALL_OH}")) return "IMAGE_REANIM_CRAZYDAVE_MOUTH6";
        return string.Empty;
    }

    /// <summary>
    /// PvzpDrawStringWrapped skips every {...} control word; prose keeps its manual newlines.
    /// Placed player/money placeholders are already substituted before this call.
    /// </summary>
    public static string DisplayText(string message)
    {
        if (string.IsNullOrEmpty(message))
            return string.Empty;
        var builder = new StringBuilder(message.Length);
        var inControl = false;
        foreach (var ch in message)
        {
            if (ch == '{') { inControl = true; continue; }
            if (ch == '}') { inControl = false; continue; }
            if (!inControl) builder.Append(ch);
        }
        return builder.ToString().Trim();
    }

    /// <summary>GetCrazyDaveText token substitution: {PLAYER_NAME}, {MONEY}, {UPGRADE_COST}.</summary>
    public static string ResolveTokens(string template, string playerName, int coins, int purchases)
    {
        if (string.IsNullOrEmpty(template))
            return string.Empty;
        var money = CoinRules.GetMoneyString(coins);
        var upgrade = CoinRules.GetMoneyString(CoinRules.GetPacketUpgradeCost(purchases));
        return template
            .Replace("{PLAYER_NAME}", string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName, StringComparison.Ordinal)
            .Replace("{MONEY}", money, StringComparison.Ordinal)
            .Replace("{UPGRADE_COST}", upgrade, StringComparison.Ordinal);
    }

    /// <summary>Original key name: [CRAZY_DAVE_%d].</summary>
    public static string KeyFor(int index) => "CRAZY_DAVE_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>First tier upgrade eligibility (local CutScene::CanGetPacketUpgrade / GOTY 647-650).</summary>
    public static bool CanGetPacketUpgrade(int purchases, int coins, int declined) =>
        purchases == 0 && coins >= 75 && declined < 2;

    /// <summary>Second tier upgrade eligibility (purchases == 1, coins &gt;= 500, declined &lt; 2).</summary>
    public static bool CanGetSecondPacketUpgrade(int purchases, int coins, int declined) =>
        purchases == 1 && coins >= 500 && declined < 2;

    /// <summary>Original LawnApp::GetMoneyString re-export for Dave/dialog formatting.</summary>
    public static string Money(int internalCoins) => CoinRules.GetMoneyString(internalCoins);
}

/// <summary>
/// Deterministic no-immediate-repeat picker for Dave's three-variant Foley families.
/// Uses its own PRNG stream (never the shared board RNG, which stays calibrated for gameplay).
/// </summary>
public sealed class DaveVoicePicker
{
    private readonly Mt19937 _rng;
    private readonly int[] _last = { -1, -1, -1, -1, -1, -1 };

    public DaveVoicePicker(uint seed) => _rng = new Mt19937(seed);

    public string Pick(DaveVoiceFamily family)
    {
        var files = DaveRules.VoiceFiles(family);
        if (files.Count == 0) return string.Empty;
        if (files.Count == 1) return files[0];
        var fid = (int)family;
        var draw = _rng.NextBelow(files.Count);
        if (draw >= _last[fid] && _last[fid] >= 0 && draw < files.Count - 1) draw++;
        else if (_last[fid] == files.Count - 1 && draw == files.Count - 1) draw = 0;
        _last[fid] = draw;
        return files[draw];
    }
}
