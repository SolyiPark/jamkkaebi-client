using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>기기를 짧게 떨게 한다. 설정의 진동(<see cref="GameSettings.Vibration"/>)이 꺼져 있으면 아무 일도 하지 않는다.</summary>
    /// <remarks>Android·iOS 기기에서만 떤다. 에디터와 다른 플랫폼에서는 떨렸다고만 셈한다.</remarks>
    public static class Haptics
    {
        /// <summary>검증용. 기기를 떨게 하는 대신 이것을 부른다.</summary>
        internal static Action VibrateOverride { get; set; }

        /// <summary>짧게 한 번 떤다.</summary>
        /// <returns>설정이 켜져 있어 떨게 했으면 true.</returns>
        public static bool Pulse()
        {
            if (!GameSettings.Current.Vibration) return false;
            if (VibrateOverride != null)
            {
                VibrateOverride();
                return true;
            }
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
            return true;
        }
    }
}
