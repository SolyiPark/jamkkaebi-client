using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 기기 안 대사 모델(LLMUnity) 오브젝트를 붙이는 앱 공용 오브젝트. 씬이 바뀌어도 남는다(DontDestroyOnLoad).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>모델이 셸 오브젝트에 붙어 있으면 로그아웃·로그인 만료로 로딩 씬을 다시 부를 때 대사를 만드는 중에 함께 지워진다.
    /// 생성 중에 모델을 지우면 앱이 꺼질 수 있어, 모델은 이 오브젝트에 붙이고 정리(<see cref="SharedRecords.ReleaseDialogue"/>)를 거쳐
    /// 하던 생성이 끝난 뒤에 지워지게 한다.</item>
    /// <item>씬을 다시 부르기 전에 <see cref="StillUnloading"/>으로 모델이 다 내려갈 때까지 기다린다. 두 모델이 메모리에 함께 올라가지 않게 한다.
    /// 끝없이 기다리지는 않는다(<see cref="WaitSeconds"/>). 늦게 내려가도 이 오브젝트에 붙어 있어 생성 중에 지워지지는 않는다.
    /// 그때 새 셸은 모델을 올리지 않고 기본 대사로 답한다(<see cref="SharedRecords.UsesDeviceModel"/>).</item>
    /// </list>
    /// </remarks>
    public static class NpcModelHost
    {
        /// <summary>앱 공용 오브젝트의 이름.</summary>
        public const string Name = "NPC Model Host";

        /// <summary>씬을 다시 부르기 전에 모델이 내려가길 기다리는 가장 긴 시간(초).</summary>
        public const float WaitSeconds = 8f;

        private static GameObject _host;

        /// <summary>
        /// 앱 공용 오브젝트. 처음 부를 때 만들어 씬이 바뀌어도 남게 하고, 그 뒤로는 있는 것을 준다. Play 중에만 부른다.
        /// </summary>
        public static GameObject Ensure()
        {
            if (_host) return _host;
            _host = new GameObject(Name);
            Object.DontDestroyOnLoad(_host);
            return _host;
        }

        /// <summary>붙어 있는 모델이 없는지. 아직 만들지 않았으면 true.</summary>
        public static bool Idle => !_host || _host.transform.childCount == 0;

        /// <summary>
        /// 모델이 아직 내려가는 중이라 더 기다려야 하는지. since(실제 시각, 초)부터 <see cref="WaitSeconds"/>가 지나면 false다.
        /// 씬을 다시 부르기 전에 <c>while (StillUnloading(since)) yield return null;</c>로 쓴다. 붙은 모델이 없으면 바로 false라 프레임을 넘기지 않는다.
        /// </summary>
        public static bool StillUnloading(float since)
        {
            if (Idle) return false;
            if (Time.realtimeSinceStartup - since < WaitSeconds) return true;
            Debug.LogWarning($"[NpcModelHost] 대사 모델이 {WaitSeconds}초 안에 내려가지 않았습니다. 씬을 그대로 다시 부릅니다(모델은 다 쓴 뒤 지워집니다).");
            return false;
        }
    }
}
