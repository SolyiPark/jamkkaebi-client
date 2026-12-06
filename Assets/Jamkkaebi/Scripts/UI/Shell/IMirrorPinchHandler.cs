namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 누름을 받은 콘텐츠의 끌기 대상이 구현하면, 첫 손가락을 누른 채 두 번째 손가락을 대고 움직일 때 <see cref="MirrorInput"/>이
    /// 두 손가락 제스처(모으기·벌리기와 함께 옮기기)를 알려 준다. 두 손가락이 닿아 있는 동안에는 첫 손가락의 끌기를 따로 보내지 않는다.
    /// </summary>
    public interface IMirrorPinchHandler
    {
        /// <param name="previousCenter">직전 두 손가락 가운데(렌더 텍스처 px).</param>
        /// <param name="center">지금 두 손가락 가운데(렌더 텍스처 px).</param>
        /// <param name="scale">직전 대비 두 손가락 사이 거리의 비. 1보다 크면 벌렸다.</param>
        void OnMirrorPinch(UnityEngine.Vector2 previousCenter, UnityEngine.Vector2 center, float scale);
    }
}
