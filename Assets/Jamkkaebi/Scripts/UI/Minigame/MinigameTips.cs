using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Tutorial;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 미니게임에서 처음 마주친 일(정찰, 손상, 형상 조각 등)에 맞는 팁을 골라 차례로 내준다. 본 팁은 계정 기록에 남겨 다시 내주지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>빈 계정으로 들어와 튜토리얼을 시작한 계정(<see cref="TutorialAccount.ShowsTips"/>)에만 내준다. 기록이 없으면 아무것도 내주지 않는다.</item>
    /// <item>창을 띄우는 때(연출이 끝난 뒤, 다른 창이 없을 때)는 HUD(<see cref="MinigameHudPresenter"/>)가 정한다. 이 클래스는 무엇을 보일지만 정한다.</item>
    /// <item>같은 팁이 여러 번 생겨도 한 번만 기다린다. 판이 끝나면 기다리던 팁은 버린다(다음에 다시 마주치면 보인다).</item>
    /// </list>
    /// </remarks>
    public sealed class MinigameTips
    {
        /// <summary>파괴 도구가 이만큼 남으면 알린다.</summary>
        public const int ToolsLowThreshold = 3;

        private readonly TutorialRecord _record;
        private readonly bool _enabled;
        private readonly Queue<TutorialTip> _queue = new Queue<TutorialTip>();
        private readonly HashSet<TutorialTip> _queued = new HashSet<TutorialTip>();
        private int _lastToolsLeft = -1;

        /// <param name="record">지금 계정의 기록. null이면 팁을 내주지 않는다.</param>
        public MinigameTips(TutorialRecord record)
        {
            _record = record;
            _enabled = TutorialAccount.ShowsTips(record);
        }

        /// <summary>팁을 내주는 계정인지.</summary>
        public bool Enabled => _enabled;

        /// <summary>내줄 팁이 기다리고 있는지.</summary>
        public bool HasPending => _queue.Count > 0;

        /// <summary>정찰로 숫자를 봤다.</summary>
        /// <returns>새로 기다리게 했으면 true.</returns>
        public bool OnScout() => Enqueue(TutorialTip.MinigameScout);

        /// <summary>위협을 건드려 손상도가 올랐다.</summary>
        public bool OnDamage() => Enqueue(TutorialTip.MinigameDamage);

        /// <summary>타일이 깨졌다. 형상 조각·도움 타일·보너스를 처음 열었으면 그 팁을 기다리게 한다.</summary>
        public bool OnBreak(TileBreakInfo info)
        {
            TutorialTip? tip = TipFor(info);
            return tip.HasValue && Enqueue(tip.Value);
        }

        /// <summary>
        /// 남은 파괴 도구 수를 알린다. <see cref="ToolsLowThreshold"/>보다 많다가 그 아래로(0은 빼고) 내려간 때에만 팁을 기다리게 한다.
        /// 처음부터 적게 주어진 판에서는 알리지 않는다.
        /// </summary>
        public bool OnToolsLeft(int remaining)
        {
            int last = _lastToolsLeft;
            _lastToolsLeft = remaining;
            if (last <= ToolsLowThreshold || remaining > ToolsLowThreshold || remaining <= 0) return false;
            return Enqueue(TutorialTip.MinigameToolsLow);
        }

        /// <summary>기다리던 팁을 버린다. 새 판을 시작하거나 판이 끝나면 부른다.</summary>
        public void Clear()
        {
            _queue.Clear();
            _queued.Clear();
            _lastToolsLeft = -1;
        }

        /// <summary>다음 팁을 꺼내고 본 것으로 남긴다. 그 사이 다른 곳에서 이미 본 팁은 건너뛴다.</summary>
        /// <returns>꺼냈으면 true.</returns>
        public bool TryTake(out TutorialTip tip)
        {
            while (_queue.Count > 0)
            {
                tip = _queue.Dequeue();
                _queued.Remove(tip);
                if (_record.Has(tip)) continue;
                _record.Mark(tip);
                return true;
            }
            tip = default;
            return false;
        }

        /// <summary>
        /// 팁 창에 보일 글. 도구 부족 팁은 기다리는 사이 도구를 더 썼을 수 있어, 띄우는 순간의 남은 수(toolsLeft)로 만든다.
        /// 정성 보너스 팁은 정성 설명을 이미 봤으면(<paramref name="jeongseongExplained"/>, 성공 화면에서 따로 봄) 첫 줄만이다.
        /// </summary>
        public static string TextOf(TutorialTip tip, int toolsLeft, bool jeongseongExplained = false)
        {
            if (tip == TutorialTip.MinigameToolsLow) return TutorialText.MinigameToolsLeft(toolsLeft);
            if (tip == TutorialTip.MinigameBonus && jeongseongExplained) return TutorialText.MinigameBonusFound;
            return TutorialText.Tip(tip);
        }

        /// <summary>이 계정의 기록으로 고른 팁 창의 글(<see cref="TextOf(TutorialTip, int, bool)"/>).</summary>
        public string TextFor(TutorialTip tip, int toolsLeft) =>
            TextOf(tip, toolsLeft, _record != null && _record.Has(TutorialTip.Jeongseong));

        /// <summary>깨진 타일이 알릴 팁. 내용물이 다 열렸고 플레이어가 연 것(판이 끝난 뒤의 정답 공개가 아님)일 때만이다.</summary>
        public static TutorialTip? TipFor(TileBreakInfo info)
        {
            if (!info.IsFullBreak || info.IsEndReveal) return null;
            switch (info.Content)
            {
                case TileContent.Target: return TutorialTip.MinigameShape;
                case TileContent.Helper: return TutorialTip.MinigameHelper;
                case TileContent.Bonus: return TutorialTip.MinigameBonus;
                default: return null;
            }
        }

        private bool Enqueue(TutorialTip tip)
        {
            if (!_enabled || _queued.Contains(tip) || _record.Has(tip)) return false;
            _queue.Enqueue(tip);
            _queued.Add(tip);
            return true;
        }
    }
}
