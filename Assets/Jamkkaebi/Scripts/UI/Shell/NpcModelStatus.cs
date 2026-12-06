namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>설정창이 보이는 대사 모델(추가 파일)의 상태.</summary>
    public enum NpcModelStatus
    {
        /// <summary>이 기기나 빌드에서는 쓸 수 없다(스위치가 꺼짐, Android가 아님, 메모리가 모자람 등). 받기·지우기를 보이지 않는다.</summary>
        Unavailable,

        /// <summary>받지 않았다. 받기를 보인다.</summary>
        Missing,

        /// <summary>받는 중이다. 진행률만 보인다.</summary>
        Downloading,

        /// <summary>받아 두었다. 지우기를 보인다.</summary>
        Ready
    }
}
