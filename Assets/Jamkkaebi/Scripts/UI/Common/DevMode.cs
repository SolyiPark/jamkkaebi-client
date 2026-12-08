using System;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 개발 빌드에서만 켜지는 디버그 모드. 로딩과 도깨비 대사의 기록(<see cref="DevLog"/>)을 시작하고 화면의 로그 창을 띄운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>쓸 수 있는지는 빌드가 정한다(<see cref="Debug.isDebugBuild"/>): 에디터와 Development Build는 켜지고, 출시 빌드는 꺼진다.</item>
    /// <item>쓸 수 있으면 기록은 늘 파일에 남긴다. 화면에 띄울지만 설정(<see cref="GameSettings.DebugOverlay"/>)을 따른다.</item>
    /// <item>로딩 화면과 셸이 뜰 때 <see cref="Begin"/>을 부른다. 여러 번 불러도 한 번만 시작한다.</item>
    /// </list>
    /// </remarks>
    public static class DevMode
    {
        /// <summary>검증용. 빌드 종류 대신 이 값으로 정한다. null이면 빌드를 따른다.</summary>
        internal static bool? AvailableOverride { get; set; }

        /// <summary>이 빌드에서 디버그 모드를 쓸 수 있는지.</summary>
        public static bool Available => AvailableOverride ?? Debug.isDebugBuild;

        /// <summary>
        /// 로그 창 맨 위에 띄울 지금 상태 한 줄을 돌려주는 곳. 셸이 넣고 내려갈 때 비운다. 로그 창이 주기적으로 부른다.
        /// </summary>
        public static Func<string> Status { get; set; }

        // 도메인을 다시 읽지 않고 Play에 들어가면 static이 앞 Play의 값으로 남는다. Play마다 기록과 파일을 새로 시작하게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AvailableOverride = null;
            Status = null;
            DevLog.Mirror = null;
            DevLog.Stop();
        }

        /// <summary>기록을 시작하고 로그 창을 만든다. 쓸 수 없는 빌드거나 Play 중이 아니면 아무 일도 하지 않는다.</summary>
        public static void Begin()
        {
            if (!Available || !Application.isPlaying) return;
            if (!DevLog.Enabled)
            {
                // 기기에서는 콘솔(logcat)에도 남긴다. 에디터에서는 남기지 않는다: 로그 창과 파일로 보이고,
                // 콘솔에 뜻하지 않은 로그가 없는지 보는 테스트(LogAssert)를 건드리지 않는다.
                if (!Application.isEditor) DevLog.Mirror = line => Debug.Log("[Dev] " + line);
                DevLog.Start(Application.persistentDataPath, DateTime.Now);
                DevLog.Write(DevLog.Loading,
                    $"기록 시작 · 버전 {Application.version} · {SystemInfo.deviceModel} · RAM {SystemInfo.systemMemorySize}MB");
            }
            DevLogOverlay.Ensure();
        }
    }
}
