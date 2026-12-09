namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼 말풍선의 글. 모두 한곳에 모아 둔다.
    /// </summary>
    /// <remarks>지금 글은 모두 임시다. 기획이 정해지면 이 파일만 고친다.</remarks>
    public static class TutorialText
    {
        /// <summary>첫 인사. 말풍선 하나씩 띄우고, 화면을 누를 때마다 다음 말풍선으로 넘어간다.</summary>
        public static readonly string Greeting = Bubbles(
            "어서 오세요!\n이 곳에는 유물에 깃든 도깨비들이 살고 있어요",
            "유물은 오랜 시간 잊혀져 봉인에 덮였고,\n도깨비들은 힘을 잃고 잠들어 있어요",
            "유물을 정화해 도깨비를 깨우고 관리해 주세요");


        public const string OpenBox = "상자를 눌러 첫 번째 도깨비를 발견하세요";
        public const string GoHomeForBox = "홈의 상자에서 첫 번째 도깨비가 기다리고 있어요";
        public const string GachaPurify = "발견한 도깨비를 깨우러 가 볼까요?";
        public const string GoWorkbench = "작업대에서 유물을 정화해 보세요";
        public const string ChooseSlot = "어떤 도깨비의 유물을 정화할까요?";
        public const string GoHomeToPlace = "깨어난 도깨비를 홈에 세워 볼까요?";
        public const string SpiritArrangeIcon = "도깨비 배치 아이콘을 눌러 보세요";
        public const string ArrangeDrawer = "도깨비 목록을 열어 보세요";
        public const string SpiritCard = "도깨비를 눌러 홈에 세워 보세요";
        public const string ArrangeOtherMode = "배치 모드를 나가 도깨비 배치로 들어가 볼까요?";
        public const string ArrangeExit = "다 세웠으면 배치 모드를 나가 보세요";
        public const string GoHomeToTalk = "홈에 세운 도깨비에게 가 볼까요?";
        public const string PlacedSpirit = "돌아다니는 도깨비를 눌러 보세요";
        public const string AskStatus = "「안부 묻기」로 말을 걸어 보세요";
        public const string CollectionTab = "깨운 유물은 도감에 모여요\n도감을 열어 보세요";
        public const string Closing = "도감에서 깨운 유물의 이야기를 볼 수 있어요\n이제 자유롭게 둘러보세요!";

        /// <summary>정화 횟수. 세 페이즈를 마치면 도깨비가 깨어난다.</summary>
        public const int PhasesToAwaken = 3;

        public const string MinigameScout = "정찰한 칸을 가운데로 한 3×3 칸에 있는 위협의 수예요\n숫자를 보고 위협을 피해 열어 보세요";
        public const string MinigameDamage = "위협을 건드려 손상도가 올랐어요\n손상도가 가득 차면 정화에 실패해요";
        public const string MinigameShape = "모양 조각을 찾았어요!\n위에 보이는 목표 모양을 모두 찾으면 정화돼요";
        public const string MinigameHelper = "도움 타일은 한 줄을 한꺼번에 열어 줘요";
        /// <summary>말풍선 글 안의 정성 아이콘 자리(<see cref="TutorialSpotlight"/>가 그림으로 바꾼다).</summary>
        public const string JeongseongIcon = "<sprite name=\"" + TutorialSpotlight.JeongseongIconName + "\">";
        /// <summary>정성이 무엇에 쓰이는지. 정성 보너스 팁에 붙는다.</summary>
        public const string JeongseongCurrency = "'정성'은 추가 뽑기, 건물 업그레이드 등에 쓰이는 화폐예요";
        /// <summary>정성 보너스 팁을 못 본 채 정화에 성공하면, 성공 화면의 정성 알약을 가리키며 띄우는 정성 설명.</summary>
        public const string Jeongseong = JeongseongIcon + "은 '정성'이에요\n" + JeongseongCurrency;
        /// <summary>정성 보너스 팁의 첫 줄. 정성 설명을 이미 봤으면 이 줄만 띄운다.</summary>
        public const string MinigameBonusFound = "정성 보너스를 찾았어요!";
        public const string MinigameBonus = MinigameBonusFound + "\n" + JeongseongCurrency;
        /// <summary>남은 수를 모를 때의 도구 부족 팁. 미니게임은 띄우는 순간의 남은 수로 <see cref="MinigameToolsLeft"/>를 쓴다.</summary>
        public const string MinigameToolsLow = "파괴 도구가 얼마 남지 않았어요\n다 쓰기 전에 모양을 모두 찾아야 해요";

        /// <summary>파괴 도구가 left번 남았을 때의 도구 부족 팁. 0 이하면 <see cref="MinigameToolsLow"/>.</summary>
        public static string MinigameToolsLeft(int left) =>
            left > 0 ? $"파괴 도구가 {left}번 남았어요\n다 쓰기 전에 모양을 모두 찾아야 해요" : MinigameToolsLow;

        // 봐주기: 튜토리얼 중 같은 페이즈를 여러 번 실패하면 이번 판을 성공으로 넘긴다(TutorialMercy)
        public const string Mercy = "처음이니까 괜찮아요\n이번엔 바로 다음 단계로 넘어갈게요";
        public const string MercyLast = "처음이니까 괜찮아요\n이번엔 바로 도깨비를 깨울게요";

        // 탭 상황 팁
        public static readonly string SpiritCare = Bubbles(
            "도깨비는 시간이 지나면 빛을 잃고 깜깜해져요\n다시 정화하면 선명해지고 정성도 얻어요",
            "깜깜해져도 도깨비가 전시관을 떠나지는 않아요");
        public const string WorkbenchFull = "작업대 칸이 모두 차면 새 유물을 뽑을 수 없어요\n유물을 끝까지 정화해 도깨비를 깨우면 칸이 비어요";
        public const string GachaChoices = "선물 상자를 열거나\n모은 정성으로 상자를 살 수 있어요";
        public const string HomeArrange = "얻은 유물과 건물을 골라\n홈을 꾸며 보세요";
        public const string CollectionRelic = "복원한 유물의 이야기를 읽어 보세요\n카드를 누르면 뒷면도 볼 수 있어요";
        public const string FriendsList = "친구 코드로 친구를 맺고\n친구의 홈에 놀러 가 보세요";
        public const string FriendVisit = "친구의 홈을 구경하고\n하루에 한 번 방문 보상을 받아 보세요";
        public const string SuccessStreak = "미니게임을 성공한 날이 이어지면\n연속 일수가 늘어나요";

        /// <summary>
        /// 말풍선 여러 개를 한 글로 잇는다. 화면을 누르면 다음 말풍선으로 넘어간다(<see cref="TutorialSpotlight.BubbleBreak"/>).
        /// 화면을 눌러 넘기는 안내(첫 인사·마무리·탭 상황 팁)에만 쓴다. 미니게임 팁 창과 강조한 곳을 눌러야 넘어가는 안내는 나누지 않는다.
        /// </summary>
        public static string Bubbles(params string[] bubbles) => string.Join(TutorialSpotlight.BubbleBreak.ToString(), bubbles);

        /// <summary>아이콘 그림이 없을 때 쓰는 글. 아이콘 자리와 그 뒤의 조사를 뺀다.</summary>
        public static string WithoutIcons(string text) =>
            text?.Replace(JeongseongIcon + "은 ", "").Replace(JeongseongIcon, "");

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
                case TutorialTip.Jeongseong: return Jeongseong;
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
