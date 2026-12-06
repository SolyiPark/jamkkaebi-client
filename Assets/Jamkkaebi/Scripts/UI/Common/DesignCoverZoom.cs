using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 시안 영역보다 캔버스가 넓을 때, 붙은 층을 캔버스 너비에 닿을 만큼 같은 비율로 키운다. 키우는 중심은 층의 pivot이다.
    /// 캔버스가 시안 너비 이하면 원래 크기(1배)다. 캔버스 크기는 매 프레임 확인해 화면이 바뀌어도 따라간다.
    /// </summary>
    /// <remarks>층은 시안 영역을 꽉 채운 사각형이고, 시안 영역의 부모가 캔버스(화면 전체)다. <see cref="DesignUI.ZoomLayer"/>가 만든다.</remarks>
    [DisallowMultipleComponent]
    public sealed class DesignCoverZoom : MonoBehaviour
    {
        private RectTransform _layer;
        private RectTransform _design;
        private RectTransform _screen;
        // 층과 함께 자리는 옮기되 크기는 그대로 둘 자식(글자 등).
        private readonly List<RectTransform> _kept = new List<RectTransform>();

        /// <summary>지금 적용한 배율.</summary>
        public float Zoom { get; private set; } = 1;

        internal void Initialize(RectTransform layer, RectTransform design)
        {
            _layer = layer;
            _design = design;
            _screen = design ? design.parent as RectTransform : null;
            Apply();
        }

        /// <summary>
        /// 층 안의 <paramref name="rect"/>를 층과 함께 옮기되 크기는 원래대로 둔다(층의 배율을 되돌리는 배율을 준다). 키우는 중심은 그 사각형의 pivot이다.
        /// 사각형에 이미 준 배율(localScale)에 곱한다.
        /// </summary>
        public void KeepSize(RectTransform rect)
        {
            if (!rect || _kept.Contains(rect)) return;
            _kept.Add(rect);
            rect.localScale = KeptScale(rect.localScale, 1, Zoom);
        }

        private static Vector3 KeptScale(Vector3 current, float previousZoom, float zoom) =>
            new Vector3(current.x * previousZoom / zoom, current.y * previousZoom / zoom, current.z);

        private void LateUpdate() => Apply();

        /// <summary>캔버스 너비 ÷ 시안 너비(1 이상)로 층을 키운다.</summary>
        public void Apply()
        {
            if (!_layer || !_design || !_screen) return;
            float design = _design.rect.width;
            float zoom = design > 1 ? Mathf.Max(1, _screen.rect.width / design) : 1;
            if (Mathf.Approximately(zoom, Zoom) && Mathf.Approximately(_layer.localScale.x, zoom)) return;
            float previous = Zoom;
            Zoom = zoom;
            _layer.localScale = new Vector3(zoom, zoom, 1);
            _kept.RemoveAll(rect => !rect);
            foreach (RectTransform rect in _kept) rect.localScale = KeptScale(rect.localScale, previous, zoom);
        }
    }
}
