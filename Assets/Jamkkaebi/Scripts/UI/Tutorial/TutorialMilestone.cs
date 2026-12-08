namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 작업대 상태로는 알 수 없어 기기에 남기는 튜토리얼 기록.
    /// </summary>
    /// <remarks>이름이 저장 키에 들어간다(<see cref="TutorialRecord"/>). 이름을 바꾸면 이미 남긴 기록을 읽지 못한다.</remarks>
    public enum TutorialMilestone
    {
        Began,               // 빈 계정으로 처음 만나 튜토리얼을 시작함
        GreetingSeen,        // 첫 인사를 봄
        TalkedToSpirit,      // 세운 도깨비에게 말을 걸어 봄
        CollectionIntroSeen, // 도감 안내를 봄
        Finished             // 끝냄(이미 진행한 계정이라 건너뛴 경우 포함)
    }
}
