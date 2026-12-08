namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼 말풍선의 글. 모두 한곳에 모아 둔다.
    /// </summary>
    /// <remarks>지금 글은 모두 임시다. 기획이 정해지면 이 파일만 고친다.</remarks>
    public static class TutorialText
    {
        public const string Greeting = "어서 오세요!\n잠든 도깨비가 깃든 유물을 정화해 도깨비를 깨워 주세요";
        public const string OpenBox = "상자를 눌러 첫 유물을 얻어 보세요";
        public const string GoHomeForBox = "홈의 상자에서 첫 유물을 얻을 수 있어요";
        public const string GachaPurify = "얻은 유물을 정화하러 가 볼까요?";
        public const string GoWorkbench = "작업대에서 유물을 정화해 보세요";
        public const string ChooseSlot = "정화할 유물을 눌러 보세요";
        public const string GoHomeToPlace = "깨어난 도깨비를 홈에 세워 볼까요?";
        public const string SpiritArrangeIcon = "도깨비 배치 아이콘을 눌러 보세요";
        public const string ArrangeDrawer = "도깨비 목록을 열어 보세요";
        public const string SpiritCard = "도깨비를 눌러 홈에 세워 보세요";
        public const string ArrangeOtherMode = "배치 모드를 나가 도깨비 배치로 들어가 볼까요?";
        public const string ArrangeExit = "다 세웠으면 배치 모드를 나가 보세요";
        public const string GoHomeToTalk = "홈에 세운 도깨비에게 가 볼까요?";
        public const string PlacedSpirit = "세운 도깨비를 눌러 보세요";
        public const string AskStatus = "「안부 묻기」로 말을 걸어 보세요";
        public const string CollectionTab = "깨운 유물은 도감에 모여요\n도감을 열어 보세요";
        public const string Closing = "도감에서 깨운 유물의 이야기를 볼 수 있어요\n이제 자유롭게 둘러보세요!";

        /// <summary>정화 횟수. 세 페이즈를 마치면 도깨비가 깨어난다.</summary>
        public const int PhasesToAwaken = 3;

        /// <summary>[유물 정화하기]를 가리킬 때의 글. done은 이미 마친 페이즈 수(0~2)다.</summary>
        public static string Purify(int done)
        {
            if (done < 0) done = 0;
            if (done > PhasesToAwaken - 1) done = PhasesToAwaken - 1;
            return done == 0
                ? $"세 번 정화하면 도깨비가 깨어나요\n유물 정화하기를 눌러 보세요 ({done}/{PhasesToAwaken})"
                : $"조금만 더! 다시 정화해 보세요 ({done}/{PhasesToAwaken})";
        }
    }
}
