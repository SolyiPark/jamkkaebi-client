using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>
    /// 친구 탭이 그리는 공용 그림과 글꼴. 새 그림은 없고, 공용 팝업·셸·뽑기 창·작업대의 그림을 다시 쓴다.
    /// 씬에는 <c>Jamkkaebi/Friends/Setup Friends Art</c> 메뉴가 넣는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Jamkkaebi/Friends/Friends Art", fileName = "FriendsArt")]
    public sealed class FriendsArt : ScriptableObject
    {
        [Tooltip("공용 팝업 그림과 글꼴. 제목은 TitleFont(국립박물관문화재단), 이름은 NameFont(세종), 본문은 BodyFont(Pretendard)다.")]
        [SerializeField] private CommonPopupArt _popup;
        [Tooltip("친구 줄과 버튼의 흰 알약(ResultButton). 9칸 경계 57로 양 끝을 반원으로 늘린다.")]
        [SerializeField] private Sprite _pill;
        [Tooltip("동그란 프로필의 테두리(셸 프로필 링).")]
        [SerializeField] private Sprite _avatarRing;
        [Tooltip("연속 기록 불꽃(셸).")]
        [SerializeField] private Sprite _streakFlame;
        [Tooltip("정성 칩 바탕(셸 정성 알약).")]
        [SerializeField] private Sprite _jeongseongPill;
        [Tooltip("선물 상자(뽑기 창).")]
        [SerializeField] private Sprite _gift;
        [Tooltip("정성 하트(뽑기 창). 방문 보상 표시에 쓴다.")]
        [SerializeField] private Sprite _heart;
        [Tooltip("기본 프로필의 도깨비 실루엣.")]
        [SerializeField] private Sprite _defaultAvatar;
        [Tooltip("방문 화면의 뒤로 화살표(전시관 배치 모드의 외곽선 화살표).")]
        [SerializeField] private Sprite _back;
        [Tooltip("방문 화면 제목 'OO의 전시관'의 검은 외곽선(세종학당체 Bold, #303030).")]
        [SerializeField] private Material _titleOutline;
        [Tooltip("도깨비 portrait와 발 자리, 흑백 재료, 관리 패널의 매듭 틀·닫기 그림을 담은 작업대 그림 묶음.")]
        [SerializeField] private WorkbenchHomeArt _portraits;

        public CommonPopupArt Popup => _popup;
        public Sprite Pill => _pill;
        public Sprite AvatarRing => _avatarRing;
        public Sprite StreakFlame => _streakFlame;
        public Sprite JeongseongPill => _jeongseongPill;
        public Sprite Gift => _gift;
        public Sprite Heart => _heart;
        public Sprite DefaultAvatar => _defaultAvatar;
        public Sprite Back => _back;
        public Material TitleOutline => _titleOutline;
        public WorkbenchHomeArt Portraits => _portraits;
        /// <summary>꺼진 선물 상자·0일 불꽃을 흑백으로 그리는 재료. 없으면 색만 흐리게 한다.</summary>
        public Material Grayscale => _portraits ? _portraits.grayscale : null;

        /// <summary>에디터 설정 도구가 그림을 한 번에 넣는다.</summary>
        public void Configure(CommonPopupArt popup, Sprite pill, Sprite avatarRing, Sprite streakFlame, Sprite jeongseongPill,
            Sprite gift, Sprite heart, Sprite defaultAvatar, WorkbenchHomeArt portraits, Sprite back, Material titleOutline)
        {
            _back = back;
            _titleOutline = titleOutline;
            _popup = popup;
            _pill = pill;
            _avatarRing = avatarRing;
            _streakFlame = streakFlame;
            _jeongseongPill = jeongseongPill;
            _gift = gift;
            _heart = heart;
            _defaultAvatar = defaultAvatar;
            _portraits = portraits;
        }
    }
}
