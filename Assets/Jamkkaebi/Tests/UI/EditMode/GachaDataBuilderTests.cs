using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>상자 상태가 홈 상자 아이콘과 상자 팝업의 선택지·문장으로 바뀌는 규칙을 검사합니다. 열 수 있는지는 서버가 준 상태만 봅니다.</summary>
    public sealed class GachaDataBuilderTests
    {
        // 한국 시간 2026-12-04 19:00.
        private static readonly DateTime Now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

        private static BoxStatus Status(bool free = true, DateTime? next = null, bool gift = true, int? price = 50, int today = 0,
            int? limit = 3, bool full = false) => new BoxStatus(free, next, gift, price, today, limit, full, null);

        private static GachaData List(BoxStatus status, bool loading = false, bool opening = false, string error = null) =>
            GachaDataBuilder.List(status, loading, opening, false, BoxSource.Free, Now, error);

        /// <summary>팝업의 선택지는 선물 상자와 상자 구매 두 가지이고, 열 수 있는지는 서버가 준 상태를 따르는지 검사합니다.</summary>
        [Test]
        public void List_ShowsGiftAndPurchaseWithWhatTheServerAllows()
        {
            GachaData data = List(Status(free: false, gift: false, today: 1));

            Assert.AreEqual(GachaDataBuilder.Title, data.Title);
            Assert.AreEqual(2, data.Options.Count, "무료 상자는 아이콘이 바로 열어 팝업에 없다");
            Assert.AreEqual(BoxSource.Gift, data.Options[0].Source);
            Assert.IsFalse(data.Options[0].Enabled);
            Assert.AreEqual(GachaDataBuilder.GiftNone, data.Options[0].Caption);
            Assert.AreEqual(BoxSource.Purchase, data.Options[1].Source);
            Assert.IsTrue(data.Options[1].Enabled);
            Assert.IsTrue(data.Options[1].NeedsConfirm, "구매는 한 번 더 묻는다");
            Assert.AreEqual(GachaDataBuilder.BuyLabel, data.Options[1].ButtonLabel);
            Assert.AreEqual("정성 50 · 오늘 1/3", data.Options[1].Caption);
            Assert.AreEqual(GachaFooter.None, data.Footer);

            GachaOption gift = List(Status(free: false, gift: true)).Options[0];
            Assert.IsTrue(gift.Enabled);
            Assert.AreEqual(GachaDataBuilder.GiftReady, gift.Caption);
        }

        /// <summary>팝업이 다음 무료 상자까지 남은 시간을 시안처럼 안내 아래에 크게 쓰는지 검사합니다.</summary>
        [Test]
        public void List_TellsHowLongUntilTheNextFreeBox()
        {
            GachaData data = List(Status(free: false, next: Now.AddMinutes(5 * 60 + 12.2)));
            Assert.AreEqual(GachaDataBuilder.NextFreeLabel, data.Notice);
            Assert.AreEqual("05:13", data.Countdown, "분은 올림");
            Assert.AreEqual(GachaDataBuilder.FreeUsed, List(Status(free: false)).Notice, "다음 시각을 모른다");
            Assert.AreEqual("", List(Status(free: false)).Countdown);
            GachaData ready = List(Status(free: true));
            Assert.AreEqual(GachaDataBuilder.FreeReady, ready.Notice, "팝업이 떠 있는 사이 무료 상자가 생겼다");
            Assert.AreEqual("", ready.Countdown);
            Assert.AreEqual("", List(Status(free: false, next: Now.AddHours(1)), error: "실패").Countdown, "실패 이유를 먼저 알린다");
        }

        /// <summary>제목 띠의 알약: 선물 상자는 있으면 1, 없으면 0이고, 가진 정성은 받은 값이며, 모르면 그리지 않는지 검사합니다.</summary>
        [Test]
        public void List_CountsGiftsAndJeongseongForTheHeader()
        {
            GachaData data = GachaDataBuilder.List(Status(gift: true), false, false, false, BoxSource.Free, Now, null, 120);
            Assert.IsTrue(data.Choices);
            Assert.AreEqual(1, data.Gifts);
            Assert.AreEqual(120, data.Jeongseong);
            Assert.AreEqual(0, List(Status(gift: false)).Gifts);
            Assert.IsNull(List(Status()).Jeongseong, "가진 정성을 모르면 그리지 않는다");
            Assert.IsNull(List(null).Gifts, "상태를 모르면 선물 수를 그리지 않는다");
            Assert.AreEqual("1", data.Options[0].Cost);
            Assert.AreEqual("50", data.Options[1].Cost);
            Assert.AreEqual("", List(Status(price: null)).Options[1].Cost, "가격을 모르면 비운다");
            Assert.IsFalse(GachaDataBuilder.Confirm(Status()).Choices, "구매 확인은 공용 버튼으로 그린다");
        }

        /// <summary>
        /// 무료 상자는 상태를 알고, 작업대에 자리가 있고, 여는 중이거나 결과를 받지 못한 요청이 없을 때만 아이콘이 바로 여는지 검사합니다.
        /// </summary>
        [Test]
        public void OpensFreeDirectly_OnlyWhenTheServerSaysSoAndNothingIsWaiting()
        {
            Assert.IsTrue(GachaDataBuilder.OpensFreeDirectly(Status(free: true), false, false, false));
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(Status(free: false), false, false, false), "무료 상자가 없으면 팝업");
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(Status(free: true, full: true), false, false, false), "가득 차면 팝업이 알린다");
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(null, false, false, false), "모르면 열지 않는다");
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(Status(free: true), true, false, false), "묻는 중에는 답을 기다린다");
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(Status(free: true), false, true, false));
            Assert.IsFalse(GachaDataBuilder.OpensFreeDirectly(Status(free: true), false, false, true), "받지 못한 결과를 먼저 확인한다");
        }

        /// <summary>
        /// 아이콘 아래의 남은 시간은 무료 상자가 없고 다음 시각을 알 때만 있고, 분은 올림해 시:분으로 쓰는지 검사합니다.
        /// </summary>
        [Test]
        public void Countdown_ShowsHoursAndMinutesUntilTheNextFreeBox()
        {
            DateTime next = Now.AddHours(24);
            TimeSpan? remaining = GachaDataBuilder.FreeRemaining(Status(free: false, next: next), Now);
            Assert.AreEqual(TimeSpan.FromHours(24), remaining);
            Assert.AreEqual("24:00", GachaDataBuilder.FormatCountdown(GachaDataBuilder.CountdownMinutes(remaining.Value)), "시안 그대로");
            Assert.AreEqual(5 * 60 + 13, GachaDataBuilder.CountdownMinutes(TimeSpan.FromMinutes(5 * 60 + 12.2)), "올림");
            Assert.AreEqual(1, GachaDataBuilder.CountdownMinutes(TimeSpan.FromSeconds(1)), "1초가 남아도 0:00을 보이지 않는다");
            Assert.AreEqual("05:13", GachaDataBuilder.FormatCountdown(313));
            Assert.AreEqual("00:01", GachaDataBuilder.FormatCountdown(1));
            Assert.AreEqual("100:00", GachaDataBuilder.FormatCountdown(6000));

            Assert.IsNull(GachaDataBuilder.FreeRemaining(Status(free: true, next: next), Now), "무료 상자가 있으면 없다");
            Assert.IsNull(GachaDataBuilder.FreeRemaining(Status(free: false), Now), "다음 시각을 모르면 없다");
            Assert.IsNull(GachaDataBuilder.FreeRemaining(null, Now));
            Assert.IsNull(GachaDataBuilder.FreeRemaining(Status(free: false, next: next), next), "시각이 지나면 없다");
        }

        /// <summary>다음 무료 상자 시각이 지나면 같은 시각으로는 한 번만 상태를 다시 묻게 하는지 검사합니다.</summary>
        [Test]
        public void FreeTimePassed_AsksOncePerFreeTime()
        {
            DateTime next = Now.AddHours(1);
            BoxStatus status = Status(free: false, next: next);

            Assert.IsFalse(GachaDataBuilder.FreeTimePassed(status, Now, null), "아직 지나지 않았다");
            Assert.IsTrue(GachaDataBuilder.FreeTimePassed(status, next, null));
            Assert.IsFalse(GachaDataBuilder.FreeTimePassed(status, next.AddMinutes(5), next), "같은 시각으로 또 묻지 않는다");
            Assert.IsFalse(GachaDataBuilder.FreeTimePassed(Status(free: true, next: next), next, null), "이미 무료 상자가 있다");
            Assert.IsFalse(GachaDataBuilder.FreeTimePassed(Status(free: false), next, null), "시각을 모른다");
            Assert.IsFalse(GachaDataBuilder.FreeTimePassed(null, next, null));
        }

        /// <summary>
        /// 가진 정성을 알고 가격보다 적으면 구매를 잠그고, 잠긴 선택지마다 누르면 띄울 이유가 있는지 검사합니다. 정성을 모르면 서버가 정하게 둔다.
        /// </summary>
        [Test]
        public void List_LockedChoicesCarryTheReason()
        {
            GachaOption Buy(BoxStatus status, int? jeongseong) =>
                GachaDataBuilder.List(status, false, false, false, BoxSource.Free, Now, null, jeongseong).Options[1];

            GachaOption poor = Buy(Status(price: 50), 49);
            Assert.IsFalse(poor.Enabled, "정성이 모자라면 잠근다");
            Assert.AreEqual(GachaDataBuilder.NotEnoughJeongseong, poor.Reason);
            Assert.IsTrue(Buy(Status(price: 50), 50).Enabled, "딱 맞으면 살 수 있다");
            Assert.IsTrue(Buy(Status(price: 50), null).Enabled, "모르면 서버가 정한다");
            Assert.AreEqual("", Buy(Status(price: 50), 50).Reason, "열 수 있으면 이유가 없다");
            Assert.AreEqual(GachaDataBuilder.LimitReached, Buy(Status(today: 3, limit: 3), 0).Reason, "상한이 먼저");
            Assert.AreEqual(GachaDataBuilder.PurchaseClosed, Buy(Status(price: null), 100).Reason);
            Assert.AreEqual(GachaDataBuilder.WorkbenchFullReason, Buy(Status(full: true), 0).Reason, "작업대가 가득 찬 것이 먼저");
            Assert.AreEqual(GachaDataBuilder.GiftNone, List(Status(gift: false)).Options[0].Reason);
            Assert.AreEqual(GachaDataBuilder.WorkbenchFullReason, List(Status(full: true)).Options[0].Reason);
            Assert.AreEqual(GachaDataBuilder.WaitReason, List(Status(), loading: true).Options[0].Reason, "묻는 중");
            Assert.AreEqual(GachaDataBuilder.WaitReason, List(null, loading: true).Options[1].Reason);
        }

        [Test]
        public void List_PurchaseFollowsThePriceAndTheDailyLimit()
        {
            GachaOption closed = List(Status(price: null)).Options[1];
            Assert.IsFalse(closed.Enabled);
            Assert.AreEqual(GachaDataBuilder.PurchaseClosed, closed.Caption);

            GachaOption spent = List(Status(today: 3, limit: 3)).Options[1];
            Assert.IsFalse(spent.Enabled);
            Assert.AreEqual("오늘은 다 샀어요 (오늘 3/3)", spent.Caption);

            GachaOption unlimited = List(Status(price: 1250, today: 9, limit: null)).Options[1];
            Assert.IsTrue(unlimited.Enabled);
            Assert.AreEqual("정성 1,250", unlimited.Caption);
        }

        [Test]
        public void List_FullWorkbenchLocksEverythingAndPointsToTheWorkbench()
        {
            GachaData data = List(Status(full: true));

            foreach (GachaOption option in data.Options) Assert.IsFalse(option.Enabled, option.Title);
            Assert.AreEqual(GachaDataBuilder.WorkbenchFull, data.Notice);
            Assert.AreEqual(GachaFooter.GoToWorkbench, data.Footer);
        }

        /// <summary>
        /// 상태를 모르면 모의로 채우지 않고 선물은 서버가 정하도록 눌러 볼 수 있게 두되,
        /// 재화를 쓰는 구매는 가격을 알기 전에는 잠그는지 검사합니다.
        /// </summary>
        [Test]
        public void List_UnknownStatusLeavesGiftOpenButLocksPurchase()
        {
            GachaData unknown = List(null);
            Assert.AreEqual(GachaDataBuilder.Unknown, unknown.Notice);
            Assert.AreEqual(2, unknown.Options.Count);
            Assert.IsTrue(unknown.Options[0].Enabled);
            Assert.IsFalse(unknown.Options[1].Enabled, "가격을 모르면 구매는 열지 않는다");
            Assert.AreEqual(GachaDataBuilder.PriceUnknown, unknown.Options[1].Caption);

            GachaData loading = List(null, loading: true);
            Assert.AreEqual(GachaDataBuilder.Loading, loading.Notice);
            foreach (GachaOption option in loading.Options) Assert.IsFalse(option.Enabled, option.Title);
        }

        /// <summary>가진 상태가 있어도 다시 묻는 중에는 옛 값으로 열지 못하게 세 경로를 잠그는지 검사합니다.</summary>
        [Test]
        public void List_RefreshingAKnownStatusLocksTheRoutes()
        {
            GachaData data = List(Status(), loading: true);
            foreach (GachaOption option in data.Options) Assert.IsFalse(option.Enabled, option.Title);
        }

        /// <summary>
        /// 다음 초기화 시각이 지나면 상태를 다시 묻게 하되, 같은 시각으로는 한 번만 묻고
        /// 시각을 모르거나 아직 지나지 않았으면 묻지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void ResetPassed_AsksOncePerResetTime()
        {
            DateTime reset = Now.AddHours(1);
            var status = new BoxStatus(false, reset, false, 50, 3, 3, false, reset);

            Assert.IsFalse(GachaDataBuilder.ResetPassed(status, Now, null), "아직 지나지 않았다");
            Assert.IsTrue(GachaDataBuilder.ResetPassed(status, reset, null));
            Assert.IsTrue(GachaDataBuilder.ResetPassed(status, reset.AddMinutes(5), reset.AddDays(-1)), "어제의 초기화로 물은 것은 별개다");
            Assert.IsFalse(GachaDataBuilder.ResetPassed(status, reset.AddMinutes(5), reset), "같은 시각으로 또 묻지 않는다");
            Assert.IsFalse(GachaDataBuilder.ResetPassed(Status(), reset.AddDays(1), null), "초기화 시각을 모른다");
            Assert.IsFalse(GachaDataBuilder.ResetPassed(null, reset.AddDays(1), null));
        }

        [Test]
        public void List_OpeningLocksTheRoutes()
        {
            GachaData data = List(Status(), opening: true);
            Assert.AreEqual(GachaDataBuilder.Opening, data.Notice);
            foreach (GachaOption option in data.Options) Assert.IsFalse(option.Enabled, option.Title);
            Assert.AreEqual(GachaFooter.None, data.Footer);
        }

        [Test]
        public void List_ShowsTheFailureReason()
        {
            Assert.AreEqual("정성이 부족합니다.", List(Status(free: false), error: "정성이 부족합니다.").Notice);
            StringAssert.StartsWith("작업대가 가득 찼습니다.\n", List(Status(full: true), error: "작업대가 가득 찼습니다.").Notice);
        }

        /// <summary>결과를 받지 못한 요청이 있으면 그 경로의 결과 확인과 넘기기만 보이는지 검사합니다.</summary>
        [Test]
        public void List_PendingRequestShowsOnlyThatRoute()
        {
            GachaData data = GachaDataBuilder.List(Status(full: true), false, false, true, BoxSource.Purchase, Now, "서버에 연결할 수 없어요.");

            Assert.AreEqual(GachaDataBuilder.PurchaseTitle, data.Title, "띠에 그 상자의 이름");
            Assert.AreEqual(1, data.Options.Count);
            Assert.AreEqual(BoxSource.Purchase, data.Options[0].Source);
            Assert.AreEqual(GachaDataBuilder.CheckLabel, data.Options[0].ButtonLabel);
            Assert.IsTrue(data.Options[0].Enabled, "가득 찼어도 같은 번호의 결과는 확인할 수 있다");
            Assert.IsFalse(data.Options[0].NeedsConfirm, "이미 보낸 요청이라 다시 묻지 않는다");
            Assert.AreEqual(GachaFooter.ForgetPending, data.Footer);
            StringAssert.Contains("서버에 연결할 수 없어요.", data.Notice);

            GachaData opening = GachaDataBuilder.List(null, false, true, true, BoxSource.Free, Now);
            Assert.AreEqual(GachaDataBuilder.FreeTitle, opening.Title, "무료 상자를 바로 열면 이 모습으로 기다린다");
            Assert.AreEqual(GachaDataBuilder.Opening, opening.Notice);
            Assert.AreEqual(0, opening.Options.Count);
            Assert.AreEqual(GachaFooter.None, opening.Footer);
        }

        [Test]
        public void Confirm_AsksWithThePriceWhenKnown()
        {
            GachaData known = GachaDataBuilder.Confirm(Status(price: 50));
            Assert.AreEqual(GachaDataBuilder.PurchaseTitle, known.Title);
            Assert.AreEqual("정성 50을 써서 상자를 열까요?", known.Notice);
            Assert.AreEqual(1, known.Options.Count);
            Assert.AreEqual(BoxSource.Purchase, known.Options[0].Source);
            Assert.IsFalse(known.Options[0].NeedsConfirm);
            Assert.AreEqual(GachaFooter.Back, known.Footer);

            Assert.IsTrue(known.Options[0].Enabled);

            GachaData unknown = GachaDataBuilder.Confirm(null);
            Assert.AreEqual(GachaDataBuilder.PriceUnknown, unknown.Notice);
            Assert.IsFalse(unknown.Options[0].Enabled, "가격을 모르면 확인을 받지 않는다");
            Assert.AreEqual(GachaFooter.Back, unknown.Footer);

            GachaData loading = GachaDataBuilder.Confirm(Status(price: 50), true);
            Assert.IsFalse(loading.Options[0].Enabled, "다시 묻는 중에는 옛 가격으로 확인을 받지 않는다");
        }

        /// <summary>
        /// 새 도깨비는 별칭과 시대를 쓰고 정성 칩을 그리지 않으며, 이미 가진 도깨비는 작업대에서 보이는 모습·이름과
        /// 가진 정성(받기 전 → 지금)·받은 정성을 쓰는지 검사합니다. 작업대를 모르면 이미 가진 도깨비도 실루엣과 별칭입니다.
        /// </summary>
        [Test]
        public void Reveal_NewSpiritShowsTheAliasAndDuplicateCountsTheBalance()
        {
            IWorkbenchRelicCatalog catalog = WorkbenchRelicSeed.Instance;
            Assert.IsTrue(catalog.TryFind(9, out WorkbenchRelicInfo info));

            GachaRevealData fresh = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.New, 9, 0, 50), catalog, 30);
            Assert.AreEqual(9, fresh.RelicId);
            Assert.IsTrue(fresh.Known);
            Assert.IsFalse(fresh.Duplicate);
            Assert.AreEqual(info.EraName, fresh.EraName);
            Assert.AreEqual(info.PoeticAlias, fresh.Name, "정화하기 전이라 이름 대신 별칭(\"시대, 별칭\")");
            Assert.IsNull(fresh.Balance, "새 도깨비는 정성 칩이 없다");
            Assert.AreEqual(0, fresh.Gained);
            Assert.AreEqual("", fresh.GainedText);
            Assert.AreEqual(DokkaebiLook.Silhouette, fresh.Look, "새 도깨비는 봉인 해제 전의 실루엣");
            WorkbenchSnapshot owned = Workbench(new[] { new WorkbenchSlot(9, RevealLevel.Named, Phase.Guard) });
            GachaRevealData freshWithWorkbench = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.New, 9, 0, 0), catalog, null, owned);
            Assert.AreEqual(DokkaebiLook.Silhouette, freshWithWorkbench.Look, "새 도깨비는 작업대를 받아도 실루엣");
            Assert.AreEqual(info.PoeticAlias, freshWithWorkbench.Name, "새 도깨비는 작업대를 받아도 별칭");

            GachaRevealData duplicate = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 20), catalog, 1200);
            Assert.IsTrue(duplicate.Duplicate);
            Assert.AreEqual(info.PoeticAlias, duplicate.Name, "작업대를 모르면 정체를 드러내지 않는 별칭");
            Assert.AreEqual((1195, 1200), duplicate.Balance, "받기 전 값에서 지금 가진 정성까지 센다");
            Assert.AreEqual("+5", duplicate.GainedText);
            Assert.AreEqual(DokkaebiLook.Silhouette, duplicate.Look, "작업대 모습을 모르면 정체를 드러내지 않는 실루엣");
            GachaRevealData unsealed = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 0), catalog, null,
                Workbench(new[] { new WorkbenchSlot(9, RevealLevel.Form, Phase.Recall) }));
            Assert.AreEqual(DokkaebiLook.Form, unsealed.Look);
            Assert.AreEqual(info.PoeticAlias, unsealed.Name, "기억을 되찾기 전이라 별칭");
            GachaRevealData spirit = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 0), catalog, null,
                Workbench(null, new[] { new WorkbenchSpirit(9, "작은 묘작이", Clarity.Resealed, 0) }));
            Assert.AreEqual(DokkaebiLook.Color, spirit.Look);
            Assert.AreEqual("작은 묘작이", spirit.Name, "작업대 정령 카드처럼 지어 준 이름");
            Assert.AreEqual((0, 3), GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 0), catalog, 3).Balance,
                "받은 것보다 적게 가졌으면(묵은 값) 0부터 센다");
            Assert.IsNull(GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 0), catalog).Balance,
                "가진 정성을 모르면 칩을 그리지 않는다");

            GachaRevealData unknown = GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 9999, 1200, 0), catalog, 2000);
            Assert.IsFalse(unknown.Known);
            Assert.AreEqual("", unknown.EraName, "모르는 유물은 시대 칩을 그리지 않는다");
            Assert.AreEqual(WorkbenchText.UnknownRelic, unknown.Name);
            Assert.AreEqual("+1,200", unknown.GainedText);
            Assert.AreEqual(WorkbenchText.UnknownRelic,
                GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.New, 2, 0, 0), null).Name, "카탈로그가 없어도 연출은 끝난다");

            var spaced = new OneRelicCatalog(new WorkbenchRelicInfo(3, "spaced", "고려", " 고려, 별칭 ", "유물", "  석류동이 ", SealMedium.Root));
            Assert.AreEqual("고려, 별칭", GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.New, 3, 0, 0), spaced).Name);
            Assert.AreEqual("고려, 별칭", GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 3, 5, 0), spaced).Name);
            Assert.AreEqual("석류동이", GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 3, 5, 0), spaced, null,
                Workbench(null, new[] { new WorkbenchSpirit(3, " 석류동이  ", Clarity.Clear, 0) })).Name);
            var blank = new OneRelicCatalog(new WorkbenchRelicInfo(3, "blank", "고려", "  ", "유물", "   ", SealMedium.Root));
            Assert.AreEqual(WorkbenchText.UnknownRelic, GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.New, 3, 0, 0), blank).Name);
            Assert.AreEqual(WorkbenchText.UnknownRelic,
                GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 3, 5, 0), blank).Name);
            Assert.AreEqual(GachaDataBuilder.UnknownSpirit, GachaDataBuilder.Reveal(new BoxOpenOutcome(AcquireResult.Duplicate, 3, 5, 0), blank,
                null, Workbench(null, new[] { new WorkbenchSpirit(3, "  ", Clarity.Clear, 0) })).Name, "이름이 모두 비면");

            Assert.Throws<ArgumentNullException>(() => GachaDataBuilder.Reveal(null, catalog));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GachaRevealData(1, true, true, "조선", "묘작이", -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GachaRevealData(1, true, true, "조선", "묘작이", 5, (10, 5)));
        }

        /// <summary>
        /// 이미 가진 도깨비의 모습·이름은 작업대를 따르는지 검사합니다. 최초 정화 중이면 공개 단계의 모습(실루엣·흑백·원래 색)과
        /// 슬롯 제목(기억을 되찾기 전 별칭, 뒤 실제 이름)이고, 최초 정화를 마친 정령은 선명도(흐려짐·재봉인)와 상관없이 원래 색과
        /// 정령 이름이며, 작업대에 없거나 작업대를 모르면 null입니다.
        /// </summary>
        [Test]
        public void DuplicateLookAndName_FollowTheWorkbench()
        {
            var snapshot = new WorkbenchSnapshot(3,
                new[]
                {
                    new WorkbenchSlot(4, RevealLevel.Silhouette, Phase.Unseal),
                    new WorkbenchSlot(5, RevealLevel.Form, Phase.Recall),
                    new WorkbenchSlot(6, RevealLevel.Named, Phase.Guard)
                },
                new[]
                {
                    new WorkbenchSpirit(2, "향산이", Clarity.Clear, 0),
                    new WorkbenchSpirit(8, "흐린 도깨비", Clarity.Faded, 0),
                    new WorkbenchSpirit(9, "다시 잠든 도깨비", Clarity.Resealed, 0)
                },
                0);

            Assert.AreEqual(DokkaebiLook.Silhouette, GachaDataBuilder.DuplicateLook(snapshot, 4), "봉인 중");
            Assert.AreEqual(DokkaebiLook.Form, GachaDataBuilder.DuplicateLook(snapshot, 5), "봉인을 풀었다");
            Assert.AreEqual(DokkaebiLook.Color, GachaDataBuilder.DuplicateLook(snapshot, 6), "기억을 되찾았다");
            Assert.AreEqual(DokkaebiLook.Color, GachaDataBuilder.DuplicateLook(snapshot, 2));
            Assert.AreEqual(DokkaebiLook.Color, GachaDataBuilder.DuplicateLook(snapshot, 8), "흐려져도 기본 초상");
            Assert.AreEqual(DokkaebiLook.Color, GachaDataBuilder.DuplicateLook(snapshot, 9), "재봉인돼도 기본 초상");
            Assert.IsNull(GachaDataBuilder.DuplicateLook(snapshot, 1), "작업대에 없는 유물");
            Assert.IsNull(GachaDataBuilder.DuplicateLook(null, 4), "작업대를 모른다");

            WorkbenchRelicInfo Info(int relicId) =>
                WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info) ? info : throw new AssertionException($"유물 {relicId}");
            string Name(int relicId) => GachaDataBuilder.DuplicateName(snapshot, relicId, Info(relicId));
            Assert.AreEqual(Info(4).PoeticAlias, Name(4), "봉인 중은 별칭");
            Assert.AreEqual(Info(5).PoeticAlias, Name(5), "봉인을 풀어도 기억을 되찾기 전이라 별칭");
            Assert.AreEqual(Info(6).RealName + "의 도깨비", Name(6), "기억을 되찾으면 \"실제 유물 이름의 도깨비\"");
            Assert.AreEqual("향산이", Name(2), "정령은 작업대가 준 정령 이름");
            Assert.AreEqual("다시 잠든 도깨비", Name(9), "재봉인돼도 정령 이름");
            Assert.AreEqual(WorkbenchText.UnknownRelic, GachaDataBuilder.DuplicateName(snapshot, 4, null), "유물 정보를 모르는 슬롯");
            Assert.IsNull(Name(1), "작업대에 없는 유물");
            Assert.IsNull(GachaDataBuilder.DuplicateName(null, 4, Info(4)), "작업대를 모른다");
        }

        private static WorkbenchSnapshot Workbench(WorkbenchSlot[] slots, WorkbenchSpirit[] spirits = null) =>
            new WorkbenchSnapshot(3, slots ?? Array.Empty<WorkbenchSlot>(), spirits ?? Array.Empty<WorkbenchSpirit>(), 0);

        /// <summary>
        /// 연출 뒤의 가진 정성은 요청 직전 값을 알면 쓴 것·받은 것으로 셈하고(서버 프로필은 아직 묵었다), 모르면 지금 값을 쓰는지 검사합니다.
        /// </summary>
        [Test]
        public void BalanceAfter_CountsFromTheValueBeforeTheRequest()
        {
            var bought = new BoxOpenOutcome(AcquireResult.Duplicate, 9, 5, 20);
            Assert.AreEqual(85, GachaDataBuilder.BalanceAfter(bought, 100, 100), "100 - 20 + 5");
            Assert.AreEqual(0, GachaDataBuilder.BalanceAfter(bought, 10, null), "음수가 되지 않는다");
            Assert.AreEqual(77, GachaDataBuilder.BalanceAfter(bought, null, 77), "요청 직전 값을 모르면 지금 값");
            Assert.IsNull(GachaDataBuilder.BalanceAfter(bought, null, null));
            Assert.Throws<ArgumentNullException>(() => GachaDataBuilder.BalanceAfter(null, 1, 1));
        }

        private sealed class OneRelicCatalog : IWorkbenchRelicCatalog
        {
            private readonly WorkbenchRelicInfo _info;
            public OneRelicCatalog(WorkbenchRelicInfo info) => _info = info;
            public int Count => 1;

            public bool TryFind(int relicId, out WorkbenchRelicInfo info)
            {
                info = relicId == _info.RelicId ? _info : null;
                return info != null;
            }
        }

        [Test]
        public void Dot_LightsOnlyWhenThereIsSomethingToSee()
        {
            Assert.IsFalse(GachaDataBuilder.HasSomethingToOpen(null, false, false), "모르면 붙이지 않는다");
            Assert.IsTrue(GachaDataBuilder.HasSomethingToOpen(Status(free: true, gift: false), false, false));
            Assert.IsTrue(GachaDataBuilder.HasSomethingToOpen(Status(free: false, gift: true), false, false));
            Assert.IsFalse(GachaDataBuilder.HasSomethingToOpen(Status(free: false, gift: false), false, false), "구매만 남으면 붙이지 않는다");
            Assert.IsFalse(GachaDataBuilder.HasSomethingToOpen(Status(full: true), false, false));
            Assert.IsTrue(GachaDataBuilder.HasSomethingToOpen(null, true, false));
            Assert.IsTrue(GachaDataBuilder.HasSomethingToOpen(null, false, true));
        }
    }
}
