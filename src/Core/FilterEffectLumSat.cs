using System;

namespace PVZGodotZP.Core;

/// <summary>R151 V3: exact PvZ-Portable FilterEffectDoLumSat (FilterEffect.cpp 109-135):
/// RGB -> HSL, s*=sat, l*=lum, HSL -> RGB; truncate each channel to uint8. WashedOut
/// (1.8,.2) and LessWashedOut (1.2,.3). Used for Imitater target card art baking and as the
/// CPU reference for the live ReanimPlayer shader.</summary>
public static class FilterEffectLumSat
{
    public static (float h, float s, float l) RgbToHsl(float r, float g, float b)
    {
        var max = MathF.Max(MathF.Max(r, g), b);
        var min = MathF.Min(MathF.Min(r, g), b);
        var l = (min + max) / 2f; float h = 0f; float s = 0f;
        if (l <= 0f) return (h, s, l);
        var delta = max - min; s = delta;
        if (s <= 0f) return (h, s, l);
        s /= (l <= 0.5f) ? (min + max) : (2f - min - max);
        var r2 = (max - r) / delta; var g2 = (max - g) / delta; var b2 = (max - b) / delta;
        if (max == r) h = (g == min) ? (5f + b2) : (1f - g2);
        else if (max == g) h = (b == min) ? (1f + r2) : (3f - b2);
        else h = (r == min) ? (3f + g2) : (5f - r2);
        h /= 6f; return (h, s, l);
    }
    public static (float r, float g, float b) HslToRgb(float h, float sl, float l)
    {
        var v = (l <= 0.5f) ? (l * (1f + sl)) : (l + sl - l * sl);
        if (v <= 0f) return (0f, 0f, 0f);
        var y = 2f * l - v; var sv = (v - y) / v; h *= 6f;
        var sextant = Math.Clamp((int)h, 0, 5);
        var vsf = v * sv * (h - sextant); var x = y + vsf; var z = v - vsf;
        return sextant switch {0=>(v,x,y),1=>(z,v,y),2=>(y,v,x),3=>(y,z,v),4=>(x,y,v),_=>(v,y,z)};
    }
    public static (byte r, byte g, byte b) WashOut(byte r, byte g, byte b, float lum, float sat)
    {
        var (h, s, l) = RgbToHsl(r / 255f, g / 255f, b / 255f);
        s *= sat; l *= lum; var (rr, gg, bb) = HslToRgb(h, s, l);
        return ((byte)Math.Clamp((int)(rr * 255f), 0, 255), (byte)Math.Clamp((int)(gg * 255f), 0, 255), (byte)Math.Clamp((int)(bb * 255f), 0, 255));
    }
    public static void ApplyDoLumSat(byte[] rgba, float lum, float sat)
    {
        for (var i = 0; i + 3 < rgba.Length; i += 4)
        {
            var (r, g, b) = WashOut(rgba[i], rgba[i + 1], rgba[i + 2], lum, sat);
            rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; // alpha untouched
        }
    }
    public static void ApplyWashedOut(byte[] rgba) => ApplyDoLumSat(rgba, 1.8f, 0.2f);
    public static void ApplyLessWashedOut(byte[] rgba) => ApplyDoLumSat(rgba, 1.2f, 0.3f);
}
