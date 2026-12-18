namespace PVZGodotZP.Level;

/// <summary>Original MessageWidget::Draw geometry families used by the Crazy Dave advice bar.
/// HintStay = MESSAGE_STYLE_HINT_STAY (y527 h55); TutorialLater covers MESSAGE_STYLE_TUTORIAL_LATER
/// and TUTORIAL_LATER_STAY (y476 h100). Both share color (253,245,173), aMinAlpha 192 and textOffsetY -4.</summary>
public enum DaveAdviceBandStyle
{
    HintStay,
    TutorialLater,
}
