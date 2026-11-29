using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 탭 씬끼리는 서로를 모른다. 한 탭이 다른 탭의 특정 화면을 열어 달라고 할 때 셸을 거치는 중계다.
    /// </summary>
    public static class ShellNavigator
    {
        /// <summary>탭 설정(MainTabs.asset)에서 작업대 탭의 ID.</summary>
        public const string WorkbenchTabId = "Workbench";

        /// <summary>
        /// 작업대 탭으로 넘어가 그 유물의 상세를 연다. 작업대 탭은 숨겨져 있는 동안 꺼져 있으므로,
        /// 열 유물만 알려 두면 탭이 켜질 때 작업대 화면이 그 상세를 조회해 그린다.
        /// </summary>
        /// <remarks>
        /// 부르는 쪽이 탭 잠금을 걸고 있었다면 먼저 풀고 불러야 한다. 잠금이 풀려 하단 탭 줄이 돌아온 뒤에 탭을 바꾼다.
        /// </remarks>
        /// <returns>셸이나 작업대 화면을 찾지 못했으면(탭 씬만 단독으로 연 경우 등) false이며 아무것도 하지 않는다.</returns>
        public static bool OpenWorkbenchDetail(int relicId)
        {
            if (relicId <= 0) return false;
            var host = Object.FindFirstObjectByType<TabHost>();
            if (!host || !host.IsReady) return false;
            int index = host.IndexOf(WorkbenchTabId);
            var root = host.GetRoot(index);
            if (!root) return false;
            var screen = root.GetComponent<WorkbenchScreenController>();
            if (!screen) return false;
            screen.OpenDetail(relicId);
            host.SelectTabWhenUnlocked(index);
            return true;
        }
    }
}
