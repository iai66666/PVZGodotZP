using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>Headless/self-test entry: validates the startup_slice contract and exits non-zero on any missing asset.</summary>
public partial class StartupAudit : Node
{
    public override void _Ready()
    {
        var assets = new StartupAssets();
        var ok = assets.Validate();
        var requestedLanguage = StartupLanguage.GetCommandLineOverride();
        if (string.IsNullOrEmpty(requestedLanguage))
            requestedLanguage = StartupLanguage.English;
        assets.LoadLocalization(requestedLanguage);
        var localization = assets.Localization;
        var requestedChinese = StartupLanguage.IsChinese(requestedLanguage);
        if (localization != null && requestedChinese)
        {
            if (localization.FallbackToEnglish)
            {
                ok = false;
                GD.Print("LOCALE TEST FAIL requested zh but fallbackEn=true");
            }
            var font = localization.Font;
            foreach (var key in StartupLocalization.RequiredKeys)
            {
                var text = localization.Get(key, key);
                if (font == null || !font.Covers(text))
                {
                    ok = false;
                    GD.Print($"LOCALE TEST FAIL glyphs key={key} text={text}");
                }
            }
            if (localization.LocalizedReanimTextureCount == 0)
            {
                ok = false;
                GD.Print("LOCALE TEST FAIL no localized reanim textures");
            }
            if (localization.Texture("SelectorScreen_Options1.png") == null ||
                localization.Texture("SelectorScreen_Help1.png") == null ||
                localization.Texture("SelectorScreen_Quit1.png") == null ||
                localization.OptionsPanel() == null)
            {
                ok = false;
                GD.Print("LOCALE TEST FAIL localized Options/Help/Quit images missing");
            }
            // CN 1.0 ships its own baked green welcome lettering in WoodSign1.png;
            // the generated clean plate is a fallback only.  Keep the native art and
            // the original BrianneTod16 player name instead of redrawing it in cn19.
            if (localization.UsesCleanWelcomeSign ||
                !localization.LocalizedReanimSymbols.Contains("IMAGE_REANIM_SELECTORSCREEN_WOODSIGN1"))
            {
                ok = false;
                GD.Print("LOCALE TEST FAIL native CN welcome sign not applied");
            }
            var welcomeText = localization.Get("MENU_WELCOME_BACK");
            if (font == null || !font.Covers(welcomeText))
            {
                ok = false;
                GD.Print($"LOCALE TEST FAIL welcome glyphs text={welcomeText}");
            }
            GD.Print($"LOCALE TEST welcome={welcomeText} width={font?.Measure(welcomeText, 1f):F1}");
            var titleLogo = localization.TitleLogo();
            if (titleLogo == null)
            {
                ok = false;
                GD.Print("LOCALE TEST FAIL CN title logo composite");
            }
            else
            {
                GD.Print($"LOCALE TEST logo={titleLogo.GetWidth()}x{titleLogo.GetHeight()}");
            }
            GD.Print($"LOCALE TEST click={localization.Get("TITLE_CLICK_START")} " +
                     $"options={localization.Get("OPTIONS_MUSIC")} help={localization.Get("MENU_HELP_PLACEHOLDER")} " +
                     $"font={font?.Name} small={localization.SmallFont?.Name} optionsFont={localization.OptionsFont?.Name} " +
                     $"big={localization.BigFont?.Name} hint={localization.HintFont?.Name} " +
                     $"art={string.Join(',', localization.LocalizedReanimSymbols)}");
        }
        GD.Print("STARTUP AUDIT BEGIN");
        GD.Print(assets.Report());
        GD.Print($"STARTUP AUDIT END passed={ok} root={assets.RootPath}");
        GetTree().Quit(ok ? 0 : 1);
    }
}