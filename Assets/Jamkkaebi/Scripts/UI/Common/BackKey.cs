using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 안드로이드 뒤로 가기 버튼(옛 Input Manager에서는 Escape 키로 들어온다)을 한 프레임에 한 곳만 쓰게 하는 표시.
    /// </summary>
    /// <remarks>
    /// 뒤로 가기를 직접 처리하는 화면(도움말 팝업·촬영 모드·꾸미기 모드)은 Update에서 <see cref="TryConsume"/>으로 가져간다.
    /// 아무도 가져가지 않은 누르기만 LateUpdate의 종료 묻기 창(<see cref="QuitPrompt"/>)이 받는다.
    /// </remarks>
    public static class BackKey
    {
        // 누르기를 가져간 프레임. 같은 프레임의 다른 곳은 누르지 않은 것으로 본다.
        private static int _consumedFrame = -1;

        /// <summary>이번 프레임에 뒤로 가기를 눌렀고 아직 아무도 가져가지 않았는지.</summary>
        public static bool Pressed => Input.GetKeyDown(KeyCode.Escape) && _consumedFrame != Time.frameCount;

        /// <summary>이번 프레임의 뒤로 가기를 가져간다. 눌렀고 아직 아무도 가져가지 않았으면 true.</summary>
        public static bool TryConsume()
        {
            if (!Pressed) return false;
            _consumedFrame = Time.frameCount;
            return true;
        }
    }
}
