// ための段が上がったときの振動（iPhone だけ。docs/thumb-pad-design.md）。
// C# の窓口は Assets/ChalkDuel/Game/Feel/Haptics.cs。style: 0 = 軽い、1 = 中くらい、2 = 重い。
// 振動の出ない端末（iPad など）では UIKit が何もしない。
#import <UIKit/UIKit.h>

extern "C" void ChalkHapticImpact(int style)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle s = style <= 0 ? UIImpactFeedbackStyleLight
                                : style == 1 ? UIImpactFeedbackStyleMedium
                                             : UIImpactFeedbackStyleHeavy;
        UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [g prepare];
        [g impactOccurred];
    });
}
