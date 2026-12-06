// 잠깨비 진동(iOS). C# Haptics(Scripts/UI/Common/Haptics.cs)가 부른다.
// pattern 숫자는 C# HapticPattern과 같다: 0 가벼움, 1 보통, 2 강함, 3 성공, 4 경고, 5 실패.
#import <UIKit/UIKit.h>

extern "C" void JamkkaebiHapticsPlay(int pattern)
{
    if (pattern >= 3)
    {
        UINotificationFeedbackType type = pattern == 3 ? UINotificationFeedbackTypeSuccess
            : pattern == 4 ? UINotificationFeedbackTypeWarning
            : UINotificationFeedbackTypeError;
        UINotificationFeedbackGenerator *generator = [[UINotificationFeedbackGenerator alloc] init];
        [generator notificationOccurred:type];
        return;
    }

    UIImpactFeedbackStyle style = pattern == 0 ? UIImpactFeedbackStyleLight
        : pattern == 1 ? UIImpactFeedbackStyleMedium
        : UIImpactFeedbackStyleHeavy;
    UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:style];
    [generator impactOccurred];
}
