using System;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>보냈지만 정산을 받지 못한 정화 결과 하나. 같은 판·같은 결과로 다시 보내는 데 필요한 것만 담는다.</summary>
    public sealed class UnsentReport
    {
        /// <summary>누구의 판인지. 서버 모드면 계정의 친구 코드, 아니면 그 판을 시작한 백엔드다.</summary>
        public object Owner { get; }

        public PurificationSession Session { get; }
        public PlayReport Report { get; }

        /// <summary>판을 시작할 때의 관리 전 상태. 다시 보내 정산을 받으면 관리 감사를 남기는 데 쓴다.</summary>
        public SpiritDialogueState CareBefore { get; }

        /// <summary>보내는 중 화면의 제목과 둘째 줄.</summary>
        public string Title { get; }
        public string Detail { get; }

        /// <summary>판을 시작할 때 가진 정성. 다시 보내 정산을 받으면 성공 화면이 이 값에서 얻은 만큼 세어 올린다. 모르면 null.</summary>
        public int? JeongseongBefore { get; }

        /// <exception cref="ArgumentNullException">owner, session, report가 null인 경우.</exception>
        public UnsentReport(object owner, PurificationSession session, PlayReport report, SpiritDialogueState careBefore,
            string title, string detail, int? jeongseongBefore = null)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            Session = session ?? throw new ArgumentNullException(nameof(session));
            Report = report ?? throw new ArgumentNullException(nameof(report));
            CareBefore = careBefore ?? SpiritDialogueState.Unknown;
            Title = title;
            Detail = detail;
            JeongseongBefore = jeongseongBefore;
        }
    }

    /// <summary>
    /// 정산을 받지 못한 정화 결과를 씬보다 오래 들고 있는 자리. 작업대 화면이나 셸이 내려가도(홈으로 나감, 로그인이 풀림)
    /// 같은 계정으로 돌아오면 다시 보낼 수 있다. 서버는 한 사람에게 보고하지 않은 판을 하나만 두므로 하나만 든다.
    /// 판의 토큰이 들어 있어 메모리에만 두고 기기에 남기지 않는다. 앱을 끄면 사라진다.
    /// 계정의 것은 세션의 계정이 다른 계정으로 바뀌는 순간 버린다(화면이 묻기를 기다리지 않는다). 로그아웃이나 로그인이 풀려
    /// 계정이 비는 것은 버리지 않는다. 같은 계정으로 돌아오면 다시 보낼 수 있어야 한다.
    /// </summary>
    public static class UnsentReports
    {
        private static UnsentReport _held;

        /// <summary>보낸 결과를 정산을 받을 때까지 맡긴다. 앞서 맡긴 것은 대체한다.</summary>
        /// <exception cref="ArgumentNullException">report가 null인 경우.</exception>
        public static void Hold(UnsentReport report)
        {
            _held = report ?? throw new ArgumentNullException(nameof(report));
            // 세션은 Play를 시작할 때 구독을 모두 비우므로 맡길 때마다 다시 건다(겹쳐 걸리지 않게 먼저 뺀다).
            ServerSession.AccountChanged -= OnAccountChanged;
            ServerSession.AccountChanged += OnAccountChanged;
        }

        // 계정(친구 코드)의 것만 본다. 모의 판의 주인은 백엔드라 계정과 무관하다.
        private static void OnAccountChanged()
        {
            string account = ServerSession.Account?.FriendCode;
            if (account == null || _held == null || !(_held.Owner is string owner)) return;
            if (!string.Equals(owner, account, StringComparison.Ordinal)) _held = null;
        }

        /// <summary>
        /// 그 주인이 맡긴 결과. 없으면 null이다. 주인을 아직 모르면(null) 맡긴 것을 그대로 두고 null을 주고,
        /// 다른 주인이 물으면 맡긴 것을 버린다(다른 계정의 판은 보낼 수 없다).
        /// </summary>
        public static UnsentReport Find(object owner)
        {
            if (_held == null || owner == null) return null;
            if (Equals(_held.Owner, owner)) return _held;
            _held = null;
            return null;
        }

        /// <summary>그 판의 결과를 치운다(정산을 받았거나 사용자가 버렸다). 다른 판을 들고 있으면 그대로 둔다.</summary>
        public static void Clear(string sessionToken)
        {
            if (_held != null && string.Equals(_held.Session.SessionToken, sessionToken, StringComparison.Ordinal)) _held = null;
        }

        /// <summary>들고 있는 것을 모두 치운다.</summary>
        public static void Clear() => _held = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => _held = null;
    }
}
