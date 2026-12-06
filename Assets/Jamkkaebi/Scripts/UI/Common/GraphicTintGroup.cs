using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 그리지 않는 그래픽. 버튼의 누름 색을 받아 자식 그래픽 모두에 넘긴다.
    /// 한 그림을 여러 조각으로 나눠 그릴 때 버튼의 대상 그래픽으로 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GraphicTintGroup : Graphic
    {
        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();

        public override void CrossFadeColor(Color targetColor, float duration, bool ignoreTimeScale, bool useAlpha)
        {
            foreach (Graphic child in GetComponentsInChildren<Graphic>(true))
                if (child != this) child.CrossFadeColor(targetColor, duration, ignoreTimeScale, useAlpha);
        }
    }
}
