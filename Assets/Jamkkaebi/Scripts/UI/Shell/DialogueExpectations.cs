using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 가진 도깨비를 대사 쪽에 알려(<see cref="ISpiritDialogueSource.Expect"/>) 대사를 미리 만들게 한다.
    /// 알리기 전에 도깨비마다 상세를 조회해 마지막 정화 시각을 채운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 작업대 조회 응답에는 마지막 정화 시각이 없다. 그 값 없이 미리 만든 안부 대사는, 상세 화면이 실제 시각으로 청하는 안부와
    /// 상황이 달라 쓰이지 못한다(최근에 정화한 도깨비). 그래서 상세 화면과 같은 조회, 같은 값으로 알린다.
    /// </item>
    /// <item>대사를 미리 만들지 않는 구현이면 조회도 알림도 하지 않는다.</item>
    /// <item>
    /// 조회는 읽기 요청이고 받은 차례대로 하나씩 한다. 실패하면 다시 보내지 않고 작업대 조회의 값으로(정화 시각 모름) 알린다.
    /// </item>
    /// <item>
    /// 돌리는 쪽(셸)이 코루틴을 들고 있어, 셸이 내려가면 함께 멈춘다. 도는 사이 대사 쪽이 정리됐으면 남은 조회를 하지 않는다.
    /// </item>
    /// </list>
    /// </remarks>
    public static class DialogueExpectations
    {
        /// <summary>도깨비마다 상세를 조회한 뒤 대사 쪽에 알린다. 돌려준 코루틴을 셸이 돌린다.</summary>
        /// <param name="spirits">작업대 조회가 준 도깨비. 이 차례대로 알린다.</param>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public static IEnumerator Run(IWorkbenchBackend backend, ISpiritDialogueSource dialogue, IEnumerable<WorkbenchSpirit> spirits)
        {
            if (backend == null) throw new ArgumentNullException(nameof(backend));
            if (dialogue == null) throw new ArgumentNullException(nameof(dialogue));
            if (spirits == null) throw new ArgumentNullException(nameof(spirits));
            // 도는 동안 호출한 쪽의 목록이 바뀌어도 받은 때의 차례로 돈다.
            return Run(backend, dialogue, new List<WorkbenchSpirit>(spirits));
        }

        private static IEnumerator Run(IWorkbenchBackend backend, ISpiritDialogueSource dialogue, List<WorkbenchSpirit> spirits)
        {
            foreach (WorkbenchSpirit spirit in spirits)
            {
                // 조회를 기다리는 사이 대사 쪽이 정리됐을 수 있다. 쓰이지 않을 조회를 더 보내지 않는다.
                if (!dialogue.MakesLinesAhead) yield break;
                RelicDetail detail = null;
                int relicId = spirit.RelicId;
                yield return backend.GetRelicDetail(relicId, value => detail = value,
                    error => DevLog.Write(DevLog.Prefetch, $"도깨비 {relicId} 상세 조회 실패: 정화 시각 없이 대사를 미리 만듦. {error}"));
                NamesOf(spirit, detail, out string currentName, out string defaultName);
                dialogue.Expect(relicId, StateOf(spirit, detail), currentName, defaultName);
            }
        }

        /// <summary>
        /// 대사 쪽에 알릴 도깨비의 지금 이름과 기본 이름. 미리 만드는 이름 짓기 반응이 처음 지어 줌인지 바꿈·되돌림인지가 이것으로 갈린다.
        /// 지금 이름은 작업대 조회의 이름(지어 준 이름이 없으면 기본 이름)이다. 기본 이름은 상세에만 있어, 받지 못했으면 모르는 값(null)이다.
        /// 작업대 화면이 이름을 고칠 때 넘기는 값(<c>WorkbenchScreenController.NamesBeforeNaming</c>)과 같은 출처다.
        /// </summary>
        /// <param name="detail">그 도깨비의 상세. 조회가 실패했으면 null.</param>
        /// <exception cref="ArgumentNullException">spirit이 null인 경우.</exception>
        public static void NamesOf(WorkbenchSpirit spirit, RelicDetail detail, out string currentName, out string defaultName)
        {
            if (spirit == null) throw new ArgumentNullException(nameof(spirit));
            currentName = spirit.SpiritName;
            defaultName = detail != null && detail.RelicId == spirit.RelicId ? detail.DefaultSpiritName : null;
        }

        /// <summary>
        /// 대사 쪽에 알릴 도깨비의 상태. 상세를 받았으면 상세 화면이 대사를 청할 때와 같은 값(선명도, 마지막 정화 시각, 관리 횟수)이고,
        /// 받지 못했으면 작업대 조회의 값에 정화 시각만 모르는 값이다.
        /// </summary>
        /// <param name="detail">그 도깨비의 상세. 조회가 실패했으면 null.</param>
        /// <exception cref="ArgumentNullException">spirit이 null인 경우.</exception>
        public static SpiritDialogueState StateOf(WorkbenchSpirit spirit, RelicDetail detail)
        {
            if (spirit == null) throw new ArgumentNullException(nameof(spirit));
            // 다른 유물의 상세나 아직 깨어나지 않은 유물의 상세는 쓰지 않는다(상세 화면도 그때는 모르는 상태로 청한다).
            return detail != null && detail.RelicId == spirit.RelicId && detail.Status == RelicStatus.Completed
                ? new SpiritDialogueState(detail.Clarity, detail.LastPurifiedAt, detail.CareCount)
                : new SpiritDialogueState(spirit.Clarity, null, spirit.CareCount);
        }
    }
}
