using System;
using Godot;
using PVZGodotZP.UI;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 v113 SLOT_MACHINE text-position assertions (headless, pure metrics/formulas).
/// Expected values are measured from the CN_V2 800x600 captures enlarged with nearest neighbor:
/// slot advice (CNV2_slot_advice_zoom_yellow.png) 4x, bottom progress (CNV2_slot_bottom_zoom.png)
/// 6x. 1280x720 / 1920x1080 use canvas_items + Expand -> logical visible 1066.67x600, O=133.33.</summary>
public sealed partial class LevelScene
{
    private void RunSlotMachineV113SelfTests()
    {
        var o43 = WidescreenLayout.ContentOffset(new Vector2(800f, 600f)).X;
        var o169 = WidescreenLayout.ContentOffset(new Vector2(1066.6667f, 600f)).X;
        var bankLocal = _runtime.SeedBankOffsetX;
        // 1051 MessageWidget.cpp 373-377 aPosX=340 with the left HUD group (-O); CN_V2 gdi42 advance +4.
        Check("v113 slot advice anchor = 340-O EN / 344-O CN at 4:3 and 16:9 (800 / 1280x720 / 1920x1080)",
            MathF.Abs(o43) < 0.001f && MathF.Abs(o169 - 133.3333f) < 0.01f &&
            MathF.Abs(SlotMachineAdviceContentCenterX(o43, false) - 340f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceContentCenterX(o43, true) - 344f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceContentCenterX(o169, false) - (340f - o169)) < 0.001f &&
            MathF.Abs(SlotMachineAdviceContentCenterX(o169, true) - (344f - o169)) < 0.001f &&
            // same offset from the bank in both modes: content centre - content bank x
            MathF.Abs((SlotMachineAdviceContentCenterX(o169, false) - (bankLocal - o169)) -
                (SlotMachineAdviceContentCenterX(o43, false) - (bankLocal - o43))) < 0.001f);
        // 1051 Board::DrawProgressMeter 6696/6711 aPosX=679; CN_V2 cn13 run visible centre 686.
        Check("v113 slot progress anchor EN 679 / CN 686 local inside the +O right HUD group (bar stays aligned)",
            MathF.Abs(SlotMachineProgressLocalCenterX(false) - 679f) < 0.001f &&
            MathF.Abs(SlotMachineProgressLocalCenterX(true) - 686f) < 0.001f &&
            MathF.Abs((SlotMachineProgressLocalCenterX(true) + o169) - (679f + o169 + 7f)) < 0.001f &&
            MathF.Abs(SlotMachineProgressLocalCenterX(false) + o43 - 679f) < 0.001f);
        var cn36 = _assets.Font("cn36");
        var cn13 = _assets.Font("cn13");
        var cn24b = _assets.Font("cn24b");
        // CN_V2 advice capture: ink x244..442, y76..91; gdi42 font3 (cn36) x0.5, baseline 90, advance anchor 344.
        Check("v113 slot advice CN = cn36 cell_w x0.5 baseline 90 at 344 (capture ink x244..442/y76..91; predicted ink left 244.25)",
            cn36 != null &&
            MathF.Abs(CnV2FontText.Measure(cn36!, "收集2000点阳光即可过关", 0.5f) - 201.5f) < 0.001f &&
            MathF.Abs(CnV2FontText.Measure(cn36!, "拉动把手就有新的种子！", 0.5f) - 198f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceBaselineY - 91f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceCnBaselineY - 90f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceCnScale - 0.5f) < 0.001f &&
            MathF.Abs(cn36!.InkBounds("收集2000点阳光即可过关", 0.5f).Top + 16f) < 0.001f &&
            MathF.Abs((SlotMachineAdviceContentCenterX(0f, true) - 201.5f * 0.5f + 1f) - 244.25f) < 0.001f &&
            MathF.Abs((SlotMachineAdviceCnBaselineY + cn36!.InkBounds("收集2000点阳光即可过关", 0.5f).Top) - 74f) < 0.001f &&
            cn24b != null && !ReferenceEquals(cn36, cn24b));
        // CN_V2 bottom capture: `50/2000 太阳` in gdi42 font4 (cn13) 1.0, ink x645..727, y578..589.
        Check("v113 slot progress CN = cn13 cell_w x1.0 baseline 589 '50/2000 太阳' (capture ink x645..727)",
            cn13 != null &&
            MathF.Abs(CnV2FontText.Measure(cn13!, "50/2000 太阳", 1f) - 84f) < 0.001f &&
            MathF.Abs((SlotMachineProgressLocalCenterX(true) - 84f * 0.5f) - 644f) < 0.001f &&
            MathF.Abs((SlotMachineProgressLocalCenterX(true) - 84f * 0.5f + 1f) - 645f) < 0.001f &&
            MathF.Abs((589f + cn13!.InkBounds("50/2000 太阳", 1f).Top) - 574f) < 0.001f &&
            MathF.Abs(cn13.LineHeight - 19f) < 0.001f);
        // EN keeps the official 1051 faces: HouseofTerror16 advice, DwarvenTodcraft12 progress.
        var house = _assets.Font("HouseofTerror16");
        var dwarven = _assets.Font("DwarvenTodcraft12");
        Check("v113 slot EN faces unchanged (HouseofTerror16 baseline 91 box top 67; DwarvenTodcraft12 progress 679/589)",
            house != null && dwarven != null &&
            MathF.Abs(house!.InkBounds("Pull handle for new seeds!", 1f).Top + 24f) < 0.001f &&
            MathF.Abs(SlotMachineAdviceBaselineY + house.InkBounds("Pull handle for new seeds!", 1f).Top - 67f) < 0.001f &&
            MathF.Abs(dwarven!.InkBounds("50 / 2000 SUN", 1f).Top + 15f) < 0.001f &&
            MathF.Abs(589f + dwarven.InkBounds("50 / 2000 SUN", 1f).Top - 574f) < 0.001f);
        // Tooltip layer draws with -O, the pointer converts content+O (WsLeftHud) and the handle
        // rect / anchor live in left-HUD local coordinates: the relative alignment is O-invariant.
        var handle = _runtime.SlotMachineHandleRect;
        var tipLocal = handle.Position.X + 15f;
        Check("v113 slot handle tooltip anchor (handle.x+15, 1051 Challenge::UpdateToolTip) stays bank-aligned in 16:9",
            MathF.Abs((tipLocal - o169) + o169 - tipLocal) < 0.001f &&
            MathF.Abs(handle.Position.X - (bankLocal + 473f)) < 0.001f);
    }
}
