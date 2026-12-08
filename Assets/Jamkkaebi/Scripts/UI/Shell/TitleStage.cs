namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>타이틀 화면(<see cref="LoadingScreen"/>)이 지금 하고 있는 일.</summary>
    public enum TitleStage
    {
        /// <summary>다음 씬을 정하고, 필요하면 기기에 남긴 로그인으로 이어 보는 중.</summary>
        Deciding,
        /// <summary>다음 씬(셸이나 로그인)을 읽는 중.</summary>
        LoadingShell,
        /// <summary>셸을 켰고, 모든 탭을 읽어 시작 탭을 보이기를 기다리는 중.</summary>
        WaitingForShell,
        /// <summary>홈 등장 연출과 서버 배치를 기다리는 중.</summary>
        ShowingHome,
        /// <summary>구멍으로 비출 대상에게 다가가는 중.</summary>
        Focusing,
        /// <summary>홈은 준비됐고, 대사 모델이 다 올라오기를 기다리는 중. 모델을 올리지 않는 기기에서는 거치지 않는다.</summary>
        WaitingForDialogue,
        /// <summary>로딩을 마치고 "화면을 터치하세요"를 띄워 플레이어가 누르기를 기다리는 중.</summary>
        WaitingForTouch,
        /// <summary>구멍을 키우며 덮개를 걷는 중.</summary>
        Revealing,
        /// <summary>덮개를 다 걷었다. 이 씬은 곧 내려간다.</summary>
        Done
    }
}
