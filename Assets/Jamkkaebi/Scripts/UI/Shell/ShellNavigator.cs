using Jamkkaebi.Scripts.UI.Exhibition;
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

        /// <summary>탭 설정(MainTabs.asset)에서 홈(전시관) 탭의 ID.</summary>
        public const string HomeTabId = "Home";

        /// <summary>작업대 탭으로 넘어간다. 부르는 쪽이 탭 잠금을 걸고 있었다면 먼저 풀고 부른다.</summary>
        /// <returns>셸이나 작업대 탭을 찾지 못했으면 false이며 아무것도 하지 않는다.</returns>
        public static bool OpenWorkbench()
        {
            var host = Object.FindFirstObjectByType<TabHost>();
            if (!host || !host.IsReady) return false;
            int index = host.IndexOf(WorkbenchTabId);
            if (!host.GetRoot(index)) return false;
            host.SelectTabWhenUnlocked(index);
            return true;
        }

        /// <summary>
        /// 홈(전시관) 탭으로 넘어가 상자 아이콘을 누른 것처럼 한다. 상자를 여는 입구는 홈의 상자 아이콘 하나다.
        /// 홈이 켜지고 열 수 있게 되는 대로(등장 연출이 끝난 뒤) 무료 상자가 있으면 바로 열고, 없으면 선물·구매 팝업이 뜬다.
        /// </summary>
        /// <returns>셸이나 홈의 가챠 화면을 찾지 못했으면(탭 씬만 단독으로 연 경우 등) false이며 아무것도 하지 않는다.</returns>
        public static bool OpenHomeGacha()
        {
            var host = Object.FindFirstObjectByType<TabHost>();
            if (!host || !host.IsReady) return false;
            int index = host.IndexOf(HomeTabId);
            var root = host.GetRoot(index);
            if (!root) return false;
            var gacha = root.GetComponent<GachaScreen>();
            if (!gacha) return false;
            gacha.RequestOpen();
            host.SelectTabWhenUnlocked(index);
            return true;
        }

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

        /// <summary>
        /// 작업대 탭으로 넘어가 그 건물의 관리(강화 팝업)를 연다. 도감의 건물 카드가 부른다.
        /// 작업대 탭이 숨겨져 꺼져 있으면 열 건물만 알려 두고, 탭이 켜질 때 작업대 화면이 조회해 그린다.
        /// </summary>
        /// <param name="buildingId">서버 건물 번호(1부터, 시대 순서).</param>
        /// <returns>셸이나 작업대 화면을 찾지 못했으면(탭 씬만 단독으로 연 경우 등) false이며 아무것도 하지 않는다.</returns>
        public static bool OpenWorkbenchBuilding(int buildingId)
        {
            if (buildingId <= 0) return false;
            var host = Object.FindFirstObjectByType<TabHost>();
            if (!host || !host.IsReady) return false;
            int index = host.IndexOf(WorkbenchTabId);
            var root = host.GetRoot(index);
            if (!root) return false;
            var screen = root.GetComponent<WorkbenchScreenController>();
            if (!screen) return false;
            screen.OpenBuilding(buildingId);
            host.SelectTabWhenUnlocked(index);
            return true;
        }
    }
}
