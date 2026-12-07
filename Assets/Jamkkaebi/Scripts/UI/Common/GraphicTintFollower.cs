using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 버튼 바탕(<see cref="Source"/>)에 입혀진 누름·비활성 색을 같은 오브젝트의 그래픽에도 똑같이 입힌다.
    /// Button의 색 전환은 대상 그래픽 하나에만 입혀져, 바탕 위의 로고·글자는 그대로 진하게 남기 때문이다.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class GraphicTintFollower : MonoBehaviour
    {
        /// <summary>색을 따라갈 그래픽(버튼의 대상 그래픽).</summary>
        public Graphic Source { get; set; }

        private CanvasRenderer _renderer;

        /// <summary>그래픽에 붙여 <paramref name="source"/>의 색을 따라가게 한다.</summary>
        public static GraphicTintFollower Attach(Graphic target, Graphic source)
        {
            if (!target || !source) return null;
            if (!target.TryGetComponent(out GraphicTintFollower follower))
                follower = target.gameObject.AddComponent<GraphicTintFollower>();
            follower.Source = source;
            return follower;
        }

        private void Awake() => _renderer = GetComponent<CanvasRenderer>();

        private void LateUpdate()
        {
            if (!Source || !_renderer) return;
            _renderer.SetColor(Source.canvasRenderer.GetColor());
        }
    }
}
