namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>도깨비 하나를 친구에게 보이는지에 대해 지금 아는 것. 화면이 그릴 값만 담는다.</summary>
    public readonly struct SpiritVisibility
    {
        /// <summary>친구에게 숨겼는지. 서버에서 아직 읽지 못했으면 null.</summary>
        public bool? Hidden { get; }

        /// <summary>숨김 여부를 읽는 중인지.</summary>
        public bool Loading { get; }

        /// <summary>바꾸는 요청의 답을 기다리는 중인지. 이 동안에는 다시 바꿀 수 없다.</summary>
        public bool Changing { get; }

        /// <summary>마지막으로 읽거나 바꾸지 못한 사유. 없으면 null.</summary>
        public string Failure { get; }

        /// <summary>숨김 여부를 알고 있어 바꿀 수 있는지.</summary>
        public bool Known => Hidden.HasValue;

        public SpiritVisibility(bool? hidden, bool loading, bool changing, string failure)
        {
            Hidden = hidden;
            Loading = loading;
            Changing = changing;
            Failure = failure;
        }
    }
}
