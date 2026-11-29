using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 생성기를 연결하기 전까지 쓰는 임시 구현. 입력마다 정해 둔 자리표시 대사를 잠깐 기다린 뒤 돌려준다.
    /// 기다리는 동안 화면의 말줄임 표시와 버튼 잠금, 닫은 뒤 늦은 대사 버리기를 확인할 수 있다.
    /// </summary>
    public sealed class PlaceholderSpiritDialogueSource : ISpiritDialogueSource
    {
        /// <summary>자리표시 대사가 나오기까지의 기본 대기 시간(초).</summary>
        public const float DefaultDelaySeconds = .6f;

        private readonly float _delaySeconds;
        private readonly Func<float> _time;
        // 정령별 요청 번호. 새 요청이나 취소가 오면 올려서 앞선 요청이 대사를 돌려주지 못하게 한다.
        private readonly Dictionary<int, int> _sequences = new Dictionary<int, int>();

        /// <param name="delaySeconds">대사를 돌려주기 전에 기다릴 시간. 0이면 요청한 그 자리에서 돌려준다.</param>
        /// <param name="time">지금 시각(초). 생략하면 게임 배속과 무관한 실행 시간을 쓴다. 테스트가 시간을 직접 움직일 때 넣는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">delaySeconds가 음수인 경우.</exception>
        public PlaceholderSpiritDialogueSource(float delaySeconds = DefaultDelaySeconds, Func<float> time = null)
        {
            if (delaySeconds < 0) throw new ArgumentOutOfRangeException(nameof(delaySeconds), "대기 시간은 0초 이상이어야 합니다.");
            _delaySeconds = delaySeconds;
            _time = time ?? (() => Time.unscaledTime);
        }

        /// <summary>입력별 자리표시 반응. 생성기를 연결하면 쓰지 않는다.</summary>
        /// <exception cref="ArgumentException">input이 정의되지 않은 값인 경우.</exception>
        public static SpiritDialogueLine LineFor(SpiritDialogueInput input) => input switch
        {
            SpiritDialogueInput.Tap => new SpiritDialogueLine("(인사 대사가 들어올 자리)", SpiritDialogueAction.Positive),
            SpiritDialogueInput.AskStatus => new SpiritDialogueLine("(안부 대사가 들어올 자리)"),
            SpiritDialogueInput.Care => new SpiritDialogueLine("(관리 감사 대사가 들어올 자리)", SpiritDialogueAction.Positive),
            SpiritDialogueInput.ListenStory => new SpiritDialogueLine("(유물 이야기가 들어올 자리)"),
            _ => throw new ArgumentException($"입력 {input}은(는) 정의되지 않았습니다.", nameof(input))
        };

        public IEnumerator Request(int relicId, SpiritDialogueInput input, Action<SpiritDialogueLine> completed)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            SpiritDialogueLine line = LineFor(input);
            int sequence = Next(relicId);
            return Wait(relicId, sequence, line, completed);
        }

        public void Cancel(int relicId)
        {
            if (_sequences.ContainsKey(relicId)) Next(relicId);
        }

        private int Next(int relicId)
        {
            _sequences.TryGetValue(relicId, out int sequence);
            _sequences[relicId] = ++sequence;
            return sequence;
        }

        private IEnumerator Wait(int relicId, int sequence, SpiritDialogueLine line, Action<SpiritDialogueLine> completed)
        {
            float until = _time() + _delaySeconds;
            while (_time() < until)
            {
                yield return null;
                // 기다리는 사이에 새 요청이나 취소가 왔으면 이 요청은 버려진 것이다.
                if (_sequences[relicId] != sequence) yield break;
            }
            if (_sequences[relicId] == sequence) completed(line);
        }
    }
}
