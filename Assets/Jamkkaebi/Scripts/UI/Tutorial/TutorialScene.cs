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

        // ───── 탭 상황 팁(<see cref="TutorialTips"/>) ─────

        /// <summary>작업대의 깨어난 도깨비 상세를 다 그렸는지(받는 중이 아님).</summary>
        public bool SpiritPageReady { get; set; }

        /// <summary>작업대 홈이 지금 그린 목록에서 칸이 모두 찼는지(새 유물을 받을 수 없음).</summary>
        public bool WorkbenchFull { get; set; }

        /// <summary>홈 상자 창이 고르기 창(선물 열기·상자 구매)을 선택지와 함께 보이는지. 상자 상태를 묻는 대기 창이나 상자 여는 연출 중이면 아니다.</summary>
        public bool GachaChoicesOpen { get; set; }

        /// <summary>배치 모드 서랍이 유물·보유 목록을 다시 받는 중인지.</summary>
        public bool ArrangeLoading { get; set; }

        /// <summary>도감이 복원한 유물 상세를 보이는지.</summary>
        public bool CollectionRelicOpen { get; set; }

        /// <summary>친구 탭이 친구 목록을 받는 데 성공해 보이는지. 조회에 실패해 안내만 보이면 아니다.</summary>
        public bool FriendsListOpen { get; set; }

        /// <summary>친구의 홈을 다 받아 방문 화면을 보이고, 친구 탭이 다른 요청을 기다리지 않으며, 친구 도깨비 상세가 닫혀 있는지.</summary>
        public bool FriendVisitOpen { get; set; }

        /// <summary>프로필 바의 연속 성공 일수가 화면에 보이는지.</summary>
        public bool StreakVisible { get; set; }

        /// <summary>작업대 정화 성공 화면이 가진 정성 알약을 그렸고, 세어 올리기까지 끝 모습에 이르렀는지.</summary>
        public bool SuccessJeongseongShown { get; set; }
    }
}
