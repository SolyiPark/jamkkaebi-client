using System;
using System.Collections;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 건물 획득 알림의 재료를 확인한다: 알릴 차례(같은 건물은 한 번만), 정산과 작업대 조회에서 건물을 읽는 것,
    /// 모의 백엔드의 지급, 알림 창의 문장과 그림. 작업대 화면이 결과 확인 뒤에 알림을 띄우는 흐름은 PlayMode가 본다.
    /// </summary>
    public sealed class BuildingAwardNoticeTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc);

        private static JToken Data(string dataJson)
        {
            string json = "{\"success\":true,\"code\":\"S000\",\"message\":\"성공\",\"data\":" + dataJson.Replace('\'', '"') + "}";
            return ServerApiResult.Parse(json, 200).Data;
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private static T Run<T>(Func<Action<T>, Action<string>, IEnumerator> call) where T : class
        {
            T value = null;
            string failure = null;
            Drain(call(result => value = result, error => failure = error));
            Assert.That(failure, Is.Null);
            Assert.That(value, Is.Not.Null);
            return value;
        }

        // ---------- 알릴 차례 ----------

        [Test]
        public void TheFirstOwnedListIsTheBaselineAndIsNotAnnounced()
        {
            var notices = new BuildingAwardNotices();

            notices.SyncOwned(new[] { new AwardedBuilding(1, "석굴암"), new AwardedBuilding(2) });

            Assert.That(notices.HasPending, Is.False, "원래 가지고 있던 건물은 알리지 않는다");
            Assert.That(notices.Next, Is.Null);
        }

        [Test]
        public void ABuildingThatAppearsInALaterListIsAnnouncedOnce()
        {
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(new[] { new AwardedBuilding(1) });

            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3, "경복궁") });
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3, "경복궁") });

            Assert.That(notices.Next.BuildingId, Is.EqualTo(3));
            Assert.That(notices.Next.Name, Is.EqualTo("경복궁"));
            notices.Dismiss();
            Assert.That(notices.HasPending, Is.False, "같은 건물은 한 번만 세운다");
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3, "경복궁") });
            Assert.That(notices.HasPending, Is.False, "본 뒤에 다시 조회해도 세우지 않는다");
        }

        [Test]
        public void AnEmptyFirstListStillCountsAsTheBaseline()
        {
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());

            notices.SyncOwned(new[] { new AwardedBuilding(2) });

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2));
        }

        [Test]
        public void AListTheBackendDidNotGiveChangesNothing()
        {
            var notices = new BuildingAwardNotices();

            notices.SyncOwned(null);
            notices.SyncOwned(new[] { new AwardedBuilding(2) });

            Assert.That(notices.HasPending, Is.False, "모르는 목록은 기준이 되지 않는다. 그 뒤의 첫 목록이 기준이다");
        }

        [Test]
        public void ASettlementAwardIsAnnouncedOnceEvenWhenTheListAlsoShowsIt()
        {
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());

            notices.Award(new AwardedBuilding(2, "수덕사"));
            notices.SyncOwned(new[] { new AwardedBuilding(2, "수덕사") });
            notices.Award(new AwardedBuilding(2, "수덕사"));

            Assert.That(notices.Next.Name, Is.EqualTo("수덕사"));
            notices.Dismiss();
            Assert.That(notices.HasPending, Is.False);
            Assert.Throws<ArgumentNullException>(() => notices.Award(null));
        }

        [Test]
        public void AListThatShowedTheBuildingFirstSuppressesTheLaterSettlementAward()
        {
            // 정산 응답을 잃고 홈으로 나왔다가(목록이 먼저 알림) 그 판을 다시 보내 정산을 받은 경우.
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());
            notices.SyncOwned(new[] { new AwardedBuilding(2) });
            notices.Dismiss();

            notices.Award(new AwardedBuilding(2, "수덕사"));

            Assert.That(notices.HasPending, Is.False);
        }

        [Test]
        public void ASettlementAwardForABuildingInTheBaselineIsStillAnnounced()
        {
            // 정산 응답을 잃고 앱을 다시 켠 뒤 그 판을 다시 보낸 경우. 첫 목록에 이미 있지만 알린 적은 없다.
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(new[] { new AwardedBuilding(2) });

            notices.Award(new AwardedBuilding(2, "수덕사"));

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2));
        }

        [Test]
        public void SeveralAwardsQueueInOrderAndResetForgetsEverything()
        {
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());
            notices.Award(new AwardedBuilding(1));
            notices.Award(new AwardedBuilding(3));

            Assert.That(notices.Next.BuildingId, Is.EqualTo(1));
            notices.Dismiss();
            Assert.That(notices.Next.BuildingId, Is.EqualTo(3));

            notices.Reset();
            Assert.That(notices.HasPending, Is.False);
            notices.Dismiss();
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3) });
            Assert.That(notices.HasPending, Is.False, "비운 뒤의 첫 목록은 다시 기준이다(다른 계정의 건물)");
        }

        [Test]
        public void TheSameOwnerComingBackKeepsTheUnseenNoticeAndTheBaseline()
        {
            // 로그인이 풀려 셸이 다시 떴고 같은 계정으로 돌아왔다. 2번은 정산이 알렸지만 보지 못했고, 3번은 정산 응답을 받지 못했다.
            var notices = new BuildingAwardNotices();
            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.Award(new AwardedBuilding(2, "수덕사"));

            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(2, "수덕사"), new AwardedBuilding(3, "경복궁") });

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2), "보지 못한 알림은 남는다");
            notices.Dismiss();
            Assert.That(notices.Next?.BuildingId, Is.EqualTo(3), "앞서 잡은 기준과 견줘 새 건물을 찾는다");
            notices.Dismiss();
            Assert.That(notices.HasPending, Is.False);
        }

        [Test]
        public void ClaimingForAnotherOwnerForgetsEverythingButTheSameOwnerKeepsIt()
        {
            var notices = new BuildingAwardNotices();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());
            notices.Award(new AwardedBuilding(2));

            notices.ClaimFor("AAAA1111");
            notices.ClaimFor(null);
            notices.ClaimFor("AAAA1111");
            Assert.That(notices.HasPending, Is.True, "주인을 처음 알리거나 같은 주인이면 그대로다");

            notices.ClaimFor("BBBB2222");
            Assert.That(notices.HasPending, Is.False, "다른 계정의 알림은 보이지 않는다");
            notices.SyncOwned(new[] { new AwardedBuilding(2) });
            Assert.That(notices.HasPending, Is.False, "새 계정의 첫 목록은 기준이다");

            notices.Reset();
            notices.Award(new AwardedBuilding(3));
            notices.ClaimFor("AAAA1111");
            Assert.That(notices.HasPending, Is.True, "비운 뒤에는 주인이 없다");
        }

        [Test]
        public void WhileAwaitingTheOwnerNothingIsShownAndTheSameOwnerThenGetsEverything()
        {
            var notices = new BuildingAwardNotices();
            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.Award(new AwardedBuilding(2, "수덕사"));

            // 셸이 다시 떴는데 계정을 아직 모른다. 그사이 작업대 조회와 정산이 먼저 왔다.
            notices.AwaitOwner();
            Assert.That(notices.HasPending, Is.False, "주인을 확인하기 전에는 앞서 쌓인 알림도 보이지 않는다");
            Assert.That(notices.Next, Is.Null);
            notices.Dismiss();
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(2), new AwardedBuilding(3, "경복궁") });
            notices.Award(new AwardedBuilding(3, "경복궁"));
            Assert.That(notices.HasPending, Is.False);

            notices.ClaimFor("AAAA1111");

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2), "보류하는 동안 Dismiss는 아무것도 빼지 않는다");
            notices.Dismiss();
            Assert.That(notices.Next?.BuildingId, Is.EqualTo(3));
            notices.Dismiss();
            Assert.That(notices.HasPending, Is.False, "정산과 목록이 같은 건물을 알려도 한 번이다");
        }

        [Test]
        public void WhileAwaitingTheOwnerAnotherAccountsMemoryIsNeverShown()
        {
            var notices = new BuildingAwardNotices();
            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(Array.Empty<AwardedBuilding>());
            notices.Award(new AwardedBuilding(2, "앞 계정의 건물"));

            notices.AwaitOwner();
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3) });
            notices.ClaimFor("BBBB2222");

            Assert.That(notices.HasPending, Is.False, "앞 계정의 알림은 버리고, 새 계정의 첫 목록은 기준으로만 삼는다");
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(3), new AwardedBuilding(2) });
            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2), "그 뒤에 생긴 건물은 알린다");
        }

        [Test]
        public void ListsHeldWhileAwaitingAreAppliedInOrderSoANewAccountStillHearsOfALaterBuilding()
        {
            var notices = new BuildingAwardNotices();
            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(new[] { new AwardedBuilding(3) });
            int raised = 0;
            notices.BecameAvailable += () => raised++;

            notices.AwaitOwner();
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.SyncOwned(new[] { new AwardedBuilding(1), new AwardedBuilding(2) });
            Assert.That(raised, Is.EqualTo(0));
            notices.ClaimFor("BBBB2222");

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2), "첫 목록이 기준이고, 둘째 목록에 생긴 건물은 알린다");
            Assert.That(raised, Is.EqualTo(1), "주인이 정해져 알림이 생기면 떠 있는 화면에 알린다");
            notices.Dismiss();
            Assert.That(notices.HasPending, Is.False);
        }

        [Test]
        public void ConfirmingTheOwnerWithNothingToShowRaisesNothing()
        {
            var notices = new BuildingAwardNotices();
            int raised = 0;
            notices.BecameAvailable += () => raised++;

            notices.AwaitOwner();
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.ClaimFor("AAAA1111");
            notices.ClaimFor("AAAA1111");

            Assert.That(raised, Is.EqualTo(0));
        }

        [Test]
        public void ResponsesHeldForAnUnconfirmedAccountDoNotSurviveALogout()
        {
            var notices = new BuildingAwardNotices();
            // 토큰만 있고 계정을 확인하지 못한 접속에서 응답이 왔다.
            notices.AwaitOwner();
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.Award(new AwardedBuilding(2, "앞 접속의 건물"));

            // 계정을 확인하지 못한 채 로그아웃됐고, 다른 계정이 로그인했다.
            notices.AwaitOwner();
            notices.ClaimFor("BBBB2222");

            Assert.That(notices.HasPending, Is.False, "앞 접속에서 쥐고 있던 건물을 새 계정에게 알리지 않는다");
            notices.SyncOwned(new[] { new AwardedBuilding(3) });
            Assert.That(notices.HasPending, Is.False, "앞 접속의 목록이 기준이 되지 않아, 새 계정의 첫 목록은 기준일 뿐이다");
        }

        [Test]
        public void ALogoutKeepsWhatAConfirmedAccountAlreadyHas()
        {
            var notices = new BuildingAwardNotices();
            notices.ClaimFor("AAAA1111");
            notices.SyncOwned(new[] { new AwardedBuilding(1) });
            notices.Award(new AwardedBuilding(2, "수덕사"));

            notices.AwaitOwner();
            notices.ClaimFor("AAAA1111");

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(2), "계정을 알고 세운 알림은 같은 계정이 돌아오면 그대로다");
        }

        [Test]
        public void ResetAlsoEndsTheWaitForAnOwner()
        {
            var notices = new BuildingAwardNotices();
            notices.AwaitOwner();
            notices.Award(new AwardedBuilding(2));

            notices.Reset();
            notices.SyncOwned(Array.Empty<AwardedBuilding>());
            notices.Award(new AwardedBuilding(3));

            Assert.That(notices.Next?.BuildingId, Is.EqualTo(3), "쥐고 있던 것은 버리고 다시 바로 받는다");
        }

        [Test]
        public void AwardedBuildingRejectsABadIdAndTreatsABlankNameAsUnknown()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AwardedBuilding(0));
            Assert.That(new AwardedBuilding(1, "  ").Name, Is.Null);
            Assert.That(new AwardedBuilding(1, "석굴암").Name, Is.EqualTo("석굴암"));
        }

        // ---------- 서버 응답 ----------

        private static PurificationSession GuardSession() =>
            new PurificationSession("token-1", 3, EntryRoute.First, Phase.Guard, MinigameDifficulty.Normal, SealMedium.Root, 1L);

        [Test]
        public void SettlementReadsTheAwardedBuilding()
        {
            SettlementResult settlement = WorkbenchServerMapper.Settlement(Data(@"{
                'result':'SUCCESS','perfect':false,'rewards':{'jeongseong':30},
                'relic':{'relicId':3,'era':'THREE_KINGDOMS','revealLevel':'NAMED','spiritName':'개굴이'},
                'status':'COMPLETED','next':{'action':'DONE'},'careCount':0,'clarity':'CLEAR',
                'buildingAwarded':{'buildingId':1,'era':'THREE_KINGDOMS','name':'석굴암','level':1,'maxLevel':3}}"), GuardSession());

            Assert.That(settlement.CompletedNow, Is.True);
            Assert.That(settlement.AwardedBuilding.BuildingId, Is.EqualTo(1));
            Assert.That(settlement.AwardedBuilding.Name, Is.EqualTo("석굴암"));
        }

        [Test]
        public void SettlementWithoutAnAwardHasNoBuilding()
        {
            foreach (string award in new[] { "", ",'buildingAwarded':null" })
            {
                SettlementResult settlement = WorkbenchServerMapper.Settlement(Data(@"{
                    'result':'SUCCESS','perfect':false,'rewards':{'jeongseong':30},
                    'relic':{'relicId':3,'era':'THREE_KINGDOMS','revealLevel':'NAMED','spiritName':'개굴이'},
                    'status':'COMPLETED','next':{'action':'DONE'},'careCount':0,'clarity':'CLEAR'" + award + "}"), GuardSession());

                Assert.That(settlement.AwardedBuilding, Is.Null);
            }
        }

        [Test]
        public void SettlementRejectsAnAwardWithoutAUsableId()
        {
            foreach (string award in new[] { "{'name':'석굴암'}", "{'buildingId':0}", "{'buildingId':'1'}" })
                Assert.Throws<FormatException>(() => WorkbenchServerMapper.Settlement(Data(@"{
                    'result':'SUCCESS','perfect':false,'rewards':{'jeongseong':30},
                    'relic':{'relicId':3,'era':'THREE_KINGDOMS','revealLevel':'NAMED','spiritName':'개굴이'},
                    'status':'COMPLETED','next':{'action':'DONE'},'careCount':0,'clarity':'CLEAR',
                    'buildingAwarded':" + award + "}"), GuardSession()), award);
        }

        [Test]
        public void SnapshotReadsTheOwnedBuildingsAndLeavesAMissingListUnknown()
        {
            WorkbenchSnapshot with = WorkbenchServerMapper.Snapshot(Data(@"{
                'capacity':3,'slots':[],'spirits':[],'lockedCount':9,
                'buildings':[{'buildingId':2,'era':'GORYEO','name':'수덕사','level':2,'maxLevel':3},{'buildingId':3,'era':'JOSEON'}]}"));
            WorkbenchSnapshot empty = WorkbenchServerMapper.Snapshot(Data(
                "{'capacity':3,'slots':[],'spirits':[],'lockedCount':9,'buildings':[]}"));
            WorkbenchSnapshot without = WorkbenchServerMapper.Snapshot(Data(
                "{'capacity':3,'slots':[],'spirits':[],'lockedCount':9}"));

            Assert.That(with.Buildings.Select(b => b.BuildingId), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(with.Buildings[0].Name, Is.EqualTo("수덕사"));
            Assert.That(with.Buildings[1].Name, Is.Null, "이름이 없는 건물도 받는다");
            Assert.That(empty.Buildings, Is.Empty);
            Assert.That(without.Buildings, Is.Null, "목록이 없는 응답은 '건물 없음'이 아니라 모르는 값이다");
            Assert.Throws<FormatException>(() => WorkbenchServerMapper.Snapshot(Data(
                "{'capacity':3,'slots':[],'spirits':[],'lockedCount':9,'buildings':[{'name':'수덕사'}]}")));
        }

        // ---------- 모의 백엔드 ----------

        private static MockWorkbenchBackend Mock(params OwnedRelic[] relics)
        {
            var inventory = new RelicInventory(ClarityPolicy.Default, RelicInventory.DefaultWorkbenchCapacity, relics);
            var planner = new PlayPlanner(ClarityPolicy.Default, RestorePolicy.Default, MinigameDifficulty.Normal);
            return new MockWorkbenchBackend(inventory, planner, WorkbenchRelicSeed.Instance.Count, WorkbenchRelicSeed.Instance,
                new System.Random(1), () => Now, 0f);
        }

        private static OwnedRelic Spirit(int relicId) =>
            new OwnedRelic(relicId, Now - TimeSpan.FromDays(2), RelicStatus.Completed, Phase.Guard,
                Now - TimeSpan.FromDays(1), Now - TimeSpan.FromDays(1), 0);

        private static OwnedRelic AtGuard(int relicId) =>
            new OwnedRelic(relicId, Now - TimeSpan.FromDays(2), RelicStatus.InProgress, Phase.Guard, null, null, 0);

        private static SettlementResult Play(MockWorkbenchBackend backend, int relicId, PlayResult result,
            MinigameDifficulty? difficulty = null)
        {
            PurificationSession session = Run<PurificationSession>((c, f) => backend.StartPurification(relicId, difficulty, c, f));
            var report = result == PlayResult.Success
                ? new PlayReport(PlayResult.Success, null, 3, 1, 10, 0)
                : new PlayReport(PlayResult.Failure, FailReason.DamageFull, 3, 1, 100, 0);
            return Run<SettlementResult>((c, f) => backend.ReportPurification(session.SessionToken, report, c, f));
        }

        [Test]
        public void MockAwardsTheEraBuildingWhenItsLastRelicIsAwakened()
        {
            // 고려(4·5·6)의 마지막 유물을 깨운다. 건물 번호는 시대 순서다.
            MockWorkbenchBackend backend = Mock(Spirit(4), Spirit(5), AtGuard(6), AtGuard(1));
            Assert.That(Run<WorkbenchSnapshot>((c, f) => backend.GetWorkbench(c, f)).Buildings, Is.Empty);

            SettlementResult other = Play(backend, 1, PlayResult.Success);
            SettlementResult failed = Play(backend, 6, PlayResult.Failure);
            SettlementResult last = Play(backend, 6, PlayResult.Success);

            Assert.That(other.CompletedNow, Is.True);
            Assert.That(other.AwardedBuilding, Is.Null, "삼국은 아직 두 유물이 남았다");
            Assert.That(failed.AwardedBuilding, Is.Null);
            Assert.That(last.AwardedBuilding?.BuildingId, Is.EqualTo(2));
            Assert.That(Run<WorkbenchSnapshot>((c, f) => backend.GetWorkbench(c, f)).Buildings.Select(b => b.BuildingId),
                Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void MockCarePlayOfACompletedEraDoesNotAwardAgain()
        {
            MockWorkbenchBackend backend = Mock(Spirit(7), Spirit(8),
                new OwnedRelic(9, Now - TimeSpan.FromDays(30), RelicStatus.Completed, Phase.Guard,
                    Now - TimeSpan.FromDays(10), Now - TimeSpan.FromDays(10), 0));
            Assert.That(Run<WorkbenchSnapshot>((c, f) => backend.GetWorkbench(c, f)).Buildings.Single().BuildingId, Is.EqualTo(3));

            SettlementResult care = Play(backend, 9, PlayResult.Success, MinigameDifficulty.Normal);

            Assert.That(care.CompletedNow, Is.False);
            Assert.That(care.AwardedBuilding, Is.Null, "관리 플레이는 건물을 주지 않는다");
        }

        // ---------- 알림 창 ----------

        [Test]
        public void NoticeNamesTheBuildingAndItsEra()
        {
            var builder = new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);

            BuildingNoticeData named = builder.BuildingNotice(new AwardedBuilding(2, "수덕사"), "도감의 이름");
            BuildingNoticeData fromCatalog = builder.BuildingNotice(new AwardedBuilding(3), "경복궁");
            BuildingNoticeData unknown = builder.BuildingNotice(new AwardedBuilding(9));

            Assert.That(named.Title, Is.EqualTo(WorkbenchText.BuildingAwardedTitle));
            Assert.That(named.Name, Is.EqualTo("수덕사"), "백엔드가 준 이름이 먼저다");
            Assert.That(named.Lines[0], Does.StartWith("고려의 유물을 모두 깨워"));
            Assert.That(fromCatalog.Name, Is.EqualTo("경복궁"));
            Assert.That(fromCatalog.Lines[0], Does.StartWith("조선의"));
            Assert.That(unknown.Name, Is.EqualTo(WorkbenchText.UnknownBuilding));
            Assert.That(unknown.Lines[0], Does.StartWith("한 시대의"), "모르는 번호는 시대를 지어내지 않는다");
            Assert.That(unknown.BuildingId, Is.EqualTo(9));
            Assert.Throws<ArgumentNullException>(() => builder.BuildingNotice(null));
        }

        [Test]
        public void NoticeViewShowsTheNameAsPlainText_AndTheFirstTapOnlySkips()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                int confirmed = 0;
                view.NoticeConfirmed += () => confirmed++;

                view.RenderBuildingNotice(new BuildingNoticeData(2, "새 건물을 얻었어요", "<b>수덕사</b>", new[] { "첫 줄", "둘째 줄" }));

                TMP_Text name = Text(canvas, "Building Name");
                Assert.That(name.text, Is.EqualTo("<b>수덕사</b>"));
                Assert.That(name.richText, Is.False);
                Assert.That(Text(canvas, "Line_0").text, Is.EqualTo("첫 줄"));
                Assert.That(Text(canvas, "Line_1").text, Is.EqualTo("둘째 줄"));
                Assert.That(Text(canvas, "NoticeTitle").text, Is.EqualTo("새 건물을 얻었어요"));
                Assert.That(Text(canvas, "NoticeTapHint").text, Is.EqualTo("화면을 터치하세요"), "연출 중에도 같은 누르기 안내");
                Assert.That(canvas.GetComponentsInChildren<Transform>(true).Any(t => t.name == "BuildingNoticePopup"), Is.False,
                    "팝업이 아니라 화면 전체 연출이다");

                // 처음에는 어둠도 글도 없다.
                Image dim = Child<Image>(canvas, "NoticeDim");
                CanvasGroup title = Child<CanvasGroup>(canvas, "Title Group");
                Assert.That(dim.color.a, Is.EqualTo(0));
                Assert.That(title.alpha, Is.EqualTo(0));

                // 연출 중에 누르면 끝 모습으로 건너뛸 뿐 닫히지 않는다.
                Assert.That(view.BuildingNoticeDone, Is.False);
                view.Buttons["NoticeTap"].onClick.Invoke();
                Assert.That(confirmed, Is.EqualTo(0));
                Assert.That(view.BuildingNoticeDone, Is.True);
                Assert.That(dim.color.a, Is.EqualTo(.72f).Within(1e-4f), "정화 성공 연출과 같은 어둠");
                Assert.That(title.alpha, Is.EqualTo(1));
                Assert.That(Child<CanvasGroup>(canvas, "Lines").alpha, Is.EqualTo(1));
                Image stamp = Child<Image>(canvas, "Stamp Star");
                Assert.That(stamp.color.a, Is.EqualTo(1));
                Assert.That(stamp.rectTransform.localScale.x, Is.EqualTo(1).Within(1e-4f));

                // 끝 모습에서 누르면 닫는다.
                view.Buttons["NoticeTap"].onClick.Invoke();
                Assert.That(confirmed, Is.EqualTo(1));
                Assert.That(view.Buttons.ContainsKey("SuccessTap"), Is.False, "성공 화면의 누르기와 다른 버튼이다");
                Assert.Throws<ArgumentNullException>(() => view.RenderBuildingNotice(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(font);
            }
        }

        [Test]
        public void NoticeRevealPopsTheBuildingThenStampsTheFirstOfThreeStars()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            var texture = new Texture2D(4, 4);
            Sprite illustration = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f));
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                int confirmed = 0;
                view.NoticeConfirmed += () => confirmed++;
                view.RenderBuildingNotice(new BuildingNoticeData(3, "새 건물을 얻었어요", "경복궁", new[] { "첫 줄", "둘째 줄" }), illustration);

                Image picture = Child<Image>(canvas, "Building Picture");
                Image stamp = Child<Image>(canvas, "Stamp Star");
                Transform slots = Child<Transform>(canvas, "Star Slots");
                Assert.That(picture.sprite, Is.SameAs(illustration));
                Assert.That(slots.childCount, Is.EqualTo(BuildingLevelCosts.MaxLevel), "건물 강화 팝업처럼 최대 레벨만큼 별 자리");
                Assert.That(picture.color.a, Is.EqualTo(0), "건물은 빛이 퍼진 뒤에 나온다");

                // 0.6초: 건물은 튀어나오는 중이고 별은 아직 찍히지 않았다.
                view.Tick(Now, .6f);
                Assert.That(picture.color.a, Is.GreaterThan(0));
                Assert.That(stamp.color.a, Is.EqualTo(0));

                // 1.2초: 첫 별이 크게 떠서 내려오는 중이다.
                view.Tick(Now, .6f);
                Assert.That(stamp.color.a, Is.InRange(.01f, .99f));
                Assert.That(stamp.rectTransform.localScale.x, Is.GreaterThan(1));
                Assert.That(view.BuildingNoticeDone, Is.False);

                // 끝까지 가면 건물과 별이 제자리·제 크기다. 이때 누르면 바로 닫는다.
                view.Tick(Now, 2f);
                Assert.That(view.BuildingNoticeDone, Is.True);
                Assert.That(picture.color.a, Is.EqualTo(1));
                Assert.That(picture.rectTransform.localScale.x, Is.EqualTo(1).Within(1e-4f));
                Assert.That(stamp.rectTransform.localScale.x, Is.EqualTo(1).Within(1e-4f));
                Vector3 slot = Center((RectTransform)slots.GetChild(0));
                Assert.That(Vector3.Distance(Center(stamp.rectTransform), slot), Is.LessThan(1e-3f), "첫 별 자리에 찍힌다");
                view.Buttons["NoticeTap"].onClick.Invoke();
                Assert.That(confirmed, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(font);
                UnityEngine.Object.DestroyImmediate(illustration);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static TMP_Text Text(GameObject root, string name) =>
            root.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == name);

        private static T Child<T>(GameObject root, string name) where T : Component =>
            root.GetComponentsInChildren<T>(true).Single(c => c.name == name);

        private static Vector3 Center(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }
    }
}
