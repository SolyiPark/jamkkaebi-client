namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 배경음 이름. 코드는 이 이름으로 부르고(<see cref="SoundManager.PlayMusic"/>), 실제 소리 파일은 사운드 라이브러리 에셋에서 이름마다 넣는다.
    /// </summary>
    /// <remarks>
    /// 값(숫자)은 에셋에 저장되므로 한 번 정한 숫자는 바꾸거나 다시 쓰지 않는다. 새 이름은 비어 있는 숫자로 덧붙인다.
    /// 팀의 사운드 에셋 시트(BGM 탭)의 ID가 이 이름과 같다.
    /// </remarks>
    public enum MusicTrack
    {
        /// <summary>배경음 없음(끄기).</summary>
        None = 0,
        /// <summary>타이틀·로딩·로그인.</summary>
        Title = 1,
        /// <summary>전시관(홈).</summary>
        Home = 2,
        /// <summary>작업대.</summary>
        Workbench = 3,
        /// <summary>도감.</summary>
        Collection = 4,
        /// <summary>친구.</summary>
        Friends = 5,
        /// <summary>발굴 미니게임.</summary>
        Minigame = 6,
        /// <summary>친구 전시관 방문.</summary>
        Visit = 7,
        /// <summary>뽑기 화면.</summary>
        Gacha = 8
    }
}
