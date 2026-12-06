using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 배치 모드(<see cref="ArrangeMode"/>)의 그림 묶음: 받침대에 올린 유물 그림, 동그란 메뉴, 글꼴(Art/Home/Placement).
    /// 서랍 판·손잡이·탭·카드·이름표·건물 카드는 작업대 그림 묶음(<see cref="Workbench"/>)의 것을 그대로 쓴다.
    /// 에디터 메뉴 Jamkkaebi/Home/Apply Home Design이 채운다.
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
        [Tooltip("유물마다 받침대 위 그림 크기 배율(칸 번호 + 1 = relicId). 1이면 기본 상자(칸 너비의 0.6×0.66)에 꽉 맞춘다. 비었거나 0 이하면 1.")]
        [SerializeField] private float[] _relicScales = new float[0];
        [Tooltip("편집 대상 둘레의 흰 고리.")]
        [SerializeField] private Sprite _ring;
        [Tooltip("고리 위 버튼의 흰 원.")]
        [SerializeField] private Sprite _button;
        [SerializeField] private Sprite _confirm;
        [SerializeField] private Sprite _cancel;
        [SerializeField] private Sprite _rotate;
        [SerializeField] private Sprite _recall;
        [Tooltip("왼쪽 위 뒤로 가기 화살표(흰 면에 먹색 외곽선, 사용자가 준 블록 화살표 모양).")]
        [SerializeField] private Sprite _back;
        [Tooltip("배치 모드 글자 글꼴(시안과 같은 세종학당체 Bold). 비면 공용 팝업의 이름 글꼴을 쓴다.")]
        [SerializeField] private TMP_FontAsset _font;
        [Tooltip("제목 '배치 모드'의 먹색 외곽선 머티리얼(위 글꼴용).")]
        [SerializeField] private Material _titleOutline;
        [Tooltip("고른 탭 글자의 외곽선(작업대 목록 탭 글자 그림과 같은 #403A38, 위 글꼴용).")]
        [SerializeField] private Material _tabOnOutline;
        [Tooltip("고르지 않은 탭 글자의 외곽선(작업대 목록 탭 글자 그림과 같은 #6C625E, 위 글꼴용).")]
        [SerializeField] private Material _tabOffOutline;
        [Tooltip("서랍 판·손잡이·탭·카드 바탕·이름표 띠·이름 외곽선·건물 카드를 가져올 작업대 그림 묶음(Configuration/WorkbenchHomeArt).")]
        [SerializeField] private WorkbenchHomeArt _workbench;

        public Sprite Pedestal => _pedestal;
        public Sprite Ring => _ring;
        public Sprite Button => _button;
        public Sprite Confirm => _confirm;
        public Sprite Cancel => _cancel;
        public Sprite Rotate => _rotate;
        public Sprite Recall => _recall;
        public Sprite Back => _back;
        public TMP_FontAsset Font => _font;
        public Material TitleOutline => _titleOutline;
        public Material TabOnOutline => _tabOnOutline;
        public Material TabOffOutline => _tabOffOutline;
        /// <summary>작업대 그림 묶음. 서랍 판·손잡이·탭·카드 바탕·이름표 띠·건물 카드(<see cref="WorkbenchBuildingCard"/>)를 가져온다.</summary>
        public WorkbenchHomeArt Workbench => _workbench;

        /// <summary>시대 번호의 이름 외곽선 재질(작업대 정령 이름과 같음). 모르면 null.</summary>
        public Material NameOutlineOf(int era) => _workbench ? _workbench.NameOutlineOf(era) : null;

        /// <summary>이 relicId의 유물 그림. 없으면 null.</summary>
        public Sprite Relic(int relicId) =>
            _relics != null && relicId >= 1 && relicId <= _relics.Length ? _relics[relicId - 1] : null;

        /// <summary>
        /// 이 relicId의 받침대 위 그림 크기 배율. 정하지 않았으면 1이다.
        /// 거의 정사각형인 그림(마패)은 기본 상자를 가로세로로 꽉 채워 다른 유물보다 커 보이므로 줄인다.
        /// </summary>
        public float RelicScale(int relicId) =>
            _relicScales != null && relicId >= 1 && relicId <= _relicScales.Length && _relicScales[relicId - 1] > 0
                ? _relicScales[relicId - 1]
                : 1;

        /// <summary>받침대와 유물 그림(칸 번호 + 1 = relicId), 유물별 크기 배율을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        /// <param name="scales">relicId 순서의 크기 배율. null이면 모두 1.</param>
        public void ConfigureRelics(Sprite pedestal, Sprite[] relics, float[] scales = null)
        {
            _pedestal = pedestal;
            _relics = relics ?? new Sprite[0];
            _relicScales = scales ?? new float[0];
        }

        /// <summary>동그란 메뉴 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureMenu(Sprite ring, Sprite button, Sprite confirm, Sprite cancel, Sprite rotate, Sprite recall)
        {
            _ring = ring; _button = button; _confirm = confirm; _cancel = cancel; _rotate = rotate; _recall = recall;
        }

        /// <summary>글꼴과 제목·탭 글자 외곽선 머티리얼을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureFonts(TMP_FontAsset font, Material titleOutline, Material tabOnOutline, Material tabOffOutline)
        {
            _font = font; _titleOutline = titleOutline; _tabOnOutline = tabOnOutline; _tabOffOutline = tabOffOutline;
        }

        /// <summary>뒤로 가기 화살표 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureBack(Sprite back) => _back = back;

        /// <summary>시대별 이름표를 가져올 작업대 그림 묶음을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureWorkbench(WorkbenchHomeArt workbench) => _workbench = workbench;
    }
}
