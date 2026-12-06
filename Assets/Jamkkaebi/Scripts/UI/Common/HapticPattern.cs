namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 진동의 종류. 세기와 박자가 서로 다르다(<see cref="HapticWaveform"/>).
    /// </summary>
    /// <remarks>숫자는 iOS 네이티브 코드(Plugins/iOS/JamkkaebiHaptics.mm)와 맞춰 두었으므로 바꾸지 않는다. 새 종류는 끝에 덧붙인다.</remarks>
    public enum HapticPattern
    {
        /// <summary>아주 짧고 약한 톡. 자주 일어나는 가벼운 동작(타일 깨기).</summary>
        Light = 0,
        /// <summary>보통 세기의 짧은 떨림.</summary>
        Medium = 1,
        /// <summary>강하고 짧은 쿵.</summary>
        Heavy = 2,
        /// <summary>약하게 한 번, 이어서 세게 한 번 올라가는 두 박자. 좋은 일(도움 타일).</summary>
        Success = 3,
        /// <summary>강한 쿵쿵 두 번. 위험(위협 타일).</summary>
        Warning = 4,
        /// <summary>세 번 떨며 길게 잦아든다. 실패.</summary>
        Failure = 5
    }
}
