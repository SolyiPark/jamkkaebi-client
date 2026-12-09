using System;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>도깨비의 반응 하나: 말풍선에 띄울 한 줄 대사와 몸짓.</summary>
    public sealed class SpiritDialogueLine
    {
        /// <summary>말풍선에 띄울 대사. 대사 없이 몸짓만 하는 반응이면 빈 문자열이다.</summary>
        public string Text { get; }

        public SpiritDialogueAction Action { get; }

        /// <summary>대사가 없어 말풍선을 띄우지 않는 반응인지.</summary>
        public bool IsSilent => Text.Length == 0;

        /// <summary>
        /// 흐려지거나 재봉인된 정령이 관리(정화)를 부탁하는 대사인지. 화면은 이 대사와 함께 시무룩한 동작을 재생한다.
        /// </summary>
        public bool AsksForCare { get; }

        /// <summary>
        /// 모델이 대사를 만들지 못해 "하려던 말이 있었는데 까먹어버렸어…"로 대신한 대사인지. 화면은 이 대사와 함께 시무룩한 동작과 실망한 목소리를 낸다.
        /// </summary>
        public bool IsForgotLine { get; }

        /// <param name="text">한 줄 대사. null이면 빈 문자열로 둔다.</param>
        /// <param name="asksForCare">관리를 부탁하는 대사인지.</param>
        /// <param name="isForgotLine">하려던 말을 까먹었다는 대사인지.</param>
        /// <exception cref="ArgumentException">action이 정의되지 않은 값인 경우.</exception>
        public SpiritDialogueLine(string text, SpiritDialogueAction action = SpiritDialogueAction.Idle, bool asksForCare = false,
            bool isForgotLine = false)
        {
            if (!Enum.IsDefined(typeof(SpiritDialogueAction), action))
                throw new ArgumentException($"몸짓 {action}은(는) 정의되지 않았습니다.", nameof(action));
            Text = text ?? "";
            Action = action;
            AsksForCare = asksForCare;
            IsForgotLine = isForgotLine;
        }
    }
}
