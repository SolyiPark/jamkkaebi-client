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
    }
}
