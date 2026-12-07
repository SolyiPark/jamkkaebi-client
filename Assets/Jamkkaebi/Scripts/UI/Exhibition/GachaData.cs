using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>상자 팝업의 선택지 말고 따로 놓는 버튼이 하는 일.</summary>
    public enum GachaFooter
    {
        None = 0,
        /// <summary>구매 확인을 그만두고 선택지로 돌아간다.</summary>
        Back = 1,
        /// <summary>팝업을 닫고 작업대 탭으로 간다.</summary>
        GoToWorkbench = 2,
        /// <summary>결과를 받지 못한 요청을 잊는다.</summary>
        ForgetPending = 3
    }

    /// <summary>상자 팝업의 선택지 하나(상자 경로 하나).</summary>
    public sealed class GachaOption
    {
        public BoxSource Source { get; }
        /// <summary>버튼 위에 쓰는 이름. 없으면 빈 글.</summary>
        public string Title { get; }
        /// <summary>열 수 없는 이유나 가격 같은 덧붙임. 없으면 빈 글.</summary>
        public string Caption { get; }
        public string ButtonLabel { get; }
        public bool Enabled { get; }
        /// <summary>누르면 바로 열지 않고 한 번 더 묻는지(재화를 쓰는 구매).</summary>
        public bool NeedsConfirm { get; }
        /// <summary>
        /// 그림 선택지 아래 알약에 쓰는 값(선물 상자 하나는 "1", 구매는 가격). 선물은 선물 그림, 구매는 하트와 함께 그린다.
        /// 모르면(가격을 모름) 빈 글이고 숫자를 비운다.
        /// </summary>
        public string Cost { get; }
        /// <summary>
        /// 열 수 없을 때 그림 선택지를 누르면 위에 잠깐 띄우는 이유(정성이 부족해요 등). 열 수 있거나 이유가 없으면 빈 글.
        /// </summary>
        public string Reason { get; }

        public GachaOption(BoxSource source, string title, string caption, string buttonLabel, bool enabled, bool needsConfirm = false,
            string cost = null, string reason = null)
        {
            Source = source;
            Title = title ?? "";
            Caption = caption ?? "";
            ButtonLabel = buttonLabel ?? "";
            Enabled = enabled;
            NeedsConfirm = needsConfirm;
            Cost = cost ?? "";
            Reason = enabled ? "" : reason ?? "";
        }
    }

    /// <summary>상자 팝업이 그리는 값. 문장까지 정해져 있고 팝업은 그대로 그린다.</summary>
    public sealed class GachaData
    {
        /// <summary>제목 띠의 글.</summary>
        public string Title { get; }
        /// <summary>안내 문장. 여러 줄일 수 있다. 없으면 빈 글.</summary>
        public string Notice { get; }
        public IReadOnlyList<GachaOption> Options { get; }
        public GachaFooter Footer { get; }
        public string FooterLabel { get; }
        /// <summary>
        /// 선택지를 시안(HomeGachaPopup_integrated.psd)의 그림 버튼(선물·카트 그림, 이름, 값 알약)으로 그리는지.
        /// false면 공용 팝업 버튼으로 그린다(구매 확인, 결과 확인 등).
        /// </summary>
        public bool Choices { get; }
        /// <summary>제목 띠 왼쪽 위 알약의 열 수 있는 선물 상자 수. 모르거나 그리지 않으면 null.</summary>
        public int? Gifts { get; }
        /// <summary>제목 띠 왼쪽 아래 알약의 가진 정성. 모르거나 그리지 않으면 null.</summary>
        public int? Jeongseong { get; }
        /// <summary>안내 아래에 크게 쓰는 다음 무료 상자까지 남은 시간("05:13"). 없으면 빈 글.</summary>
        public string Countdown { get; }

        public GachaData(string title, string notice, IReadOnlyList<GachaOption> options, GachaFooter footer = GachaFooter.None,
            string footerLabel = null, bool choices = false, int? gifts = null, int? jeongseong = null, string countdown = null)
        {
            Title = title ?? "";
            Notice = notice ?? "";
            Options = options ?? Array.Empty<GachaOption>();
            Footer = footer;
            FooterLabel = footerLabel ?? "";
            Choices = choices;
            Gifts = choices ? gifts : null;
            Jeongseong = choices ? jeongseong : null;
            Countdown = countdown ?? "";
        }
    }

    /// <summary>
    /// 상자를 연 뒤 「도깨비 발견!」 화면(<see cref="GachaReveal"/>)이 그리는 값. 새 도깨비는 정화하기 전이라 정체 모를 실루엣·별칭과
    /// 「유물 정화하러 가기」를, 이미 가진 도깨비는 작업대에서 보이는 모습·이름과 가진 정성(바꿔 받은 만큼 세어 올린다)을 보인다
    /// (시안 HomeGacha.psd).
    /// </summary>
    public sealed class GachaRevealData
    {
        /// <summary>뽑은 유물 번호. 도깨비 그림을 찾고 정화하러 갈 때 쓴다.</summary>
        public int RelicId { get; }
        /// <summary>유물 카탈로그에서 찾았는지. 모르면 시대 칩을 그리지 않는다.</summary>
        public bool Known { get; }
        /// <summary>이미 가진 도깨비라 정성으로 바뀌었는지. false면 새 도깨비다.</summary>
        public bool Duplicate { get; }
        /// <summary>시대 칩의 글. 모르면 빈 글.</summary>
        public string EraName { get; }
        /// <summary>
        /// 새 도깨비는 유물 별칭("조선, 참새를 올려다보는 눈")이다. 이미 가진 도깨비는 작업대에서 보이는 이름이다: 최초 정화 중이면 기억을
        /// 되찾기 전까지 별칭, 되찾은 뒤 "○○의 도깨비", 최초 정화를 마쳤으면 정령 이름(<see cref="GachaDataBuilder.DuplicateName"/>).
        /// 작업대를 모르면 별칭이다.
        /// </summary>
        public string Name { get; }
        /// <summary>바꿔 받은 정성("+N"으로 떠오른다). 새 도깨비면 0.</summary>
        public int Gained { get; }
        /// <summary>
        /// 가진 정성을 세어 올릴 처음 값(받기 전)과 끝 값(지금 가진 정성). 새 도깨비이거나 가진 정성을 모르면 null이고 정성 칩을 그리지 않는다.
        /// </summary>
        public (int From, int To)? Balance { get; }
        /// <summary>
        /// 도깨비를 그릴 모습. 새 도깨비는 늘 실루엣이다(작업대에 막 올라 봉인 해제 전). 이미 가진 도깨비는 작업대의 지금 모습을 따른다:
        /// 최초 정화 중이면 공개 단계의 모습, 최초 정화를 마쳤으면 원래 색(선명도와 상관없이)이다(<see cref="GachaDataBuilder.DuplicateLook"/>).
        /// </summary>
        public DokkaebiLook Look { get; }

        /// <param name="look">이미 가진 도깨비의 모습. 새 도깨비면 무시하고 실루엣으로 둔다. 모르면 기본값(실루엣)이라 정체를 미리 드러내지 않는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">gained가 음수이거나, balance의 처음 값이 음수이거나 끝 값이 처음 값보다 작은 경우.</exception>
        public GachaRevealData(int relicId, bool known, bool duplicate, string eraName, string name, int gained = 0,
            (int From, int To)? balance = null, DokkaebiLook look = DokkaebiLook.Silhouette)
        {
            if (gained < 0) throw new ArgumentOutOfRangeException(nameof(gained));
            if (balance is { } range && (range.From < 0 || range.To < range.From))
                throw new ArgumentOutOfRangeException(nameof(balance), "가진 정성은 0 이상이고 줄지 않아야 합니다.");
            RelicId = relicId;
            Known = known;
            Duplicate = duplicate;
            EraName = eraName ?? "";
            Name = name ?? "";
            Gained = gained;
            Balance = balance;
            Look = duplicate ? look : DokkaebiLook.Silhouette;
        }

        /// <summary>떠오르는 받은 정성("+5"). 받은 것이 없으면 빈 글.</summary>
        public string GainedText => Gained > 0 ? "+" + GachaDataBuilder.Amount(Gained) : "";
    }

    /// <summary>
    /// 상자 창구의 상태를 홈 상자 아이콘과 상자 팝업의 문장으로 바꾼다. 열 수 있는지는 서버가 준 상태를 따르고, 가진 정성을 알면
    /// 가격보다 적을 때 구매를 잠근다(누르면 「정성이 부족해요」). 정성을 모르면 서버가 정하게 둔다.
    /// </summary>
    /// <remarks>
    /// 무료 상자가 있으면 아이콘을 누르자마자 연다(<see cref="OpensFreeDirectly"/>). 그래서 팝업의 선택지는 선물 열기와 상자 구매 두 가지다.
    /// 무료 상자가 없으면 아이콘 아래와 팝업 안내 아래에 다음 무료 상자까지 남은 시간을 띄운다(<see cref="FreeRemaining"/>).
    /// </remarks>
    public static class GachaDataBuilder
    {
        public const string Title = "유물 뽑기";
        public const string FreeTitle = "무료 상자";
        public const string GiftTitle = "선물 상자";
        public const string PurchaseTitle = "상자 구매";
        /// <summary>그림 선택지의 이름(시안 「선물 열기」·「상자 구매」). 그림이 있으면 글자 대신 그림으로 쓴다.</summary>
        public const string GiftChoice = "선물 열기";
        public const string PurchaseChoice = "상자 구매";
        /// <summary>남은 시간 위의 안내(시안 「다음 무료 상자까지」).</summary>
        public const string NextFreeLabel = "다음 무료 상자까지";
        public const string OpenLabel = "열기";
        public const string BuyLabel = "구매";
        public const string CheckLabel = "결과 확인";
        public const string Loading = "상자를 살펴보는 중…";
        public const string Opening = "상자를 여는 중…";
        public const string Unknown = "상자 상태를 불러오지 못했어요.\n선물 상자는 눌러서 열어 볼 수 있어요.";
        public const string PriceUnknown = "가격을 확인하지 못했어요";
        public const string WorkbenchFull = "작업대가 가득 찼어요.\n정화를 먼저 마쳐 주세요.";
        public const string Pending = "결과를 받지 못한 상자가 있어요.\n같은 상자의 결과를 다시 확인해요.";
        public const string FreeUsed = "오늘의 무료 상자는 이미 열었어요.";
        public const string FreeReady = "무료 상자가 생겼어요.\n창을 닫고 상자 아이콘을 눌러 열어요.";
        public const string GiftReady = "받은 선물이 있어요";
        public const string GiftNone = "받은 선물이 없어요";
        public const string PurchaseClosed = "지금은 살 수 없어요";
        // 잠긴 그림 선택지를 누르면 띄우는 이유.
        public const string NotEnoughJeongseong = "정성이 부족해요";
        public const string LimitReached = "오늘은 더 살 수 없어요";
        public const string WorkbenchFullReason = "작업대가 가득 찼어요";
        public const string WaitReason = "잠시 기다려 주세요";
        public const string GoToWorkbenchLabel = "작업대로";
        public const string ForgetLabel = "넘기기";
        public const string BackLabel = "그만두기";
        // 「도깨비 발견!」 화면(시안 HomeGacha.psd).
        public const string RevealTitle = "도깨비 발견!";
        /// <summary>닫힌 상자가 누르기를 기다리는 동안의 안내.</summary>
        public const string RevealTapHint = "터치하세요";
        /// <summary>상자가 열리는 연출 동안의 안내. 누르면 결과로 건너뛴다.</summary>
        public const string RevealHint = "터치하면 바로 넘어가요";
        public const string RevealNote = "중복 도깨비는 정성으로 전환돼요";
        public const string CloseLabel = "닫기";
        public const string PurifyLabel = "유물 정화하러 가기";
        public const string UnknownSpirit = "알 수 없는 도깨비";

        /// <summary>
        /// 아이콘을 눌렀을 때 팝업 없이 무료 상자를 바로 열지. 상태를 알고(묻는 중이 아니고), 무료 상자가 있고,
        /// 작업대에 자리가 있고, 여는 중이거나 결과를 받지 못한 요청이 없을 때만 연다.
        /// </summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="loading">상태를 묻는 중인지.</param>
        /// <param name="opening">상자를 여는 중인지.</param>
        /// <param name="hasPending">결과를 받지 못한 요청이 있는지(있으면 그 요청을 먼저 확인해야 한다).</param>
        public static bool OpensFreeDirectly(BoxStatus status, bool loading, bool opening, bool hasPending) =>
            status != null && !loading && !opening && !hasPending && status.FreeAvailable && !status.WorkbenchFull;

        /// <summary>
        /// 팝업의 선택지(선물 상자·상자 구매). 결과를 받지 못한 요청이 있으면 그 요청을 다시 확인하는 버튼만 낸다.
        /// </summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="loading">상태를 묻는 중인지.</param>
        /// <param name="opening">상자를 여는 중인지.</param>
        /// <param name="hasPending">결과를 받지 못한 요청이 있는지.</param>
        /// <param name="pendingSource">그 요청의 경로.</param>
        /// <param name="nowUtc">지금(UTC). 다음 무료 시각을 "오늘"로 적을지 가른다.</param>
        /// <param name="error">방금 실패한 이유. 없으면 null.</param>
        /// <param name="jeongseong">가진 정성. 제목 띠의 알약에 쓴다. 모르면 null이고 그 알약을 그리지 않는다.</param>
        public static GachaData List(BoxStatus status, bool loading, bool opening, bool hasPending, BoxSource pendingSource,
            DateTime nowUtc, string error = null, int? jeongseong = null)
        {
            if (hasPending)
            {
                // 여는 중이면 그 상자 이름을 띠에 두고 기다린다. 무료 상자를 바로 열었을 때도 이 모습이다.
                if (opening) return new GachaData(TitleOf(pendingSource), Opening, Array.Empty<GachaOption>());
                var check = new[] { new GachaOption(pendingSource, "", "", CheckLabel, true) };
                return new GachaData(TitleOf(pendingSource), Join(error, Pending), check, GachaFooter.ForgetPending, ForgetLabel);
            }

            if (status == null)
            {
                // 모르는 동안에도 선물은 서버가 정하게 눌러 볼 수 있게 둔다. 묻는 중과 여는 중에만 잠근다.
                // 구매는 재화를 쓰므로 가격을 알기 전에는 열지 않는다.
                bool enabled = !loading && !opening;
                string notice = opening ? Opening : loading ? Loading : Join(error, Unknown);
                return new GachaData(Title, notice, new[]
                {
                    new GachaOption(BoxSource.Gift, GiftChoice, "", OpenLabel, enabled, cost: GiftCost, reason: WaitReason),
                    new GachaOption(BoxSource.Purchase, PurchaseChoice, loading ? "" : PriceUnknown, BuyLabel, false, true,
                        reason: loading || opening ? WaitReason : PriceUnknown)
                }, choices: true, jeongseong: jeongseong);
            }

            // 다시 묻는 중에는 가진 값이 옛것일 수 있어 새 열기를 잠근다.
            bool open = !loading && !opening && !status.WorkbenchFull;
            // 잠긴 까닭: 묻는 중·여는 중이면 기다리라고, 작업대가 가득 찼으면 그것을 먼저 알린다.
            string blocked = loading || opening ? WaitReason : status.WorkbenchFull ? WorkbenchFullReason : null;
            bool shortOfJeongseong = jeongseong is int balance && status.PurchasePrice is int price && balance < price;
            string purchaseReason = blocked
                ?? (!status.PurchasePrice.HasValue ? PurchaseClosed
                    : status.PurchaseLimitReached ? LimitReached
                    : shortOfJeongseong ? NotEnoughJeongseong : null);
            var options = new[]
            {
                new GachaOption(BoxSource.Gift, GiftChoice, status.GiftAvailable ? GiftReady : GiftNone, OpenLabel,
                    open && status.GiftAvailable, cost: GiftCost, reason: blocked ?? GiftNone),
                new GachaOption(BoxSource.Purchase, PurchaseChoice, PurchaseCaption(status), BuyLabel,
                    open && status.PurchasePrice.HasValue && !status.PurchaseLimitReached && !shortOfJeongseong, true,
                    status.PurchasePrice.HasValue ? Amount(status.PurchasePrice.Value) : "", purchaseReason)
            };
            // 선물 상자는 받은 날에만 하나 열 수 있어 서버는 있는지만 알린다. 그래서 1 아니면 0이다.
            int gifts = status.GiftAvailable ? 1 : 0;
            GachaData Choices(string notice, GachaFooter footer = GachaFooter.None, string footerLabel = null,
                string countdown = null) =>
                new GachaData(Title, notice, options, footer, footerLabel, true, gifts, jeongseong, countdown);
            if (opening) return Choices(Opening);
            if (status.WorkbenchFull) return Choices(Join(error, WorkbenchFull), GachaFooter.GoToWorkbench, GoToWorkbenchLabel);
            if (!string.IsNullOrEmpty(error)) return Choices(error);
            if (status.FreeAvailable) return Choices(FreeReady);
            TimeSpan? remaining = FreeRemaining(status, nowUtc);
            return remaining.HasValue
                ? Choices(NextFreeLabel, countdown: FormatCountdown(CountdownMinutes(remaining.Value)))
                : Choices(NextFreeNotice(status, nowUtc));
        }

        /// <summary>선물 열기가 쓰는 선물 상자 수.</summary>
        private const string GiftCost = "1";

        /// <summary>아이콘을 누른 뒤 상자 상태를 아직 몰라 무엇을 보일지 기다리는 동안의 모습.</summary>
        public static GachaData Checking() => new GachaData(Title, Loading, Array.Empty<GachaOption>());

        /// <summary>
        /// 서버가 알린 다음 초기화 시각이 지나 상태를 다시 물어야 하는지. 같은 초기화 시각으로는 한 번만 묻는다
        /// (조회가 실패했거나 서버가 같은 시각을 다시 보내도 프레임마다 묻지 않는다).
        /// </summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="nowUtc">지금(UTC).</param>
        /// <param name="askedFor">이미 다시 물은 초기화 시각. 없으면 null.</param>
        public static bool ResetPassed(BoxStatus status, DateTime nowUtc, DateTime? askedFor)
        {
            DateTime? reset = status?.NextResetAt;
            return reset.HasValue && nowUtc >= reset.Value && reset != askedFor;
        }

        /// <summary>
        /// 다음 무료 상자 시각이 지나 상태를 다시 물어야 하는지. <see cref="ResetPassed"/>처럼 같은 시각으로는 한 번만 묻는다.
        /// </summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="nowUtc">지금(UTC).</param>
        /// <param name="askedFor">이미 다시 물은 무료 상자 시각. 없으면 null.</param>
        public static bool FreeTimePassed(BoxStatus status, DateTime nowUtc, DateTime? askedFor)
        {
            if (status == null || status.FreeAvailable) return false;
            DateTime? next = status.FreeNextOpenAt;
            return next.HasValue && nowUtc >= next.Value && next != askedFor;
        }

        /// <summary>
        /// 다음 무료 상자까지 남은 시간. 무료 상자가 있거나, 상태나 다음 시각을 모르거나, 그 시각이 이미 지났으면 null이다.
        /// </summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="nowUtc">지금(UTC).</param>
        public static TimeSpan? FreeRemaining(BoxStatus status, DateTime nowUtc)
        {
            if (status == null || status.FreeAvailable || !status.FreeNextOpenAt.HasValue) return null;
            TimeSpan remaining = status.FreeNextOpenAt.Value - nowUtc;
            return remaining > TimeSpan.Zero ? remaining : (TimeSpan?)null;
        }

        /// <summary>남은 시간을 분으로 올림한다. 1초가 남아도 1분이라 0:00이 보이지 않는다.</summary>
        public static int CountdownMinutes(TimeSpan remaining) =>
            remaining <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(remaining.TotalMinutes);

        /// <summary>아이콘 아래와 팝업 안내 아래의 남은 시간 글자. 시안 「24:00」처럼 시:분이다.</summary>
        public static string FormatCountdown(int minutes)
        {
            minutes = Math.Max(0, minutes);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        /// <summary>구매 확인. 가격을 적어 묻는다. 가격을 모르거나 상태를 다시 묻는 중이면 구매를 잠근다.</summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="loading">상태를 묻는 중인지.</param>
        public static GachaData Confirm(BoxStatus status, bool loading = false)
        {
            bool known = status?.PurchasePrice != null;
            string notice = loading ? Loading
                : known ? $"정성 {Amount(status.PurchasePrice.Value)}을 써서 상자를 열까요?"
                : PriceUnknown;
            bool enabled = known && !loading && !status.WorkbenchFull && !status.PurchaseLimitReached;
            return new GachaData(PurchaseTitle, notice, new[] { new GachaOption(BoxSource.Purchase, "", "", BuyLabel, enabled) },
                GachaFooter.Back, BackLabel);
        }

        /// <summary>
        /// 상자를 연 결과를 「도깨비 발견!」 화면의 값으로 바꾼다. 새 도깨비는 별칭과 정화하러 가기를, 이미 가진 도깨비는 작업대에서
        /// 보이는 모습·이름과 가진 정성을 보인다. 구매로 쓴 정성은 적지 않는다(상단 바의 정성이 따라 바뀐다).
        /// </summary>
        /// <param name="outcome">상자를 연 결과.</param>
        /// <param name="catalog">유물 고정 정보. 없거나 그 유물을 모르면 별칭 대신 "알 수 없는 유물"로 둔다.</param>
        /// <param name="balance">결과를 반영한 지금 가진 정성. 모르면 null이고 정성 칩을 그리지 않는다.</param>
        /// <param name="workbench">
        /// 이미 가진 도깨비의 모습·이름을 찾을 작업대(<see cref="DuplicateLook"/>, <see cref="DuplicateName"/>). 모르거나 그 유물이 없으면
        /// 새 도깨비처럼 실루엣과 별칭으로 둔다.
        /// </param>
        /// <exception cref="ArgumentNullException">outcome이 null인 경우.</exception>
        public static GachaRevealData Reveal(BoxOpenOutcome outcome, IWorkbenchRelicCatalog catalog, int? balance = null,
            WorkbenchSnapshot workbench = null)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            bool duplicate = outcome.Result == AcquireResult.Duplicate;
            int gained = outcome.JeongseongGained;
            // 받기 전 값이 음수가 되면(잔액이 받은 양보다 적게 보임: 다른 곳에서 쓴 뒤의 묵은 값) 0부터 센다.
            (int, int)? range = duplicate && balance is int to && to >= 0 ? (Math.Max(0, to - gained), to) : ((int, int)?)null;
            WorkbenchRelicInfo info = null;
            bool known = catalog != null && catalog.TryFind(outcome.RelicId, out info) && info != null;
            if (!known) info = null;
            string alias = Trimmed(info?.PoeticAlias) ?? WorkbenchText.UnknownRelic;
            // 이미 가진 도깨비도 작업대를 모르면 별칭과 실루엣으로 둔다. 정화로 아직 드러나지 않은 이름·모습을 미리 보이지 않는다.
            string name = duplicate ? DuplicateName(workbench, outcome.RelicId, info) ?? alias : alias;
            DokkaebiLook look = (duplicate ? DuplicateLook(workbench, outcome.RelicId) : null) ?? DokkaebiLook.Silhouette;
            return new GachaRevealData(outcome.RelicId, known, duplicate, known ? info.EraName : "", name, gained, range, look);
        }

        /// <summary>
        /// 이미 가진 도깨비를 결과 화면에 그릴 모습. 작업대에서 보이는 것과 같게 그려 정화로 아직 드러나지 않은 모습을 미리 보이지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>최초 정화 중(작업대 슬롯)이면 공개 단계의 모습이다. 봉인 중은 실루엣, 봉인을 풀면 흑백, 기억을 되찾으면 원래 색.</item>
        /// <item>최초 정화를 마친 정령이면 원래 색으로 고정한다. 선명도(흐려짐·재봉인)는 관리 상태라 따르지 않는다.</item>
        /// </list>
        /// </remarks>
        /// <returns>작업대에 그 유물이 없거나 작업대를 모르면 null.</returns>
        public static DokkaebiLook? DuplicateLook(WorkbenchSnapshot snapshot, int relicId)
        {
            if (snapshot == null) return null;
            foreach (WorkbenchSlot slot in snapshot.Slots)
                if (slot.RelicId == relicId) return WorkbenchViewDataBuilder.LookOf(slot.RevealLevel);
            foreach (WorkbenchSpirit spirit in snapshot.Spirits)
                if (spirit.RelicId == relicId) return DokkaebiLook.Color;
            return null;
        }

        /// <summary>
        /// 이미 가진 도깨비를 결과 화면에 쓸 이름. 작업대에서 보이는 이름과 같게 써 정화로 아직 드러나지 않은 이름을 미리 보이지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>최초 정화 중(작업대 슬롯)이면 작업대 슬롯 제목과 같다. 기억을 되찾기 전까지 별칭, 되찾은 뒤 "○○의 도깨비"다.</item>
        /// <item>최초 정화를 마친 정령이면 작업대 정령 카드와 같은 정령 이름(지어 준 이름, 없으면 기본 이름)이다.</item>
        /// </list>
        /// </remarks>
        /// <param name="info">그 유물의 고정 정보. 모르면 null이고 슬롯의 이름을 "알 수 없는 유물"로 둔다.</param>
        /// <returns>작업대에 그 유물이 없거나 작업대를 모르면 null.</returns>
        public static string DuplicateName(WorkbenchSnapshot snapshot, int relicId, WorkbenchRelicInfo info)
        {
            if (snapshot == null) return null;
            foreach (WorkbenchSlot slot in snapshot.Slots)
                if (slot.RelicId == relicId)
                {
                    if (!slot.RevealLevel.ShowsRealName()) return Trimmed(info?.PoeticAlias) ?? WorkbenchText.UnknownRelic;
                    string realName = Trimmed(info?.RealName);
                    return realName != null ? WorkbenchText.DokkaebiOf(realName) : WorkbenchText.UnknownRelic;
                }
            foreach (WorkbenchSpirit spirit in snapshot.Spirits)
                if (spirit.RelicId == relicId)
                    return Trimmed(spirit.SpiritName) ?? Trimmed(info?.DefaultSpiritName) ?? UnknownSpirit;
            return null;
        }

        /// <summary>
        /// 연출 뒤의 가진 정성. 요청을 보낼 때의 잔액을 알면 쓴 것·받은 것을 셈해 정하고(서버 모드의 프로필은 응답 뒤에 다시 조회해 아직 묵었다),
        /// 모르면 지금 잔액을 그대로 쓴다(닫혀 있던 사이에 온 결과는 이미 반영돼 있다). 둘 다 모르면 null.
        /// </summary>
        public static int? BalanceAfter(BoxOpenOutcome outcome, int? before, int? now)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            if (before is int start) return Math.Max(0, start - outcome.JeongseongSpent + outcome.JeongseongGained);
            return now;
        }

        /// <summary>
        /// 아이콘을 원래 색으로 그리고 "지금 볼 것이 있다"는 점을 붙일지. 무료·선물 상자를 열 수 있거나, 결과를 받지 못한 요청이나 아직 보지 않은
        /// 결과가 있으면 true다. 구매만 남았거나, 작업대가 가득 찼거나, 상태를 모르면 false이고 아이콘을 꺼진 버튼처럼 흐리게 그린다.
        /// </summary>
        public static bool HasSomethingToOpen(BoxStatus status, bool hasPending, bool hasUnseen)
        {
            if (hasPending || hasUnseen) return true;
            return status != null && !status.WorkbenchFull && (status.FreeAvailable || status.GiftAvailable);
        }

        public static string TitleOf(BoxSource source) =>
            source == BoxSource.Gift ? GiftTitle : source == BoxSource.Purchase ? PurchaseTitle : FreeTitle;

        private static string NextFreeNotice(BoxStatus status, DateTime nowUtc)
        {
            if (!status.FreeNextOpenAt.HasValue) return FreeUsed;
            DateTime next = GameClock.ToKorea(status.FreeNextOpenAt.Value);
            DateTime now = GameClock.ToKorea(nowUtc);
            string day = next.Date == now.Date ? "오늘" : next.Date == now.Date.AddDays(1) ? "내일" : $"{next.Month}월 {next.Day}일";
            return $"다음 무료 상자: {day} {next.Hour:00}:{next.Minute:00}";
        }

        private static string PurchaseCaption(BoxStatus status)
        {
            if (!status.PurchasePrice.HasValue) return PurchaseClosed;
            string price = $"정성 {Amount(status.PurchasePrice.Value)}";
            if (!status.PurchaseDailyLimit.HasValue) return price;
            string count = $"오늘 {status.PurchasedToday}/{status.PurchaseDailyLimit.Value}";
            return status.PurchaseLimitReached ? $"오늘은 다 샀어요 ({count})" : $"{price} · {count}";
        }

        internal static string Amount(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private static string Trimmed(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string Join(string error, string notice) => string.IsNullOrEmpty(error) ? notice : error + "\n" + notice;
    }
}
