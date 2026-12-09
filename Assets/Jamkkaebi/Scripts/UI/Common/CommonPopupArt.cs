using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 공용 팝업(<see cref="CommonPopup"/>)의 그림과 글꼴 묶음. 작업대에서 처음 만든 팝업 그림을 어느 화면에서나 쓰도록 모았다.
    /// 에디터 메뉴 Jamkkaebi/UI/Build Common Popup Art가 채운다.
    /// </summary>
    /// <remarks>비어 있는 칸은 팝업이 단색 상자와 TMP 기본 글꼴로 대신 그린다. 그래서 이 자산 없이도 팝업은 뜬다(EditMode 테스트).</remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/UI/Common Popup Art")]
    public sealed class CommonPopupArt : ScriptableObject
    {
        [Tooltip("팝업 틀. 흰 테·#706969 테·#f4f3f3 바탕의 9-slice(테두리 72). Art/Common/Popup/PopupFrame.")]
        [SerializeField] private Sprite _frame;
        [Tooltip("팝업 위쪽의 #706969 제목 띠. 틀의 어두운 테와 이어지는 9-slice(좌우·위 72). Art/Common/Popup/PopupHeader.")]
        [SerializeField] private Sprite _header;
        [Tooltip("제목 띠 오른쪽의 흰 X(닫기). Art/Common/Popup/PopupClose.")]
        [SerializeField] private Sprite _close;
        [Tooltip("공용 버튼(흰 캡슐에 회색 테, 325×114). 미니게임 결과 팝업의 버튼과 같은 그림이다.")]
        [SerializeField] private Sprite _button;
        [Tooltip("제목 띠 글꼴(국립박물관문화재단클래식 Bold).")]
        [SerializeField] private TMP_FontAsset _titleFont;
        [Tooltip("제목 띠 글자의 외곽선(#303030, 상단 바 닉네임과 같은 색).")]
        [SerializeField] private Material _titleOutline;
        [Tooltip("팝업 안의 이름처럼 크게 쓰는 글꼴(세종학당체 Bold).")]
        [SerializeField] private TMP_FontAsset _nameFont;
        [Tooltip("안내 문장과 버튼 글자 글꼴(Pretendard Medium, 굵기는 Font Weight로 고른다).")]
        [SerializeField] private TMP_FontAsset _bodyFont;
        [Tooltip("글 안에 넣는 정성 아이콘(노란 하트, Art/Home/Gacha/GachaPopupHeart). 튜토리얼 말풍선의 정성 설명이 쓴다.")]
        [SerializeField] private Sprite _jeongseongIcon;

        public Sprite Frame => _frame;
        public Sprite Header => _header;
        public Sprite Close => _close;
        public Sprite Button => _button;
        public TMP_FontAsset TitleFont => _titleFont;
        public Material TitleOutline => _titleOutline;
        public TMP_FontAsset NameFont => _nameFont;
        public TMP_FontAsset BodyFont => _bodyFont;
        public Sprite JeongseongIcon => _jeongseongIcon;

        /// <summary>그림을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureSprites(Sprite frame, Sprite header, Sprite close, Sprite button)
        {
            _frame = frame;
            _header = header;
            _close = close;
            _button = button;
        }

        /// <summary>글 안에 넣는 아이콘을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureIcons(Sprite jeongseong) => _jeongseongIcon = jeongseong;

        /// <summary>글꼴과 제목 외곽선을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureFonts(TMP_FontAsset titleFont, Material titleOutline, TMP_FontAsset nameFont, TMP_FontAsset bodyFont)
        {
            _titleFont = titleFont;
            _titleOutline = titleOutline;
            _nameFont = nameFont;
            _bodyFont = bodyFont;
        }
    }
}
