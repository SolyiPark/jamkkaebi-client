using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 지금 떠 있는 소프트 키보드의 높이(Unity 화면 픽셀)를 읽는다. 키보드가 없거나 알 수 없으면 0이다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>먼저 <see cref="TouchScreenKeyboard.area"/>를 본다. Android에서는 0을 돌려주는 경우가 있어(Unity 6 문서),
    /// 그때는 Android 창이 알려 주는 키보드 높이를 읽는다.</item>
    /// <item>Android 11(API 30) 이상은 창의 키보드 여백(<c>WindowInsets.Type.ime()</c>)을 먼저 보고, 그 아래이거나 여백이 0이면
    /// 보이는 영역(<c>getWindowVisibleDisplayFrame</c>)의 아래 끝을 쓴다. 앱이 전체 화면이라 키보드가 떠도 창 크기는 바뀌지 않는다.</item>
    /// <item>에디터와 데스크톱에는 소프트 키보드가 없어 늘 0이다. 그래서 그곳의 화면은 움직이지 않는다.</item>
    /// <item>입력 칸에 초점이 있을 때만 부른다(<see cref="KeyboardAvoider"/>). Android 호출은 매번 Java 객체를 만들고 바로 놓는다.</item>
    /// </list>
    /// </remarks>
    public static class SoftKeyboard
    {
        /// <summary>검증용. 기기에서 읽는 대신 이 값을 키보드 높이(화면 픽셀)로 쓴다.</summary>
        internal static Func<float> HeightOverride { get; set; }

        /// <summary>키보드 높이(Unity 화면 픽셀). 없으면 0.</summary>
        public static float Height
        {
            get
            {
                if (HeightOverride != null) return Mathf.Max(0, HeightOverride());
                if (!TouchScreenKeyboard.isSupported) return 0;
                Rect area = TouchScreenKeyboard.area;
                if (area.height > 0) return area.height;
#if UNITY_ANDROID && !UNITY_EDITOR
                return AndroidHeight();
#else
                return 0;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => HeightOverride = null;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool _failed;

        private static float AndroidHeight()
        {
            if (_failed) return 0;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null) return 0;
                using var window = activity.Call<AndroidJavaObject>("getWindow");
                using var decor = window.Call<AndroidJavaObject>("getDecorView");
                int windowHeight = decor.Call<int>("getHeight");
                if (windowHeight <= 0) return 0;

                float native = 0;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (version.GetStatic<int>("SDK_INT") >= 30) native = ImeInset(decor);
                }
                // Android 10 이하이거나, 11 이상이라도 키보드 여백을 아직 받지 못한 프레임(키보드가 올라오는 중 등)에는
                // 보이는 영역으로 어림한다.
                if (native <= 0) native = VisibleFrameHeight(decor, windowHeight);
                return KeyboardInset.ToScreen(native, windowHeight, Screen.height);
            }
            catch (Exception e)
            {
                // 기기마다 다를 수 있는 Java 호출이다. 한 번 실패하면 더 부르지 않고 화면을 그대로 둔다.
                _failed = true;
                Debug.LogWarning("소프트 키보드 높이를 읽지 못해 입력 칸을 올리지 않습니다: " + e.Message);
                return 0;
            }
        }

        // Android 11 이상: 창의 키보드 여백 아래쪽 크기.
        private static float ImeInset(AndroidJavaObject decor)
        {
            using var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets");
            if (insets == null) return 0;
            using var types = new AndroidJavaClass("android.view.WindowInsets$Type");
            using var ime = insets.Call<AndroidJavaObject>("getInsets", types.CallStatic<int>("ime"));
            return ime.Get<int>("bottom");
        }

        // 보이는 영역의 아래 끝으로 어림한다(Android 10 이하, 또는 키보드 여백을 받지 못했을 때).
        private static float VisibleFrameHeight(AndroidJavaObject decor, int windowHeight)
        {
            using var rect = new AndroidJavaObject("android.graphics.Rect");
            decor.Call("getWindowVisibleDisplayFrame", rect);
            return KeyboardInset.FromVisibleFrame(windowHeight, rect.Get<int>("bottom"));
        }
#endif
    }
}
