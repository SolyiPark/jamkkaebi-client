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

        public const string MinigameScout = "정찰한 칸을 가운데로 한 3×3 칸에 있는 위협의 수예요\n숫자를 보고 위협을 피해 열어 보세요";
        public const string MinigameDamage = "위협을 건드려 손상도가 올랐어요\n손상도가 가득 차면 정화에 실패해요";
        public const string MinigameShape = "형상 조각을 찾았어요!\n위에 보이는 형상을 모두 찾으면 정화돼요";
        public const string MinigameHelper = "도움 타일은 한 줄을 한꺼번에 열어 줘요";
        public const string MinigameBonus = "정성 보너스를 찾았어요!\n찾은 만큼 정성을 더 받아요";
        /// <summary>남은 수를 모를 때의 도구 부족 팁. 미니게임은 띄우는 순간의 남은 수로 <see cref="MinigameToolsLeft"/>를 쓴다.</summary>
        public const string MinigameToolsLow = "파괴 도구가 얼마 남지 않았어요\n다 쓰기 전에 형상을 모두 찾아야 해요";

        /// <summary>파괴 도구가 left번 남았을 때의 도구 부족 팁. 0 이하면 <see cref="MinigameToolsLow"/>.</summary>
        public static string MinigameToolsLeft(int left) =>
            left > 0 ? $"파괴 도구가 {left}번 남았어요\n다 쓰기 전에 형상을 모두 찾아야 해요" : MinigameToolsLow;

        // 탭 상황 팁
        public const string SpiritCare = "도깨비의 선명도는 시간이 지나면 흐려져요\n다시 정화하면 선명해지고 정성도 받아요";
        public const string WorkbenchFull = "작업대 칸이 모두 차면 새 유물을 받을 수 없어요\n유물을 끝까지 정화해 깨우면 칸이 비어요";
        public const string GachaChoices = "선물 상자를 열거나\n모은 정성으로 상자를 살 수 있어요";
        public const string HomeArrange = "얻은 유물과 건물을 골라\n홈을 꾸며 보세요";
        public const string CollectionRelic = "복원한 유물의 이야기를 읽어 보세요\n카드를 누르면 뒷면도 볼 수 있어요";
        public const string FriendsList = "친구 코드로 친구를 맺고\n친구의 홈에 놀러 가 보세요";
        public const string FriendVisit = "친구의 홈을 구경하고\n하루에 한 번 방문 보상을 받아 보세요";
        public const string SuccessStreak = "미니게임을 성공한 날이 이어지면\n연속 일수가 늘어나요";

        /// <summary>그 팁의 글.</summary>
        public static string Tip(TutorialTip tip)
        {
            switch (tip)
            {
                case TutorialTip.MinigameScout: return MinigameScout;
                case TutorialTip.MinigameDamage: return MinigameDamage;
                case TutorialTip.MinigameShape: return MinigameShape;
                case TutorialTip.MinigameHelper: return MinigameHelper;
                case TutorialTip.MinigameBonus: return MinigameBonus;
                case TutorialTip.MinigameToolsLow: return MinigameToolsLow;
                case TutorialTip.SpiritCare: return SpiritCare;
                case TutorialTip.WorkbenchFull: return WorkbenchFull;
                case TutorialTip.GachaChoices: return GachaChoices;
                case TutorialTip.HomeArrange: return HomeArrange;
                case TutorialTip.CollectionRelic: return CollectionRelic;
                case TutorialTip.FriendsList: return FriendsList;
                case TutorialTip.FriendVisit: return FriendVisit;
                case TutorialTip.SuccessStreak: return SuccessStreak;
                default: return null;
            }
        }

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
