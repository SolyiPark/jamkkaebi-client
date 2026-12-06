namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>공용 로딩 화면이 지금 하는 일.</summary>
    public enum LoadingOverlayStage
    {
        /// <summary>로딩이 없다. 화면도 입력 막기도 없다.</summary>
        Hidden,
        /// <summary>로딩은 시작했지만 아직 보이지 않는다. 짧은 로딩에 화면이 깜빡이지 않게 잠깐 기다린다. 입력은 막는다.</summary>
        Waiting,
        /// <summary>넘어가기 전 화면 위에 떠서 도깨비가 차오르기를 반복한다.</summary>
        Showing,
        /// <summary>로딩이 끝나 도깨비를 마저 채우는 중이다. 가득 차면 다음 화면으로 넘긴다.</summary>
        Finishing,
        /// <summary>다음 화면으로 넘긴 뒤(또는 넘기지 않고 끝낸 뒤) 사라지는 중이다.</summary>
        Leaving
    }
}
