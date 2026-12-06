using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 설정창(<see cref="SettingsPanel"/>)과 계정 창(<see cref="AccountPanel"/>)의 그림·글꼴과 크레딧 글. 에디터 메뉴 Jamkkaebi/UI/Setup Settings Panel이 채우고 셸에 잇는다.
    /// </summary>
    /// <remarks>
    /// 판은 작업대 도깨비 상세의 정보 패널 그림을 세로로 늘려 쓰고, 버튼·닫기·글꼴은 공용 팝업 그림(<see cref="CommonPopupArt"/>)을 쓴다.
    /// 비어 있는 칸은 설정창이 단색 상자와 TMP 기본 글꼴로 대신 그린다(EditMode·PlayMode 테스트).
    /// </remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/UI/Settings Panel Art")]
    public sealed class SettingsPanelArt : ScriptableObject
    {
        [Tooltip("공용 팝업 그림(Configuration/CommonPopupArt). 버튼·닫기(X)·글꼴과 확인 팝업에 쓴다.")]
        [SerializeField] private CommonPopupArt _popup;
        [Tooltip("판 그림. 작업대 도깨비 상세의 정보 패널(Art/Workbench/WorkbenchDetailPanel, 909×642)을 위아래 볼록한 곳을 테두리로 잡아 세로로 늘린다.")]
        [SerializeField] private Sprite _panel;
        [Tooltip("크레딧 탭에 보일 글. 비우면 설정창의 임시 글을 쓴다.")]
        [TextArea(6, 30)]
        [SerializeField] private string _credits;
        [Tooltip("계정 창의 프로필 그림에 쓸 도깨비 그림(portrait)과 발 자리. 작업대 그림 묶음(Configuration/WorkbenchHomeArt)을 가리킨다.")]
        [SerializeField] private WorkbenchHomeArt _portraits;
        [Tooltip("기본 프로필 그림. 로딩 화면·타이틀 구멍과 같은 기본 도깨비 실루엣(Art/Common/Loading/LoadingDokkaebi).")]
        [SerializeField] private Sprite _defaultAvatar;

        public CommonPopupArt Popup => _popup;
        public Sprite Panel => _panel;
        public string Credits => _credits;
        public WorkbenchHomeArt Portraits => _portraits;
        public Sprite DefaultAvatar => _defaultAvatar;

        /// <summary>그림을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void Configure(CommonPopupArt popup, Sprite panel)
        {
            _popup = popup;
            _panel = panel;
        }

        /// <summary>크레딧 글을 넣는다. 에디터 메뉴가 비어 있을 때만 임시 글로 채운다.</summary>
        public void ConfigureCredits(string credits) => _credits = credits;

        /// <summary>계정 창의 프로필 그림 재료를 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureAvatars(WorkbenchHomeArt portraits, Sprite defaultAvatar)
        {
            _portraits = portraits;
            _defaultAvatar = defaultAvatar;
        }
    }
}
