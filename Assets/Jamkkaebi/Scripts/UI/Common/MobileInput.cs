using TMPro;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>입력칸을 휴대폰 소프트 키보드에 맞게 설정한다. 모든 입력칸은 만들 때 이것을 거친다.</summary>
    public static class MobileInput
    {
        /// <summary>
        /// 키보드 위의 네이티브 입력 줄을 쓰지 않고, 입력칸의 커서를 키보드로 보내게 한다.
        /// </summary>
        /// <remarks>
        /// Android(GameActivity)에서는 키보드 위의 네이티브 입력 줄이 뜨지 않는다. 그런데 이 값이 꺼져 있으면 입력칸이
        /// 키보드 쪽 커서를 매 프레임 받아 와서, 미리 들어 있는 글의 맨 앞(0번)에서 입력이 시작되고 지우기가 먹지 않는다
        /// (2026-12-07 첫 실기기 시험). 켜 두면 입력칸의 커서와 선택을 키보드로 보낸다. 에디터·데스크톱에는 영향이 없다.
        /// </remarks>
        public static void Configure(TMP_InputField input)
        {
            if (input) input.shouldHideMobileInput = true;
        }
    }
}
