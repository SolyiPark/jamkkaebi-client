using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 배치 모드(<see cref="ArrangeMode"/>)의 그림 묶음. 시안 Design/Jamkkaebi/UI/Home/HomeArrange.psd의 서랍(그룹 32)과,
    /// 받침대에 올린 유물 그림(Art/Home/Placement). 에디터 메뉴 Jamkkaebi/Home/Apply Home Design이 채운다.
    /// </summary>
    /// <remarks>
    /// 비어 있는 칸은 화면이 단색 상자로, 전시관의 유물은 임시 전시대 그림으로 대신 그린다. 그래서 이 자산 없이도 배치 모드는 열린다(EditMode 테스트).
    /// </remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/Exhibition/Arrange Mode Art")]
    public sealed class ArrangeModeArt : ScriptableObject
    {
        [Tooltip("유물을 올리는 어두운 마름모 받침대.")]
        [SerializeField] private Sprite _pedestal;
        [Tooltip("복원한 유물 그림. 칸 번호 + 1이 relicId다(1 거북이 모양 연적 … 9 묘작도, 서버 시드 순서).")]
        [SerializeField] private Sprite[] _relics = new Sprite[0];
        [Tooltip("서랍 판(위쪽 둥근 모서리, 어두운 바깥 획). 9-slice.")]
        [SerializeField] private Sprite _drawer;
        [Tooltip("서랍 안 회색 장식틀(레이어 29). 9-slice.")]
        [SerializeField] private Sprite _frame;
        [Tooltip("서랍 탭(위쪽 둥근 흰 판, 색은 화면이 입힌다). 9-slice.")]
        [SerializeField] private Sprite _tab;
        [Tooltip("물건 카드(둥근 흰 판). 9-slice.")]
        [SerializeField] private Sprite _card;
        [Tooltip("카드 아래 이름 띠(파란 리본, 레이어 31).")]
        [SerializeField] private Sprite _ribbon;
        [Tooltip("서랍 손잡이(∨ 모양).")]
        [SerializeField] private Sprite _handle;
        [Tooltip("편집 대상 둘레의 흰 고리.")]
        [SerializeField] private Sprite _ring;
        [Tooltip("고리 위 버튼의 흰 원.")]
        [SerializeField] private Sprite _button;
        [SerializeField] private Sprite _confirm;
        [SerializeField] private Sprite _cancel;
        [SerializeField] private Sprite _rotate;
        [SerializeField] private Sprite _recall;
        [Tooltip("배치 모드 글자 글꼴(시안과 같은 세종학당체 Bold). 비면 공용 팝업의 이름 글꼴을 쓴다.")]
        [SerializeField] private TMP_FontAsset _font;
        [Tooltip("제목 '배치 모드'의 먹색 외곽선 머티리얼(위 글꼴용).")]
        [SerializeField] private Material _titleOutline;
        [Tooltip("카드 이름표의 시대별 띠 그림과 이름 외곽선을 가져올 작업대 그림 묶음(Configuration/WorkbenchHomeArt). 작업대 정령 카드와 같은 것을 쓴다.")]
        [SerializeField] private WorkbenchHomeArt _workbench;

        public Sprite Pedestal => _pedestal;
        public Sprite Drawer => _drawer;
        public Sprite Frame => _frame;
        public Sprite Tab => _tab;
        public Sprite Card => _card;
        public Sprite Ribbon => _ribbon;
        public Sprite Handle => _handle;
        public Sprite Ring => _ring;
        public Sprite Button => _button;
        public Sprite Confirm => _confirm;
        public Sprite Cancel => _cancel;
        public Sprite Rotate => _rotate;
        public Sprite Recall => _recall;
        public TMP_FontAsset Font => _font;
        public Material TitleOutline => _titleOutline;

        /// <summary>시대 번호(<see cref="WorkbenchHomeView.EraIndexOf"/>)의 이름표 띠 그림. 모르는 시대거나 작업대 그림이 없으면 기본 띠(레이어 31).</summary>
        public Sprite RibbonOf(int era)
        {
            Sprite banner = _workbench ? _workbench.BannerOf(era) : null;
            return banner ? banner : _ribbon;
        }

        /// <summary>시대 번호의 이름 외곽선 재질(작업대 정령 이름과 같음). 모르면 null.</summary>
        public Material NameOutlineOf(int era) => _workbench ? _workbench.NameOutlineOf(era) : null;

        /// <summary>이 relicId의 유물 그림. 없으면 null.</summary>
        public Sprite Relic(int relicId) =>
            _relics != null && relicId >= 1 && relicId <= _relics.Length ? _relics[relicId - 1] : null;

        /// <summary>받침대와 유물 그림(칸 번호 + 1 = relicId)을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureRelics(Sprite pedestal, Sprite[] relics)
        {
            _pedestal = pedestal;
            _relics = relics ?? new Sprite[0];
        }

        /// <summary>서랍 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureDrawer(Sprite drawer, Sprite frame, Sprite tab, Sprite card, Sprite ribbon, Sprite handle)
        {
            _drawer = drawer; _frame = frame; _tab = tab; _card = card; _ribbon = ribbon; _handle = handle;
        }

        /// <summary>동그란 메뉴 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureMenu(Sprite ring, Sprite button, Sprite confirm, Sprite cancel, Sprite rotate, Sprite recall)
        {
            _ring = ring; _button = button; _confirm = confirm; _cancel = cancel; _rotate = rotate; _recall = recall;
        }

        /// <summary>글꼴과 제목 외곽선 머티리얼을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureFonts(TMP_FontAsset font, Material titleOutline)
        {
            _font = font; _titleOutline = titleOutline;
        }

        /// <summary>시대별 이름표를 가져올 작업대 그림 묶음을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureWorkbench(WorkbenchHomeArt workbench) => _workbench = workbench;
    }
}
