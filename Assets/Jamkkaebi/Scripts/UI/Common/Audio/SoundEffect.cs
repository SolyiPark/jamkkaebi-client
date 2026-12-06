namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 효과음 이름. 코드는 이 이름으로 부르고(<see cref="SoundManager.Play"/>), 실제 소리 파일은 사운드 라이브러리 에셋에서 이름마다 넣는다.
    /// </summary>
    /// <remarks>
    /// 값(숫자)은 에셋에 저장되므로 한 번 정한 숫자는 바꾸거나 다시 쓰지 않는다. 새 이름은 비어 있는 숫자로 덧붙인다.
    /// 무리별로 숫자 구간을 나눠 두었다(화면 공통 1~, 발굴 20~, 작업대·도감 40~, 뽑기·보상 60~, 전시관 70~, 기타 80~).
    /// 팀의 사운드 에셋 시트(SFX 탭)의 ID가 이 이름과 같다.
    /// </remarks>
    public enum SoundEffect
    {
        /// <summary>소리 없음.</summary>
        None = 0,

        // 화면 공통
        /// <summary>버튼을 눌렀다(기본 누르기).</summary>
        UiTap = 1,
        /// <summary>뒤로 가기·취소·닫기.</summary>
        UiBack = 2,
        /// <summary>아래 탭(전시관·작업대·도감·친구)을 바꿨다.</summary>
        TabSwitch = 3,
        /// <summary>팝업이 열렸다.</summary>
        PopupOpen = 4,
        /// <summary>팝업이 닫혔다.</summary>
        PopupClose = 5,
        /// <summary>설정의 켜기/끄기를 눌렀다.</summary>
        Toggle = 6,
        /// <summary>할 수 없는 동작·실패 안내.</summary>
        Error = 7,

        // 발굴 미니게임
        /// <summary>타일 덮개가 깨져 내용물이 열렸다(빈 칸).</summary>
        DigTile = 20,
        /// <summary>정찰 도구로 3×3을 살폈다.</summary>
        DigScout = 21,
        /// <summary>유물이 다쳤다(손상도가 올라 화면 가장자리가 붉게 번쩍일 때).</summary>
        DigDamage = 22,
        /// <summary>유물(형상) 칸을 열었다.</summary>
        DigFound = 23,
        /// <summary>판을 깼다.</summary>
        MinigameClear = 24,
        /// <summary>판을 실패했다.</summary>
        MinigameFail = 25,
        /// <summary>강화된 덮개의 강화만 벗겨졌다(아직 열리지 않음).</summary>
        DigReinforced = 26,
        /// <summary>위협 타일을 열었다.</summary>
        DigThreat = 27,
        /// <summary>도움 타일이 한 줄을 열기 시작했다.</summary>
        DigHelper = 28,
        /// <summary>정성 보너스 타일을 열었다.</summary>
        DigBonus = 29,
        /// <summary>누른 칸에 도구를 쓰지 못했다(이미 열림, 남은 횟수 없음).</summary>
        DigRejected = 30,
        /// <summary>도구를 바꿨다.</summary>
        ToolSelect = 31,
        /// <summary>판이 시작됐다.</summary>
        MinigameStart = 32,

        // 작업대·도감
        /// <summary>정화를 시작했다.</summary>
        PurifyStart = 40,
        /// <summary>정화 결과를 받았다.</summary>
        PurifyDone = 41,
        /// <summary>도감에 등록했다(복원 완료).</summary>
        CollectionRegister = 42,
        /// <summary>건물을 강화했다.</summary>
        BuildingUpgrade = 43,
        /// <summary>도감 페이지를 넘겼다.</summary>
        CollectionPageTurn = 44,

        // 뽑기·보상
        /// <summary>뽑기 결과가 드러났다.</summary>
        GachaReveal = 60,
        /// <summary>보상을 받았다.</summary>
        Reward = 61,
        /// <summary>뽑기를 시작했다.</summary>
        GachaStart = 62,
        /// <summary>정성을 얻었다(숫자가 떠오를 때).</summary>
        JeongseongGain = 63,

        // 전시관
        /// <summary>배치 모드에서 물건을 내려놓았다.</summary>
        HousingPlace = 70,
        /// <summary>배치 모드에서 물건을 돌렸다.</summary>
        HousingRotate = 71,
        /// <summary>배치 모드에서 물건을 집어 들었다.</summary>
        HousingPickUp = 72,
        /// <summary>전시관의 도깨비를 눌렀다.</summary>
        DokkaebiTap = 73,

        // 기타
        /// <summary>스크린샷을 찍었다.</summary>
        ScreenshotShutter = 80,
        /// <summary>도깨비가 말을 걸었다.</summary>
        DokkaebiTalk = 81
    }
}
