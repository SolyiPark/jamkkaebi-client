using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 안드로이드 하단 내비게이션 바(제스처 막대 자리)를 완전히 투명하게 한다. 앱이 시작할 때와 다시 앞으로 올 때 맞춘다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>게임은 안전 영역 밖까지 그린다(Render Outside Safe Area). 그런데 시스템이 내비게이션 바 자리에 대비용 반투명 막(scrim)을 덮으면,
    /// 화면 전체를 어둡게 가리는 연출(정화 결과 등)에서 아래 띠만 밝게 남아 덜 가린 것처럼 보인다.</item>
    /// <item>그래서 내비게이션 바 색을 투명으로, 구분선을 없음으로 두고, 대비를 위해 막을 덮는 기능(Android 10 이상)을 끈다.</item>
    /// <item>안드로이드 기기에서만 동작한다. 에디터·테스트에서는 아무것도 만들지 않는다. 기기마다 실패하면 경고만 남기고 게임을 막지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AndroidSystemBars : MonoBehaviour
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // android.view.WindowManager.LayoutParams의 값.
        private const int FlagTranslucentNavigation = 0x08000000;
        private const int FlagDrawsSystemBarBackgrounds = unchecked((int)0x80000000);
        private const int Transparent = 0;
        private static bool _failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var holder = new GameObject("Android System Bars");
            holder.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(holder);
            holder.AddComponent<AndroidSystemBars>();
        }

        private void Start() => Apply();

        // 다른 앱에 다녀오거나 알림창을 내리면 시스템이 창 설정을 다시 잡을 수 있어 앞으로 올 때마다 다시 맞춘다.
        private void OnApplicationFocus(bool focused)
        {
            if (focused) Apply();
        }

        private static void Apply()
        {
            if (_failed) return;
            try
            {
                int sdk;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    sdk = version.GetStatic<int>("SDK_INT");
                using (AndroidJavaObject activity = CurrentActivity())
                {
                    // 창 설정은 안드로이드 UI 스레드에서만 바꿀 수 있다. 실행은 나중이라 그 안에서 액티비티를 다시 얻는다.
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() => ApplyOnUiThread(sdk)));
                }
            }
            catch (System.Exception exception)
            {
                Fail(exception);
            }
        }

        private static AndroidJavaObject CurrentActivity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static void ApplyOnUiThread(int sdk)
        {
            try
            {
                using (AndroidJavaObject activity = CurrentActivity())
                using (AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow"))
                {
                    // 반투명 내비게이션 플래그가 있으면 색을 정해도 시스템 막이 남는다. 끄고, 바 배경을 앱이 정하게 한다.
                    window.Call("clearFlags", FlagTranslucentNavigation);
                    window.Call("addFlags", FlagDrawsSystemBarBackgrounds);
                    window.Call("setNavigationBarColor", Transparent);
                    if (sdk >= 28) window.Call("setNavigationBarDividerColor", Transparent);
                    if (sdk >= 29) window.Call("setNavigationBarContrastEnforced", false);
                }
            }
            catch (System.Exception exception)
            {
                Fail(exception);
            }
        }

        private static void Fail(System.Exception exception)
        {
            _failed = true;
            Debug.LogWarning($"[AndroidSystemBars] 내비게이션 바를 투명하게 하지 못했습니다: {exception.Message}");
        }
#endif
    }
}
