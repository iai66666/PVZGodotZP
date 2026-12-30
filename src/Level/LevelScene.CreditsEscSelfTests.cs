using Godot;
using PVZGodotZP.UI.Credits;
using PauseKeyAction = PVZGodotZP.UI.Credits.CreditScreenOverlay.PauseKeyAction;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0: credits pause dialog key rule. The user explicitly required ESC while the
/// dialog is open to cancel the dialog and resume playback. This intentionally differs from
/// 1051 LawnDialog::KeyDown (207-223), where ESC is NO (main menu) like N. N keeps that path.
/// End-to-end audio/latch and mouse+keyboard concurrency are covered by the real-1x probe
/// under docs/evidence/v1.1.0/credits-esc.</summary>
public partial class LevelScene
{
    private void RunCreditsEscSelfTests()
    {
        PauseKeyAction Act(bool open, bool pressed, bool echo, Key key) =>
            CreditScreenOverlay.ResolvePauseKey(open, pressed, echo, key);

        var modalMapOk =
            Act(true, true, false, Key.Escape) == PauseKeyAction.ResumeCredits &&
            Act(true, true, false, Key.Escape) != PauseKeyAction.RequestMainMenu &&
            Act(true, true, false, Key.Space) == PauseKeyAction.ResumeCredits &&
            Act(true, true, false, Key.Enter) == PauseKeyAction.ResumeCredits &&
            Act(true, true, false, Key.KpEnter) == PauseKeyAction.ResumeCredits &&
            Act(true, true, false, Key.Y) == PauseKeyAction.ResumeCredits &&
            Act(true, true, false, Key.N) == PauseKeyAction.RequestMainMenu &&
            Act(true, true, false, Key.R) == PauseKeyAction.Consume &&
            Act(true, false, false, Key.Escape) == PauseKeyAction.Consume &&
            Act(true, false, false, Key.N) == PauseKeyAction.Consume &&
            Act(true, true, true, Key.Escape) == PauseKeyAction.Consume &&
            Act(true, true, true, Key.N) == PauseKeyAction.Consume;
        Check("v1.1.0 credits ESC dialog: ESC cancels/resumes (never main menu); N menu; Space/Enter/KpEnter/Y resume; other/echo/release consumed",
            modalMapOk);

        var closedMapOk =
            Act(false, true, false, Key.Escape) == PauseKeyAction.OpenPause &&
            Act(false, true, false, Key.Space) == PauseKeyAction.OpenPause &&
            Act(false, true, false, Key.Enter) == PauseKeyAction.OpenPause &&
            Act(false, true, false, Key.KpEnter) == PauseKeyAction.OpenPause &&
            Act(false, true, false, Key.N) == PauseKeyAction.None &&
            Act(false, true, false, Key.Y) == PauseKeyAction.None &&
            Act(false, false, false, Key.Escape) == PauseKeyAction.None &&
            Act(false, true, true, Key.Escape) == PauseKeyAction.None;
        Check("v1.1.0 credits ESC open rule: fresh Space/Enter/KpEnter/ESC opens; echo/release/N/Y untouched",
            closedMapOk);

        var state = false;
        var menus = 0;
        var log = new System.Collections.Generic.List<PauseKeyAction>();
        void Feed(Key key, bool pressed = true, bool echo = false)
        {
            var action = Act(state, pressed, echo, key);
            log.Add(action);
            if (action == PauseKeyAction.OpenPause) state = true;
            else if (action == PauseKeyAction.ResumeCredits) state = false;
            else if (action == PauseKeyAction.RequestMainMenu) { state = false; menus++; }
        }

        Feed(Key.Escape); Feed(Key.Escape);
        var escEsc = string.Join(",", log) == "OpenPause,ResumeCredits" && !state && menus == 0;
        log.Clear(); Feed(Key.Enter); Feed(Key.Escape);
        var enterEsc = string.Join(",", log) == "OpenPause,ResumeCredits" && !state && menus == 0;
        log.Clear(); Feed(Key.Escape); Feed(Key.Escape); Feed(Key.Escape);
        var escThree = string.Join(",", log) == "OpenPause,ResumeCredits,OpenPause" && state && menus == 0;
        Check("v1.1.0 credits ESC sequences: ESC-ESC and Enter-Esc open then cancel (never main menu); ESC x3 toggles open-cancel-open",
            escEsc && enterEsc && escThree);

        state = false; menus = 0; log.Clear();
        Feed(Key.Escape);
        Feed(Key.Escape, true, true); Feed(Key.Escape, true, true); Feed(Key.N, true, true);
        Feed(Key.Escape, false, false);
        Feed(Key.R);
        Feed(Key.Escape);
        var echoAudit = string.Join(",", log) == "OpenPause,Consume,Consume,Consume,Consume,Consume,ResumeCredits" && !state && menus == 0;
        state = false; menus = 0; log.Clear();
        Feed(Key.Escape); Feed(Key.N);
        var nMenu = string.Join(",", log) == "OpenPause,RequestMainMenu" && !state && menus == 1;
        Check("v1.1.0 credits ESC modal audit: echo/release/other keys are consumed while open; N goes to main menu",
            echoAudit && nMenu);
    }
}
