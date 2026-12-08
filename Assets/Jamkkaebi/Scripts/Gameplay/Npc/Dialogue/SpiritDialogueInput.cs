namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 도깨비 상세 화면에서 도깨비에게 건네는 입력. NPC 대사 생성기의 입력 가운데 상세 화면이 쓰는 것만 담는다.
    /// 손님 관람(<see cref="Visit"/>)만 친구 전시관의 손님 입력이고 나머지는 내 전시관의 주인 입력이다.
    /// 끌어당기기(drag)는 배치 모드에서 일어나므로 여기에 없다.
    /// </summary>
    public enum SpiritDialogueInput
    {
        /// <summary>도깨비를 탭해 상세 화면에 들어갈 때의 인사. 생성기 입력 tap.</summary>
        Tap = 0,

        /// <summary>안부 묻기. 생성기 입력 ask_status.</summary>
        AskStatus = 1,

        /// <summary>관리(정화) 직후 첫 방문의 감사. 생성기 입력 care.</summary>
        Care = 2,

        /// <summary>이야기 듣기. 생성기 입력 listen_story.</summary>
        ListenStory = 3,

        /// <summary>
        /// 처음 깨어남. 최초 정화를 마친 도깨비를 처음 만났을 때의 감사다. 생성기 입력 awaken.
        /// 관리 감사(<see cref="Care"/>)와 달리 정해진 대사만 쓰고 정령의 상태를 보지 않는다.
        /// </summary>
        Awaken = 4,

        /// <summary>
        /// 이름 짓기 반응. 작업대에서 이름을 지어 준(바꾼, 되돌린) 뒤 도깨비를 처음 만났을 때 그 이름을 반긴다. 생성기 입력 name.
        /// 이름은 화면이 넘기지 않고 작업대가 남겨 둔 값을 쓴다.
        /// </summary>
        Name = 5,

        /// <summary>
        /// 손님 관람. 친구 전시관에서 그 친구의 도깨비를 탭했을 때의 인사다. 생성기 입력 visit.
        /// 손님은 도깨비를 돌보지 않고 구경만 하므로 주인 입력과 따로 <see cref="ISpiritDialogueSource.RequestVisit"/>으로만 청한다.
        /// </summary>
        Visit = 6
    }
}
