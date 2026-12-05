using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대·상자·정화의 서버 경계. 모의 구현과 HTTP 구현이 같은 계약을 따른다.
    /// 메서드마다 서버 API 하나에 대응한다.
    /// </summary>
    public interface IWorkbenchBackend
    {
        /// <summary>GET /api/workbench</summary>
        IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed);

        /// <summary>GET /api/relics/{relicId}</summary>
        IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed);

        /// <summary>GET /api/box. 세 경로(무료·선물·구매)를 지금 열 수 있는지와 구매가.</summary>
        IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed);

        /// <summary>POST /api/box/open. requestId가 같으면 서버는 다시 뽑지 않고 같은 결과를 돌려준다.</summary>
        IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed,
            Action<string> failed);

        /// <summary>POST /api/purifications. difficulty는 관리 플레이에서 고른 값, 최초 정화면 null.</summary>
        IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
            Action<PurificationSession> completed, Action<string> failed);

        /// <summary>POST /api/purifications/{sessionToken}/result</summary>
        IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
            Action<string> failed);

        /// <summary>
        /// PATCH /api/relics/{relicId}/spirit-name. 이름을 비우면 기본 이름으로 되돌린다.
        /// 성공하면 실제로 저장된 이름(사용자 이름 또는 기본 이름)을 돌려준다.
        /// </summary>
        IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed);

        /// <summary>GET /api/buildings/{buildingId}. 레벨, 가진 그 시대의 결정, 다음 레벨 비용.</summary>
        IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed);

        /// <summary>
        /// POST /api/buildings/{buildingId}/level-up. targetLevel은 올리려는 레벨(지금 레벨 + 1)이다.
        /// 같은 targetLevel로 다시 보내면 서버는 결정을 다시 빼지 않고 같은 결과를 돌려준다(Spent 0).
        /// </summary>
        IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
            Action<string> failed);
    }
}