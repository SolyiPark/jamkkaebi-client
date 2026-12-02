using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>게임 시계가 한국 시간으로 날짜·시각을 내는지 확인한다: 서버 값을 받기 전, 받은 뒤, 자정 넘김, 지난 날 수.</summary>
    public class GameClockTests
    {
        private DateTime _device;
        private TimeSpan _uptime;
        private GameClock _clock;

        [SetUp]
        public void SetUp()
        {
            _device = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
            _uptime = TimeSpan.FromSeconds(100);
            _clock = new GameClock(() => _device, () => _uptime);
        }

        [Test]
        public void BeforeSync_UsesDeviceClockInKoreanTime()
        {
            Assert.That(_clock.Synced, Is.False);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 29, 12, 0, 0)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 29)));
            Assert.That(_clock.Nickname, Is.Null);

            // UTC로는 아직 29일이지만 한국은 30일이다.
            _device = new DateTime(2026, 11, 29, 15, 30, 0, DateTimeKind.Utc);
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(_clock.Now.Kind, Is.EqualTo(DateTimeKind.Unspecified), "한국 시간을 UTC나 현지 시각으로 표시하지 않는다");
        }

        [Test]
        public void SentOnAnotherDay_ComparesTheGameDaysOfTheRequestAndNow()
        {
            // 한국 시간 23:59에 보낸다.
            _device = new DateTime(2026, 11, 29, 14, 59, 0, DateTimeKind.Utc);
            GameClock.RequestMark sent = _clock.MarkRequest();
            Assert.That(_clock.SentOnAnotherDay(sent), Is.False);

            _device = _device.AddSeconds(59);
            Assert.That(_clock.SentOnAnotherDay(sent), Is.False, "같은 날");

            _device = _device.AddSeconds(2);
            Assert.That(_clock.SentOnAnotherDay(sent), Is.True, "자정을 넘겼다");
        }

        /// <summary>기기 시계가 서버보다 늦어 기기 날짜는 그대로여도, 게임 일자가 바뀌었으면 다른 날로 보는지 검사합니다.</summary>
        [Test]
        public void SentOnAnotherDay_FollowsTheServerDayWhenTheDeviceClockIsBehind()
        {
            // 기기는 한국 시간 23:54, 서버는 23:59:59.
            _device = new DateTime(2026, 11, 29, 14, 54, 0, DateTimeKind.Utc);
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 23, 59, 59), null);
            GameClock.RequestMark sent = _clock.MarkRequest();

            _device = _device.AddSeconds(2);
            _uptime += TimeSpan.FromSeconds(2);

            Assert.That(GameClock.ToKorea(_device).Date, Is.EqualTo(new DateTime(2026, 11, 29)), "기기 날짜는 그대로다");
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(_clock.SentOnAnotherDay(sent), Is.True);
        }

        [Test]
        public void AfterSync_UsesServerTimeInsteadOfDeviceClock()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 34, 10), "달토끼");

            Assert.That(_clock.Synced, Is.True);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10)), "기기 시계가 하루 늦어도 서버 값을 쓴다");
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(_clock.Nickname, Is.EqualTo("달토끼"));
        }

        [Test]
        public void AfterSync_AddsTimeElapsedSinceTheResponse()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 34, 10), null);

            _uptime += TimeSpan.FromMinutes(10);
            // 기기 시계를 바꿔도 지난 시간은 실행 시간으로만 센다.
            _device = _device.AddDays(5);

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 21, 44, 10)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
        }

        [Test]
        public void AfterSync_CrossingMidnightMovesToday()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 23, 59, 0), null);

            _uptime += TimeSpan.FromMinutes(2);

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 0, 1, 0)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)));

            _uptime += TimeSpan.FromDays(1);
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 2)));
        }

        [Test]
        public void Sync_ReplacesEarlierValuesAndClearsMissingNickname()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 9, 0, 0), "달토끼");
            _uptime += TimeSpan.FromHours(1);

            _clock.Sync(new DateTime(2026, 12, 1, 5, 0, 0), new DateTime(2026, 12, 1, 8, 0, 0), "  ");

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 8, 0, 0)), "앞선 응답 뒤로 지난 시간을 다시 더하지 않는다");
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)), "today의 시각 부분은 버린다");
            Assert.That(_clock.Nickname, Is.Null);
        }

        [Test]
        public void UptimeGoingBackwards_DoesNotRewindTheClock()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 0, 0, 30), null);

            _uptime -= TimeSpan.FromMinutes(1);

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 0, 0, 30)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
        }

        [Test]
        public void ToKorea_AddsNineHours()
        {
            DateTime korea = GameClock.ToKorea(new DateTime(2026, 11, 29, 20, 0, 0, DateTimeKind.Utc));

            Assert.That(korea, Is.EqualTo(new DateTime(2026, 11, 30, 5, 0, 0)));
            Assert.That(korea.Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        [Test]
        public void DaysSince_CountsKoreanCalendarDaysNotTwentyFourHours()
        {
            DateTime today = new DateTime(2026, 11, 30);

            // 한국 시간 29일 23시에 정화했다. 두 시간 뒤여도 달력으로는 어제다.
            Assert.That(GameClock.DaysSince(new DateTime(2026, 11, 29, 14, 0, 0, DateTimeKind.Utc), today), Is.EqualTo(1));
            // 한국 시간 30일 0시 30분에 정화했다. UTC 날짜는 29일이지만 하루 밀리지 않는다.
            Assert.That(GameClock.DaysSince(new DateTime(2026, 11, 29, 15, 30, 0, DateTimeKind.Utc), today), Is.EqualTo(0));
            // 한국 시간 27일 8시 59분. UTC 날짜는 26일이지만 3일 전이다.
            Assert.That(GameClock.DaysSince(new DateTime(2026, 11, 26, 23, 59, 0, DateTimeKind.Utc), today), Is.EqualTo(3));
        }

        [Test]
        public void DaysSince_NeverGoesNegative()
        {
            // 기기 시계가 늦어 마지막 정화가 내일로 보이는 경우.
            Assert.That(GameClock.DaysSince(new DateTime(2026, 11, 30, 16, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 30)),
                Is.EqualTo(0));
        }

        [Test]
        public void RejectsMissingSources()
        {
            Assert.Throws<ArgumentNullException>(() => new GameClock(null, () => TimeSpan.Zero));
            Assert.Throws<ArgumentNullException>(() => new GameClock(() => DateTime.UtcNow, null));
        }

        // ---------- 뒤로 내려갔다 돌아옴 ----------

        /// <summary>한국 시간 2026-11-30 22:00에 서버 값을 받는다.</summary>
        private void SyncAtTenAtNight()
        {
            _device = new DateTime(2026, 11, 30, 13, 0, 0, DateTimeKind.Utc);
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 0), null);
        }

        [Test]
        public void Resume_AddsTheTimeUptimeDidNotCountWhileTheDeviceSlept()
        {
            SyncAtTenAtNight();
            _clock.Suspend();

            // 기기가 잠든 여덟 시간 동안 실행 시간은 멈춰 있었다.
            _device = _device.AddHours(8);
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)), "돌아왔다고 알리기 전에는 내려가던 때에 머문다");

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.FromHours(8)));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)), "자정을 넘긴 만큼 날짜도 넘어간다");

            // 그 뒤로는 다시 실행 시간으로 흐른다.
            _uptime += TimeSpan.FromMinutes(30);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 30, 0)));
        }

        [Test]
        public void Resume_AddsNothingWhenUptimeKeptRunning()
        {
            SyncAtTenAtNight();
            _clock.Suspend();

            // 실행 시간이 멈추지 않는 기기: 두 시계가 같은 만큼 흐른다.
            _device = _device.AddHours(8);
            _uptime += TimeSpan.FromHours(8);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)), "실행 시간만으로 이미 맞다");
        }

        [Test]
        public void Resume_AddsOnlyThePartUptimeMissed()
        {
            SyncAtTenAtNight();
            _clock.Suspend();

            // 여덟 시간 가운데 실행 시간이 센 것은 두 시간뿐이다.
            _device = _device.AddHours(8);
            _uptime += TimeSpan.FromHours(2);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.FromHours(6)));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));
        }

        [Test]
        public void Resume_IgnoresADeviceClockThatWentBackwardsOrJumpedTooFar()
        {
            SyncAtTenAtNight();

            // 뒤에 있는 동안 사용자가 기기 시계를 하루 앞으로 되돌렸다.
            _clock.Suspend();
            _device = _device.AddDays(-1);
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 0, 0)), "뒤로 간 시계로는 고치지 않는다");

            // 이번에는 여드레 뒤로 건너뛰었다(믿는 한도는 이레).
            _device = _device.AddDays(1);
            _clock.Suspend();
            _device = _device.Add(GameClock.MaxResumeCorrection + TimeSpan.FromDays(1));
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 0, 0)), "한도를 넘는 공백은 시계를 바꾼 것으로 본다");

            // 한도 안이면 고친다.
            _clock.Suspend();
            _device = _device.Add(GameClock.MaxResumeCorrection);
            Assert.That(_clock.Resume(), Is.EqualTo(GameClock.MaxResumeCorrection));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 7)));
        }

        [Test]
        public void Resume_IgnoresTinyDifferencesAndCallsWithoutASuspend()
        {
            SyncAtTenAtNight();

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero), "내려간 적이 없으면 할 일이 없다");

            _clock.Suspend();
            _device = _device.AddMilliseconds(400);
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero), "두 시계의 눈금 차이는 고치지 않는다");
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero), "한 번 돌아온 뒤 다시 불러도 더하지 않는다");
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 0, 0)));
        }

        [Test]
        public void Suspend_KeepsTheFirstMomentWhenCalledTwice()
        {
            SyncAtTenAtNight();
            _clock.Suspend();
            _device = _device.AddHours(3);

            // 돌아왔다는 알림 없이 한 번 더 내려갔다고 알린다. 처음 내려간 때부터 센다.
            _clock.Suspend();
            _device = _device.AddHours(2);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.FromHours(5)));
        }

        [Test]
        public void Resume_DoesNothingBeforeTheServerTimeArrives()
        {
            _clock.Suspend();
            _device = _device.AddHours(8);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_clock.Now, Is.EqualTo(GameClock.ToKorea(_device)), "받기 전에는 기기 시각을 그대로 쓴다");

            // 그 뒤에 서버 값을 받아도 앞의 공백이 더해지지 않는다.
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 0), null);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 0, 0)));
        }

        [Test]
        public void Sync_ReplacesTheResumeCorrection()
        {
            SyncAtTenAtNight();
            _clock.Suspend();
            _device = _device.AddHours(8);
            _clock.Resume();
            Assume.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));

            // 서버가 알려 준 시각이 기준이 된다. 앞서 더한 여덟 시간을 또 더하지 않는다.
            _clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 5), null);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 5)));
            Assert.That(_clock.DeviceOffsetDays, Is.Zero, "처음 받을 때의 날짜 차이는 그대로다");
        }

        [Test]
        public void Sync_WhileSuspended_RestartsTheGapFromThatAnswer()
        {
            SyncAtTenAtNight();
            _clock.Suspend();

            // 실행 시간이 멈춘 채 여덟 시간이 지난 뒤, 내려가기 전에 보낸 요청의 답이 온다. 그 답에 여덟 시간이 이미 들어 있다.
            _device = _device.AddHours(8);
            _clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 0), null);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero), "답을 받은 뒤로 흐른 시간이 없다");
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)), "여덟 시간을 또 더하지 않는다");
        }

        [Test]
        public void Sync_WhileSuspended_StillAddsTheSleepAfterThatAnswer()
        {
            SyncAtTenAtNight();
            _clock.Suspend();
            _device = _device.AddHours(8);
            _clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 0), null);

            // 답을 받은 뒤에도 두 시간을 더 잠들어 있었다. 그 두 시간만 더한다.
            _device = _device.AddHours(2);

            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.FromHours(2)));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 8, 0, 0)));
        }

        [Test]
        public void Sync_SkipsAnAnswerThatWaitedWhileTheDeviceSlept_BeforeResume()
        {
            SyncAtTenAtNight();
            // 밤 10시에 요청을 보내고 곧바로 내려갔다. 서버는 10시에 답을 만들었지만 기기가 잠들어 처리하지 못했다.
            GameClock.RequestMark requested = _clock.MarkRequest();
            _clock.Suspend();
            _device = _device.AddHours(8);

            // 깨어나 돌아왔다는 알림보다 먼저, 묵은 답(10시)이 처리된다.
            bool synced = _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 1), "묵은답", requested);

            Assert.That(synced, Is.False);
            Assert.That(_clock.Nickname, Is.Null, "묵은 답으로는 아무것도 바꾸지 않는다");
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.FromHours(8)), "복귀 보정이 그대로 일한다");
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));
            Assert.That(_clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)));
        }

        [Test]
        public void Sync_SkipsAnAnswerThatWaitedWhileTheDeviceSlept_AfterResume()
        {
            SyncAtTenAtNight();
            GameClock.RequestMark requested = _clock.MarkRequest();
            _clock.Suspend();
            _device = _device.AddHours(8);
            _clock.Resume();

            // 돌아온 뒤에 묵은 답이 처리돼도 방금 더한 여덟 시간을 지우지 않는다.
            _uptime += TimeSpan.FromSeconds(2);
            _device = _device.AddSeconds(2);
            Assert.That(_clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 1), null, requested), Is.False);

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 2)));
        }

        [Test]
        public void Sync_SkipsAnAnswerThatCrossedASuspend_EvenWhenUptimeKeptRunning()
        {
            SyncAtTenAtNight();
            GameClock.RequestMark requested = _clock.MarkRequest();
            _uptime += TimeSpan.FromSeconds(1);
            _device = _device.AddSeconds(1);
            _clock.Suspend();

            // 뒤에 있던 여덟 시간 동안 실행 시간도 함께 흘렀다. 두 시계의 차이로는 묵은 답을 가릴 수 없다.
            _uptime += TimeSpan.FromHours(8);
            _device = _device.AddHours(8);
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assume.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 1)));

            Assert.That(_clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 0), null, requested), Is.False);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 1)), "이미 흐른 시계를 전날 밤으로 되돌리지 않는다");

            // 돌아온 뒤에 새로 보낸 요청의 답은 받는다.
            requested = _clock.MarkRequest();
            _uptime += TimeSpan.FromSeconds(1);
            _device = _device.AddSeconds(1);
            Assert.That(_clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 3), null, requested), Is.True);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 3)));
        }

        [Test]
        public void Sync_AcceptsAnAnswerToARequestSentRightAfterResume_WhenUptimeDidNotMove()
        {
            SyncAtTenAtNight();
            _clock.Suspend();
            _device = _device.AddHours(8);
            _clock.Resume();

            // 실행 시간이 멈춘 채 돌아와, 새 요청의 실행 시간이 내려갈 때와 같다. 그래도 돌아온 뒤에 보낸 요청이다.
            GameClock.RequestMark requested = _clock.MarkRequest();

            Assert.That(_clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 0), null, requested), Is.True);
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));
        }

        [Test]
        public void Sync_AcceptsAnAnswerToARequestSentWhileInTheBackground()
        {
            SyncAtTenAtNight();
            _clock.Suspend();

            // 뒤에서도 앱이 돌아 요청을 새로 보냈다. 내려간 뒤에 보낸 요청이라 그 답은 받는다.
            _uptime += TimeSpan.FromMinutes(5);
            _device = _device.AddMinutes(5);
            GameClock.RequestMark requested = _clock.MarkRequest();
            _uptime += TimeSpan.FromSeconds(1);
            _device = _device.AddSeconds(1);

            Assert.That(_clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 5, 1), null, requested), Is.True);
            Assert.That(_clock.Resume(), Is.EqualTo(TimeSpan.Zero));
            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 5, 1)));
        }

        [Test]
        public void Sync_SkipsAStaleFirstAnswerAndKeepsUsingTheDeviceClock()
        {
            GameClock.RequestMark requested = _clock.MarkRequest();
            _device = _device.AddHours(8);

            Assert.That(_clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null, requested), Is.False);

            Assert.That(_clock.Synced, Is.False);
            Assert.That(_clock.Now, Is.EqualTo(GameClock.ToKorea(_device)));
            Assert.That(_clock.DeviceOffsetDays, Is.Zero, "처음 받을 때의 날짜 차이를 묵은 답으로 적지 않는다");
        }

        [Test]
        public void Sync_AcceptsAnAnswerWhenUptimeRanForTheWholeRequest()
        {
            GameClock.RequestMark requested = _clock.MarkRequest();
            // 응답을 기다린 3초 동안 두 시계가 함께 흘렀다. 눈금 차이(1초 미만)는 묵은 답으로 보지 않는다.
            _uptime += TimeSpan.FromSeconds(3);
            _device = _device.AddSeconds(3.5);

            Assert.That(_clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 22, 0, 0), "달토끼", requested), Is.True);

            Assert.That(_clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 22, 0, 0)));
            Assert.That(_clock.Nickname, Is.EqualTo("달토끼"));

            // 기기 시계를 뒤로 돌린 동안의 요청도 받는다. 묵었는지는 기기 시계가 더 흐른 것으로만 본다.
            requested = _clock.MarkRequest();
            _device = _device.AddDays(-2);
            Assert.That(_clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 23, 0, 0), null, requested), Is.True);
        }
    }
}
