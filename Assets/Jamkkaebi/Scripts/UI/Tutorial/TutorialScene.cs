using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼이 안내할 곳을 정하려고 셸에서 읽어 온 지금 화면의 상태. 셸의 안내(<see cref="TutorialGuide"/>)가 매 프레임 채운다.
    /// </summary>
    /// <remarks>읽기만 하는 값 묶음이라 화면 객체를 담지 않는다. 그래서 <see cref="TutorialGuidance.For"/>를 화면 없이 시험할 수 있다.</remarks>
    public sealed class TutorialScene
    {
        /// <summary>
        /// 안내를 띄워도 되는지. 셸이 준비됐고, 타이틀 덮개를 다 걷었고, 홈 등장 연출을 마쳤고, 로딩 화면이 없고,
        /// 미니게임처럼 다른 화면이 셸을 덮지 않을 때다.
        /// </summary>
        public bool Ready { get; set; }

        /// <summary>지금 보이는 탭.</summary>
        public TutorialTab Tab { get; set; }

        /// <summary>홈의 상자 창(뽑기)이 열려 있는지.</summary>
        public bool GachaOpen { get; set; }

        /// <summary>상자 연출 결과의 「유물 정화하러 가기」가 보이고 누를 수 있는지.</summary>
        public bool GachaPurifyReady { get; set; }

        /// <summary>홈의 배치 모드에 들어가 있는지.</summary>
        public bool ArrangeActive { get; set; }

        /// <summary>배치 모드가 도깨비 배치인지(아니면 유물·건물 배치).</summary>
        public bool ArrangeSpiritMode { get; set; }

        /// <summary>배치 모드의 서랍이 펼쳐져 있는지.</summary>
        public bool ArrangeDrawerOpen { get; set; }

        /// <summary>도깨비 배치 서랍에 아직 세우지 않은 도깨비 카드가 있는지.</summary>
        public bool HasUnplacedSpiritCard { get; set; }

        /// <summary>홈에서 도깨비 상세가 열려 있는지.</summary>
        public bool SpiritDetailOpen { get; set; }

        /// <summary>도깨비 상세의 [안부 묻기]가 보이고 누를 수 있는지.</summary>
        public bool AskStatusReady { get; set; }

        /// <summary>작업대 화면. 작업대 탭이 아니면 의미가 없다.</summary>
        public WorkbenchScreenController.Page WorkbenchPage { get; set; }

        /// <summary>
        /// 작업대가 응답을 기다리거나 성공 연출·팝업(난이도 고르기, 이름 바꾸기)을 띄운 중인지, 보내지 못한 정화 결과의
        /// 다시 보내기·버리기 상자가 떠 있는지. 그 결과를 처리하기 전에는 정화를 시작할 수 없다.
        /// </summary>
        public bool WorkbenchBusy { get; set; }

        /// <summary>작업대 상세의 [유물 정화하기]가 보이고 누를 수 있는지.</summary>
        public bool PurifyReady { get; set; }

        /// <summary>작업대 홈의 목록 시트가 펼쳐져 있거나 움직이는 중인지. 펼치면 패널이 슬롯을 덮는다.</summary>
        public bool WorkbenchSheetOpen { get; set; }
    }
}
