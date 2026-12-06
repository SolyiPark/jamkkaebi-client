using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>기기를 떨게 한다. 설정의 진동(<see cref="GameSettings.Vibration"/>)이 꺼져 있으면 아무 일도 하지 않는다.</summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Android는 종류마다 박자·세기(<see cref="HapticWaveform"/>)로 떤다. 진동 장치가 없으면 떨지 않는다.</item>
    /// <item>iOS는 시스템 햅틱(가벼움·보통·강함, 성공·경고·실패)으로 떤다. 햅틱 엔진이 없는 기기는 시스템이 무시한다.</item>
    /// <item>에디터와 다른 플랫폼에서는 떨렸다고만 셈한다.</item>
    /// </list>
    /// </remarks>
    public static class Haptics
    {
        /// <summary>검증용. 기기를 떨게 하는 대신 이것을 부른다.</summary>
        internal static Action<HapticPattern> VibrateOverride { get; set; }

        /// <summary>보통 세기로 짧게 한 번 떤다.</summary>
        /// <returns>설정이 켜져 있어 떨게 했으면 true.</returns>
        public static bool Pulse() => Play(HapticPattern.Medium);

        /// <summary>정한 종류로 떤다. 앞의 떨림이 아직 끝나지 않았으면 끊고 새로 떤다.</summary>
        /// <returns>설정이 켜져 있어 떨게 했으면 true.</returns>
        public static bool Play(HapticPattern pattern)
        {
            if (!GameSettings.Current.Vibration) return false;
            if (VibrateOverride != null)
            {
                VibrateOverride(pattern);
                return true;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidVibrator.Play(pattern);
#elif UNITY_IOS && !UNITY_EDITOR
            JamkkaebiHapticsPlay((int)pattern);
#endif
            return true;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void JamkkaebiHapticsPlay(int pattern);
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Android의 Vibrator를 직접 부른다. Handheld.Vibrate는 길이·세기를 고를 수 없어 종류를 구분하지 못한다.</summary>
        private static class AndroidVibrator
        {
            // VibrationEffect(세기 조절)가 생긴 Android 8.0
            private const int WaveformApi = 26;

            private static AndroidJavaObject _vibrator;
            private static int _sdk;
            private static bool _failed;

            public static void Play(HapticPattern pattern)
            {
                if (_failed) return;
                try
                {
                    if (_vibrator == null && !Connect()) return;
                    long[] timings = HapticWaveform.Timings(pattern);
                    if (_sdk >= WaveformApi)
                    {
                        using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (AndroidJavaObject effect = effects.CallStatic<AndroidJavaObject>("createWaveform", timings,
                                   HapticWaveform.Amplitudes(pattern), -1))
                            _vibrator.Call("vibrate", effect);
                    }
                    else
                    {
                        _vibrator.Call("vibrate", timings, -1);
                    }
                }
                catch (Exception exception)
                {
                    // 기기마다 다른 이유로 실패하면 게임을 막지 않고 진동만 멈춘다. 한 번만 알린다.
                    _failed = true;
                    Debug.LogWarning($"[Haptics] 진동을 쓰지 못해 끕니다: {exception.Message}");
                }
            }

            private static bool Connect()
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    _sdk = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (_vibrator != null && _vibrator.Call<bool>("hasVibrator")) return true;
                _failed = true;   // 진동 장치가 없는 기기
                return false;
            }

            // VIBRATE 권한을 매니페스트에 넣게 한다. Unity는 Handheld.Vibrate를 쓰는 빌드에만 권한을 넣는다. 부르지는 않는다.
            [UnityEngine.Scripting.Preserve]
            private static void RequestPermissionInManifest() => Handheld.Vibrate();
        }
#endif
    }
}
