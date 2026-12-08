namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>띄운 대사가 어느 길로 나왔는지. 디버그 기록에 쓴다.</summary>
    public enum SpiritDialogueOrigin
    {
        /// <summary>띄울 것이 없는 응답.</summary>
        None,

        /// <summary>검수해 둔 고정 대사(이야기, 처음 깨어남).</summary>
        Fixed,

        /// <summary>미리 만들어 둔 대사를 바로 꺼냈다.</summary>
        Prefetched,

        /// <summary>같은 상황의 대사를 뒤에서 만들고 있어, 끝나기를 기다렸다가 꺼냈다.</summary>
        PrefetchedAfterWait,

        /// <summary>말을 건 그 자리에서 모델이 만들었다.</summary>
        Generated,

        /// <summary>규칙 기반 기본 대사. 모델이 없거나, 준비되지 않았거나, 제때 만들지 못했다.</summary>
        Default
    }
}
