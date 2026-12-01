namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 이름을 받은 정령이 주인에게 아직 보이지 못한 반응. 작업대에서 이름 저장이 성공하면 남기고,
    /// 도깨비 상세 화면이 그 대사를 실제로 띄우면 지운다. 기한은 없고, 그 정령을 회수해 두었어도 남는다.
    /// </summary>
    /// <remarks>
    /// 반응은 "무엇에서 무엇으로 바뀌었는지"로 갈린다(처음 지어 줌, 새 이름으로 바꿈, 원래 이름으로 되돌림).
    /// 그래서 바꾸기 전의 이름과 지금 이름을 함께 담는다. 반응을 보이기 전에 여러 번 바꿨으면 한 번의 반응으로 묶는다:
    /// 바꾸기 전은 처음 값, 지금 이름은 마지막 값이다.
    /// </remarks>
    public sealed class NpcNamingReaction
    {
        /// <summary>바꾸기 전에 보이던 이름. 모르면 null.</summary>
        public string PreviousName { get; }

        /// <summary>저장된 이름. 기본 이름으로 되돌렸으면 기본 이름이다. 모르면 null.</summary>
        public string Name { get; }

        /// <summary>기본 이름. 모르면 null이고, 대사 생성기는 페르소나의 이름을 기본 이름으로 본다.</summary>
        public string DefaultName { get; }

        /// <summary>이름을 비워 보내 기본 이름으로 되돌렸는지. 기본 이름을 모를 때만 되돌림을 가르는 데 쓰인다.</summary>
        public bool Reset { get; }

        public NpcNamingReaction(string previousName, string name, string defaultName, bool reset)
        {
            PreviousName = Blank(previousName);
            Name = Blank(name);
            DefaultName = Blank(defaultName);
            Reset = reset;
        }

        /// <summary>
        /// 반응을 보이기 전에 이름을 다시 바꿨을 때의 반응. 바꾸기 전 이름은 그대로 두고 지금 이름과 되돌림 여부만 바꾼다.
        /// 기본 이름은 새로 알게 됐으면 그것을, 아니면 알던 것을 쓴다.
        /// </summary>
        public NpcNamingReaction RenamedAgain(string name, string defaultName, bool reset) =>
            new NpcNamingReaction(PreviousName, name, Blank(defaultName) ?? DefaultName, reset);

        /// <summary>담긴 값이 모두 같은지. 같은 이름을 다시 저장해 달라진 것이 없는 반응을 가려낼 때 쓴다.</summary>
        public bool SameAs(NpcNamingReaction other) =>
            other != null && PreviousName == other.PreviousName && Name == other.Name && DefaultName == other.DefaultName &&
            Reset == other.Reset;

        private static string Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
