using System;
using System.Collections;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 화면이 "이 정령에게 이 입력의 대사를 달라"고 요청하는 경계. 화면은 이 인터페이스만 알고,
    /// 뒤에 자리표시 구현을 두든 NPC 대사 생성기(<c>Jamkkaebi.Npc</c> 패키지)를 두든 화면 코드는 바뀌지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>같은 정령의 요청은 하나만 유지한다. 새 요청이 오면 앞선 요청은 버린다.</item>
    /// <item>버려지거나 취소된 요청은 completed를 부르지 않는다. 화면도 늦게 온 응답을 스스로 버린다.</item>
    /// <item>대사를 만들지 못해도 실패를 알리지 않고 기본 대사를 돌려준다. 돌려줄 것이 없으면 대사 없는 반응을 돌려준다.</item>
    /// </list>
    /// </remarks>
    public interface ISpiritDialogueSource
    {
        /// <summary>대사를 요청한다. 돌려준 코루틴을 화면이 돌린다.</summary>
        /// <param name="relicId">도깨비가 깃든 유물의 relicId. 1부터 시작한다.</param>
        /// <param name="completed">대사가 준비되면 한 번 불린다. 취소되면 불리지 않는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">completed가 null인 경우.</exception>
        IEnumerator Request(int relicId, SpiritDialogueInput input, Action<SpiritDialogueLine> completed);

        /// <summary>그 정령의 진행 중 요청을 버린다. 화면을 닫을 때 부른다. 진행 중 요청이 없으면 아무 일도 하지 않는다.</summary>
        void Cancel(int relicId);
    }
}
