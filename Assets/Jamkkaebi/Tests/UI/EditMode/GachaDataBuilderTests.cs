using System;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>상자 상태가 가챠 창의 줄과 문장으로 바뀌는 규칙을 검사합니다. 열 수 있는지는 서버가 준 상태만 봅니다.</summary>
    public sealed class GachaDataBuilderTests
    {
        // 한국 시간 2026-12-04 19:00.
        private static readonly DateTime Now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

        private static BoxStatus Status(bool free = true, DateTime? next = null, bool gift = true, int? price = 50, int today = 0,
            int? limit = 3, bool full = false) => new BoxStatus(free, next, gift, price, today, limit, full, null);

        private static GachaData List(BoxStatus status, bool loading = false, bool opening = false, string error = null) =>
            GachaDataBuilder.List(status, loading, opening, false, BoxSource.Free, Now, error);

        [Test]
        public void List_ShowsThreeRoutesWithWhatTheServerAllows()
        {
            GachaData data = List(Status(free: true, gift: false, today: 1));

            Assert.AreEqual(3, data.Options.Count);
            Assert.AreEqual(BoxSource.Free, data.Options[0].Source);
            Assert.IsTrue(data.Options[0].Enabled);
            Assert.AreEqual("", data.Options[0].Caption);
            Assert.IsFalse(data.Options[1].Enabled);
            Assert.AreEqual(GachaDataBuilder.GiftNone, data.Options[1].Caption);
            Assert.IsTrue(data.Options[2].Enabled);
            Assert.IsTrue(data.Options[2].NeedsConfirm, "구매는 한 번 더 묻는다");
            Assert.AreEqual("정성 50 · 오늘 1/3", data.Options[2].Caption);
            Assert.AreEqual(GachaFooter.None, data.Footer);
            Assert.AreEqual("", data.Notice);
        }

        [Test]
        public void List_TellsWhenTheNextFreeBoxComes()
        {
            // 한국 시간 내일 05:00.
            DateTime next = new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual("다음 상자: 내일 05:00", List(Status(free: false, next: next)).Options[0].Caption);
            Assert.AreEqual("다음 상자: 오늘 23:30",
                List(Status(free: false, next: new DateTime(2026, 12, 4, 14, 30, 0, DateTimeKind.Utc))).Options[0].Caption);
            Assert.AreEqual("다음 상자: 12월 7일 05:00",
                List(Status(free: false, next: new DateTime(2026, 12, 6, 20, 0, 0, DateTimeKind.Utc))).Options[0].Caption);
            Assert.AreEqual(GachaDataBuilder.FreeUsed, List(Status(free: false)).Options[0].Caption);
            Assert.IsFalse(List(Status(free: false, next: next)).Options[0].Enabled);
        }

        [Test]
        public void List_PurchaseFollowsThePriceAndTheDailyLimit()
        {
            GachaOption closed = List(Status(price: null)).Options[2];
            Assert.IsFalse(closed.Enabled);
            Assert.AreEqual(GachaDataBuilder.PurchaseClosed, closed.Caption);

            GachaOption spent = List(Status(today: 3, limit: 3)).Options[2];
            Assert.IsFalse(spent.Enabled);
            Assert.AreEqual("오늘은 다 샀어요 (오늘 3/3)", spent.Caption);

            GachaOption unlimited = List(Status(price: 1250, today: 9, limit: null)).Options[2];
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
        /// 상태를 모르면 모의로 채우지 않고 무료·선물은 서버가 정하도록 눌러 볼 수 있게 두되,
        /// 재화를 쓰는 구매는 가격을 알기 전에는 잠그는지 검사합니다.
        /// </summary>
        [Test]
        public void List_UnknownStatusLeavesFreeAndGiftOpenButLocksPurchase()
        {
            GachaData unknown = List(null);
            Assert.AreEqual(GachaDataBuilder.Unknown, unknown.Notice);
            Assert.IsTrue(unknown.Options[0].Enabled);
            Assert.IsTrue(unknown.Options[1].Enabled);
            Assert.IsFalse(unknown.Options[2].Enabled, "가격을 모르면 구매는 열지 않는다");
            Assert.AreEqual(GachaDataBuilder.PriceUnknown, unknown.Options[2].Caption);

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
            Assert.AreEqual("정성이 부족합니다.", List(Status(), error: "정성이 부족합니다.").Notice);
            StringAssert.StartsWith("작업대가 가득 찼습니다.\n", List(Status(full: true), error: "작업대가 가득 찼습니다.").Notice);
        }

        /// <summary>결과를 받지 못한 요청이 있으면 그 경로의 결과 확인 한 줄과 넘기기만 보이는지 검사합니다.</summary>
        [Test]
        public void List_PendingRequestShowsOnlyThatRoute()
        {
            GachaData data = GachaDataBuilder.List(Status(full: true), false, false, true, BoxSource.Purchase, Now, "서버에 연결할 수 없어요.");

            Assert.AreEqual(1, data.Options.Count);
            Assert.AreEqual(BoxSource.Purchase, data.Options[0].Source);
            Assert.AreEqual(GachaDataBuilder.CheckLabel, data.Options[0].ButtonLabel);
            Assert.IsTrue(data.Options[0].Enabled, "가득 찼어도 같은 번호의 결과는 확인할 수 있다");
            Assert.IsFalse(data.Options[0].NeedsConfirm, "이미 보낸 요청이라 다시 묻지 않는다");
            Assert.AreEqual(GachaFooter.ForgetPending, data.Footer);
            StringAssert.Contains("서버에 연결할 수 없어요.", data.Notice);

            GachaData opening = GachaDataBuilder.List(null, false, true, true, BoxSource.Purchase, Now);
            Assert.IsFalse(opening.Options[0].Enabled);
            Assert.AreEqual(GachaFooter.None, opening.Footer);
        }

        [Test]
        public void Confirm_AsksWithThePriceWhenKnown()
        {
            GachaData known = GachaDataBuilder.Confirm(Status(price: 50));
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

        [Test]
        public void Result_TellsWhatCameOut()
        {
            IWorkbenchRelicCatalog catalog = WorkbenchRelicSeed.Instance;
            Assert.IsTrue(catalog.TryFind(2, out WorkbenchRelicInfo info));

            GachaData fresh = GachaDataBuilder.Result(new BoxOpenOutcome(AcquireResult.New, 2, 0, 50), catalog);
            StringAssert.Contains(info.PoeticAlias, fresh.Notice);
            StringAssert.Contains("정성 -50", fresh.Notice);
            Assert.AreEqual(0, fresh.Options.Count);
            Assert.AreEqual(GachaFooter.Dismiss, fresh.Footer);

            GachaData duplicate = GachaDataBuilder.Result(new BoxOpenOutcome(AcquireResult.Duplicate, 2, 10, 0), catalog);
            StringAssert.Contains("정성 +10", duplicate.Notice);
            StringAssert.DoesNotContain("결정", duplicate.Notice);
            StringAssert.DoesNotContain("정성 -", duplicate.Notice);

            StringAssert.Contains(WorkbenchText.UnknownRelic,
                GachaDataBuilder.Result(new BoxOpenOutcome(AcquireResult.New, 9999, 0, 0), catalog).Notice);
            Assert.Throws<ArgumentNullException>(() => GachaDataBuilder.Result(null, catalog));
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
