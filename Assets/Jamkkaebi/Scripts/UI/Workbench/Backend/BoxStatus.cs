using System;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 오늘의 상자 상태. 서버 BoxStatusResponse(<c>GET /api/box</c>, 상자 열기 응답의 <c>box</c>)를 그대로 옮긴 값이다.
    /// 열 수 있는지는 서버가 정하고 클라이언트는 계산하지 않는다.
    /// </summary>
    public sealed class BoxStatus
    {
        /// <summary>무료 상자를 지금 열 수 있는지.</summary>
        public bool FreeAvailable { get; }
        /// <summary>다음 무료 상자 시각(UTC). 지금 열 수 있거나 서버가 주지 않으면 null.</summary>
        public DateTime? FreeNextOpenAt { get; }
        /// <summary>쓰지 않은 선물 상자권이 있는지.</summary>
        public bool GiftAvailable { get; }
        /// <summary>정성 구매가. 구매 경로가 닫혀 있으면 null.</summary>
        public int? PurchasePrice { get; }
        /// <summary>오늘 구매한 횟수.</summary>
        public int PurchasedToday { get; }
        /// <summary>하루 구매 상한. 상한이 없으면 null.</summary>
        public int? PurchaseDailyLimit { get; }
        /// <summary>작업대가 가득 찼는지. 가득 차면 세 경로 모두 열 수 없다.</summary>
        public bool WorkbenchFull { get; }
        /// <summary>다음 게임 일자가 시작되는 시각(UTC). 서버가 주지 않으면 null.</summary>
        public DateTime? NextResetAt { get; }

        /// <summary>오늘의 구매 상한을 다 썼는지. 상한이 없으면 false.</summary>
        public bool PurchaseLimitReached => PurchaseDailyLimit.HasValue && PurchasedToday >= PurchaseDailyLimit.Value;

        /// <exception cref="ArgumentOutOfRangeException">가격·횟수·상한이 음수인 경우.</exception>
        public BoxStatus(bool freeAvailable, DateTime? freeNextOpenAt, bool giftAvailable, int? purchasePrice,
            int purchasedToday, int? purchaseDailyLimit, bool workbenchFull, DateTime? nextResetAt)
        {
            if (purchasePrice < 0) throw new ArgumentOutOfRangeException(nameof(purchasePrice));
            if (purchasedToday < 0) throw new ArgumentOutOfRangeException(nameof(purchasedToday));
            if (purchaseDailyLimit < 0) throw new ArgumentOutOfRangeException(nameof(purchaseDailyLimit));
            FreeAvailable = freeAvailable;
            FreeNextOpenAt = freeNextOpenAt;
            GiftAvailable = giftAvailable;
            PurchasePrice = purchasePrice;
            PurchasedToday = purchasedToday;
            PurchaseDailyLimit = purchaseDailyLimit;
            WorkbenchFull = workbenchFull;
            NextResetAt = nextResetAt;
        }
    }
}
