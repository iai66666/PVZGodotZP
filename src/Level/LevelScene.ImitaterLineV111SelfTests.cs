using System;
using System.IO;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>v1.1.1: shared RGBA edge-bleed self-tests (chooser + battle/minigame SeedBank). Source PNGs keep white RGB under
/// alpha=0 (Imitater AddOn left column, panel edge, button top rows); 1280x1920 linear
/// upscaling of the 800x600 UI bled that white into the visible border as a pale line.
/// The fix fills only alpha=0 RGB from opaque neighbours; these checks pin the source
/// counts and prove alpha and every visible texel stay byte-for-byte identical.</summary>
public partial class LevelScene
{
    private static int CountBrightAlphaZero(byte[] rgba)
    {
        var count = 0;
        for (var i = 0; i + 3 < rgba.Length; i += 4)
        {
            if (rgba[i + 3] == 0 && rgba[i] >= 200 && rgba[i + 1] >= 200 && rgba[i + 2] >= 200)
                count++;
        }
        return count;
    }

    private void RunImitaterLineV111SelfTests()
    {
        // Synthetic 3x1: white transparent ends, opaque middle. Bleed must copy the middle
        // RGB into both transparent texels and never change alpha.
        var synthetic = new byte[]
        {
            255, 255, 255, 0, 10, 20, 30, 255, 255, 255, 255, 0,
        };
        TransparentEdgeBleed.BleedTransparentRgb(synthetic, 3, 1);
        Check("v1.1.1 bleed fills transparent RGB from opaque neighbour, alpha untouched",
            synthetic[0] == 10 && synthetic[1] == 20 && synthetic[2] == 30 && synthetic[3] == 0 &&
            synthetic[4] == 10 && synthetic[5] == 20 && synthetic[6] == 30 && synthetic[7] == 255 &&
            synthetic[8] == 10 && synthetic[9] == 20 && synthetic[10] == 30 && synthetic[11] == 0 &&
            CountBrightAlphaZero(synthetic) == 0);


        // v1.1.1 shared helper (used by chooser, battle HUD, Beghouled, I,Zombie, Zombiquarium):
        // the 800x600 path must return the very same texture object; 1.2/1.8 must process it.
        var rawBankTexture = _assets.Texture("SeedBank.png");
        var bankAt800 = TransparentEdgeBleed.Apply(rawBankTexture, "v1.1.1-selftest-bank-800", 1.0f);
        var bankAt105 = TransparentEdgeBleed.Apply(rawBankTexture, "v1.1.1-selftest-bank-105", 1.05f);
        var bankAt1280 = TransparentEdgeBleed.Apply(rawBankTexture, "v1.1.1-selftest-bank-1280", 1.2f);
        Check("v1.1.1 shared edge-bleed: 800/1.05 returns original texture, 1.2/1.8 enabled",
            !TransparentEdgeBleed.IsEnabled(0.9f) && !TransparentEdgeBleed.IsEnabled(1.0f) &&
            !TransparentEdgeBleed.IsEnabled(1.05f) && TransparentEdgeBleed.IsEnabled(1.2f) &&
            TransparentEdgeBleed.IsEnabled(1.8f) && rawBankTexture != null &&
            ReferenceEquals(rawBankTexture, bankAt800) && ReferenceEquals(rawBankTexture, bankAt105) &&
            bankAt1280 != null && !ReferenceEquals(rawBankTexture, bankAt1280));

        // Exercise the real texture -> Image -> bleed -> ImageTexture path used by the HUD
        // (not just the raw byte helper): the bled SeedBank must remove the two white alpha0
        // corner texels while preserving alpha bytes and every opaque RGB byte.
        var processedOk = false;
        var rawImage = rawBankTexture?.GetImage();
        var scaledImage = bankAt1280?.GetImage();
        if (rawImage != null && scaledImage != null)
        {
            if (rawImage.GetFormat() != Image.Format.Rgba8) rawImage.Convert(Image.Format.Rgba8);
            if (scaledImage.GetFormat() != Image.Format.Rgba8) scaledImage.Convert(Image.Format.Rgba8);
            var srcBytes = rawImage.GetData();
            var dstBytes = scaledImage.GetData();
            processedOk = srcBytes.Length > 0 && srcBytes.Length == dstBytes.Length;
            for (var i = 0; processedOk && i + 3 < srcBytes.Length; i += 4)
            {
                if (srcBytes[i + 3] != dstBytes[i + 3]) processedOk = false;
                if (srcBytes[i + 3] != 0 && (srcBytes[i] != dstBytes[i] || srcBytes[i + 1] != dstBytes[i + 1] ||
                        srcBytes[i + 2] != dstBytes[i + 2]))
                    processedOk = false;
            }
            processedOk = processedOk && CountBrightAlphaZero(dstBytes) == 0;
        }
        Check("v1.1.1 shared edge-bleed: 1.2 SeedBank texture path removes bright alpha0, keeps alpha/opaque",
            processedOk);

        // Real chooser assets: pinned bright-alpha0 counts from the raw PNG slices. After
        // the bleed no bright transparent texel may remain, alpha bytes must be identical
        // and every alpha>0 RGB byte must be untouched.
        var assets = new (string Name, int Bright)[]
        {
            ("SeedChooser_ImitaterAddOn.png", 130),
            ("SeedChooser_Background.png", 78),
            ("SeedChooser_Button.png", 156),
            ("SeedChooser_Button_Disabled.png", 156),
            ("SeedChooser_Button_Glow.png", 507),
            ("SeedChooser_Button2.png", 162),
            ("SeedChooser_Button2_Glow.png", 163),
            ("SeedBank.png", 2),
        };
        foreach (var (name, bright) in assets)
        {
            var image = new Image();
            var loaded = image.Load(Path.Combine(_assets.AssetRoot, "images", name)) == Error.Ok;
            if (loaded && image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
            var width = loaded ? image.GetWidth() : 0;
            var height = loaded ? image.GetHeight() : 0;
            var source = loaded ? image.GetData() : Array.Empty<byte>();
            var sized = loaded && width > 0 && height > 0 && source.Length == width * height * 4;
            var before = sized ? CountBrightAlphaZero(source) : 0;
            var processed = sized ? (byte[])source.Clone() : Array.Empty<byte>();
            if (sized) TransparentEdgeBleed.BleedTransparentRgb(processed, width, height);
            var after = CountBrightAlphaZero(processed);
            var alphaSame = sized;
            var visibleSame = sized;
            for (var i = 0; sized && i + 3 < source.Length; i += 4)
            {
                if (source[i + 3] != processed[i + 3]) alphaSame = false;
                if (source[i + 3] != 0 && (source[i] != processed[i] || source[i + 1] != processed[i + 1] ||
                        source[i + 2] != processed[i + 2]))
                    visibleSame = false;
            }
            Check($"v1.1.1 bleed {name}: bright alpha0 {bright}->0, alpha and opaque RGB unchanged",
                sized && before == bright && after == 0 && alphaSame && visibleSame);
        }
    }
}