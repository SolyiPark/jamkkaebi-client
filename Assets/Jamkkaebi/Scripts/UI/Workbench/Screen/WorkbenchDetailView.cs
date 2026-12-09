using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 유물 상세, 정화 중(임시 결과 버튼), 정산 결과, 요청 실패 화면을 그린다.
    /// 홈과 같은 캔버스를 쓰며, 그릴 때마다 이전 화면을 지운다. 버튼은 이벤트로 알린다.
    /// </summary>
    /// <remarks>
    /// 최초 정화 중인 유물 상세(<see cref="RenderRelic"/>)는 시안 WorkbenchDetail_intergrated.psd대로,
    /// 정령 상세(<see cref="RenderSpirit"/>)는 시안 WorkbenchRelicDetail_integrated.psd대로 캔버스 전체에 그리고,
    /// 셸의 바가 그 위에 겹친다. 나머지 화면은 바가 덮지 않는 자리(생성자의 root)에 그린다.
    /// </remarks>
    public sealed class WorkbenchDetailView
    {
        // ---------- 유물 상세(시안 좌표, 1080×2400, 왼쪽 위 원점) ----------
        private const float DesignWidth = 1080;
        private const float DesignHeight = 2400;

        // 진행 단계 패널. 상단 바(시안 0~250) 아래 119에 있다. 화면이 짧아도 상단 바 밑으로 들어가지 않게 내린다.
        private const float CardTop = 369;
        private const float CardTopMargin = 16;

        // 단계 매듭의 가운데(x)와 세로 가운데. 이번 단계는 134×134, 나머지는 113×111(잠김 112×111).
        private static readonly float[] StepCenters = { 391.5f, 540, 690 };
        private const float StepCenterY = 707.5f;
        // 매듭 사이 선(46×11)의 왼쪽 위. 시안 그대로 둔다.
        private static readonly Vector2[] LinePositions = { new Vector2(437, 702), new Vector2(596, 701) };
        private const float LineWidth = 46;
        private static readonly Vector2 CurrentKnotSize = new Vector2(134, 134);
        private const float LineHeight = 11;
        // 단계 이름의 기준선. 이번 단계는 33.3pt로 더 아래, 나머지는 25pt.
        private const float StepNameBaseline = 793.4f;
        private const float CurrentNameBaseline = 814.4f;
        private const float StepNameSize = 25;
        private const float CurrentNameSize = 33.33f;
        // 마친 단계 매듭 위의 도장(매듭 왼쪽 위에서 5,5, 65×65).
        private const float StampInset = 5;
        private const float StampSize = 65;

        // 도깨비: 시안처럼 발 너비 178로, 발 가운데를 (540, 1541)에 둔다(책상 위).
        private const float DokkaebiFeetX = 540;
        private const float DokkaebiFeetY = 1541;
        private const float DokkaebiFeetWidth = 178;
        // 실루엣 뒤 흰 빛의 불투명도(시안 drop-shadow의 60%).
        internal const float GlowAlpha = .6f;   // 실루엣 뒤 흰 빛의 투명도. 상자 결과의 새 도깨비도 같은 값을 쓴다.

        // ---------- 정령 상세(시안 WorkbenchRelicDetail_integrated.psd, 같은 좌표계) ----------
        // 패널은 유물 상세보다 40 위(329)에 있다. 선명도 매듭·선·이름은 유물 상세의 단계 매듭과 같은 그림·간격이고 44 아래에 있다.
        // (시안은 58 아래지만, 양옆 매듭이 클 때 이름이 패널 아래 테두리에 붙어서 14 올렸다. 친밀도 게이지는 매듭과 가깝도록 6만 올렸다.)
        private const float SpiritCardTop = 329;
        private const float SpiritStepOffset = 44;
        // 친밀도 게이지: 테두리(141, 625, 798×44) 안쪽 3px에 채움(높이 39)을 친밀도만큼 늘인다.
        // 홈의 도깨비 상세 화면은 같은 게이지를 높이·글자만 키워 그린다(BuildIntimacyGauge의 scale).
        private static readonly Rect GaugeFrame = new Rect(141, 625, 798, IntimacyFrameHeight);
        /// <summary>게이지 테두리 그림(WorkbenchIntimacyFrame)의 높이. 양 끝 반원의 지름이다.</summary>
        internal const float IntimacyFrameHeight = 44;
        private const float GaugeInset = 3;
        private const float GaugeHeight = 39;
        // 채움이 이보다 짧으면 "N단계" 흰 글자가 흰 바탕에 놓이므로 글자를 녹색으로 칠한다(글자 오른쪽 끝 218 - 144 + 여유).
        private const float GaugeLevelCover = 90;
        // 글자 자리(테두리 기준, 배율 1): 위 글자 기준선은 테두리 위 7.1, "친밀도" 가운데는 왼쪽 끝에서 47.6,
        // "관리 정화 횟수" 가운데는 오른쪽 끝에서 86.5. 단계·횟수 기준선은 테두리 위에서 31.2, 왼쪽 21·오른쪽 23 안쪽.
        private const float GaugeTextSize = 25;
        private const float GaugeLabelRise = 7.1f;
        private const float GaugeIntimacyLabelX = 47.6f;
        private const float GaugeCareLabelX = 86.5f;
        private const float GaugeValueBaseline = 31.2f;
        private const float GaugeLevelX = 21;
        private const float GaugeCountX = 23;
        // 도깨비: 시안의 거북이(발 너비 0.432)가 432×455로 (324, 1048)에 있다 → 발 너비 186.7, 발 가운데 (540, 1501).
        private const float SpiritFeetY = 1501;
        private const float SpiritFeetWidth = 186.7f;
        // 남은 시간 줄의 기준선. 정화 버튼(위 1685) 바로 위에 붙인다(글자 아래와 버튼 위 사이 약 29).
        private const float CountdownBaseline = 1656;
        // 돌아가기 버튼: 정화 버튼(아래 끝 1839) 아래 60, 가운데. 글자는 세종학당체 41.67pt, 자간 -3.3(시안 그대로).
        private const float BackButtonLeft = 409;
        private const float BackButtonTop = 1899;
        private const float BackButtonWidth = 261;
        private const float BackButtonHeight = 92;
        private const float BackCaptionX = 540.7f;
        private const float BackCaptionBaseline = 1957.8f;
        private const float BackCaptionSize = 41.67f;
        private const float BackCaptionSpacing = -3.3f;
        private const float FadedAlpha = .6f;
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");

        // ---------- 성공 연출 ----------
        // 방 위를 검은 반투명으로 가리고, 도깨비를 상세 화면보다 크게 가운데에 둔다(발 가운데 (540, 1560), 발 너비 260).
        private const float SuccessDimAlpha = .72f;
        private const float SuccessFeetY = 1560;
        private const float SuccessFeetWidth = 260;
        // 어둡게 가리며 이전 모습이 나타나는 시간, 잠시 멈춤, 성공 후 모습으로 바뀌는 시간(초).
        private const float SuccessFadeIn = .4f;
        private const float SuccessHold = .6f;
        private const float SuccessMorph = 1.6f;
        // 다 바뀐 뒤 제목·문장이 나타나는 시간(초).
        private const float SuccessInfoFade = .4f;
        // 도장 연출: 도깨비보다 먼저, 상세의 매듭 줄을 따로 새로 그려 보이는 화면 가운데에서 크게 확대하고
        // 지금 매듭에 도장을 찍은 뒤 다음 매듭으로 옮겨 가 그 매듭을 진행 중 그림으로 바꾼다. 매듭 줄이 사라지면 도깨비가 나타난다.
        private const float KnotZoom = 1.8f; // 확대 배율
        private const float KnotZoomIn = .5f; // 줄 전체에서 지금 매듭으로 확대하는 시간
        private const float StampDrop = .25f; // 도장이 크게 떠 있다가 내려찍히는 시간
        private const float StampDropScale = 2.6f; // 내려찍기 시작할 때 도장 크기 배율
        private const float StampSettle = .1f; // 찍힌 도장이 끝난 매듭 그림으로 바뀌는 시간
        private const float StampPunch = .04f; // 찍힐 때 줄이 살짝 커졌다 돌아오는 비율
        private const float StampHold = .35f; // 찍고 멈추는 시간
        private const float KnotPan = .5f; // 다음 매듭으로 옮겨 가는 시간
        private const float KnotGrow = .2f; // 다음 매듭(잠긴 그림)이 진행 중 매듭 크기만큼 커지는 시간
        private const float KnotSwap = .25f; // 커진 다음 매듭이 진행 중 그림으로 바뀌는 시간
        private const float KnotSwapHold = .4f; // 바꾸고 멈추는 시간
        private const float KnotsOut = .4f; // 매듭 줄이 사라지는 시간
        // 도깨비 아래: 「정화 성공」 제목(세종학당체 62.5pt), 도깨비에게 생긴 변화 한 줄(Pretendard Bold 33.3pt, 경과일 줄과 같은 외곽선).
        private const float SuccessTitleBaseline = 1675;
        private const float SuccessLineBaseline = 1752;
        private const float SuccessLineGap = 50; // 변화 문장이 두 줄이면 둘째 줄 기준선을 이만큼 내린다(33.3pt의 1.5배)
        // 연출 중 아래에 깜빡이는 건너뛰기 안내. 미니게임 족자 연출(PhaseIntroPanel)과 같은 모양이다:
        // Pretendard Medium 41pt 흰색(1차 빌드 뒤 작은 글자를 36에서 키움), 0.2초 동안 나타난 뒤 1.2초 주기로 투명도 0.4~1을 오간다.
        // 확인 버튼이 있던 자리(409, 1850, 261×92)의 가운데 높이 1896(기준선 1909)에 두고, 끝 모습에서도 계속 깜빡인다.
        private const float SkipHintBaseline = 1909;
        private const float SkipHintSize = 41;
        private const float SkipHintAppear = .2f;
        private const float SkipHintPeriod = 1.2f;
        private const float SkipHintMinAlpha = .4f;
        // 가진 정성: 마지막 문장 아래에 강화 팝업의 비용 칸(하트 알약)을 1.5배로 두고, 글이 다 나타나면 판을 시작할 때의 값에서
        // 얻은 만큼 세어 올린 뒤 알약이 한 번 튄다. 얻은 정성은 세기와 함께 알약 오른쪽 옆에서 "+N"으로 떠올랐다 사라진다
        // (상자 결과와 같은 JeongseongGainFloat). 알약이 들어가면 건너뛰기 안내를 그 아래로 내린다.
        private const float SuccessJeongseongGap = 30;       // 마지막 문장 기준선에서 알약 위 끝까지
        private const float SuccessJeongseongScale = 1.5f;   // 비용 칸(133×52) 대비 배율
        private const float SuccessJeongseongCount = .9f;    // 세어 올리는 시간(초)
        private const float SuccessJeongseongPunch = .12f;   // 다 세면 알약이 커졌다 돌아오는 비율
        private const float SuccessJeongseongPunchTime = .25f;
        private const float SkipHintBelowJeongseong = 70;    // 알약 아래 끝에서 건너뛰기 안내 기준선까지
        // 난이도 선택 팝업(틀 984×960, 틀 왼쪽 위 원점). 제목 띠(150) 아래에 선명도 매듭, 그 아래에 카드 셋이 있다.
        private const float PopupHeight = 960;
        // 매듭 줄은 정령 상세의 매듭(가운데 x 391.5·540·690, 가운데 y 707.5)을 그대로 옮긴다: 틀 왼쪽(48)만큼 왼쪽, 가운데 y 260.
        private const float PopupKnotLeft = -48;
        private const float PopupKnotCenterY = 260;
        // 카드 272×452, 사이 24. 첫 카드 왼쪽 60, 위 430.
        private const float CardLeft = 60;
        private const float CardGap = 24;
        private const float CardsTop = 430;

        // ---------- 이름 바꾸기 팝업(틀 984×700, 틀 왼쪽 위 원점) ----------
        // 제목 띠(150) 아래에 안내 한 줄, 흰 이름 띠 입력칸, 이유 줄, 저장 버튼이 차례로 있다. 닫기는 X뿐이다.
        private const string RenamePopupName = "RenamePopup";

        // 건물 강화 팝업(시안 WorkbenchTowerDetail_integrated.psd). 틀 왼쪽 위 기준 좌표(시안의 틀은 x 48·y 621에서 시작).
        // 위에서부터 건물 그림, 큰 별(레벨), 이름 띠, 레벨 줄(효과·비용, 잠긴 줄은 어둡게), 강화 버튼(비용 칸), 상태 줄.
        private const string BuildingPopupName = "BuildingPopup";
        private const float BuildingPictureTop = 195;     // 경복궁 그림(1939×1108)이 높이 419에 시안 크기로 들어간다
        private const float BuildingPictureHeight = 419;
        private const float BuildingPictureWidth = 900;
        private const float BuildingStarTop = 545;        // 큰 별(80×77) 줄. 별 사이 81.5, 그림 아래 끝에 겹친다
        private const float BuildingStarWidth = 80;
        private const float BuildingStarHeight = 77;
        private const float BuildingStarPitch = 81.5f;
        private const float BuildingNamePillLeft = 251;   // 흰 이름 띠(483×74)
        private const float BuildingNamePillTop = 632;
        private const float BuildingNamePillWidth = 483;
        private const float BuildingNamePillHeight = 74;
        private const float BuildingNameSize = 41.67f;
        private const float BuildingNameBaseline = 51.8f; // 이름 띠 위에서
        private const float BuildingRowLeft = 51;         // 레벨 줄(894×81), 줄 간격 94
        private const float BuildingRowTop = 747;
        private const float BuildingRowWidth = 894;
        private const float BuildingRowHeight = 81;
        private const float BuildingRowPitch = 94;
        private const float BuildingRowStarLeft = 43;     // 줄 안의 작은 별(56×54), 겹쳐서 38.5씩
        private const float BuildingRowStarTop = 14;
        private const float BuildingRowStarWidth = 56;
        private const float BuildingRowStarHeight = 54;
        private const float BuildingRowStarPitch = 38.5f;
        // 줄 오른쪽 끝의 상태 아이콘: 잠긴 줄은 자물쇠(34×45), 연 줄은 체크(64×64 그림, 보이는 부분 약 45×35).
        // 별 왼쪽 여백(43)만큼 줄 오른쪽 끝에서 들어온 자리에 두고, 둘 다 같은 점을 가운데로 줄 세로 가운데에 놓는다.
        private const float BuildingStateRight = 851;
        private const float BuildingLockTop = 18;
        private const float BuildingDoneSize = 64;
        private static readonly Color BuildingDoneFallback = new Color32(76, 175, 80, 255);
        private const float BuildingLockWidth = 34;
        private const float BuildingLockHeight = 45;
        private const float BuildingEffectSize = 33.33f;
        private const float BuildingEffectBaseline = 52;
        private const float BuildingEffectWidth = 540;
        // 비용 칸(133×52). 2026-12-08부터 레벨 줄에는 두지 않고(해금 때 받는 정성으로 읽힐 수 있어) 강화 버튼에만 둔다.
        private const float BuildingCostWidth = 133;
        private const float BuildingCostHeight = 52;
        private const float BuildingCostSize = 29.17f;
        private const float BuildingCostBaseline = 38;    // 비용 칸 위에서
        private const float BuildingCostRight = 118;      // 비용 칸 왼쪽에서 숫자 오른쪽 끝까지

        // 최초 정화 상세의 정화 버튼(167, 1685, 747×154) 글자와 그 오른쪽의 받는 정성 칸.
        private const float PurifyCaptionX = 543.2f;      // 글자(칸이 있으면 글자와 칸 덩어리)의 가운데
        private const float PurifyCaptionWidth = 394;     // 글꼴이 없을 때 어림한 "유물 정화하기"(62.5pt)의 너비
        private const float PurifyCaptionMaxWidth = 470;  // 칸까지 버튼 안에 들어가도록 글자 너비를 이 안으로 줄인다
        private const float PurifyCaptionSlack = 4;       // 글자 상자 양옆의 여유
        // 칸은 강화 버튼(113 높이) 안의 비용 칸(133×52)을 정화 버튼 높이(154)에 맞춰 같은 비율로 키운다(181×71).
        private const float PurifyRewardScale = 154f / BuildingButtonHeight;
        private const float PurifyRewardGap = 20 * PurifyRewardScale;  // 글자 오른쪽 끝과 칸 사이
        private const float PurifyButtonMiddle = 1685 + 154 / 2f;      // 칸의 세로 가운데를 버튼 가운데(1762)에 맞춘다
        private const float BuildingButtonGap = 41;       // 마지막 줄 아래에서 버튼 위까지
        private const float BuildingButtonLeft = 219;     // 강화 버튼(546×113, 유물 정화 버튼 그림을 0.731배)
        private const float BuildingButtonWidth = 546;
        private const float BuildingButtonHeight = 113;
        private const float BuildingButtonTextSize = 50;
        private const float BuildingButtonTextX = 198;    // 비용 칸이 있을 때 글자 가운데(없으면 버튼 가운데)
        private const float BuildingButtonBaseline = 71.5f;
        private const float BuildingButtonCostLeft = 365; // 버튼 안의 비용 칸
        private const float BuildingButtonCostTop = 31;
        private const float BuildingStatusGap = 52;       // 버튼 아래에서 상태 줄 기준선까지
        private const float BuildingStatusSize = 28;
        private const float BuildingBottom = 85;          // 버튼 아래 여백
        private const float BuildingDisabledAlpha = .5f;
        private const float BuildingNoticeGap = 12;       // 꺼진 버튼을 누르면 뜨는 안내: 버튼 위에서 떠올라 사라진다
        private const float BuildingNoticeRise = 40;
        // 잠긴 줄은 시안처럼 #757575(117)를 곱한다. 불투명한 그림 위에 검은 반투명을 덮으면 곱하기와 같다.
        // 섞기는 색 공간에서 일어나므로 Linear 프로젝트에서는 117을 선형 값으로 바꿔 투명도를 정한다(Gamma면 1 - 117/255).
        private const float BuildingLockedMultiply = 117f / 255f;
        private static readonly Color BuildingDimStar = new Color(117f / 255f, 117f / 255f, 117f / 255f, 1);
        // 강화 성공 연출: 새로 밝아진 큰 별이 크게 떠 있다가 도장처럼 내려찍히고, 찍히는 순간 건물 그림이 잠깐 부풀었다 돌아온다.
        private const float LevelUpDelay = .1f;        // 다시 그린 팝업이 한 번 보인 뒤 시작한다
        private const float LevelUpStampDrop = .25f;   // 별이 내려찍히는 시간(구역 매듭 도장과 같다)
        private const float LevelUpStampScale = 2.6f;  // 내려찍기 시작할 때 별 크기 배율
        private const float LevelUpStarPunch = .18f;   // 찍힐 때 별이 커졌다 돌아오는 비율
        private const float LevelUpStarPunchTime = .2f;
        private const float LevelUpPicturePop = .08f;  // 건물 그림이 부푸는 비율
        private const float LevelUpPicturePopTime = .35f;
        private static readonly Color BuildingRowFallback = new Color32(222, 215, 210, 255); // #ded7d2
        private static readonly Color BuildingCostFallback = new Color(1, 1, 1, .5f);
        private static readonly Color BuildingStarFallback = new Color32(255, 182, 0, 255);
        private const string BuildingEmphasisColor = "#AA5858";
        private const float RenamePopupHeight = 700;
        private const float RenameSideMargin = 72;
        private const float RenameHintBaseline = 240;
        private const float RenameHintSize = 41;
        // 정령 상세의 이름 띠 430×68을 같은 비율(약 1.77배)로 키운다.
        private const float RenameFieldWidth = 760;
        private const float RenameFieldHeight = 120;
        private const float RenameFieldTop = 280;
        private const float RenameFieldPadding = 48;
        // 상세 이름 33.3pt를 띠와 같은 비율로 키운 크기.
        private const float RenameFieldTextSize = 56;
        private const float RenameErrorBaseline = 470;
        private const float RenameErrorSize = 32;
        // 공용 버튼(미니게임 결과 팝업의 ResultButton, 325×114)을 가운데에 하나 둔다. 글자는 SemiBold 56pt(CommonPopup.AddButton).
        private const float RenameButtonTop = 520;
        private const float RenameButtonWidth = CommonPopup.ButtonWidth;
        private static readonly Color RenameHintInk = new Color32(112, 105, 105, 255);       // #706969(팝업 띠와 같은 색)
        private static readonly Color RenamePlaceholderInk = new Color32(188, 188, 188, 255); // #bcbcbc(연필과 같은 색)
        private static readonly Color RenameErrorInk = new Color32(184, 46, 53, 255);        // #b82e35
        private static readonly Color RenameSaveInk = new Color32(43, 128, 110, 255);        // #2b806e(결과 팝업 '다음 단계')
        private const float CardWidth = 272;
        private const float CardHeight = 452;
        // 카드 안: 난이도 이름(윗부분 무늬 위), 흰 판(y 155~423) 위의 효과·나눔선·선명도 변화·받는 정성. 기준선은 카드 위에서 잰다.
        // 받는 정성은 건물 강화 줄의 비용 칸(133×52)을 그대로 쓰고, 흰 판 위아래 여백이 같도록 위의 글을 함께 올렸다.
        private const float CardNameBaseline = 100;
        private const float CardNameSize = 54;
        private const float CardEffectBaseline = 218;
        private const float CardEffectSize = 36;
        private const float CardDividerTop = 252;
        private const float CardDividerWidth = 180;
        private const float CardResultBaseline = 308;
        private const float CardResultSize = 30;
        private const float CardLockedBaseline = 234; // 두 줄. 받는 정성 칸 위 빈자리의 가운데
        private const float CardLockedSize = 28;
        private const float CardRewardTop = 334;      // 고를 수 없는 카드도 같은 높이에 두어 세 카드를 나란히 견준다
        // 고를 수 없는 카드는 흑백 재질에 어둡게 칠하고 이름도 회색으로 둔다.
        private static readonly Color CardDisabledTint = new Color(.62f, .62f, .62f, 1);
        private static readonly Color CardDisabledName = new Color(.8f, .8f, .8f, 1);
        // 받는 정성 숫자. 강화 비용(쓰는 정성)과 달리 얻는 정성이라 초록(친구 화면·결과 팝업과 같은 #2b806e)으로 쓴다.
        private static readonly Color CardRewardInk = new Color32(43, 128, 110, 255);
        private static readonly Color CardRewardDisabledInk = new Color32(110, 110, 110, 255); // #6e6e6e
        private static readonly Color DisabledFallback = new Color32(170, 170, 170, 255);
        // 요청 결과 알약: 돌아가기 버튼 아래(2064)와 하단 바(위 끝 2136) 사이에 낮게 둔다.
        private const float SpiritStatusTop = 2064;
        private const float SpiritStatusHeight = 70;
        // 화면 가운데에 잠깐 뜨는 안내(정화 실패 등). 미니게임의 "이미 열린 칸이에요"와 같은 시간에 사라진다.
        private const float NoticeHeight = 96;
        private const float NoticeDuration = 1.2f;
        private const float NoticeHoldRatio = .5f;

        private static readonly Color DesignWall = new Color32(213, 207, 203, 255);
        private static readonly Color DeskFallback = new Color32(60, 52, 50, 255);
        private static readonly Color PanelFallback = new Color32(242, 242, 242, 255);
        private static readonly Color TextInk = new Color32(56, 56, 56, 255);      // #383838
        private static readonly Color StepInk = new Color32(112, 105, 105, 255);   // #706969
        private static readonly Color CurrentInk = new Color32(161, 96, 96, 255);  // #a16060
        private static readonly Color LineReached = new Color32(161, 96, 96, 255); // #a16060
        private static readonly Color LineLocked = new Color32(211, 209, 209, 255); // #d3d1d1
        private static readonly Color PurifyFallback = new Color32(115, 173, 176, 255);
        private static readonly Color CloseFallback = new Color32(146, 146, 146, 255);
        private static readonly Color GaugeInk = new Color32(61, 115, 108, 255);      // #3d736c
        private static readonly Color GaugeFillFallback = new Color32(145, 188, 179, 255); // #91bcb3
        private static readonly Color CountdownInk = new Color32(201, 65, 65, 255);   // #c94141
        private static readonly Color PencilInk = new Color32(188, 188, 188, 255);    // #bcbcbc
        // 난이도 버튼 색(그림이 없을 때). 쉬움·보통·어려움.
        private static readonly Color[] DifficultyFallback =
        {
            new Color32(146, 172, 125, 255), new Color32(113, 152, 184, 255), new Color32(183, 113, 113, 255)
        };
        // 시대 칩 색(그림이 없을 때). 삼국·고려·조선 띠의 옅은 색. 상자 연출의 결과 화면도 같은 칩을 쓴다(GachaReveal).
        internal static readonly Color[] EraChipFallback =
        {
            new Color32(191, 162, 87, 255), new Color32(115, 173, 176, 255), new Color32(108, 131, 182, 255)
        };

        private readonly RectTransform _root;
        private readonly RectTransform _fullRoot;
        private readonly Font _font;
        private readonly WorkbenchHomeArt _art;
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        private Text _status;
        private TMP_Text _relicStatus;
        private RectTransform _relicStatusBox;
        private RectTransform _card;
        private float _cardTop = CardTop;
        private float _topInset;
        // 정령 상세의 남은 시간(1초마다 Tick이 고친다)과 화면 가운데 안내.
        private TMP_Text _countdown;
        private Clarity _countdownNext;
        private DateTime _countdownAt;
        private RectTransform _design;
        private RectTransform _notice;
        private CommonPopup _difficultyPopup; // 난이도 선택 팝업. 떠 있지 않으면 null.
        private CommonPopup _renamePopup; // 이름 바꾸기 팝업. 떠 있지 않으면 null.
        private TMP_Text _renameMessage; // 이름 바꾸기 팝업의 이유·진행 줄.
        private TMP_Text _buildingStatus; // 건물 강화 팝업의 진행·결과 줄.
        private readonly List<Image> _buildingStars = new List<Image>(); // 강화 팝업의 큰 별(레벨 순서)
        private RectTransform _buildingPicture;
        // 강화 성공 연출. 연출 중이 아니면 _stampStar가 null이다.
        private Image _stampStar;
        private Image _stampSlot; // 별이 찍히기 전까지 자리에 보이는 어두운 별
        private float _levelUpElapsed;
        private CanvasGroup _noticeGroup;
        private Vector2 _noticeStart;
        private float _noticeElapsed;
        private float _noticeRise;
        // 성공 연출
        private Image _successDim;
        private CanvasGroup _successGroup;
        private Image _successGlow;
        private Image _successBefore;
        private Image _successAfter;
        private float _successAfterAlpha;
        // 같은 그림끼리 바뀌면(흑백↔원래 색, 반투명↔불투명) 두 장을 겹치지 않고 한 장의 채도·투명도만 바꾼다.
        // 겹치면 반투명끼리 더해져 중간에 진해졌다가 끝에서 다시 옅어진다.
        private Material _successBlend;
        private Vector2 _successSaturation; // (이전, 이후) 채도 0~1
        private Vector2 _successAlpha; // (이전, 이후) 투명도
        private float _successElapsed;
        private float _successTotal;
        private bool _successChanges; // 성공 전후 도깨비 모습이 다른지. 같으면 멈춤·바뀌기 시간을 건너뛴다.
        private float _successInfoEnd; // 제목·문장이 다 나타나는 시각. 가진 정성을 세는 것은 이때 시작한다.
        private CanvasGroup _successInfo;
        private RectTransform _successJeongseongPill; // 가진 정성 알약. 그리지 않으면 null.
        private TMP_Text _successJeongseong;
        private TMP_Text _successGain;                // 떠오르는 "+N". 얻은 것이 없으면 null.
        private float _successGainBaseline;
        private (int From, int To) _successJeongseongRange;
        private TMP_Text _successHint;
        private float _successHintTime; // 끝 모습에서도 깜빡이도록 연출 시간과 따로 센다
        private BuildingAwardReveal _buildingAward; // 새 건물 획득 연출. 떠 있지 않으면 null
        private StreakReveal _streakReveal;         // 연속 기록 연출. 떠 있지 않으면 null
        // 도장 연출: 매듭 줄 층, 확대·이동하는 줄 묶음, 도장 차례, 매듭 줄이 사라지는 시각(도깨비가 나타나기 시작하는 시각)
        private CanvasGroup _knotLayer;
        private RectTransform _knotRig;
        private readonly List<CanvasGroup> _knotRows = new List<CanvasGroup>();
        private readonly List<KnotBeat> _knotBeats = new List<KnotBeat>();
        private float _knotsEnd;

        /// <summary>도장 하나: 찍기 시작하는 시각, 찍는 매듭·다음 매듭 순번, 찍기 전·찍은 뒤·다음 매듭이 바뀐 뒤 줄, 내려찍는 도장.</summary>
        private sealed class KnotBeat
        {
            public float Start;
            public int Stamp;
            public int Next;
            public CanvasGroup From;
            public CanvasGroup Stamped;
            public CanvasGroup To;
            public Image Flying;
            public RectTransform LineFill;
            public RectTransform Grow;
            public Vector2 GrowScale;
            public TMP_Text GrowName;
            public Vector2 GrowNameFrom;
        }

        public IReadOnlyDictionary<string, Button> Buttons => _buttons;

        public event Action BackClicked;
        public event Action PurifyClicked;

        /// <summary>새 건물 획득 연출이 끝 모습일 때 화면을 눌렀다(연출 중에 누르면 끝 모습으로 건너뛸 뿐이다).</summary>
        public event Action NoticeConfirmed;

        /// <summary>연속 기록 연출이 끝 모습일 때 화면을 눌렀다(연출 중에 누르면 끝 모습으로 건너뛸 뿐이다).</summary>
        public event Action StreakConfirmed;

        /// <summary>건물 강화 팝업의 "강화하기"를 눌렀다.</summary>
        public event Action LevelUpClicked;
        public event Action RetryClicked;
        public event Action<MinigameDifficulty> DifficultySelected;
        public event Action RenameClicked;
        public event Action<string> RenameSubmitted;
        public event Action RenameCancelled;
        public event Action Rebuilt;

        /// <summary>성공 화면이 끝 모습일 때 화면을 누르면 알린다(연출 중에 누르면 끝 모습으로 건너뛸 뿐이다).</summary>
        public event Action SuccessFinished;

        /// <summary>성공 연출이 바뀌는 중이거나 끝 모습에서 누르기를 기다리는지.</summary>
        public bool SuccessShowing => _successDim;

        /// <summary>성공 연출이 끝 모습까지 갔는지.</summary>
        public bool SuccessDone => _successDim && _successElapsed >= _successTotal;

        /// <summary>성공 연출의 가진 정성 알약. 그리지 않았으면(가진 정성을 모름) null. 튜토리얼 정성 설명이 가리킨다.</summary>
        public RectTransform SuccessJeongseongPill => _successJeongseongPill;

        /// <summary>화면 가운데에 잠깐 띄운 안내 문장(<see cref="ShowCenterNotice"/>). 떠 있지 않으면 null.</summary>
        public string Notice => _notice ? _notice.GetComponentInChildren<TMP_Text>(true).text : null;

        /// <summary>난이도 선택 팝업이 떠 있는지.</summary>
        public bool DifficultyPopupShowing => _difficultyPopup != null && _difficultyPopup.Root;

        /// <summary>이름 바꾸기 입력칸. 열려 있을 때만 값이 있다.</summary>
        public TMP_InputField RenameInput { get; private set; }

        /// <summary>이름 바꾸기 팝업이 떠 있는지.</summary>
        public bool RenamePopupShowing => _renamePopup != null && _renamePopup.Root;

        /// <param name="root">바가 덮지 않는 자리. 정령 상세·정화 중·결과·재전송 화면을 그린다.</param>
        /// <param name="font">root에 그리는 화면의 글꼴.</param>
        /// <param name="fullRoot">캔버스 전체. 유물 상세를 그린다. 생략하면 root에 그린다.</param>
        /// <param name="art">유물 상세의 그림·글꼴. 생략하면 단색 상자와 TMP 기본 글꼴로 그린다(EditMode 테스트).</param>
        public WorkbenchDetailView(RectTransform root, Font font, RectTransform fullRoot = null, WorkbenchHomeArt art = null)
        {
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            _font = font ? font : throw new ArgumentNullException(nameof(font));
            _fullRoot = fullRoot ? fullRoot : root;
            _art = art;
        }

        /// <summary>
        /// 셸의 바가 화면을 덮는 높이(화면 높이에 대한 비율). 유물 상세의 단계 패널이 상단 바 밑으로 들어가지 않게 한다.
        /// </summary>
        public void SetInsets(float top, float bottom)
        {
            _topInset = Mathf.Clamp01(top);
            PlaceCard();
        }

        /// <summary>
        /// 최초 정화 중인 유물 상세(시안 WorkbenchDetail_intergrated.psd). 위에서부터 시대 칩·제목 띠·세 단계 매듭·안내가 든 패널,
        /// 책상 위의 도깨비와 정화 버튼이 있다.
        /// </summary>
        /// <remarks>
        /// 도깨비는 봉인을 풀기 전에는 검은 실루엣에 흰 빛을 두르고, 봉인을 풀면 흑백, 기억을 되찾으면 원래 색이다.
        /// 정화 버튼 아래의 돌아가기 버튼이 <see cref="BackClicked"/>를 알린다. 빈 곳을 눌러서는 돌아가지 않는다.
        /// </remarks>
        public void RenderRelic(RelicDetailData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            RectTransform design = BuildDesign();
            BuildRoom(design);
            BuildDokkaebi(design, data);
            BuildCard(design, data);

            Image purify = Fill("Purify", design, _art ? _art.purifyButton : null, PurifyFallback, 167, 1685, 747, 154);
            WorkbenchHomeView.Press(purify, () => PurifyClicked?.Invoke());
            Register("Purify", purify.GetComponent<Button>());
            TMP_Text caption = DesignText("PurifyCaption", design, _art ? _art.titleFont : null, data.PurifyButton, 62.5f, Color.white,
                PurifyCaptionX, 1780.5f, 700);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40;
            caption.fontSizeMax = 62.5f;
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;
            if (data.Jeongseong is int reward) BuildPurifyReward(design, caption, reward);

            BuildBackButton(design);
            BuildRelicStatus(design, 2004);
            PlaceCard();
            End();
        }

        /// <summary>
        /// 최초 정화 상세의 정화 버튼 글자 오른쪽에 받는 정성 "+N" 칸을 둔다. 난이도 선택 카드의 칸과 같은 하트 알약·초록 숫자이고,
        /// 크기는 강화 버튼 안의 비용 칸과 같은 비율이 되도록 버튼 높이에 맞춰 키운다.
        /// 글자와 칸을 한 덩어리로 보고 버튼 가운데에 놓는다. 칸은 누르기를 받지 않아 눌러도 버튼이 눌린다.
        /// </summary>
        private void BuildPurifyReward(RectTransform design, TMP_Text caption, int reward)
        {
            // 글꼴이 없으면(TMP 기본 글꼴도 없는 테스트) 잴 수 없으니 시안의 글자 너비로 어림한다.
            float measured = caption.font ? caption.GetPreferredValues(caption.text, 0, 0).x : PurifyCaptionWidth;
            float textWidth = Mathf.Min(measured, PurifyCaptionMaxWidth);
            float width = BuildingCostWidth * PurifyRewardScale;
            float height = BuildingCostHeight * PurifyRewardScale;
            float left = PurifyCaptionX - (textWidth + PurifyRewardGap + width) / 2;
            // 글자 상자를 글자 너비로 줄여 왼쪽으로 옮긴다(가운데 정렬이라 상자 가운데가 글자 가운데다).
            // 자동 크기가 반올림 오차로 글자를 줄이지 않게 양옆에 조금 여유를 둔다.
            RectTransform text = caption.rectTransform;
            text.anchoredPosition = new Vector2(left - PurifyCaptionSlack, text.anchoredPosition.y);
            text.sizeDelta = new Vector2(textWidth + PurifyCaptionSlack * 2, text.sizeDelta.y);

            Image pill = Fill("PurifyReward", design, _art ? _art.levelUpCostPill : null, BuildingCostFallback,
                left + textWidth + PurifyRewardGap, PurifyButtonMiddle - height / 2, width, height);
            pill.raycastTarget = false;
            RewardAmount(pill.rectTransform, reward, CardRewardInk, PurifyRewardScale);
        }

        /// <summary>상세 책상 윗면 가운데(시안 좌표). 넓은 화면에서 방 그림을 이 점을 중심으로 키운다.</summary>
        private static readonly Vector2 RoomFocus = new Vector2(DesignWidth / 2, 1350 + 3);

        /// <summary>벽·창문·책상과 책상 아래쪽을 어둡게 하는 그라데이션. 유물 상세와 정령 상세가 같다.</summary>
        private void BuildRoom(RectTransform design)
        {
            // 방 그림은 누르기를 받지 않는다(누를 것은 버튼뿐이다).
            // 넓은 화면에서는 방 그림 전체가 책상 윗면 가운데를 중심으로 커져 양옆을 채운다. 도깨비·패널·버튼은 커지지 않는다.
            RectTransform room = DesignUI.ZoomLayer("Room", design, RoomFocus);
            Fill("Wall", room, _art ? _art.wall : null, DesignWall, 0, 0, DesignWidth, DesignHeight).raycastTarget = false;
            Fill("Window", room, _art ? _art.detailWindow : null, Color.clear, 0, 122, DesignWidth, 1052).raycastTarget = false;
            Fill("Desk", room, _art ? _art.detailDesk : null, DeskFallback, 0, 1350, DesignWidth, 1050).raycastTarget = false;
            Fill("Shade", room, _art ? _art.shade : null, Color.clear, 0, 1201, DesignWidth, 1199).raycastTarget = false;
        }

        /// <summary>정화 버튼 아래의 돌아가기 버튼(상세의 닫기 그림 261×92). 누르면 <see cref="BackClicked"/>를 알린다.</summary>
        private void BuildBackButton(RectTransform design)
        {
            Image close = Fill("Close", design, _art ? _art.closeButton : null, CloseFallback, BackButtonLeft, BackButtonTop,
                BackButtonWidth, BackButtonHeight);
            WorkbenchHomeView.Press(close, () => BackClicked?.Invoke());
            Register("Close", close.GetComponent<Button>());
            ButtonSound.Attach(close.GetComponent<Button>(), SoundEffect.UiBack);
            TMP_Text caption = DesignText("CloseCaption", design, _art ? _art.titleFont : null, WorkbenchText.BackButton,
                BackCaptionSize, Color.white, BackCaptionX, BackCaptionBaseline, BackButtonWidth - 21);
            caption.characterSpacing = BackCaptionSpacing;
        }

        /// <summary>책상 위의 도깨비. 발을 기준으로 시안과 같은 크기·자리에 놓고 공개 단계에 맞춰 칠한다.</summary>
        private void BuildDokkaebi(RectTransform design, RelicDetailData data)
        {
            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, DokkaebiFeetY, DokkaebiFeetWidth);
                if (data.RevealLevel == RevealLevel.Silhouette && portrait.glow)
                {
                    // 빛 그림은 원본보다 사방이 GlowMargin(원본 px)만큼 크다. 같은 배율로 키워 윤곽을 맞춘다.
                    float margin = WorkbenchHomeArt.GlowMargin * at.width / portrait.sprite.rect.width;
                    Image glow = Fill("Glow", design, portrait.glow, Color.white, at.x - margin, at.y - margin,
                        at.width + margin * 2, at.height + margin * 2);
                    glow.color = new Color(1, 1, 1, GlowAlpha);
                }
                Image dokkaebi = Fill("Dokkaebi", design, portrait.SpriteFor(data.RevealLevel), Color.white, at.x, at.y,
                    at.width, at.height);
                ApplyReveal(dokkaebi, data.RevealLevel);
                return;
            }
            // 그림이 없으면 시안의 도깨비 자리를 상자로 채운다.
            ApplyReveal(Fill("Dokkaebi", design, null, Color.white, 278, 1045, 524, 498), data.RevealLevel);
        }

        /// <summary>봉인 중에는 검은 실루엣, 봉인을 풀면 흑백(재질이 없으면 회색), 기억을 되찾으면 원래 색.</summary>
        private void ApplyReveal(Image image, RevealLevel level) => ApplyLook(image, WorkbenchViewDataBuilder.LookOf(level));

        /// <summary>
        /// 도깨비 모습대로 칠한다. 실루엣은 검게, 흑백은 흑백 재질(없으면 회색), 흐려짐은 반투명, 재봉인은 흑백 반투명이다.
        /// 흑백 재질은 그림이 있을 때만 쓴다(상자에 쓰면 색이 사라진다).
        /// </summary>
        private void ApplyLook(Image image, DokkaebiLook look)
        {
            image.material = null;
            switch (look)
            {
                case DokkaebiLook.Silhouette:
                    image.color = Color.black;
                    break;
                case DokkaebiLook.Form:
                case DokkaebiLook.Resealed:
                    if (_art && _art.grayscale && image.sprite)
                    {
                        image.material = _art.grayscale;
                        image.color = Color.white;
                    }
                    else image.color = new Color(.6f, .6f, .6f);
                    if (look == DokkaebiLook.Resealed) image.color = new Color(image.color.r, image.color.g, image.color.b, FadedAlpha);
                    break;
                case DokkaebiLook.Faded:
                    image.color = new Color(1, 1, 1, FadedAlpha);
                    break;
                default:
                    image.color = Color.white;
                    break;
            }
        }

        /// <summary>진행 단계 패널: 시대 칩, 제목 띠, 세 단계 매듭과 이름, 안내 문구.</summary>
        private void BuildCard(RectTransform design, RelicDetailData data)
        {
            // 패널과 그 안의 것은 한 층에 시안 좌표 그대로 놓고, 층을 내려 상단 바를 피한다(PlaceCard).
            _card = WorkbenchHomeView.Rect("Card", design, 0, 0, DesignWidth, DesignHeight);
            _cardTop = CardTop;
            Fill("Panel", _card, _art ? _art.detailPanel : null, PanelFallback, 86, CardTop, 909, 642);

            int era = WorkbenchHomeView.EraIndexOf(data.EraName);
            Sprite chipSprite = _art ? _art.EraChipOf(era) : null;
            Fill("Era", _card, chipSprite, era >= 0 ? EraChipFallback[era] : CloseFallback, 478, 471, 123, 50);
            TMP_Text eraLabel = DesignText("EraName", _card, _art ? _art.bodyFont : null, data.EraName, 29.17f, Color.white,
                539.2f, 506.3f, 110);
            eraLabel.fontWeight = FontWeight.SemiBold;

            Fill("TitleBar", _card, _art ? _art.titleBar : null, Color.white, 273, 545, 535, 66);
            TMP_Text title = DesignText("Title", _card, _art ? _art.titleFont : null, data.Title, 33.33f, TextInk,
                539.2f, 587.9f, 500);
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 33.33f;

            BuildSteps(_card, data.Steps.Select(step => (step.Phase.ToString(), step.Name, step.State)).ToList(), 0);

            TMP_Text notice = DesignText("Notice", _card, _art ? _art.bodyFont : null, data.Notice, 29.17f, TextInk, 540.3f, 887.2f, 800);
            notice.fontWeight = FontWeight.Regular;
        }

        /// <summary>
        /// 세 단계 매듭. 마친 단계는 옅은 매듭에 '完' 도장, 이번 단계는 크고 진한 매듭, 잠긴 단계는 회색 매듭이다.
        /// 사이의 선은 다다른 단계 쪽이면 붉은색, 잠긴 단계 쪽이면 회색이다. 정령 상세의 선명도 매듭도 같은 그림이다.
        /// </summary>
        /// <param name="steps">왼쪽부터 매듭의 이름(오브젝트 이름 Step_{Id}·Name_{Id})·화면 이름·상태.</param>
        /// <param name="offsetY">유물 상세의 매듭 자리에서 아래로 내릴 거리.</param>
        private void BuildSteps(RectTransform card, IReadOnlyList<(string Id, string Name, PhaseStepState State)> steps,
            float offsetY)
        {
            int count = Mathf.Min(steps.Count, StepCenters.Length);
            for (int i = 1; i < count; i++)
            {
                Vector2 at = LinePositions[i - 1];
                Fill("Line_" + i, card, null, steps[i].State == PhaseStepState.Locked ? LineLocked : LineReached,
                    at.x, at.y + offsetY, LineWidth, LineHeight);
            }

            for (int i = 0; i < count; i++)
            {
                var step = steps[i];
                (Sprite sprite, Vector2 size, Color fallback) = step.State switch
                {
                    PhaseStepState.Done => (_art ? _art.stepDone : null, new Vector2(113, 111), new Color32(232, 224, 224, 255)),
                    PhaseStepState.Current => (_art ? _art.stepCurrent : null, CurrentKnotSize, new Color32(248, 248, 248, 255)),
                    _ => (_art ? _art.stepLocked : null, new Vector2(112, 111), new Color32(216, 216, 216, 255))
                };
                float left = StepCenters[i] - size.x / 2;
                float top = StepCenterY + offsetY - size.y / 2;
                Image knot = Fill("Step_" + step.Id, card, sprite, fallback, left, top, size.x, size.y);
                if (step.State == PhaseStepState.Done)
                    Fill("Stamp", knot.rectTransform, _art ? _art.stepStamp : null, LineReached, StampInset, StampInset,
                        StampSize, StampSize);

                bool current = step.State == PhaseStepState.Current;
                TMP_Text name = DesignText("Name_" + step.Id, card, _art ? _art.titleFont : null, step.Name,
                    current ? CurrentNameSize : StepNameSize, current ? CurrentInk : StepInk, StepCenters[i],
                    (current ? CurrentNameBaseline : StepNameBaseline) + offsetY, 180);
                if (_art && _art.stepOutline) name.fontSharedMaterial = _art.stepOutline;
            }
        }

        /// <summary>요청 결과를 알릴 문장. 닫기 버튼 아래(시안 y = top, 높이 height)의 반투명 알약 안에 보이고, 비어 있으면 감춘다.</summary>
        private void BuildRelicStatus(RectTransform design, float top, float height = 96)
        {
            Image box = Fill("Status", design, WorkbenchUI.PillSprite, new Color(1, 1, 1, .88f), 70, top, 940, height);
            box.color = new Color(1, 1, 1, .88f);
            box.type = Image.Type.Sliced;
            _relicStatusBox = box.rectTransform;
            RectTransform text = WorkbenchHomeView.Rect("Text", _relicStatusBox, 30, 0, 880, height);
            _relicStatus = text.gameObject.AddComponent<TextMeshProUGUI>();
            if (_art && _art.bubbleFont) _relicStatus.font = _art.bubbleFont;
            _relicStatus.fontSize = 30;
            _relicStatus.enableAutoSizing = true;
            _relicStatus.fontSizeMin = 22;
            _relicStatus.fontSizeMax = 30;
            _relicStatus.color = TextInk;
            _relicStatus.alignment = TextAlignmentOptions.Center;
            _relicStatus.textWrappingMode = TextWrappingModes.Normal;
            _relicStatus.raycastTarget = false;
            _relicStatus.text = string.Empty;
            _relicStatusBox.gameObject.SetActive(false);
        }

        /// <summary>
        /// 단계 패널을 시안 자리에 두되, 화면이 시안보다 짧아 상단 바 밑으로 들어가면 바 아래로 내린다.
        /// 시안 영역은 캔버스 아래에 붙어 있어, 화면이 짧을수록 패널이 위로 올라간다.
        /// </summary>
        private void PlaceCard()
        {
            if (!_card) return;
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float top = _cardTop - (DesignHeight - height);
            float limit = _topInset * height + CardTopMargin;
            float shift = Mathf.Max(0, limit - top);
            _card.anchoredPosition = new Vector2(_card.anchoredPosition.x, -shift);
        }

        /// <summary>
        /// 시안 영역(1080×2400)을 캔버스 아래쪽 가운데에 붙인다. 위쪽 빈 곳은 벽 색으로 채운다.
        /// 넓은 화면에서 남는 양옆은 방 그림(<see cref="BuildRoom"/>)이 커져 채운다.
        /// </summary>
        private RectTransform BuildDesign()
        {
            UIFactory.Image("Backdrop", _fullRoot, DesignWall, Vector2.zero, Vector2.one);
            _design = DesignLayer("Design");
            return _design;
        }

        /// <summary>캔버스 아래쪽 가운데에 붙인 시안 크기(1080×2400)의 빈 층. 지금까지 그린 것보다 위에 놓인다.</summary>
        private RectTransform DesignLayer(string name)
        {
            RectTransform layer = UIFactory.Rect(name, _fullRoot, new Vector2(.5f, 0), new Vector2(.5f, 0));
            layer.pivot = new Vector2(.5f, 0);
            layer.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            return layer;
        }

        /// <summary>공용 팝업 그림(틀·띠·X·공용 버튼). 그림 묶음이 없으면 null이고 팝업은 단색으로 그린다.</summary>
        private CommonPopupArt PopupArt => _art ? _art.popup : null;

        private static Image Fill(string name, RectTransform parent, Sprite sprite, Color fallback, float x, float y,
            float width, float height) =>
            WorkbenchHomeView.Fill(name, parent, sprite, fallback, x, y, width, height);

        /// <summary>
        /// 한 줄 TMP 글자를 시안의 기준선에 맞춰 놓는다. (x, baseline)은 시안 글자의 가운데 정렬 기준점이다.
        /// 상자 높이는 글자 크기의 3배로 넉넉히 잡아(기준선이 상자 가운데) 줄 높이 때문에 글자가 지워지지 않게 한다.
        /// </summary>
        internal static TMP_Text DesignText(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float baseline, float width) =>
            DesignUI.Text(name, parent, font, text, size, color, x, baseline, width);

        /// <summary>
        /// 최초 정화를 마친 정령의 상세(시안 WorkbenchRelicDetail_integrated.psd). 위에서부터 시대 칩·이름 띠(누르면 이름 바꾸기)·
        /// "○○의 도깨비"·친밀도 게이지·선명도 매듭이 든 패널, 책상 위의 도깨비, 다음 선명도까지 남은 시간과 정화 버튼이 있다.
        /// </summary>
        /// <remarks>
        /// 난이도는 정화 버튼을 누른 뒤 뜨는 난이도 선택 팝업(<see cref="ShowDifficultyPopup"/>)에서 고른다.
        /// 도깨비는 선명이면 원래 색, 흐려짐이면 반투명, 재봉인이면 흑백 반투명이다. 정화 버튼 아래의 돌아가기 버튼이 <see cref="BackClicked"/>를 알린다.
        /// </remarks>
        /// <param name="now">남은 시간을 셀 지금 시각(UTC). 생략하면 기기 시각. 그 뒤로는 <see cref="Tick"/>이 고친다.</param>
        public void RenderSpirit(SpiritDetailData data, DateTime? now = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            RectTransform design = BuildDesign();
            BuildRoom(design);
            BuildSpiritDokkaebi(design, data);
            BuildSpiritCard(design, data);
            BuildClarityLines(design, data, now ?? DateTime.UtcNow);

            Image purify = Fill("Purify", design, _art ? _art.purifyButton : null, PurifyFallback, 167, 1685, 747, 154);
            WorkbenchHomeView.Press(purify, () => PurifyClicked?.Invoke());
            Register("Purify", purify.GetComponent<Button>());
            TMP_Text caption = DesignText("PurifyCaption", design, _art ? _art.titleFont : null, data.PurifyButton, 62.5f,
                Color.white, 543.2f, 1780.5f, 700);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40;
            caption.fontSizeMax = 62.5f;
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;

            BuildBackButton(design);
            BuildRelicStatus(design, SpiritStatusTop, SpiritStatusHeight);
            PlaceCard();
            End();
        }

        /// <summary>
        /// 남은 시간과 화면 가운데 안내를 움직인다. 컨트롤러가 매 프레임 부른다.
        /// 남은 시간은 글자가 바뀔 때(1초마다)만 고친다.
        /// </summary>
        /// <param name="now">지금 시각(UTC).</param>
        /// <param name="deltaTime">지난 프레임부터 흐른 시간(초). 게임 시간 배율과 상관없는 값을 준다.</param>
        public void Tick(DateTime now, float deltaTime)
        {
            if (_countdown)
            {
                string text = WorkbenchText.ClarityCountdown(_countdownNext, _countdownAt - now);
                if (_countdown.text != text) _countdown.text = text;
            }
            AnimateNotice(deltaTime);
            AnimateLevelUp(deltaTime);
            _buildingAward?.Advance(deltaTime);
            _streakReveal?.Advance(deltaTime);
            if (_successDim)
            {
                _successHintTime += deltaTime;
                float before = _successElapsed;
                SetSuccessTime(_successElapsed + deltaTime);
                PlayStampSound(before, _successElapsed);
            }
        }

        /// <summary>책상 위의 도깨비. 선명도에 따라 원래 색·반투명·흑백 반투명으로 칠한다.</summary>
        private void BuildSpiritDokkaebi(RectTransform design, SpiritDetailData data)
        {
            Image dokkaebi;
            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, SpiritFeetY, SpiritFeetWidth);
                dokkaebi = Fill("Dokkaebi", design, portrait.sprite, Color.white, at.x, at.y, at.width, at.height);
            }
            else
            {
                // 그림이 없으면 시안의 도깨비 자리를 상자로 채운다.
                dokkaebi = Fill("Dokkaebi", design, null, Color.white, 324, 1048, 432, 455);
            }

            ApplyLook(dokkaebi, WorkbenchViewDataBuilder.LookOf(data.Clarity));
        }

        /// <summary>정령 상세의 패널: 시대 칩, 이름 띠와 연필(이름 바꾸기), 유물 이름, 친밀도 게이지, 선명도 매듭.</summary>
        private void BuildSpiritCard(RectTransform design, SpiritDetailData data)
        {
            _card = WorkbenchHomeView.Rect("Card", design, 0, 0, DesignWidth, DesignHeight);
            _cardTop = SpiritCardTop;
            Fill("Panel", _card, _art ? _art.detailPanel : null, PanelFallback, 86, SpiritCardTop, 909, 642);

            // 시대 칩은 유물 상세와 같은 그림·크기이고, 가운데가 (540, 446.5)다.
            int era = WorkbenchHomeView.EraIndexOf(data.EraName);
            Fill("Era", _card, _art ? _art.EraChipOf(era) : null, era >= 0 ? EraChipFallback[era] : CloseFallback,
                478.5f, 421.5f, 123, 50);
            TMP_Text eraLabel = DesignText("EraName", _card, _art ? _art.bodyFont : null, data.EraName, 29.17f, Color.white,
                539.2f, 456.8f, 110);
            eraLabel.fontWeight = FontWeight.SemiBold;

            // 이름 띠와 연필을 한 버튼으로 누른다. 연필·글자는 누름을 가로채지 않는다.
            Image nameBar = Fill("Rename", _card, _art ? _art.spiritNameBar : null, Color.white, 325, 484, 430, 68);
            WorkbenchHomeView.Press(nameBar, () => RenameClicked?.Invoke());
            Register("Rename", nameBar.GetComponent<Button>());
            TMP_Text title = DesignText("Title", _card, _art ? _art.titleFont : null, data.SpiritName, 33.33f, TextInk,
                539.2f, 527.9f, 300);
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 33.33f;
            Image pencil = Fill("Pencil", _card, _art ? _art.pencilIcon : null, PencilInk, 700, 500, 36, 36);
            pencil.color = PencilInk;
            pencil.raycastTarget = false;

            TMP_Text relicName = DesignText("RelicName", _card, _art ? _art.bodyFont : null, $"<b>{data.RelicName}</b>의 도깨비",
                29.17f, TextInk, 539.3f, 591.2f, 800);
            relicName.fontWeight = FontWeight.Regular;

            BuildIntimacy(_card, data.Intimacy);
            BuildSteps(_card, data.ClaritySteps.Select(step => (step.Clarity.ToString(), step.Name, step.State)).ToList(),
                SpiritStepOffset);
        }

        private void BuildIntimacy(RectTransform card, IntimacyGauge gauge) => BuildIntimacyGauge(card, _art, gauge, GaugeFrame);

        /// <summary>
        /// 친밀도 게이지. 위에 "친밀도"·"관리 정화 횟수", 막대 안 왼쪽에 단계, 오른쪽에 이번 단계의 관리 횟수(현재/필요)를 쓴다.
        /// 최고 단계면 막대를 가득 채우고 오른쪽에 "최고"라고 쓴다.
        /// </summary>
        /// <remarks>
        /// 작업대 정령 상세는 시안 크기(798×44, 글자 25pt)로 그린다. 홈의 도깨비 상세 화면은 높이와 글자를 scale배로 키우고
        /// 너비는 따로 정해 그린다. 그때 테두리는 양 끝 반원이 찌그러지지 않게 9-slice한 frameSprite를 받는다.
        /// </remarks>
        /// <param name="frame">테두리 자리(parent 기준 시안 px, 왼쪽 위 원점). 높이는 <see cref="IntimacyFrameHeight"/> × scale이어야 한다.</param>
        /// <param name="gauge">친밀도. 모르면 null이고, 막대를 채우지 않고 단계와 횟수 자리에 unknown을 쓴다.</param>
        /// <param name="scale">높이·글자·여백 배율. 1이면 작업대 시안 그대로.</param>
        /// <param name="frameSprite">늘일 수 있게 테두리를 잡은 테두리 그림. null이면 작업대 그림을 그대로(늘이지 않고) 쓴다.</param>
        /// <param name="unknown">모르는 값 대신 쓸 글자.</param>
        /// <returns>단계 글자와 횟수 글자.</returns>
        internal static (TMP_Text level, TMP_Text count) BuildIntimacyGauge(RectTransform parent, WorkbenchHomeArt art,
            IntimacyGauge? gauge, Rect frame, float scale = 1, Sprite frameSprite = null, string unknown = "–")
        {
            TMP_FontAsset font = art ? art.bodyFont : null;
            float size = GaugeTextSize * scale;
            float labelBaseline = frame.y - GaugeLabelRise * scale;
            DesignText("IntimacyLabel", parent, font, "친밀도", size, GaugeInk, frame.x + GaugeIntimacyLabelX * scale, labelBaseline,
                200 * scale).fontWeight = FontWeight.Regular;
            DesignText("CareLabel", parent, font, "관리 정화 횟수", size, GaugeInk, frame.xMax - GaugeCareLabelX * scale, labelBaseline,
                300 * scale).fontWeight = FontWeight.Regular;

            BuildGaugeFrame(parent, art, frame, scale, frameSprite);
            float width = gauge.HasValue ? GaugeFillWidth(frame, gauge.Value.Fill, scale) : 0;
            if (width > 0) BuildGaugeFill(parent, art, frame, width, scale);

            float valueBaseline = frame.y + GaugeValueBaseline * scale;
            TMP_Text level = DesignText("IntimacyLevel", parent, font, gauge.HasValue ? $"{gauge.Value.Level}단계" : unknown, size,
                width >= GaugeLevelCover * scale ? Color.white : GaugeInk, frame.x + GaugeLevelX * scale + 100 * scale, valueBaseline,
                200 * scale);
            level.fontWeight = FontWeight.SemiBold;
            level.alignment = TextAlignmentOptions.BaselineLeft;

            string countText = !gauge.HasValue ? unknown : gauge.Value.IsMax ? "최고" : $"{gauge.Value.Current}/{gauge.Value.Max}";
            TMP_Text count = BuildGaugeCount(parent, art, frame, countText, scale);
            return (level, count);
        }

        // ---------- 게이지 조각: 친밀도 게이지와 타이틀 화면의 진행 막대가 함께 쓴다 ----------

        // 게이지 테두리 그림의 양 끝 반원(반지름 22px)은 늘이지 않는다.
        private const float GaugeFrameCap = 22;

        /// <summary>
        /// 게이지 테두리 그림(<see cref="WorkbenchHomeArt.intimacyFrame"/>)을 양 끝 반원을 지키며 가로로 늘일 수 있게 9-slice로 다시 자른다.
        /// 작업대 시안 너비(798)가 아닌 게이지를 그릴 때 <see cref="BuildGaugeFrame"/>에 넘긴다. 만든 그림은 부르는 쪽이 지운다.
        /// </summary>
        internal static Sprite StretchableGaugeFrame(Sprite source)
        {
            if (!source) return null;
            Rect rect = source.rect;
            var sprite = Sprite.Create(source.texture, rect, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect,
                new Vector4(GaugeFrameCap, 0, GaugeFrameCap, 0));
            sprite.name = source.name + " Sliced";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        /// <summary>게이지 테두리. frameSprite가 있으면 그것을 높이 배율에 맞춰 9-slice로 늘이고, 없으면 작업대 그림을 그대로 쓴다.</summary>
        /// <param name="frame">테두리 자리(parent 기준 시안 px). 높이는 <see cref="IntimacyFrameHeight"/> × scale이어야 한다.</param>
        internal static Image BuildGaugeFrame(RectTransform parent, WorkbenchHomeArt art, Rect frame, float scale = 1,
            Sprite frameSprite = null)
        {
            Image border = Fill("IntimacyFrame", parent, frameSprite ? frameSprite : art ? art.intimacyFrame : null, Color.white,
                frame.x, frame.y, frame.width, frame.height);
            if (frameSprite) StretchGauge(border, scale);
            return border;
        }

        /// <summary>채움 막대의 너비(시안 px). 테두리 안쪽 너비에 fill(0~1)을 곱한다.</summary>
        internal static float GaugeFillWidth(Rect frame, float fill, float scale = 1) =>
            (frame.width - GaugeInset * scale * 2) * Mathf.Clamp01(fill);

        /// <summary>테두리 안쪽에 채움 막대를 width만큼 그린다. width가 0이면 숨긴다(<see cref="ResizeGaugeFill"/>).</summary>
        internal static Image BuildGaugeFill(RectTransform parent, WorkbenchHomeArt art, Rect frame, float width, float scale = 1)
        {
            float inset = GaugeInset * scale, height = GaugeHeight * scale;
            Image fill = Fill("IntimacyFill", parent, art ? art.intimacyFill : null, GaugeFillFallback, frame.x + inset,
                frame.y + inset, 0, height);
            if (fill.sprite) StretchGauge(fill, scale);
            ResizeGaugeFill(fill, width, scale);
            return fill;
        }

        /// <summary>채움 막대의 너비를 바꾼다. 왼쪽 끝은 그대로다. 0 이하면 숨긴다.</summary>
        internal static void ResizeGaugeFill(Image fill, float width, float scale = 1)
        {
            float height = GaugeHeight * scale;
            // 양 끝 반원(지름 39)이 찌그러지지 않게 너비는 높이보다 작게 하지 않는다.
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(width, height + 1), height);
            fill.gameObject.SetActive(width > 0);
        }

        /// <summary>테두리 안 오른쪽 끝의 값 글자(Pretendard SemiBold 25pt, 녹색). 친밀도는 관리 횟수를, 타이틀은 퍼센트를 쓴다.</summary>
        internal static TMP_Text BuildGaugeCount(RectTransform parent, WorkbenchHomeArt art, Rect frame, string text, float scale = 1)
        {
            TMP_Text count = DesignText("IntimacyCount", parent, art ? art.bodyFont : null, text, GaugeTextSize * scale, GaugeInk,
                frame.xMax - GaugeCountX * scale - 100 * scale, frame.y + GaugeValueBaseline * scale, 200 * scale);
            count.fontWeight = FontWeight.SemiBold;
            count.alignment = TextAlignmentOptions.BaselineRight;
            return count;
        }

        // 9-slice 그림의 양 끝(반원)을 높이와 같은 배율로 키운다.
        private static void StretchGauge(Image image, float factor)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1 / factor;
        }

        /// <summary>
        /// 책상 앞의 한 줄: 다음 선명도까지 남은 시간(붉은 글자). 재봉인(깜깜)이면 더 떨어지지 않아 아무것도 쓰지 않는다.
        /// </summary>
        private void BuildClarityLines(RectTransform design, SpiritDetailData data, DateTime now)
        {
            if (data.ClarityChangesAt.HasValue && data.Clarity != Clarity.Resealed)
            {
                _countdownNext = data.Clarity.StepDown();
                _countdownAt = data.ClarityChangesAt.Value;
                _countdown = CountdownText("Countdown", design, _art,
                    WorkbenchText.ClarityCountdown(_countdownNext, _countdownAt - now), 540.3f, CountdownBaseline, 900);
            }
        }

        /// <summary>
        /// 다음 선명도까지 남은 시간 줄의 글자(Pretendard Bold 33.33pt 붉은 글자). 작업대는 어두운 책상 위라 외곽선을 두르고,
        /// 홈의 도깨비 상세 화면은 밝은 판 위라 외곽선 없이 같은 글자를 쓴다.
        /// </summary>
        internal static TMP_Text CountdownText(string name, RectTransform parent, WorkbenchHomeArt art, string text, float x,
            float baseline, float width, bool outline = true)
        {
            TMP_Text label = DesignText(name, parent, art ? art.boldFont : null, text, 33.33f, CountdownInk, x, baseline, width);
            if (outline && art && art.noticeOutline) label.fontSharedMaterial = art.noticeOutline;
            return label;
        }

        /// <summary>
        /// 정령 상세 위에 난이도 선택 팝업을 띄운다. 제목 띠 아래에 선명도 매듭(지금 단계를 보고 난이도를 고르도록),
        /// 그 아래에 난이도 카드 셋이 있다. 카드에는 난이도 이름, 효과, 정화에 성공하면 바뀌는 선명도("흐릿 → 반짝"),
        /// 성공하면 받는 정성(하트 알약)을 쓴다.
        /// </summary>
        /// <remarks>
        /// 고를 수 있는 카드를 누르면 <see cref="DifficultySelected"/>를 알린다(받는 쪽이 바로 정화를 시작한다).
        /// 고를 수 없는 카드는 흑백으로 어둡고 이유를 카드에 쓰며, 눌러도 아무 일이 없다.
        /// X나 팝업 바깥을 누르면 팝업만 닫는다. 이미 떠 있으면 새로 그린다.
        /// </remarks>
        public void ShowDifficultyPopup(SpiritDetailData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            HideDifficultyPopup();

            _difficultyPopup = CommonPopup.Open(_fullRoot, PopupArt, "DifficultyPopup", WorkbenchText.DifficultyPopupTitle,
                PopupHeight, HideDifficultyPopup, closeOnDim: false); // 고르다 바깥을 잘못 눌러 닫히지 않게 X로만 닫는다
            RectTransform panel = _difficultyPopup.Panel;
            Register("PopupClose", _difficultyPopup.CloseButton);
            Register("PopupDim", _difficultyPopup.DimButton);

            RectTransform knots = WorkbenchHomeView.Rect("Knots", panel, PopupKnotLeft, PopupKnotCenterY - StepCenterY,
                DesignWidth, StepCenterY * 2);
            BuildSteps(knots, data.ClaritySteps.Select(step => (step.Clarity.ToString(), step.Name, step.State)).ToList(), 0);

            foreach (DifficultyOption option in data.Difficulties)
            {
                int index = (int)option.Difficulty - (int)MinigameDifficulty.Easy;
                if (index < 0 || index >= DifficultyFallback.Length) continue;
                BuildDifficultyCard(panel, option, data.Clarity, CardLeft + index * (CardWidth + CardGap));
            }

            // 화면을 다 그린 뒤에 생기므로 콘텐츠 카메라가 비추는 레이어를 맞춘다.
            End();
        }

        /// <summary>난이도 선택 팝업을 닫는다. 떠 있지 않으면 아무 일도 없다.</summary>
        public void HideDifficultyPopup()
        {
            if (_difficultyPopup == null) return;
            _difficultyPopup.Destroy();
            _difficultyPopup = null;
            foreach (string id in _buttons.Keys.Where(id => id.StartsWith("Popup") || id.StartsWith("DifficultyCard_")).ToList())
                _buttons.Remove(id);
        }

        /// <summary>난이도 카드 하나. 버튼 이름은 DifficultyCard_{난이도}다.</summary>
        private void BuildDifficultyCard(RectTransform panel, DifficultyOption option, Clarity clarity, float left)
        {
            int index = (int)option.Difficulty - (int)MinigameDifficulty.Easy;
            Image card = Fill("DifficultyCard_" + option.Difficulty, panel, _art ? _art.DifficultyCardOf(option.Difficulty) : null,
                DifficultyFallback[index], left, CardsTop, CardWidth, CardHeight);
            RectTransform rect = card.rectTransform;
            float center = CardWidth / 2;

            TMP_Text name = DesignText("Name", rect, _art ? _art.titleFont : null, option.Name, CardNameSize, Color.white, center,
                CardNameBaseline, CardWidth - 32);
            if (option.Jeongseong is int reward) BuildCardReward(rect, reward, option.Enabled);

            if (!option.Enabled)
            {
                if (_art && _art.grayscale && card.sprite) card.material = _art.grayscale;
                else card.color = DisabledFallback;
                card.color *= CardDisabledTint;
                name.color = CardDisabledName;
                if (_art && _art.difficultyDisabledOutline) name.fontSharedMaterial = _art.difficultyDisabledOutline;

                TMP_Text locked = DesignText("Locked", rect, _art ? _art.bodyFont : null, WorkbenchText.CardLocked(option.Effect),
                    CardLockedSize, TextInk, center, CardLockedBaseline, CardWidth - 40);
                locked.alignment = TextAlignmentOptions.Center;
                locked.fontWeight = FontWeight.Regular;
                return;
            }

            if (_art && _art.DifficultyOutlineOf(option.Difficulty)) name.fontSharedMaterial = _art.DifficultyOutlineOf(option.Difficulty);
            DesignText("Effect", rect, _art ? _art.titleFont : null, WorkbenchText.CardEffectText(option.Effect), CardEffectSize,
                TextInk, center, CardEffectBaseline, CardWidth - 36);
            Image divider = Fill("Divider", rect, null, LineLocked, center - CardDividerWidth / 2, CardDividerTop,
                CardDividerWidth, 3);
            divider.raycastTarget = false;
            Clarity after = WorkbenchViewDataBuilder.ClarityAfter(clarity, option.Effect);
            TMP_Text result = DesignText("Result", rect, _art ? _art.bodyFont : null,
                $"{WorkbenchText.ClarityName(clarity)} → <color=#a16060><b>{WorkbenchText.ClarityName(after)}</b></color>",
                CardResultSize, TextInk, center, CardResultBaseline, CardWidth - 40);
            result.fontWeight = FontWeight.Regular;

            MinigameDifficulty difficulty = option.Difficulty;
            WorkbenchHomeView.Press(card, () => DifficultySelected?.Invoke(difficulty));
            Register("DifficultyCard_" + option.Difficulty, card.GetComponent<Button>());
        }

        /// <summary>
        /// 카드 아래쪽 가운데의 받는 정성 칸. 건물 강화 줄의 비용 칸(하트 알약)과 같은 그림·숫자 자리에 쓰되,
        /// 쓰는 정성(비용)과 헷갈리지 않게 숫자 앞에 "+"를 붙이고 초록으로 쓴다(성공 화면의 "+N"과 같은 표기).
        /// 고를 수 없는 카드에서는 카드처럼 흑백으로 어둡게 하고 숫자도 회색이다.
        /// </summary>
        private void BuildCardReward(RectTransform card, int reward, bool enabled)
        {
            Image pill = Fill("Reward", card, _art ? _art.levelUpCostPill : null, BuildingCostFallback,
                CardWidth / 2 - BuildingCostWidth / 2, CardRewardTop, BuildingCostWidth, BuildingCostHeight);
            pill.raycastTarget = false;
            RewardAmount(pill.rectTransform, reward, enabled ? CardRewardInk : CardRewardDisabledInk);
            if (enabled) return;
            if (_art && _art.grayscale && pill.sprite) pill.material = _art.grayscale;
            pill.color *= CardDisabledTint;
        }

        /// <summary>
        /// 화면 가운데(보이는 높이의 가운데)에 반투명 흰 캡슐을 잠깐 띄운다. 미니게임 안내와 같은 시간에 사라지지만
        /// 떠오르지 않고 그 자리에서 투명해진다. 상세를 그린 뒤에 부른다(정화 실패 등).
        /// </summary>
        public void ShowCenterNotice(string message)
        {
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float center = DesignHeight - height / 2;
            ShowNotice(message, DesignWidth / 2, center + NoticeHeight / 2, "CenterNotice", 0);
        }

        /// <summary>
        /// (x, bottom) 위에 반투명한 흰 알약 안내를 띄운다. rise만큼 떠오르며 사라지고, 다시 부르면 이전 것을 지우고 새로 띄운다.
        /// </summary>
        /// <param name="parent">안내를 놓을 곳. 생략하면 상세 화면(시안 좌표). 팝업 틀이면 틀 좌표로 놓고 틀 너비 안에 가둔다.</param>
        private void ShowNotice(string message, float x, float bottom, string name, float rise, RectTransform parent = null,
            float areaWidth = DesignWidth)
        {
            parent = parent ? parent : _design;
            if (!parent || string.IsNullOrEmpty(message)) return;
            RemoveNotice();

            Image box = Fill(name, parent, WorkbenchUI.PillSprite, Color.white, 0, 0, 10, NoticeHeight);
            box.color = new Color(1, 1, 1, .85f);
            box.type = Image.Type.Sliced;
            // 알약 그림의 둥근 테두리(31)를 높이의 절반까지 키워 양 끝이 반원인 캡슐로 만든다.
            box.pixelsPerUnitMultiplier = WorkbenchUI.PillSprite.border.x / (NoticeHeight / 2);
            box.raycastTarget = false;
            _notice = box.rectTransform;

            RectTransform textRect = UIFactory.Rect("Text", _notice, Vector2.zero, Vector2.one);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_art && _art.bodyFont) text.font = _art.bodyFont;
            text.text = message;
            text.fontSize = 34;
            text.fontWeight = FontWeight.Bold;
            text.color = TextInk;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            // 글자 너비에 맞추고, 화면(또는 틀) 밖으로 나가지 않게 가운데를 옮긴다.
            float width = Mathf.Clamp(text.GetPreferredValues(message).x + 80, 300, areaWidth - 40);
            float center = Mathf.Clamp(x, 20 + width / 2, areaWidth - 20 - width / 2);
            _notice.pivot = new Vector2(.5f, 0);
            _notice.sizeDelta = new Vector2(width, NoticeHeight);
            _noticeStart = new Vector2(center, -bottom);
            _notice.anchoredPosition = _noticeStart;

            _noticeGroup = _notice.gameObject.AddComponent<CanvasGroup>();
            _noticeGroup.blocksRaycasts = false;
            _noticeElapsed = 0;
            _noticeRise = rise;

            // 화면을 다 그린 뒤에 생기므로, 콘텐츠 카메라가 비추는 레이어를 직접 맞춘다.
            foreach (Transform child in _notice.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = parent.gameObject.layer;
        }

        /// <summary>안내 말풍선: 처음에 빠르게 떠오르다 느려지고, 시간의 절반이 지나면 서서히 투명해진다.</summary>
        private void AnimateNotice(float deltaTime)
        {
            if (!_notice) return;
            _noticeElapsed += Mathf.Max(0, deltaTime);
            float t = _noticeElapsed / NoticeDuration;
            if (t >= 1)
            {
                RemoveNotice();
                return;
            }
            float eased = 1 - (1 - t) * (1 - t);
            _notice.anchoredPosition = _noticeStart + new Vector2(0, _noticeRise * eased);
            _noticeGroup.alpha = t < NoticeHoldRatio ? 1 : 1 - (t - NoticeHoldRatio) / (1 - NoticeHoldRatio);
        }

        private void RemoveNotice()
        {
            if (_notice)
            {
                _notice.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_notice.gameObject);
                else UnityEngine.Object.DestroyImmediate(_notice.gameObject);
            }
            _notice = null;
            _noticeGroup = null;
        }

        /// <summary>이름 바꾸기 팝업을 지금 화면 위에 띄운다. 비워 두면 기본 이름으로 되돌린다.</summary>
        /// <remarks>
        /// 범용 팝업 틀 안에 안내 한 줄, 정령 상세의 흰 이름 띠를 키운 입력칸, 규칙에 어긋날 때의 이유, 저장(공용 버튼)이 있다.
        /// X로만 닫히며 X는 <see cref="RenameCancelled"/>를 알린다. 어두운 바깥은 누르기만 막는다(잘못 눌러 입력이 사라지지 않게). 떠 있는 동안 <see cref="ShowStatus"/>는 팝업의 이유 줄에 쓴다.
        /// </remarks>
        /// <param name="current">지금 이름. 입력칸의 처음 값.</param>
        /// <param name="defaultName">기본 이름. 입력칸을 비우면 흐리게 보여 "비우고 저장하면 이 이름"임을 알린다.</param>
        public void ShowRenameSheet(string current, string defaultName)
        {
            HideRenameSheet();

            // 정령 상세는 캔버스 전체(fullRoot)에 그려져 root보다 위에 보이므로, 팝업도 fullRoot의 맨 위에 띄운다.
            _renamePopup = CommonPopup.Open(_fullRoot, PopupArt, RenamePopupName, WorkbenchText.RenamePopupTitle, RenamePopupHeight,
                () => RenameCancelled?.Invoke(), closeOnDim: false);
            RectTransform panel = _renamePopup.Panel;
            Register("RenameClose", _renamePopup.CloseButton);
            Register("RenameDim", _renamePopup.DimButton);

            TMP_Text hint = DesignText("Hint", panel, _art ? _art.bodyFont : null,
                $"{SpiritNameRule.MinLength}~{SpiritNameRule.MaxLength}자. 비워 두면 기본 이름으로 돌아가요.", RenameHintSize,
                RenameHintInk, CommonPopup.Width / 2, RenameHintBaseline, CommonPopup.Width - 2 * RenameSideMargin);
            hint.fontWeight = FontWeight.SemiBold;

            // 입력칸: 정령 상세의 흰 이름 띠(430×68)를 같은 비율로 키운다. 글자는 상세의 정령 이름처럼 세종학당체로 가운데에 쓴다.
            Image field = Fill("Name Input", panel, _art ? _art.spiritNameBar : null, Color.white,
                (CommonPopup.Width - RenameFieldWidth) / 2, RenameFieldTop, RenameFieldWidth, RenameFieldHeight);
            field.raycastTarget = true;
            // 입력칸은 꺼 둔 채로 글자 칸을 다 연결한 뒤 켠다. 켜질 때(OnEnable) 글자 칸이 있어야
            // 입력칸이 커서·선택 표시를 만들고 글자 변화를 듣는다. 켠 채로 붙이면 커서가 없어 눌러도 입력 중인지 보이지 않는다.
            field.gameObject.SetActive(false);
            RectTransform area = UIFactory.Rect("Text Area", field.rectTransform, Vector2.zero, Vector2.one);
            area.offsetMin = new Vector2(RenameFieldPadding, 0);
            area.offsetMax = new Vector2(-RenameFieldPadding, 0);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text placeholder = FieldText("Placeholder", area, defaultName, RenamePlaceholderInk);
            TMP_Text inputText = FieldText("Text", area, "", TextInk);
            inputText.richText = false;

            TMP_InputField input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = inputText;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이 검사는 SpiritNameRule이 코드포인트로 한다.
            input.characterLimit = SpiritNameRule.MaxLength * 2;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.transition = Selectable.Transition.None;
            MobileInput.Configure(input);
            // 이름을 적는 동안 키보드가 틀을 가리면 틀을 키보드 위로 올린다.
            KeyboardAvoider.Attach(panel);
            input.text = current;
            field.gameObject.SetActive(true);
            RenameInput = input;

            _renameMessage = DesignText("Error", panel, _art ? _art.bodyFont : null, "", RenameErrorSize, RenameErrorInk,
                CommonPopup.Width / 2, RenameErrorBaseline, CommonPopup.Width - 2 * RenameSideMargin);
            _renameMessage.fontWeight = FontWeight.SemiBold;

            // 취소는 X와 같은 일이라 따로 두지 않고 저장만 가운데에 둔다.
            Button save = RenameButton(panel, "RenameSave", WorkbenchText.RenameSave, RenameSaveInk,
                (CommonPopup.Width - RenameButtonWidth) / 2, () => RenameSubmitted?.Invoke(RenameInput ? RenameInput.text : ""));

            input.onValueChanged.AddListener(value =>
            {
                bool valid = SpiritNameRule.TryNormalize(value, out _, out string message);
                if (_renameMessage) _renameMessage.text = valid ? "" : message;
                SetRenameSaveEnabled(save, valid);
            });
            SetRenameSaveEnabled(save, SpiritNameRule.TryNormalize(current, out _, out _));

            // 화면을 다 그린 뒤에 생기므로 콘텐츠 카메라가 비추는 레이어를 맞춘다.
            End();
        }

        /// <summary>이름 바꾸기 팝업을 닫는다. 떠 있지 않으면 아무 일도 없다.</summary>
        public void HideRenameSheet()
        {
            _renamePopup?.Destroy();
            _renamePopup = null;
            _renameMessage = null;
            foreach (string id in _buttons.Keys.Where(id => id.StartsWith("Rename") && id != "Rename").ToList())
                _buttons.Remove(id);
            RenameInput = null;
        }

        /// <summary>입력칸 안의 한 줄 글자(입력한 이름·기본 이름). 입력칸 가운데에 맞춘다.</summary>
        private TMP_Text FieldText(string name, RectTransform area, string text, Color color)
        {
            RectTransform rect = UIFactory.Rect(name, area, Vector2.zero, Vector2.one);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_art && _art.titleFont) label.font = _art.titleFont;
            label.text = text;
            label.fontSize = RenameFieldTextSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>공용 버튼(흰 캡슐) 하나. 글자는 미니게임 결과 팝업의 버튼과 같은 Pretendard SemiBold다.</summary>
        private Button RenameButton(RectTransform panel, string id, string caption, Color ink, float left, Action click) =>
            CommonButton(panel, id, caption, ink, left, RenameButtonTop, click);

        /// <summary>공용 버튼(흰 캡슐, <see cref="CommonPopup.AddButton"/>)을 틀 안 (left, top)에 놓고 검증용으로 등록한다.</summary>
        private Button CommonButton(RectTransform panel, string id, string caption, Color ink, float left, float top, Action click)
        {
            Button button = CommonPopup.AddButton(panel, PopupArt, id, caption, ink, left, top, click);
            Register(id, button);
            return button;
        }

        /// <summary>저장 버튼을 켜고 끈다. 꺼지면 글자도 함께 흐려진다.</summary>
        private static void SetRenameSaveEnabled(Button save, bool enabled) => CommonPopup.SetButtonEnabled(save, enabled);

        /// <summary>
        /// 정화 중. 미니게임이 셸을 가리는 동안에는 보이지 않고, 미니게임이 내려간 뒤 보고 응답을 기다리는 동안 보인다.
        /// 글자 없이 작업대 방만 그린다. 성공 화면이 같은 방을 어둡게 가리며 시작하므로 미니게임에서 결과로 바로 넘어가 보인다.
        /// </summary>
        public void RenderPlaying()
        {
            Begin();
            BuildRoom(BuildDesign());
            End();
        }

        /// <summary>
        /// 성공 화면(성공한 판의 결과. 실패하면 컨트롤러가 바로 상세로 돌아간다). 작업대 방을 검은 반투명으로 가리고, 가운데의 도깨비가 이전 모습에서
        /// 성공 후 모습으로 서서히 바뀐 뒤, 도깨비 아래에 제목·정산 문장이 나타난다. <see cref="Tick"/>이 시간을 흘리고,
        /// 연출 중에 화면을 누르면 끝 모습으로 건너뛰고, 끝 모습에서 누르면 <see cref="SuccessFinished"/>를 알린다.
        /// </summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void RenderSuccess(SuccessShowData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();
            RectTransform design = BuildDesign();
            BuildRoom(design);

            _successDim = UIFactory.Image("SuccessDim", _fullRoot, Color.black, Vector2.zero, Vector2.one);
            RectTransform stage = DesignLayer("SuccessStage"); // 어둡게 가린 층보다 위, 시안 좌표는 방과 같다.
            _successGroup = stage.gameObject.AddComponent<CanvasGroup>();
            _successGroup.blocksRaycasts = false;

            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, SuccessFeetY, SuccessFeetWidth);
                if (data.Before == DokkaebiLook.Silhouette && portrait.glow)
                {
                    float margin = WorkbenchHomeArt.GlowMargin * at.width / portrait.sprite.rect.width;
                    _successGlow = Fill("SuccessGlow", stage, portrait.glow, Color.white, at.x - margin, at.y - margin,
                        at.width + margin * 2, at.height + margin * 2);
                }
                _successBefore = Fill("SuccessBefore", stage, SpriteOf(portrait, data.Before), Color.white, at.x, at.y,
                    at.width, at.height);
                _successAfter = Fill("SuccessAfter", stage, SpriteOf(portrait, data.After), Color.white, at.x, at.y,
                    at.width, at.height);
            }
            else
            {
                // 그림이 없으면 도깨비 자리를 상자로 채운다.
                _successBefore = Fill("SuccessBefore", stage, null, Color.white, 290, 1000, 500, 560);
                _successAfter = Fill("SuccessAfter", stage, null, Color.white, 290, 1000, 500, 560);
            }
            ApplyLook(_successBefore, data.Before);
            ApplyLook(_successAfter, data.After);
            _successAfterAlpha = _successAfter.color.a;
            if (_art && _art.grayscale && _successBefore.sprite && _successBefore.sprite == _successAfter.sprite
                && _art.grayscale.HasProperty(SaturationId))
            {
                _successSaturation = new Vector2(_successBefore.material == _art.grayscale ? 0 : 1,
                    _successAfter.material == _art.grayscale ? 0 : 1);
                _successAlpha = new Vector2(_successBefore.color.a, _successAfter.color.a);
                _successBlend = new Material(_art.grayscale) { name = "SuccessBlend", hideFlags = HideFlags.DontSave };
                _successBefore.material = _successBlend;
                _successAfter.gameObject.SetActive(false);
            }

            _successHint = DesignText("SuccessSkipHint", DesignLayer("SuccessHint"), _art ? _art.bodyFont : null,
                WorkbenchText.SkipHint, SkipHintSize, Color.white, DesignWidth / 2, SkipHintBaseline, 900);
            RectTransform hintRect = _successHint.rectTransform;

            // 화면 어디를 눌러도 받는 투명한 판. 연출 중에는 끝 모습으로 건너뛰고, 끝 모습에서는 상세로 돌아간다.
            Image tap = UIFactory.Image("SuccessTap", _fullRoot, Color.clear, Vector2.zero, Vector2.one);
            tap.raycastTarget = true;
            Register("SuccessTap", WorkbenchUI.Button(tap, OnSuccessTap));

            BuildSuccessKnots(data.KnotStates);
            // 모습이 그대로인 판(최초 정화의 마지막 오염 관리 페이즈처럼 이미 원래 색인 판)은 바뀔 것이 없으므로
            // 도깨비가 나타난 뒤 멈추고 바뀌는 시간을 기다리지 않고 바로 글로 넘어간다.
            _successChanges = data.Before != data.After;
            _successInfoEnd = _knotsEnd + SuccessFadeIn + (_successChanges ? SuccessHold + SuccessMorph : 0) + SuccessInfoFade;
            float lastBaseline = BuildSuccessInfo(data.Line);
            _successTotal = _successInfoEnd;
            if (data.Jeongseong is { } range)
            {
                float pillBottom = BuildSuccessJeongseong(range, lastBaseline);
                _successTotal += SuccessJeongseongCount + SuccessJeongseongPunchTime;
                // 안내를 알약 아래로 내린다. 기준선만 바꾸므로 안내 글자 상자를 그만큼 옮긴다.
                hintRect.anchoredPosition += new Vector2(0, -(pillBottom + SkipHintBelowJeongseong - SkipHintBaseline));
            }
            if (data.Gained > 0)
            {
                BuildSuccessGain(data.Gained, lastBaseline, data.Jeongseong.HasValue);
                _successTotal = Mathf.Max(_successTotal, _successInfoEnd + JeongseongGainFloat.Length);
            }
            // 도장 연출도 없고 도깨비 모습도 그대로인 판(선명할 때의 관리 플레이)은 보일 변화가 없으므로
            // 글이 다 나타난 모습에서 시작한다. 가진 정성을 세어 올리는 연출은 그대로 이어진다.
            SetSuccessTime(_knotsEnd <= 0 && data.Before == data.After ? _successInfoEnd : 0);
            End();
        }

        private static Sprite SpriteOf(WorkbenchHomeArt.Portrait portrait, DokkaebiLook look) =>
            portrait.SpriteFor(look == DokkaebiLook.Silhouette ? RevealLevel.Silhouette : RevealLevel.Named);

        /// <summary>도깨비 아래의 제목·변화 문장. 연출이 끝날 때 나타난다. 얻은 정성은 문장으로 쓰지 않고 "+N"으로 떠오른다.</summary>
        /// <returns>마지막 줄의 기준선(시안 좌표).</returns>
        private float BuildSuccessInfo(string message)
        {
            float last = SuccessTitleBaseline;
            RectTransform info = DesignLayer("SuccessInfo");
            _successInfo = info.gameObject.AddComponent<CanvasGroup>();
            _successInfo.blocksRaycasts = false; // 글자만 있다. 누르기는 아래의 투명한 판이 받는다.

            TMP_FontAsset titleFont = _art ? (_art.successTitleFont ? _art.successTitleFont : _art.titleFont) : null;
            TMP_Text title = DesignText("SuccessTitle", info, titleFont, WorkbenchText.SuccessTitle, 62.5f,
                Color.white, 540, SuccessTitleBaseline, 900);
            if (_art && _art.successTitleOutline) title.fontSharedMaterial = _art.successTitleOutline;

            if (!string.IsNullOrEmpty(message))
            {
                // 줄마다 따로 기준선에 놓는다(DesignText는 한 줄 기준). 첫 줄은 "SuccessLine", 다음 줄부터 "SuccessLine2"…다.
                string[] lines = message.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    float baseline = SuccessLineBaseline + i * SuccessLineGap;
                    TMP_Text line = DesignText(i == 0 ? "SuccessLine" : "SuccessLine" + (i + 1), info,
                        _art ? _art.boldFont : null, lines[i], 33.33f, Color.white, 540, baseline, 1000);
                    if (_art && _art.noticeOutline) line.fontSharedMaterial = _art.noticeOutline;
                    last = baseline;
                }
            }
            return last;
        }

        /// <summary>
        /// 얻은 정성 "+N". 알약이 있으면 알약 오른쪽 옆(숫자와 같은 기준선)에서, 없으면 알약이 놓일 자리 가운데에서 떠오른다.
        /// 글과 함께 나타나는 묶음 밖에 두어 제 투명도로만 보인다.
        /// </summary>
        private void BuildSuccessGain(int gained, float lastBaseline, bool besidePill)
        {
            float top = lastBaseline + SuccessJeongseongGap;
            _successGainBaseline = top + BuildingCostBaseline * SuccessJeongseongScale;
            float x = besidePill
                ? DesignWidth / 2 + BuildingCostWidth * SuccessJeongseongScale / 2 + JeongseongGainFloat.Gap
                : DesignWidth / 2;
            _successGain = JeongseongGainFloat.Create(DesignLayer("SuccessGain"), _art ? _art.boldFont : null,
                _art ? _art.noticeOutline : null, "+" + gained.ToString("N0"), x, _successGainBaseline, besidePill);
        }

        /// <summary>마지막 문장 아래의 가진 정성 알약. 글과 함께 나타나고, 숫자는 <see cref="SetSuccessTime"/>이 세어 올린다.</summary>
        /// <returns>알약 아래 끝(시안 좌표).</returns>
        private float BuildSuccessJeongseong((int From, int To) range, float lastBaseline)
        {
            _successJeongseongRange = range;
            float width = BuildingCostWidth * SuccessJeongseongScale;
            float height = BuildingCostHeight * SuccessJeongseongScale;
            float top = lastBaseline + SuccessJeongseongGap;
            Image pill = Fill("SuccessJeongseong", (RectTransform)_successInfo.transform, _art ? _art.levelUpCostPill : null,
                new Color(1, 1, 1, .35f), DesignWidth / 2 - width / 2, top, width, height);
            pill.raycastTarget = false;
            // 다 세면 가운데를 축으로 튄다.
            WorkbenchUI.MovePivot(pill.rectTransform, new Vector2(.5f, .5f));
            _successJeongseongPill = pill.rectTransform;
            // 숫자는 비용 칸과 같은 자리(오른쪽 끝 맞춤)를 배율만큼 키운다. 흰 글자에 문장과 같은 외곽선을 둘러 어두운 바탕에서 읽힌다.
            _successJeongseong = CostAmount(pill.rectTransform, ProfileBar.FormatJeongseong(range.From), Color.white,
                SuccessJeongseongScale);
            // 외곽선 재질은 굵은 글꼴의 것이라 글꼴도 문장과 같은 굵은 글꼴로 바꾼다.
            if (_art && _art.boldFont && _art.noticeOutline)
            {
                _successJeongseong.font = _art.boldFont;
                _successJeongseong.fontWeight = FontWeight.Regular;
                _successJeongseong.fontSharedMaterial = _art.noticeOutline;
            }
            return top + height;
        }

        /// <summary>
        /// 연출 중에 누르면 건너뛰고, 끝 모습에서 누르면 <see cref="SuccessFinished"/>를 알린다.
        /// 가진 정성을 세어 올리는 연출(알약·"+N")이 있으면 처음 누르기는 그 시작까지만 건너뛰어, 건너뛰어도 받은 정성이 보인다.
        /// </summary>
        private void OnSuccessTap()
        {
            if (!_successDim) return;
            if (_successElapsed >= _successTotal)
            {
                SuccessFinished?.Invoke();
                return;
            }
            bool counts = _successJeongseong || _successGain;
            SetSuccessTime(counts && _successElapsed < _successInfoEnd ? _successInfoEnd : _successTotal);
        }

        /// <summary>
        /// 성공 연출을 time초 지점의 모습으로 놓는다. 어둡게 가리며 이전 모습이 나타나고, 잠시 멈춘 뒤
        /// 성공 후 모습이 이전 모습 위에 서서히 겹쳐진다(둘을 함께 옅게 하면 가운데에서 뒤가 비친다). 다 바뀌면 이전 모습을 숨긴다.
        /// </summary>
        private void SetSuccessTime(float time)
        {
            _successElapsed = Mathf.Clamp(time, 0, _successTotal);
            float dim = Mathf.SmoothStep(0, 1, _successElapsed / SuccessFadeIn);
            // 도깨비는 매듭 줄이 사라진 뒤(도장 연출이 없으면 처음부터) 나타난다.
            float shown = _successElapsed - _knotsEnd;
            float fade = Mathf.SmoothStep(0, 1, shown / SuccessFadeIn);
            float morph = _successChanges ? Mathf.SmoothStep(0, 1, (shown - SuccessFadeIn - SuccessHold) / SuccessMorph) : 1;

            _successDim.color = new Color(0, 0, 0, SuccessDimAlpha * dim);
            _successGroup.alpha = fade;
            if (_successGlow) _successGlow.color = new Color(1, 1, 1, GlowAlpha * (1 - morph));
            if (_successBlend)
            {
                // 한 장의 채도와 투명도만 바꾼다. 흐려짐(반투명)까지 오르면 투명도는 그대로 두고 색만 돌아온다.
                _successBlend.SetFloat(SaturationId, Mathf.Lerp(_successSaturation.x, _successSaturation.y, morph));
                _successBefore.color = new Color(1, 1, 1, Mathf.Lerp(_successAlpha.x, _successAlpha.y, morph));
            }
            else
            {
                Color after = _successAfter.color;
                _successAfter.color = new Color(after.r, after.g, after.b, _successAfterAlpha * morph);
                _successBefore.gameObject.SetActive(morph < 1);
            }
            SetKnotTime(_successElapsed);
            if (_successInfo)
                _successInfo.alpha = Mathf.SmoothStep(0, 1, (_successElapsed - _successInfoEnd + SuccessInfoFade) / SuccessInfoFade);
            if (_successJeongseong)
            {
                // 처음에는 빠르게, 끝에 가까울수록 천천히 센다. 다 세면 알약이 한 번 튄다.
                float count = Mathf.Clamp01((_successElapsed - _successInfoEnd) / SuccessJeongseongCount);
                float eased = 1 - Mathf.Pow(1 - count, 3);
                int amount = Mathf.RoundToInt(Mathf.Lerp(_successJeongseongRange.From, _successJeongseongRange.To, eased));
                string text = ProfileBar.FormatJeongseong(amount);
                if (_successJeongseong.text != text) _successJeongseong.text = text;
                float punch = Mathf.Clamp01((_successElapsed - _successInfoEnd - SuccessJeongseongCount) / SuccessJeongseongPunchTime);
                float scale = 1 + SuccessJeongseongPunch * Mathf.Sin(Mathf.PI * punch);
                _successJeongseongPill.localScale = new Vector3(scale, scale, 1);
            }
            if (_successGain) JeongseongGainFloat.Apply(_successGain, _successElapsed - _successInfoEnd, _successGainBaseline);
            if (_successHint)
            {
                // 코사인은 1에서 시작하므로 또렷한 상태에서 흐려지기 시작한다. 끝 모습에서도 계속 깜빡인다.
                float pulse = Mathf.Lerp(SkipHintMinAlpha, 1,
                    .5f + .5f * Mathf.Cos(_successHintTime * Mathf.PI * 2 / SkipHintPeriod));
                _successHint.color = new Color(1, 1, 1, Mathf.Clamp01(_successHintTime / SkipHintAppear) * pulse);
                // 연출 중에는 건너뛰기, 끝 모습에서는 닫기를 알린다.
                string hint = _successElapsed >= _successTotal ? WorkbenchText.TapHint : WorkbenchText.SkipHint;
                if (_successHint.text != hint) _successHint.text = hint;
            }
        }

        /// <summary>
        /// 도장 연출의 매듭 줄을 그린다. 상세 화면의 매듭이 아니라 이 화면에 따로 새로 그린 줄이다.
        /// 차례마다 찍기 전·찍은 뒤·다음 매듭이 바뀐 뒤 줄을 겹쳐 두고, 시각에 따라 하나씩 비춘다.
        /// </summary>
        private void BuildSuccessKnots(IReadOnlyList<IReadOnlyList<KnotStep>> states)
        {
            _knotsEnd = 0;
            if (states == null || states.Count < 2) return;

            RectTransform layer = DesignLayer("SuccessKnots");
            _knotLayer = layer.gameObject.AddComponent<CanvasGroup>();
            _knotLayer.blocksRaycasts = false;
            _knotRig = WorkbenchHomeView.Rect("KnotRig", layer, 0, 0, DesignWidth, DesignHeight);

            CanvasGroup from = KnotRow("Knots_0", states[0]);
            float start = SuccessFadeIn + KnotZoomIn;
            for (int i = 0; i + 1 < states.Count; i++)
            {
                int stamp = CurrentKnot(states[i]);
                if (stamp < 0) break;
                int next = CurrentKnot(states[i + 1]);

                // 찍은 뒤 줄: 찍기 전 줄에서 찍은 매듭만 끝난 매듭. 다음 매듭이 없으면 성공 후 줄과 같다.
                CanvasGroup stamped = null;
                RectTransform lineFill = null;
                RectTransform grow = null;
                Vector2 growScale = Vector2.one;
                TMP_Text growName = null;
                Vector2 growNameFrom = Vector2.zero;
                if (next >= 0)
                {
                    stamped = KnotRow($"Knots_{i}_Stamped", states[i]
                        .Select((step, index) => index == stamp
                            ? new KnotStep(step.Id, step.Name, PhaseStepState.Done)
                            : step)
                        .ToList());
                    // 다음 매듭으로 옮겨 가는 동안 두 매듭 사이 줄이 왼쪽부터 게이지처럼 차오른다.
                    // 매듭보다 아래에 그려야 하므로 찍은 뒤 줄 안에서 그 사이 줄 바로 위에 둔다.
                    Transform line = stamped.transform.Find("Line_" + next);
                    if (line && next - 1 < LinePositions.Length)
                    {
                        Vector2 at = LinePositions[next - 1];
                        lineFill = Fill("LineFill_" + next, (RectTransform)stamped.transform, null, LineReached, at.x,
                            at.y, 0, LineHeight).rectTransform;
                        lineFill.SetSiblingIndex(line.GetSiblingIndex() + 1);
                    }

                    // 다음 매듭은 진행 중 그림으로 바꾸기 전에 그 크기만큼 먼저 커진다. 가운데를 기준으로 키운다.
                    grow = (RectTransform)stamped.transform.Find("Step_" + states[i][next].Id);
                    if (grow)
                    {
                        Vector2 size = grow.sizeDelta;
                        grow.pivot = new Vector2(.5f, .5f);
                        grow.anchoredPosition += new Vector2(size.x / 2, -size.y / 2);
                        growScale = new Vector2(CurrentKnotSize.x / size.x, CurrentKnotSize.y / size.y);
                    }
                    // 이름도 같이 진행 중 이름의 크기·색·기준선으로 바뀐다(글자 상자의 가운데가 기준선이라 가운데 기준으로 키운다).
                    growName = stamped.transform.Find("Name_" + states[i][next].Id)?.GetComponent<TMP_Text>();
                    if (growName)
                    {
                        RectTransform rect = growName.rectTransform;
                        Vector2 size = rect.sizeDelta;
                        rect.pivot = new Vector2(.5f, .5f);
                        rect.anchoredPosition += new Vector2(size.x / 2, -size.y / 2);
                        growNameFrom = rect.anchoredPosition;
                    }
                }
                CanvasGroup to = KnotRow($"Knots_{i + 1}", states[i + 1]);

                // 내려찍는 도장: 끝난 매듭 그림의 도장 자리(가운데 기준)에 놓고 크기를 바꾼다.
                float center = StepCenters[Mathf.Min(stamp, StepCenters.Length - 1)];
                Image flying = UIFactory.Image("StampDrop_" + i, _knotRig, _art && _art.stepStamp ? Color.white : LineReached,
                    Vector2.zero, Vector2.zero);
                flying.sprite = _art ? _art.stepStamp : null;
                flying.raycastTarget = false;
                WorkbenchUI.Place(flying.rectTransform, new Vector2(0, 1), new Vector2(.5f, .5f),
                    new Vector2(center - 113 / 2f + StampInset + StampSize / 2,
                        -(StepCenterY - 111 / 2f + StampInset + StampSize / 2)),
                    new Vector2(StampSize, StampSize));
                flying.gameObject.SetActive(false);

                _knotBeats.Add(new KnotBeat
                {
                    Start = start, Stamp = stamp, Next = next, From = from, Stamped = stamped ?? to, To = to,
                    Flying = flying, LineFill = lineFill, Grow = grow, GrowScale = growScale,
                    GrowName = growName, GrowNameFrom = growNameFrom
                });
                start += StampDrop + StampSettle + StampHold
                    + (next >= 0 ? KnotPan + KnotGrow + KnotSwap + KnotSwapHold : 0);
                from = to;
            }
            _knotsEnd = _knotBeats.Count > 0 ? start + KnotsOut : 0;
            if (_knotBeats.Count == 0)
            {
                layer.gameObject.SetActive(false);
                _knotLayer = null;
            }
        }

        /// <summary>
        /// 연출이 흘러 도장이 내려찍히기 시작하는 시각을 지났으면 도장 소리를 낸다. 소리의 쿵 소리가 내려찍는 시간(<see cref="StampDrop"/>) 뒤에
        /// 가장 크므로 내려오기 시작할 때 튼다. 눌러서 끝 모습으로 건너뛸 때는 부르지 않으므로 소리가 몰려 나지 않는다.
        /// </summary>
        private void PlayStampSound(float from, float to)
        {
            foreach (KnotBeat beat in _knotBeats)
            {
                if (beat.Start <= from || beat.Start > to) continue;
                SoundManager.Play(SoundEffect.PurifyStamp);
                return;
            }
        }

        private CanvasGroup KnotRow(string name, IReadOnlyList<KnotStep> steps)
        {
            RectTransform row = WorkbenchHomeView.Rect(name, _knotRig, 0, 0, DesignWidth, DesignHeight);
            CanvasGroup group = row.gameObject.AddComponent<CanvasGroup>();
            BuildSteps(row, steps.Select(step => (step.Id, step.Name, step.State)).ToList(), 0);
            _knotRows.Add(group);
            return group;
        }

        private static int CurrentKnot(IReadOnlyList<KnotStep> steps)
        {
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].State == PhaseStepState.Current) return i;
            return -1;
        }

        /// <summary>
        /// 도장 연출을 time초 지점의 모습으로 놓는다. 가리며 줄 전체가 나타나고, 지금 매듭을 화면 가운데로 크게 확대한 뒤
        /// 차례마다 도장을 내려찍고(찍은 매듭이 끝난 매듭 그림으로), 다음 매듭으로 옮겨 가 그 매듭을 진행 중 그림으로 바꾼다.
        /// 마지막 차례 뒤 줄이 사라진다.
        /// </summary>
        private void SetKnotTime(float time)
        {
            if (!_knotLayer) return;
            float leave = Mathf.SmoothStep(0, 1, (time - _knotsEnd + KnotsOut) / KnotsOut);
            _knotLayer.alpha = Mathf.SmoothStep(0, 1, time / SuccessFadeIn) * (1 - leave);
            _knotLayer.gameObject.SetActive(leave < 1);

            foreach (CanvasGroup row in _knotRows) row.alpha = 0;
            foreach (KnotBeat beat in _knotBeats)
            {
                beat.Flying.gameObject.SetActive(false);
                if (beat.LineFill) beat.LineFill.sizeDelta = new Vector2(0, LineHeight);
                if (beat.Grow) beat.Grow.localScale = Vector3.one;
                SetGrowName(beat, 0);
            }

            float zoom = Mathf.SmoothStep(0, 1, (time - SuccessFadeIn) / KnotZoomIn);
            float focus = Mathf.Lerp(StepCenters[1], KnotCenter(_knotBeats[0].Stamp), zoom);
            float punch = 0;
            CanvasGroup shown = _knotBeats[0].From;
            shown.alpha = 1;
            foreach (KnotBeat beat in _knotBeats)
            {
                float drop = Mathf.Clamp01((time - beat.Start) / StampDrop);
                float settle = Mathf.Clamp01((time - beat.Start - StampDrop) / StampSettle);
                if (drop > 0 && settle < 1)
                {
                    // 크게 떠 있던 도장이 점점 빨리 내려와 매듭에 닿는다.
                    beat.Flying.gameObject.SetActive(true);
                    float scale = Mathf.Lerp(StampDropScale, 1, drop * drop);
                    beat.Flying.rectTransform.localScale = new Vector3(scale, scale, 1);
                    Color color = beat.Flying.color;
                    beat.Flying.color = new Color(color.r, color.g, color.b, drop);
                }
                if (settle <= 0) break;
                punch = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - beat.Start - StampDrop) / (StampSettle * 2)));
                shown.alpha = 1 - settle;
                beat.Stamped.alpha = settle;
                shown = beat.Stamped;
                if (settle < 1 || beat.Next < 0) continue;

                float panStart = beat.Start + StampDrop + StampSettle + StampHold;
                float pan = Mathf.SmoothStep(0, 1, (time - panStart) / KnotPan);
                focus = Mathf.Lerp(KnotCenter(beat.Stamp), KnotCenter(beat.Next), pan);
                if (beat.LineFill) beat.LineFill.sizeDelta = new Vector2(LineWidth * pan, LineHeight);
                float grow = Mathf.SmoothStep(0, 1, (time - panStart - KnotPan) / KnotGrow);
                if (beat.Grow)
                {
                    Vector2 scale = Vector2.Lerp(Vector2.one, beat.GrowScale, grow);
                    beat.Grow.localScale = new Vector3(scale.x, scale.y, 1);
                }
                SetGrowName(beat, grow);
                float swap = Mathf.Clamp01((time - panStart - KnotPan - KnotGrow) / KnotSwap);
                if (swap <= 0) break;
                shown.alpha = 1 - swap;
                beat.To.alpha = swap;
                shown = beat.To;
                if (swap < 1) break;
            }

            // 묶음의 왼쪽 위가 시안 (0, 0)이다. 초점 매듭의 가운데가 보이는 화면의 가운데에 오도록 옮긴다.
            float size = Mathf.Lerp(1, KnotZoom, zoom) * (1 + StampPunch * punch);
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float screenCenter = DesignHeight - height / 2;
            _knotRig.localScale = new Vector3(size, size, 1);
            _knotRig.anchoredPosition = new Vector2(DesignWidth / 2 - size * focus, -screenCenter + size * StepCenterY);
        }

        /// <summary>다음 매듭 이름을 잠긴 이름(25pt, 회색, 기준선 793.4)에서 진행 중 이름(33.3pt, 붉은색, 기준선 814.4)으로 옮긴다.</summary>
        private static void SetGrowName(KnotBeat beat, float t)
        {
            if (!beat.GrowName) return;
            float scale = Mathf.Lerp(1, CurrentNameSize / StepNameSize, t);
            RectTransform rect = beat.GrowName.rectTransform;
            rect.localScale = new Vector3(scale, scale, 1);
            rect.anchoredPosition = beat.GrowNameFrom + new Vector2(0, -(CurrentNameBaseline - StepNameBaseline) * t);
            beat.GrowName.color = Color.Lerp(StepInk, CurrentInk, t);
        }

        private static float KnotCenter(int index) => StepCenters[Mathf.Clamp(index, 0, StepCenters.Length - 1)];

        /// <summary>
        /// 새 건물 획득 연출(<see cref="BuildingAwardReveal"/>). 작업대 방을 어둡게 가리고 뽑기의 흰 방사형 빛 속에서 건물 그림이 튀어나온 뒤
        /// 첫 별이 찍히고 제목·이름·안내 두 줄이 떠오른다. 움직임은 <see cref="Tick"/>이 진행한다.
        /// 연출 중에 화면을 누르면 끝 모습으로 건너뛰고, 끝 모습에서 누르면 <see cref="NoticeConfirmed"/>를 알린다.
        /// 컨트롤러가 다음 알림이나 원래 가려던 화면으로 넘긴다.
        /// </summary>
        /// <param name="illustration">건물 그림. 없으면 그림 없이 빛과 별만 보인다.</param>
        public void RenderBuildingNotice(BuildingNoticeData data, Sprite illustration = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();
            // 정화 성공 연출처럼 작업대 방을 그리고 그 위를 어둡게 가린다.
            BuildRoom(BuildDesign());
            Image dim = UIFactory.Image("NoticeDim", _fullRoot, Color.black, Vector2.zero, Vector2.one);
            dim.raycastTarget = false;
            _buildingAward = new BuildingAwardReveal(dim, DesignLayer("NoticeStage"), _art, data, illustration,
                BuildingLevelCosts.MaxLevel);

            // 화면 어디를 눌러도 받는 투명한 판. 정화 성공 연출의 누르기와 같다.
            Image tap = UIFactory.Image("NoticeTap", _fullRoot, Color.clear, Vector2.zero, Vector2.one);
            tap.raycastTarget = true;
            Register("NoticeTap", WorkbenchUI.Button(tap, OnBuildingNoticeTap));
            End();
        }

        /// <summary>새 건물 획득 연출이 끝 모습까지 갔는지. 이때 화면을 누르면 <see cref="NoticeConfirmed"/>를 알린다.</summary>
        public bool BuildingNoticeDone => _buildingAward != null && _buildingAward.Done;

        private void OnBuildingNoticeTap()
        {
            if (_buildingAward == null) return;
            if (_buildingAward.Done) NoticeConfirmed?.Invoke();
            else _buildingAward.Skip();
        }

        /// <summary>
        /// 그날 처음 정화에 성공해 연속 일수가 늘었을 때의 연출(<see cref="StreakReveal"/>). 정화 성공 화면을 닫은 뒤에 뜬다.
        /// 작업대 방을 어둡게 가리고 가장자리를 파랗게 밝힌 뒤, 가운데에 도깨비불이 튀어나와 타오르고 그 아래 숫자가 늘기 전 일수에서 늘어난 일수로 올라간다.
        /// 연출 중에 화면을 누르면 끝 모습으로 건너뛰고, 끝 모습에서 누르면 <see cref="StreakConfirmed"/>를 알린다.
        /// </summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void RenderStreak(StreakShowData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();
            // 정화 성공 연출처럼 작업대 방을 그리고 그 위를 어둡게 가린다. 가장자리 빛은 어둠 위, 불과 숫자는 그 위다.
            BuildRoom(BuildDesign());
            Image dim = UIFactory.Image("StreakDim", _fullRoot, Color.black, Vector2.zero, Vector2.one);
            dim.raycastTarget = false;
            Image edge = UIFactory.Image("StreakEdge", _fullRoot, Color.clear, Vector2.zero, Vector2.one);
            _streakReveal = new StreakReveal(dim, edge, DesignLayer("StreakStage"), _art, data);

            // 화면 어디를 눌러도 받는 투명한 판. 건물 획득 연출의 누르기와 같다.
            Image tap = UIFactory.Image("StreakTap", _fullRoot, Color.clear, Vector2.zero, Vector2.one);
            tap.raycastTarget = true;
            Register("StreakTap", WorkbenchUI.Button(tap, OnStreakTap));
            End();
        }

        /// <summary>연속 기록 연출이 끝 모습까지 갔는지. 이때 화면을 누르면 <see cref="StreakConfirmed"/>를 알린다.</summary>
        public bool StreakDone => _streakReveal != null && _streakReveal.Done;

        private void OnStreakTap()
        {
            if (_streakReveal == null) return;
            if (_streakReveal.Done) StreakConfirmed?.Invoke();
            else _streakReveal.Skip();
        }

        /// <summary>
        /// 건물 강화 팝업(시안 WorkbenchTowerDetail_integrated.psd). 뒤의 홈 위에 뜬다(바탕을 깔지 않는다).
        /// 건물 그림 아래에 레벨만큼 밝은 별, 이름, 레벨마다 효과와 비용을 적은 줄(아직 올리지 않은 줄은 어둡게 잠근다), 비용을 적은 강화 버튼이 있다.
        /// X는 <see cref="BackClicked"/>, 강화하기는 <see cref="LevelUpClicked"/>를 알린다.
        /// 올릴 수 없으면(최대 레벨·비용 미정·정성 부족) 버튼을 흐리게 그리고, 누르면 이유를 버튼 위에 잠깐 띄웠다가 지운다.
        /// 실패 이유는 <see cref="ShowStatus"/>가 버튼 아래 상태 줄에 쓴다. 성공은 다시 그린 뒤 <see cref="PlayLevelUp"/>으로 보인다.
        /// </summary>
        /// <param name="illustration">건물 그림. 없으면 그림 자리를 비워 둔다.</param>
        public void RenderBuilding(BuildingLevelUpData data, Sprite illustration = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            int rowCount = data.Rows.Count;
            float rowsBottom = BuildingRowTop + Mathf.Max(0, rowCount - 1) * BuildingRowPitch + BuildingRowHeight;
            float buttonTop = rowsBottom + BuildingButtonGap;
            float height = buttonTop + BuildingButtonHeight + BuildingBottom;
            const float center = CommonPopup.Width / 2;

            // 건물 카드를 누른 버튼 소리가 여는 소리다. 이 팝업은 서버 응답·강화 뒤에도 다시 그리므로 팝업 소리를 내지 않는다.
            CommonPopup popup = CommonPopup.Open(_fullRoot, PopupArt, BuildingPopupName, WorkbenchText.LevelUpTitle, height,
                () => BackClicked?.Invoke(), closeOnDim: false, openSound: false);
            RectTransform panel = popup.Panel;
            Register("BuildingClose", popup.CloseButton);

            if (illustration)
            {
                Image picture = Fill("Building Picture", panel, illustration, Color.white, center - BuildingPictureWidth / 2,
                    BuildingPictureTop, BuildingPictureWidth, BuildingPictureHeight);
                picture.preserveAspect = true;
                // 비율을 지킨 그림은 pivot 쪽에 붙는다. 팝업 가운데에 오도록 pivot을 가운데로 둔다.
                WorkbenchUI.MovePivot(picture.rectTransform, new Vector2(.5f, .5f));
                picture.raycastTarget = false;
                _buildingPicture = picture.rectTransform;
            }

            // 큰 별: 최대 레벨만큼, 지금 레벨까지 밝다. 그림 아래 끝에 겹친다.
            float starsLeft = center - (BuildingStarWidth + BuildingStarPitch * (data.MaxLevel - 1)) / 2;
            for (int i = 0; i < data.MaxLevel; i++)
            {
                Image star = Fill("Star_" + (i + 1), panel, _art ? _art.levelUpStarLarge : null, BuildingStarFallback,
                    starsLeft + i * BuildingStarPitch, BuildingStarTop, BuildingStarWidth, BuildingStarHeight);
                if (i >= data.Level) star.color = _art && _art.levelUpStarLarge ? BuildingDimStar : BuildingDimStar * BuildingStarFallback;
                star.raycastTarget = false;
                _buildingStars.Add(star);
            }

            Image namePill = Fill("Name Pill", panel, WorkbenchUI.PillSprite, Color.white, BuildingNamePillLeft,
                BuildingNamePillTop, BuildingNamePillWidth, BuildingNamePillHeight);
            namePill.type = Image.Type.Sliced;
            namePill.raycastTarget = false;
            TMP_Text name = DesignText("Building Name", panel, _art ? _art.titleFont : null, data.Name, BuildingNameSize, TextInk,
                center, BuildingNamePillTop + BuildingNameBaseline, BuildingNamePillWidth - 48);
            // 서버가 준 이름이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            name.richText = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 28;
            name.fontSizeMax = BuildingNameSize;

            for (int i = 0; i < rowCount; i++)
                BuildLevelRow(panel, data.Rows[i], BuildingRowTop + i * BuildingRowPitch);

            Image background = Fill("LevelUp", panel, _art ? _art.purifyButton : null, PurifyFallback, BuildingButtonLeft,
                buttonTop, BuildingButtonWidth, BuildingButtonHeight);
            // 올릴 수 없으면 흐린 버튼으로 보이되 누를 수는 있다. 누르면 강화하지 않고 이유(정성 부족 등)를 버튼 위에 잠깐 띄운다.
            // (Button.interactable을 끄면 누르기 자체를 받지 못해 안내를 띄울 수 없다.)
            bool canLevelUp = data.CanLevelUp;
            string hint = data.Hint;
            float noticeBottom = buttonTop - BuildingNoticeGap;
            Button levelUp = WorkbenchUI.Button(background, () =>
            {
                if (canLevelUp) LevelUpClicked?.Invoke();
                else ShowNotice(hint, center, noticeBottom, "BuildingNotice", BuildingNoticeRise, panel, CommonPopup.Width);
            });
            levelUp.navigation = new Navigation { mode = Navigation.Mode.None };
            // 꺼진 모습은 비용 칸까지 함께 흐리게 한다(버튼 색 대신 묶음의 투명도로).
            background.gameObject.AddComponent<CanvasGroup>().alpha = canLevelUp ? 1 : BuildingDisabledAlpha;
            Register("LevelUp", levelUp);

            bool showCost = data.NextCost.HasValue;
            TMP_Text caption = DesignText("Caption", background.rectTransform, _art ? _art.titleFont : null,
                WorkbenchText.LevelUpButton, BuildingButtonTextSize, Color.white,
                showCost ? BuildingButtonTextX : BuildingButtonWidth / 2, BuildingButtonBaseline, BuildingButtonWidth);
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;
            if (showCost)
            {
                Image cost = Fill("Cost", background.rectTransform, _art ? _art.levelUpButtonCost : null,
                    new Color32(89, 144, 131, 255), BuildingButtonCostLeft, BuildingButtonCostTop, BuildingCostWidth, BuildingCostHeight);
                cost.raycastTarget = false;
                CostAmount(cost.rectTransform, data.NextCost.Value.ToString("N0"), Color.white);
            }

            _buildingStatus = DesignText("Status", panel, _art ? _art.bodyFont : null, "", BuildingStatusSize,
                RenameErrorInk, center, buttonTop + BuildingButtonHeight + BuildingStatusGap, CommonPopup.Width - 2 * RenameSideMargin);
            _buildingStatus.fontWeight = FontWeight.SemiBold;
            End();
        }

        /// <summary>강화 성공 연출이 진행 중인지.</summary>
        public bool LevelUpPlaying => _stampStar;

        /// <summary>
        /// 강화 성공 연출. 오른 레벨로 <see cref="RenderBuilding"/>을 다시 그린 뒤 부른다.
        /// 그 레벨의 큰 별이 크게 떠 있다가 도장처럼 내려찍히고, 찍히는 순간 건물 그림이 잠깐 부풀었다 돌아온다.
        /// 움직임은 <see cref="Tick"/>이 진행한다. 강화 팝업이 아니거나 그 레벨의 별이 없으면 아무것도 하지 않는다.
        /// </summary>
        /// <param name="level">강화 뒤의 레벨(1부터).</param>
        public void PlayLevelUp(int level)
        {
            if (level < 1 || level > _buildingStars.Count || !_buildingStars[level - 1]) return;
            FinishLevelUp();
            SoundManager.Play(SoundEffect.BuildingUpgrade);
            _stampStar = _buildingStars[level - 1];
            RectTransform starRect = _stampStar.rectTransform;
            // 시안 크기 기준으로 커졌다 줄도록 pivot을 가운데로 옮긴다(자리는 그대로).
            WorkbenchUI.MovePivot(starRect, new Vector2(.5f, .5f));
            if (_buildingPicture) WorkbenchUI.MovePivot(_buildingPicture, new Vector2(.5f, .5f));

            // 찍히기 전에는 빈자리 대신 어두운 별을 보인다. 찍힌 뒤에는 밝은 별이 덮으므로 연출이 끝나면 지운다.
            _stampSlot = UnityEngine.Object.Instantiate(_stampStar, starRect.parent, false);
            _stampSlot.name = "Stamp Slot";
            _stampSlot.color = _stampStar.sprite ? BuildingDimStar : BuildingDimStar * BuildingStarFallback;
            _stampSlot.transform.SetSiblingIndex(starRect.GetSiblingIndex());

            _levelUpElapsed = 0;
            SetLevelUpTime(0);
        }

        private void AnimateLevelUp(float deltaTime)
        {
            if (!_stampStar) return;
            float before = _levelUpElapsed;
            _levelUpElapsed += deltaTime;
            // 별이 내려오기 시작할 때 도장 소리를 낸다. 쿵 소리가 내려찍는 시간 뒤에 가장 크므로 별이 닿는 순간과 겹친다.
            if (before < LevelUpDelay && _levelUpElapsed >= LevelUpDelay) SoundManager.Play(SoundEffect.PurifyStamp);
            SetLevelUpTime(_levelUpElapsed);
        }

        private void SetLevelUpTime(float time)
        {
            float t = time - LevelUpDelay;
            // 내려찍기: 크게·투명하게 떠 있다가 가속하며 제자리로 내려온다.
            float drop = Mathf.Clamp01(t / LevelUpStampDrop);
            float starScale = Mathf.Lerp(LevelUpStampScale, 1, drop * drop);
            // 찍힌 순간: 별이 살짝 튀었다 돌아온다.
            float hit = t - LevelUpStampDrop;
            if (hit > 0) starScale = 1 + LevelUpStarPunch * Mathf.Sin(Mathf.PI * Mathf.Clamp01(hit / LevelUpStarPunchTime));
            _stampStar.rectTransform.localScale = new Vector3(starScale, starScale, 1);
            Color color = _stampStar.color;
            color.a = drop;
            _stampStar.color = color;

            // 같은 순간 건물 그림이 부풀었다 돌아온다.
            if (_buildingPicture)
            {
                float pop = 1 + LevelUpPicturePop * Mathf.Sin(Mathf.PI * Mathf.Clamp01(hit / LevelUpPicturePopTime));
                _buildingPicture.localScale = new Vector3(pop, pop, 1);
            }

            if (hit >= Mathf.Max(LevelUpStarPunchTime, LevelUpPicturePopTime)) FinishLevelUp();
        }

        /// <summary>연출을 끝 모습(별·그림 원래 크기, 별 불투명)으로 두고 정리한다.</summary>
        private void FinishLevelUp()
        {
            if (_stampStar)
            {
                _stampStar.rectTransform.localScale = Vector3.one;
                Color color = _stampStar.color;
                color.a = 1;
                _stampStar.color = color;
            }
            if (_buildingPicture) _buildingPicture.localScale = Vector3.one;
            if (_stampSlot)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_stampSlot.gameObject);
                else UnityEngine.Object.DestroyImmediate(_stampSlot.gameObject);
            }
            _stampStar = null;
            _stampSlot = null;
        }

        /// <summary>
        /// 강화 팝업의 레벨 한 줄: 왼쪽에 레벨 수만큼의 별, 가운데 효과, 오른쪽 끝에 상태 아이콘(연 줄은 체크, 잠긴 줄은 자물쇠). 잠긴 줄은 어둡게 덮는다.
        /// 비용은 줄에 쓰지 않는다. 해금하면 받는 정성으로 잘못 읽힐 수 있어 다음 레벨 비용만 강화 버튼에 보인다.
        /// 자물쇠는 모든 줄에서 레벨 2 줄의 자리(왼쪽 끝 맞춤)에 둔다.
        /// </summary>
        private void BuildLevelRow(RectTransform panel, BuildingLevelRow row, float top)
        {
            Sprite rowSprite = _art ? _art.levelUpRow : null;
            Image back = Fill("Level_" + row.Level, panel, rowSprite, BuildingRowFallback, BuildingRowLeft, top,
                BuildingRowWidth, BuildingRowHeight);
            back.raycastTarget = false;
            RectTransform rect = back.rectTransform;

            for (int i = 0; i < row.Level; i++)
            {
                Image star = Fill("Star_" + (i + 1), rect, _art ? _art.levelUpStar : null, BuildingStarFallback,
                    BuildingRowStarLeft + i * BuildingRowStarPitch, BuildingRowStarTop, BuildingRowStarWidth, BuildingRowStarHeight);
                star.raycastTarget = false;
            }

            // 효과 문구 끝을 강조 색으로 쓴다. 문구는 코드가 만든 것이라 서식을 넣어도 된다.
            string text = string.IsNullOrEmpty(row.Emphasis) ? row.Text
                : $"{row.Text}<color={BuildingEmphasisColor}><b>{row.Emphasis}</b></color>";
            DesignText("Effect", rect, _art ? _art.bubbleFont : null, text, BuildingEffectSize, TextInk,
                CommonPopup.Width / 2 - BuildingRowLeft, BuildingEffectBaseline, BuildingEffectWidth);

            float stateCenter = BuildingStateRight - BuildingLockWidth / 2;
            if (row.Unlocked)
            {
                // 연 줄은 비용 칸 자리였던 오른쪽 끝에 체크를 둔다(2026-12-08)
                Image done = Fill("Done", rect, _art ? _art.levelUpDone : null, BuildingDoneFallback,
                    stateCenter - BuildingDoneSize / 2, (BuildingRowHeight - BuildingDoneSize) / 2, BuildingDoneSize, BuildingDoneSize);
                done.raycastTarget = false;
                return;
            }
            float multiply = QualitySettings.activeColorSpace == ColorSpace.Linear
                ? Mathf.GammaToLinearSpace(BuildingLockedMultiply) : BuildingLockedMultiply;
            var shadeColor = new Color(0, 0, 0, 1 - multiply);
            Image shade = Fill("Shade", rect, rowSprite, shadeColor, 0, 0, BuildingRowWidth, BuildingRowHeight);
            shade.color = shadeColor;
            shade.raycastTarget = false;
            // 자물쇠는 체크와 같은 오른쪽 끝 자리에 둔다(2026-12-08, 예전에는 별 위)
            Image lockIcon = Fill("Lock", rect, _art ? _art.levelUpLock : null, Color.white,
                stateCenter - BuildingLockWidth / 2, BuildingLockTop, BuildingLockWidth, BuildingLockHeight);
            lockIcon.raycastTarget = false;
        }

        /// <summary>비용 칸(하트 오른쪽)에 숫자를 오른쪽 끝에 맞춰 쓴다.</summary>
        /// <param name="scale">비용 칸(133×52)을 키워 그렸으면 그 배율. 숫자 자리와 크기를 함께 키운다.</param>
        // Pretendard의 "+"는 세로 가운데가 숫자보다 0.075em 낮아(32pt 기준 8.9 대 11.3) 숫자 옆에서 혼자 내려앉아 보인다.
        private const string RaisedPlus = "<voffset=0.075em>+</voffset>";
        // Pretendard 숫자의 세로 가운데가 기준선에서 위로 떨어진 거리(글자 크기 배율, 32pt 기준 11.3)
        private const float DigitMiddle = 11.3f / 32;

        /// <summary>받는 정성 칸의 "+N". "+"만 숫자 가운데 높이로 올린다.</summary>
        private static string RewardAmount(int reward) => RaisedPlus + reward.ToString("N0");

        /// <summary>
        /// 받는 정성 칸의 "+N"을 둔다. 칸 그림의 하트가 칸 세로 가운데에 있으므로 숫자 가운데도 칸 가운데에 맞춘다.
        /// </summary>
        private TMP_Text RewardAmount(RectTransform pill, int reward, Color color, float scale = 1)
        {
            TMP_Text label = CostAmount(pill, RewardAmount(reward), color, scale);
            float baseline = BuildingCostHeight * scale / 2 + DigitMiddle * label.fontSize;
            float height = label.rectTransform.sizeDelta.y;
            label.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, -(baseline - height / 2));
            return label;
        }

        private TMP_Text CostAmount(RectTransform pill, string amount, Color color, float scale = 1)
        {
            float width = 80 * scale;
            TMP_Text label = DesignText("Amount", pill, _art ? _art.bodyFont : null, amount, BuildingCostSize * scale, color,
                BuildingCostRight * scale - width / 2, BuildingCostBaseline * scale, width);
            label.alignment = TextAlignmentOptions.BaselineRight;
            label.fontWeight = FontWeight.SemiBold;
            return label;
        }

        /// <summary>보고처럼 다시 보내도 되는 요청이 실패했을 때. 같은 내용으로 다시 보내거나 홈으로 간다.</summary>
        public void RenderRetry(string message)
        {
            Begin();
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            WorkbenchUI.Label("Message", _root, _font, message, 32, WorkbenchUI.Ink, new Vector2(.5f, .62f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(940, 200));
            ActionButton(_root, "Retry", "다시 보내기", new Vector2(.5f, .45f), () => RetryClicked?.Invoke());
            ActionButton(_root, "Home", "홈으로", new Vector2(.5f, .37f), () => BackClicked?.Invoke());
            ButtonSound.Attach(_buttons["Home"], SoundEffect.UiBack);
            End();
        }

        public void ShowStatus(string message)
        {
            // 이름 바꾸기 팝업이 떠 있으면 팝업 안에 알린다(뒤의 상세 안내는 팝업에 가려 보이지 않는다).
            if (_renameMessage)
            {
                _renameMessage.text = message;
                return;
            }
            if (_status) _status.text = message;
            if (_buildingStatus) _buildingStatus.text = message;
            if (_relicStatus)
            {
                _relicStatus.text = message;
                _relicStatusBox.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        private void Begin()
        {
            WorkbenchUI.ClearChildren(_root);
            if (_fullRoot != _root) WorkbenchUI.ClearChildren(_fullRoot);
            _buttons.Clear();
            _status = null;
            _relicStatus = null;
            _relicStatusBox = null;
            _card = null;
            _cardTop = CardTop;
            _countdown = null;
            _design = null;
            _notice = null;
            _noticeGroup = null;
            _difficultyPopup = null; // 위에서 캔버스를 비울 때 함께 지워졌다
            _renamePopup = null;
            _renameMessage = null;
            _buildingStatus = null;
            _buildingStars.Clear();
            _buildingPicture = null;
            _stampStar = null;
            _stampSlot = null;
            _successDim = null;
            _successGroup = null;
            _successGlow = null;
            _successBefore = null;
            _successAfter = null;
            _successInfo = null;
            _successHint = null;
            _successJeongseongPill = null;
            _successJeongseong = null;
            _successGain = null;
            if (_successBlend)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_successBlend);
                else UnityEngine.Object.DestroyImmediate(_successBlend);
            }
            _successBlend = null;
            _buildingAward = null;
            _streakReveal = null;
            _successHintTime = 0;
            _successElapsed = 0;
            _successTotal = 0;
            _successInfoEnd = 0;
            _knotLayer = null;
            _knotRig = null;
            _knotRows.Clear();
            _knotBeats.Clear();
            _knotsEnd = 0;
            RenameInput = null;
        }

        private void End() => Rebuilt?.Invoke();

        private void ActionButton(RectTransform parent, string id, string caption, Vector2 anchor, Action click)
        {
            Image background = WorkbenchUI.Box(id, parent, WorkbenchUI.Card, anchor, new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(560, 100));
            Register(id, WorkbenchUI.Button(background, click));
            WorkbenchUI.Fill("Caption", background.transform, _font, caption, 32, WorkbenchUI.Ink);
        }

        private void Register(string id, Button button) => _buttons[id] = button;
    }
}
