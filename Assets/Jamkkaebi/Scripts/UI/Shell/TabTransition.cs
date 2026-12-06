using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 하단 탭 선택으로 시작한 전환을 처리합니다. 밀어 넘기는 애니메이션 없이 바로 다음 탭을 보입니다.
    /// </summary>
    public sealed class TabTransition : MonoBehaviour
    {
        private TabHost _host;

        /// <summary>
        /// 입력 뷰포트는 고정한 채 탭 화면을 표시할 이미지를 생성합니다.
        /// </summary>
        public void Initialize(TabHost host)
        {
            _host = host;
            // 원래 뷰포트는 고정된 입력 표면으로 두고, 자식 이미지에 탭 화면을 그립니다.
            host.mirror.color = Color.clear;
            if (!host.viewport.GetComponent<RectMask2D>()) host.viewport.gameObject.AddComponent<RectMask2D>();
            var current = UIFactory.Rect("Current tab", host.viewport, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            current.raycastTarget = false;
            host.mirror = current;
        }
        /// <summary>
        /// 대상이 현재와 다른 유효한 탭이면 바로 그 탭으로 바꿉니다.
        /// </summary>
        /// <returns>전환했으면 true입니다.</returns>
        public bool Play(int target)
        {
            if (!_host.IsReady) return false;
            if (target < 0 || target >= _host.catalog.tabs.Count || target == _host.ActiveIndex) return false;
            _host.CompleteTransition(target);
            return true;
        }
    }
}
