using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 붙은 사각형의 크기가 바뀌면 알린다(화면 크기·방향이 바뀌거나, 처음 배치되어 크기가 정해질 때).
    /// 크기에 맞춰 손으로 자리를 잡는 화면이 그 계산을 다시 하는 데 쓴다.
    /// </summary>
    [ExecuteAlways]
    public sealed class RectChangeNotifier : UIBehaviour
    {
        public event Action Changed;

        protected override void OnRectTransformDimensionsChange() => Changed?.Invoke();
    }
}
