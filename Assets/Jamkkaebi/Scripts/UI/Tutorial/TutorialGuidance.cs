using System;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 지금 가리킬 곳과 그 말풍선 글. <see cref="For"/>가 단계와 화면 상태로 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>단계(<see cref="TutorialProgress.Decide"/>)는 "무엇을 해야 하는지", 이 안내는 "지금 화면에서 어디를 누르면 되는지"다.
    /// 같은 단계라도 사용자가 다른 탭이나 창에 가 있으면 그곳에서 돌아오는 길을 가리킨다.</item>
    /// <item>연출 중이거나 다른 창이 떠 있어 가리킬 곳이 없으면 <see cref="TutorialFocus.None"/>이다. 셸은 이때 오버레이를 걷어
    /// 사용자가 하던 일을 막지 않는다.</item>
    /// </list>
    /// </remarks>
    public readonly struct TutorialGuidance : IEquatable<TutorialGuidance>
    {
        /// <summary>아무것도 안내하지 않음.</summary>
        public static readonly TutorialGuidance Nothing = default;

        public TutorialFocus Focus { get; }

        /// <summary>말풍선 글. <see cref="TutorialFocus.None"/>이면 null.</summary>
        public string Message { get; }

        /// <summary>구멍 없이 말풍선만 띄우고 화면을 누르면 넘어가는 안내인지.</summary>
        public bool IsSay => Focus == TutorialFocus.Greeting || Focus == TutorialFocus.Closing;

        public TutorialGuidance(TutorialFocus focus, string message)
        {
            Focus = focus;
            Message = focus == TutorialFocus.None ? null : message;
        }

        /// <summary>지금 안내할 곳.</summary>
        /// <param name="step">지금 단계.</param>
        /// <param name="scene">지금 화면 상태.</param>
        /// <param name="purifiedPhases">정화 중인 유물이 마친 페이즈 수. 정화 단계의 글에 쓴다.</param>
        /// <exception cref="ArgumentNullException">scene이 null인 경우.</exception>
        public static TutorialGuidance For(TutorialStep step, TutorialScene scene, int purifiedPhases)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (step == TutorialStep.Done || !scene.Ready) return Nothing;

            switch (step)
            {
                case TutorialStep.Greeting:
                    return Calm(scene) ? new TutorialGuidance(TutorialFocus.Greeting, TutorialText.Greeting) : Nothing;
                case TutorialStep.OpenBox:
                    return ForOpenBox(scene);
                case TutorialStep.Purify:
                    return ForPurify(scene, purifiedPhases);
                case TutorialStep.PlaceSpirit:
                    return ForPlaceSpirit(scene);
                case TutorialStep.TalkToSpirit:
                    return ForTalkToSpirit(scene);
                case TutorialStep.CollectionIntro:
                    return ForCollectionIntro(scene);
                default:
                    return Nothing;
            }
        }

        private static TutorialGuidance ForOpenBox(TutorialScene scene)
        {
            if (!Calm(scene)) return Nothing;
            return scene.Tab == TutorialTab.Home
                ? new TutorialGuidance(TutorialFocus.GachaIcon, TutorialText.OpenBox)
                : new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeForBox);
        }

        private static TutorialGuidance ForPurify(TutorialScene scene, int purifiedPhases)
        {
            switch (scene.Tab)
            {
                case TutorialTab.Home:
                    // 상자 연출의 결과 화면에서 바로 작업대로 가는 버튼이 있다. 결과가 뜨기 전에는 연출을 막지 않는다.
                    if (scene.GachaOpen)
                        return scene.GachaPurifyReady ? new TutorialGuidance(TutorialFocus.GachaPurify, TutorialText.GachaPurify) : Nothing;
                    return HomeBusy(scene) ? Nothing : new TutorialGuidance(TutorialFocus.WorkbenchTab, TutorialText.GoWorkbench);
                case TutorialTab.Workbench:
                    if (scene.WorkbenchBusy) return Nothing;
                    switch (scene.WorkbenchPage)
                    {
                        case WorkbenchScreenController.Page.Home:
                            // 목록 시트를 펼치면 패널이 슬롯을 덮는다. 그때 슬롯을 가리키면 구멍 안은 패널이, 밖은 오버레이가 받아
                            // 시트를 접을 수도 없으니, 접을 때까지 아무것도 띄우지 않는다.
                            return scene.WorkbenchSheetOpen
                                ? Nothing
                                : new TutorialGuidance(TutorialFocus.WorkbenchSlot, TutorialText.ChooseSlot);
                        case WorkbenchScreenController.Page.RelicDetail:
                            return scene.PurifyReady
                                ? new TutorialGuidance(TutorialFocus.PurifyButton, TutorialText.Purify(purifiedPhases))
                                : Nothing;
                        default:
                            // 미니게임·결과·건물 알림은 그 화면이 이끈다.
                            return Nothing;
                    }
                default:
                    return new TutorialGuidance(TutorialFocus.WorkbenchTab, TutorialText.GoWorkbench);
            }
        }

        private static TutorialGuidance ForPlaceSpirit(TutorialScene scene)
        {
            if (scene.Tab != TutorialTab.Home)
                return Calm(scene) ? new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeToPlace) : Nothing;
            if (scene.GachaOpen || scene.SpiritDetailOpen) return Nothing;
            if (!scene.ArrangeActive) return new TutorialGuidance(TutorialFocus.SpiritArrangeIcon, TutorialText.SpiritArrangeIcon);
            // 건물·유물 배치로 들어왔으면 나갔다가 도깨비 배치로 다시 들어온다.
            if (!scene.ArrangeSpiritMode) return new TutorialGuidance(TutorialFocus.ArrangeExit, TutorialText.ArrangeOtherMode);
            if (!scene.ArrangeDrawerOpen) return new TutorialGuidance(TutorialFocus.ArrangeDrawer, TutorialText.ArrangeDrawer);
            // 세울 카드가 없으면(이미 세웠는데 아직 홈에 반영되지 않음) 나가는 길을 가리킨다.
            return scene.HasUnplacedSpiritCard
                ? new TutorialGuidance(TutorialFocus.SpiritCard, TutorialText.SpiritCard)
                : new TutorialGuidance(TutorialFocus.ArrangeExit, TutorialText.ArrangeExit);
        }

        private static TutorialGuidance ForTalkToSpirit(TutorialScene scene)
        {
            if (scene.Tab != TutorialTab.Home)
                return Calm(scene) ? new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeToTalk) : Nothing;
            if (scene.ArrangeActive) return new TutorialGuidance(TutorialFocus.ArrangeExit, TutorialText.ArrangeExit);
            if (scene.GachaOpen) return Nothing;
            if (scene.SpiritDetailOpen)
                return scene.AskStatusReady ? new TutorialGuidance(TutorialFocus.AskStatus, TutorialText.AskStatus) : Nothing;
            return new TutorialGuidance(TutorialFocus.PlacedSpirit, TutorialText.PlacedSpirit);
        }

        private static TutorialGuidance ForCollectionIntro(TutorialScene scene)
        {
            if (scene.Tab == TutorialTab.Collection) return new TutorialGuidance(TutorialFocus.Closing, TutorialText.Closing);
            return Calm(scene) ? new TutorialGuidance(TutorialFocus.CollectionTab, TutorialText.CollectionTab) : Nothing;
        }

        /// <summary>지금 탭에서 하던 일이 없어 안내를 띄워도 되는지.</summary>
        private static bool Calm(TutorialScene scene)
        {
            switch (scene.Tab)
            {
                case TutorialTab.Home:
                    return !HomeBusy(scene);
                case TutorialTab.Workbench:
                    return !scene.WorkbenchBusy && IsWorkbenchBrowsing(scene.WorkbenchPage);
                default:
                    return true;
            }
        }

        private static bool HomeBusy(TutorialScene scene) => scene.GachaOpen || scene.ArrangeActive || scene.SpiritDetailOpen;

        /// <summary>작업대에서 목록이나 상세를 보는 중인지. 미니게임·결과·건물 알림 중에는 다른 곳을 가리키지 않는다.</summary>
        private static bool IsWorkbenchBrowsing(WorkbenchScreenController.Page page) =>
            page == WorkbenchScreenController.Page.Home ||
            page == WorkbenchScreenController.Page.RelicDetail ||
            page == WorkbenchScreenController.Page.SpiritDetail;

        public bool Equals(TutorialGuidance other) => Focus == other.Focus && Message == other.Message;
        public override bool Equals(object obj) => obj is TutorialGuidance other && Equals(other);
        public override int GetHashCode() => ((int)Focus * 397) ^ (Message != null ? Message.GetHashCode() : 0);
        public static bool operator ==(TutorialGuidance left, TutorialGuidance right) => left.Equals(right);
        public static bool operator !=(TutorialGuidance left, TutorialGuidance right) => !left.Equals(right);
        public override string ToString() => Focus == TutorialFocus.None ? "None" : $"{Focus}: {Message}";
    }
}
