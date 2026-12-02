using System;

namespace Jamkkaebi.Scripts.Gameplay.Data
{
    /// <summary>
    /// 게임의 날짜·시각(한국 시간)과 서버가 알려 준 내 닉네임. 셸이 하나를 만들어 앱이 켜져 있는 동안 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 값을 받기 전과 모의 모드에서는 기기 시계의 한국 시간을 쓴다.</item>
    /// <item>서버 시각은 받은 순간의 값이다. 받은 때의 실행 시간을 함께 적어 두고, 읽을 때 그 뒤로 지난 시간을 더한다.
    /// 자정을 넘기면 날짜도 함께 넘어간다.</item>
    /// <item>돌려주는 값은 모두 한국 시간이고 <see cref="DateTimeKind.Unspecified"/>다. UTC로 바꾸지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class GameClock
    {
        /// <summary>한국 시간과 UTC의 차이. 서버의 날짜가 한국 자정에 바뀐다.</summary>
        public static readonly TimeSpan KoreaOffset = TimeSpan.FromHours(9);

        /// <summary>
        /// 돌아올 때 믿는 가장 긴 공백. 뒤에 있던 동안 기기 시계가 실행 시간보다 이보다 더 많이 흘렀으면
        /// 사용자가 시계를 바꾼 것으로 보고 보정하지 않는다. 서버 값을 다시 받으면 어차피 바로잡힌다.
        /// </summary>
        public static readonly TimeSpan MaxResumeCorrection = TimeSpan.FromDays(7);

        /// <summary>이보다 작은 차이는 두 시계의 눈금 차이로 보고 보정하지 않는다.</summary>
        public static readonly TimeSpan MinResumeCorrection = TimeSpan.FromSeconds(1);

        private readonly Func<DateTime> _utcNow;
        private readonly Func<TimeSpan> _uptime;
        private DateTime _serverToday;
        private DateTime _serverNow;
        private TimeSpan _syncedAt;
        // 앱이 뒤로 내려갈 때의 기기 시계와 실행 시간. 돌아올 때 둘이 흐른 양을 견준다.
        private DateTime _suspendedUtc;
        private TimeSpan _suspendedUptime;
        private bool _suspended;
        // 뒤로 내려간 횟수. 요청을 보낼 때의 값과 다르면 그 요청 뒤에 내려간 적이 있어, 응답이 언제 만든 것인지 믿을 수 없다.
        private int _suspendCount;
        // 뒤에 있던 동안 실행 시간이 세지 못한 시간. 서버 값을 다시 받으면 0으로 돌아간다.
        private TimeSpan _lostWhileSuspended;

        /// <summary>서버의 날짜·시각을 받은 적이 있는지.</summary>
        public bool Synced { get; private set; }

        /// <summary>서버가 알려 준 내 닉네임. 받은 적이 없거나 서버에 없으면 null.</summary>
        public string Nickname { get; private set; }

        /// <summary>지금의 한국 시각.</summary>
        public DateTime Now => Synced ? _serverNow + Elapsed() : ToKorea(_utcNow());

        /// <summary>오늘의 한국 달력 날짜(자정).</summary>
        public DateTime Today
        {
            get
            {
                DateTime now = Now;
                // 서버의 today를 기준으로 두고, 받은 뒤 넘긴 자정 수만큼 민다.
                return Synced ? _serverToday.AddDays((now.Date - _serverNow.Date).Days) : now.Date;
            }
        }

        /// <summary>
        /// 서버 값을 처음 받은 순간에 서버의 오늘이 기기 시계의 오늘보다 며칠 앞서 있었는지. 기기 시계가 앞서 있었으면 음수이고,
        /// 받은 적이 없으면 0이다. 서버 값을 받기 전에 기기 날짜로 적어 둔 것을 이만큼 옮겨 고쳐 적는다.
        /// 처음 받은 순간의 값을 적어 두고 그 뒤의 응답으로는 바꾸지 않는다. 그 뒤에 기기 시계를 바로잡으면 지금의 차이는 0이 되어,
        /// 앞서 적어 둔 날짜를 고칠 수 없다.
        /// </summary>
        public int DeviceOffsetDays { get; private set; }

        /// <param name="utcNow">기기 시계(UTC). 서버 값을 받기 전에 쓴다.</param>
        /// <param name="uptime">앱이 켜진 뒤 지난 실행 시간. 기기 시계를 바꿔도 변하지 않는 값이어야 한다.</param>
        /// <exception cref="ArgumentNullException">utcNow나 uptime이 null인 경우.</exception>
        public GameClock(Func<DateTime> utcNow, Func<TimeSpan> uptime)
        {
            _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
            _uptime = uptime ?? throw new ArgumentNullException(nameof(uptime));
        }

        /// <summary>
        /// 요청을 보내기 직전의 기기 시계와 실행 시간, 게임 일자. 그 요청의 응답으로 <see cref="Sync"/>를 부를 때 함께 넘긴다.
        /// </summary>
        public readonly struct RequestMark
        {
            internal readonly DateTime Utc;
            internal readonly TimeSpan Uptime;
            internal readonly int SuspendCount;
            internal readonly DateTime Today;

            internal RequestMark(DateTime utc, TimeSpan uptime, int suspendCount, DateTime today)
            {
                Today = today;
                Utc = utc;
                Uptime = uptime;
                SuspendCount = suspendCount;
            }
        }

        /// <summary>서버에 시각을 묻는 요청을 실제로 내보내기 직전에 부른다. 인증을 갱신하고 다시 보내면 그때 다시 부른다.</summary>
        public RequestMark MarkRequest() => new RequestMark(_utcNow(), _uptime(), _suspendCount, Today);

        /// <summary>
        /// 그 요청을 보낸 때의 게임 일자(<see cref="Today"/>)와 지금의 게임 일자가 다른지. 날짜에 따라 달라지는 응답 값이 어제 기준일 수 있는지 가릴 때 쓴다.
        /// </summary>
        /// <remarks>
        /// 기기 날짜가 아니라 게임 일자로 견준다. 기기 시계가 서버와 몇 분 어긋나 있으면 게임 일자가 바뀌어도 기기 날짜는 그대로일 수 있다.
        /// 요청을 보낸 뒤 서버 시각으로 처음 맞추면서 게임 일자가 기기 날짜에서 서버 날짜로 옮겨 간 경우에도 true다(다시 확인하는 쪽으로 틀린다).
        /// </remarks>
        /// <param name="requested">요청을 보낼 때 <see cref="MarkRequest"/>로 받은 값.</param>
        public bool SentOnAnotherDay(RequestMark requested) => requested.Today != Today;

        /// <summary>서버가 방금 알려 준 날짜와 시각으로 맞춘다. 닉네임도 그 응답의 값으로 바꾼다.</summary>
        /// <remarks>
        /// 서버의 시각은 응답을 만든 순간의 값이고, 받아서 처리하는 순간의 값이 아니다. 요청을 보낸 뒤 기기가 잠들어
        /// 응답이 한참 뒤에 처리되면 그 값은 이미 지난 시각이다. 언제 만든 응답인지 알 수 없으므로 다음 두 경우에는 맞추지 않는다.
        /// <list type="bullet">
        /// <item>요청을 보낸 뒤에 앱이 뒤로 내려간 적이 있다(<see cref="Suspend"/>). 실행 시간이 뒤에서도 흐르는 기기에서는
        /// 두 시계가 같은 만큼 흘러 아래 검사로는 가려지지 않는다.</item>
        /// <item>요청을 보낸 때부터 지금까지 실행 시간이 세지 못한 시간이 있다(내려간다는 알림 없이 잠든 경우).</item>
        /// </list>
        /// 맞추지 않으면 앞서 맞춘 값과 복귀 보정(또는 기기 시계)이 그대로 쓰인다. 부른 쪽이 새로 물어 다시 맞춘다.
        /// </remarks>
        /// <param name="today">서버의 오늘(한국 달력 날짜). 시각 부분은 버린다.</param>
        /// <param name="now">서버의 지금(한국 시간).</param>
        /// <param name="nickname">서버가 알려 준 닉네임. 없으면 null.</param>
        /// <param name="requested">이 응답의 요청을 보낼 때 <see cref="MarkRequest"/>로 받은 값. 없으면 방금 만든 응답으로 믿는다.</param>
        /// <returns>맞췄으면 true. 요청을 보낸 뒤에 뒤로 내려갔거나 실행 시간이 멈춘 구간이 있어 맞추지 않았으면 false.</returns>
        public bool Sync(DateTime today, DateTime now, string nickname, RequestMark? requested = null)
        {
            if (requested.HasValue)
            {
                if (_suspendCount != requested.Value.SuspendCount) return false;
                TimeSpan deviceElapsed = _utcNow() - requested.Value.Utc;
                TimeSpan uptimeElapsed = _uptime() - requested.Value.Uptime;
                if (deviceElapsed - uptimeElapsed >= MinResumeCorrection) return false;
            }

            _serverToday = DateTime.SpecifyKind(today.Date, DateTimeKind.Unspecified);
            _serverNow = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
            _syncedAt = _uptime();
            // 방금 받은 서버 시각이 기준이다. 앞서 더해 둔 보정은 이 값에 이미 들어 있다.
            _lostWhileSuspended = TimeSpan.Zero;
            // 뒤에 내려가 있는 동안 받은 값이면(실행 시간이 멈추지 않아 뒤에서 주고받음) 내려간 때부터 지금까지가 이 값에 들어 있다.
            // 돌아올 때 그 공백을 또 더하지 않도록, 견줄 기준을 지금으로 다시 잡는다.
            if (_suspended)
            {
                _suspendedUtc = _utcNow();
                _suspendedUptime = _syncedAt;
            }
            // 처음 받을 때만 적는다. 서버 응답마다 다시 맞추므로, 기기 시계를 바로잡은 뒤의 응답이 이 값을 0으로 덮으면
            // 처음 받기 전에 기기 날짜로 적어 둔 것을 고칠 차이를 잃는다. 받은 뒤에는 기기 날짜로 적는 것이 없어 다시 셀 일이 없다.
            if (!Synced) DeviceOffsetDays = (_serverToday - ToKorea(_utcNow()).Date).Days;
            Synced = true;
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname;
            return true;
        }

        /// <summary>
        /// 닉네임만 바꾼다. 날짜와 시각은 건드리지 않는다. 셸이 서버 세션의 지금 계정이 바뀔 때 불러,
        /// 대사가 부르는 이름과 화면의 닉네임이 같은 값을 보게 한다.
        /// </summary>
        /// <param name="nickname">닉네임. 비어 있으면 없는 것으로 둔다.</param>
        public void SetNickname(string nickname) => Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname;

        /// <summary>
        /// 앱이 뒤로 내려갈 때 부른다. 그 순간의 기기 시계와 실행 시간을 적어 둔다.
        /// 이미 적어 둔 것이 있으면(돌아오는 알림 없이 다시 내려감) 처음 것을 그대로 둔다.
        /// </summary>
        public void Suspend()
        {
            if (_suspended) return;
            _suspendedUtc = _utcNow();
            _suspendedUptime = _uptime();
            _suspended = true;
            _suspendCount++;
        }

        /// <summary>
        /// 앱이 돌아올 때 부른다. 뒤에 있던 동안 기기 시계가 실행 시간보다 더 많이 흘렀으면, 그 차이만큼을 지난 시간에 더한다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>서버 시각을 받은 뒤의 시계는 실행 시간만으로 흐른다. 기기가 잠든 동안 실행 시간이 멈추는 기기에서는
        /// 돌아온 뒤에도 내려가던 때의 시각에 머물러, 다음 서버 응답이 올 때까지 날짜가 뒤처진다.</item>
        /// <item>실행 시간이 멈추지 않는 기기에서는 두 시계가 같은 만큼 흘러 보정이 0이다.</item>
        /// <item>기기 시계가 뒤로 갔거나 차이가 <see cref="MaxResumeCorrection"/>을 넘으면 사용자가 시계를 바꾼 것으로 보고 보정하지 않는다.</item>
        /// <item>서버 값을 받은 적이 없으면 시계가 기기 시각을 그대로 쓰므로 할 일이 없다.</item>
        /// </list>
        /// </remarks>
        /// <returns>더한 시간. 보정하지 않았으면 0.</returns>
        public TimeSpan Resume()
        {
            if (!_suspended) return TimeSpan.Zero;
            _suspended = false;
            if (!Synced) return TimeSpan.Zero;

            TimeSpan deviceElapsed = _utcNow() - _suspendedUtc;
            TimeSpan uptimeElapsed = _uptime() - _suspendedUptime;
            if (deviceElapsed < TimeSpan.Zero || uptimeElapsed < TimeSpan.Zero) return TimeSpan.Zero;

            TimeSpan lost = deviceElapsed - uptimeElapsed;
            if (lost < MinResumeCorrection || lost > MaxResumeCorrection) return TimeSpan.Zero;
            _lostWhileSuspended += lost;
            return lost;
        }

        /// <summary>UTC 시각을 한국 시간으로 바꾼다. 기기 현지 시각이면 UTC로 바꾼 뒤 옮긴다.</summary>
        /// <returns>한국 시간. <see cref="DateTimeKind.Unspecified"/>다.</returns>
        public static DateTime ToKorea(DateTime utc)
        {
            if (utc.Kind == DateTimeKind.Local) utc = utc.ToUniversalTime();
            return DateTime.SpecifyKind(utc + KoreaOffset, DateTimeKind.Unspecified);
        }

        /// <summary>
        /// 그 시각부터 오늘까지 지난 날 수. 24시간 단위가 아니라 한국 달력 날짜끼리 뺀다(어젯밤 11시와 오늘 새벽 1시는 1일 차이).
        /// </summary>
        /// <param name="utc">지난 시각(UTC).</param>
        /// <param name="today">오늘의 한국 달력 날짜. <see cref="Today"/>를 넘긴다.</param>
        /// <returns>지난 날 수. 그 시각이 오늘보다 뒤면 0.</returns>
        public static int DaysSince(DateTime utc, DateTime today)
        {
            int days = (today.Date - ToKorea(utc).Date).Days;
            return days < 0 ? 0 : days;
        }

        private TimeSpan Elapsed()
        {
            TimeSpan elapsed = _uptime() - _syncedAt + _lostWhileSuspended;
            return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        }
    }
}
