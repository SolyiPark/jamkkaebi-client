namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>대사와 함께 도깨비가 하는 몸짓. 생성기 출력의 행동 가운데 제자리 반응만 담는다.</summary>
    public enum SpiritDialogueAction
    {
        /// <summary>몸짓 없이 서 있는다.</summary>
        Idle = 0,

        /// <summary>기뻐한다.</summary>
        Positive = 1,

        /// <summary>버둥거린다.</summary>
        Struggle = 2
    }
}
