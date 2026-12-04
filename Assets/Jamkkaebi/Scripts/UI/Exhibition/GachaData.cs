using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>가챠 창의 맨 아래 버튼이 하는 일.</summary>
    public enum GachaFooter
    {
        None = 0,
        /// <summary>구매 확인을 그만두고 목록으로 돌아간다.</summary>
        Back = 1,
        /// <summary>창을 닫고 작업대 탭으로 간다.</summary>
        GoToWorkbench = 2,
        /// <summary>결과를 받지 못한 요청을 잊는다.</summary>
        ForgetPending = 3,
        /// <summary>결과를 다 보고 목록으로 돌아간다.</summary>
        Dismiss = 4
    }

    /// <summary>가챠 창의 한 줄(상자 경로 하나).</summary>
    public sealed class GachaOption
    {
        public BoxSource Source { get; }
        public string Title { get; }
        /// <summary>열 수 없는 이유나 가격 같은 덧붙임. 없으면 빈 글.</summary>
        public string Caption { get; }
        public string ButtonLabel { get; }
        public bool Enabled { get; }
        /// <summary>누르면 바로 열지 않고 한 번 더 묻는지(재화를 쓰는 구매).</summary>
        public bool NeedsConfirm { get; }

        public GachaOption(BoxSource source, string title, string caption, string buttonLabel, bool enabled, bool needsConfirm = false)
        {
            Source = source;
            Title = title ?? "";
            Caption = caption ?? "";
            ButtonLabel = buttonLabel ?? "";
            Enabled = enabled;
            NeedsConfirm = needsConfirm;
        }
    }

    /// <summary>가챠 창이 그리는 값. 문장까지 정해져 있고 창은 그대로 그린다.</summary>
    public sealed class GachaData
    {
        /// <summary>줄 위의 안내. 없으면 빈 글.</summary>
        public string Notice { get; }
        public IReadOnlyList<GachaOption> Options { get; }
        public GachaFooter Footer { get; }
        public string FooterLabel { get; }

        public GachaData(string notice, IReadOnlyList<GachaOption> options, GachaFooter footer = GachaFooter.None, string footerLabel = null)
        {
            Notice = notice ?? "";
            Options = options ?? Array.Empty<GachaOption>();
            Footer = footer;
            FooterLabel = footerLabel ?? "";
        }
    }

    /// <summary>
    /// 상자 창구의 상태를 가챠 창의 문장으로 바꾼다. 열 수 있는지는 서버가 준 상태만 보고, 가진 정성으로 구매를 막지 않는다.
    /// </summary>
    public static class GachaDataBuilder
    {
        public const string Title = "오늘의 상자";
        public const string FreeTitle = "무료 상자";
        public const string GiftTitle = "선물 상자";
        public const string PurchaseTitle = "구매 상자";
        public const string OpenLabel = "열기";
        public const string CheckLabel = "결과 확인";
        public const string Loading = "상자를 살펴보는 중…";
        public const string Opening = "상자를 여는 중…";
        public const string Unknown = "상자 상태를 불러오지 못했어요. 무료·선물 상자는 눌러서 열어 볼 수 있어요.";
        public const string PriceUnknown = "가격을 확인하지 못했어요";
        public const string WorkbenchFull = "작업대가 가득 찼어요. 정화를 먼저 마쳐 주세요.";
        public const string Pending = "결과를 받지 못한 상자가 있어요. 같은 상자의 결과를 다시 확인해요.";
        public const string FreeUsed = "오늘은 이미 열었어요";
        public const string GiftNone = "받은 선물이 없어요";
        public const string PurchaseClosed = "지금은 살 수 없어요";
        public const string GoToWorkbenchLabel = "작업대로 가기";
        public const string ForgetLabel = "결과 없이 넘기기";
        public const string BackLabel = "그만두기";
        public const string DismissLabel = "확인";

        /// <summary>세 경로의 목록. 결과를 받지 못한 요청이 있으면 그 요청을 다시 확인하는 한 줄만 낸다.</summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="loading">상태를 묻는 중인지.</param>
        /// <param name="opening">상자를 여는 중인지.</param>
        /// <param name="hasPending">결과를 받지 못한 요청이 있는지.</param>
        /// <param name="pendingSource">그 요청의 경로.</param>
        /// <param name="nowUtc">지금(UTC). 다음 무료 시각을 "오늘"로 적을지 가른다.</param>
        /// <param name="error">방금 실패한 이유. 없으면 null.</param>
        public static GachaData List(BoxStatus status, bool loading, bool opening, bool hasPending, BoxSource pendingSource,
            DateTime nowUtc, string error = null)
        {
            if (hasPending)
            {
                string notice = opening ? Opening : string.IsNullOrEmpty(error) ? Pending : error + "\n" + Pending;
                var pending = new[] { new GachaOption(pendingSource, TitleOf(pendingSource), "", CheckLabel, !opening) };
                return opening
                    ? new GachaData(notice, pending)
                    : new GachaData(notice, pending, GachaFooter.ForgetPending, ForgetLabel);
            }

            if (status == null)
            {
                // 모르는 동안에도 무료·선물은 서버가 정하게 눌러 볼 수 있게 둔다. 묻는 중과 여는 중에만 잠근다.
                // 구매는 재화를 쓰므로 가격을 알기 전에는 열지 않는다.
                bool enabled = !loading && !opening;
                string notice = opening ? Opening : loading ? Loading : Join(error, Unknown);
                return new GachaData(notice, new[]
                {
                    new GachaOption(BoxSource.Free, FreeTitle, "", OpenLabel, enabled),
                    new GachaOption(BoxSource.Gift, GiftTitle, "", OpenLabel, enabled),
                    new GachaOption(BoxSource.Purchase, PurchaseTitle, loading ? "" : PriceUnknown, OpenLabel, false, true)
                });
            }

            // 다시 묻는 중에는 가진 값이 옛것일 수 있어 새 열기를 잠근다.
            bool open = !loading && !opening && !status.WorkbenchFull;
            var options = new[]
            {
                new GachaOption(BoxSource.Free, FreeTitle, status.FreeAvailable ? "" : FreeCaption(status, nowUtc), OpenLabel,
                    open && status.FreeAvailable),
                new GachaOption(BoxSource.Gift, GiftTitle, status.GiftAvailable ? "" : GiftNone, OpenLabel,
                    open && status.GiftAvailable),
                new GachaOption(BoxSource.Purchase, PurchaseTitle, PurchaseCaption(status), OpenLabel,
                    open && status.PurchasePrice.HasValue && !status.PurchaseLimitReached, true)
            };
            if (opening) return new GachaData(Opening, options);
            return status.WorkbenchFull
                ? new GachaData(Join(error, WorkbenchFull), options, GachaFooter.GoToWorkbench, GoToWorkbenchLabel)
                : new GachaData(error, options);
        }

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

        /// <summary>구매 확인. 가격을 적어 묻는다. 가격을 모르거나 상태를 다시 묻는 중이면 열기를 잠근다.</summary>
        /// <param name="status">가장 최근에 안 상자 상태. 모르면 null.</param>
        /// <param name="loading">상태를 묻는 중인지.</param>
        public static GachaData Confirm(BoxStatus status, bool loading = false)
        {
            bool known = status?.PurchasePrice != null;
            string notice = loading ? Loading
                : known ? $"정성 {Amount(status.PurchasePrice.Value)}을 써서 상자를 열까요?"
                : PriceUnknown;
            bool enabled = known && !loading && !status.WorkbenchFull && !status.PurchaseLimitReached;
            return new GachaData(notice, new[] { new GachaOption(BoxSource.Purchase, PurchaseTitle, "", OpenLabel, enabled) },
                GachaFooter.Back, BackLabel);
        }

        /// <summary>상자를 연 결과. 새 유물은 정체가 드러나기 전이라 별칭만, 중복은 받은 재화를 적는다.</summary>
        /// <exception cref="ArgumentNullException">outcome이 null인 경우.</exception>
        public static GachaData Result(BoxOpenOutcome outcome, IWorkbenchRelicCatalog catalog)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            string text;
            if (outcome.Result == AcquireResult.New)
            {
                string alias = catalog != null && catalog.TryFind(outcome.RelicId, out WorkbenchRelicInfo info)
                    ? info.PoeticAlias : WorkbenchText.UnknownRelic;
                text = $"새 유물을 얻었어요\n{alias}\n작업대에 올려 두었어요.";
            }
            else
            {
                text = $"이미 가진 유물이 나왔어요\n정성 +{Amount(outcome.JeongseongGained)} · 결정 +{Amount(outcome.CrystalGained)}";
            }
            if (outcome.JeongseongSpent > 0) text += $"\n정성 -{Amount(outcome.JeongseongSpent)}";
            return new GachaData(text, Array.Empty<GachaOption>(), GachaFooter.Dismiss, DismissLabel);
        }

        /// <summary>아이콘에 "지금 볼 것이 있다"는 점을 붙일지. 상태를 모르면 붙이지 않는다.</summary>
        public static bool HasSomethingToOpen(BoxStatus status, bool hasPending, bool hasUnseen)
        {
            if (hasPending || hasUnseen) return true;
            return status != null && !status.WorkbenchFull && (status.FreeAvailable || status.GiftAvailable);
        }

        public static string TitleOf(BoxSource source) =>
            source == BoxSource.Gift ? GiftTitle : source == BoxSource.Purchase ? PurchaseTitle : FreeTitle;

        private static string FreeCaption(BoxStatus status, DateTime nowUtc)
        {
            if (!status.FreeNextOpenAt.HasValue) return FreeUsed;
            DateTime next = GameClock.ToKorea(status.FreeNextOpenAt.Value);
            DateTime now = GameClock.ToKorea(nowUtc);
            string day = next.Date == now.Date ? "오늘" : next.Date == now.Date.AddDays(1) ? "내일" : $"{next.Month}월 {next.Day}일";
            return $"다음 상자: {day} {next.Hour:00}:{next.Minute:00}";
        }

        private static string PurchaseCaption(BoxStatus status)
        {
            if (!status.PurchasePrice.HasValue) return PurchaseClosed;
            string price = $"정성 {Amount(status.PurchasePrice.Value)}";
            if (!status.PurchaseDailyLimit.HasValue) return price;
            string count = $"오늘 {status.PurchasedToday}/{status.PurchaseDailyLimit.Value}";
            return status.PurchaseLimitReached ? $"오늘은 다 샀어요 ({count})" : $"{price} · {count}";
        }

        private static string Amount(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private static string Join(string error, string notice) => string.IsNullOrEmpty(error) ? notice : error + "\n" + notice;
    }
}
