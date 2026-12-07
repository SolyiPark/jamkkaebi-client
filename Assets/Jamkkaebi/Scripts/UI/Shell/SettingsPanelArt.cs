using System;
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
        [Tooltip("동그랗게 구운 도깨비 프로필 그림(칸 번호 + 1이 유물 번호). 도깨비 그림을 봉인 매개체의 깨어난 배경 위에 놓고 가장자리를 부드럽게 잘랐다. " +
                 "에디터 메뉴 Jamkkaebi/UI/Bake Profile Avatars가 Art/Profile에 굽고 채운다.")]
        [SerializeField] private Sprite[] _avatarCircles = Array.Empty<Sprite>();
        [Tooltip("동그랗게 구운 기본 프로필 그림(기본 도깨비 실루엣을 팝업 바탕색 위에). 같은 메뉴가 굽는다.")]
        [SerializeField] private Sprite _defaultAvatarCircle;

        public CommonPopupArt Popup => _popup;
        public Sprite Panel => _panel;
        public string Credits => _credits;
        public WorkbenchHomeArt Portraits => _portraits;
        public Sprite DefaultAvatar => _defaultAvatar;

        /// <summary>
        /// 동그랗게 구운 프로필 그림. 마스크로 자르지 않고 그대로 그려 가장자리가 부드럽다.
        /// </summary>
        /// <param name="spiritId">도깨비의 유물 번호. null이면 기본 그림.</param>
        /// <returns>구운 그림. 아직 굽지 않았거나 모르는 번호면 null(부르는 쪽이 마스크로 잘라 그린다).</returns>
        public Sprite AvatarCircle(int? spiritId)
        {
            if (!spiritId.HasValue) return _defaultAvatarCircle;
            int index = spiritId.Value - 1;
            return _avatarCircles != null && index >= 0 && index < _avatarCircles.Length ? _avatarCircles[index] : null;
        }

        /// <summary>구운 프로필 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        /// <param name="spirits">칸 번호 + 1이 유물 번호인 도깨비 그림.</param>
        /// <param name="fallback">기본 그림.</param>
        public void ConfigureAvatarCircles(Sprite[] spirits, Sprite fallback)
        {
            _avatarCircles = spirits ?? Array.Empty<Sprite>();
            _defaultAvatarCircle = fallback;
        }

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
