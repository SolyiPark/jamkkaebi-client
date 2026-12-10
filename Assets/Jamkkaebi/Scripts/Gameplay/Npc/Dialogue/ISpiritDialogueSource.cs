using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 화면이 "이 정령에게 이 입력의 대사를 달라"고 요청하는 경계. 화면은 이 인터페이스만 알고,
    /// 뒤에 NPC 대사 생성기(<c>Jamkkaebi.Npc</c> 패키지)를 두든 테스트 대역을 두든 화면 코드는 바뀌지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>같은 정령의 요청은 하나만 유지한다. 새 요청이 오면 앞선 요청은 버린다.</item>
    /// <item>버려지거나 취소된 요청은 completed를 부르지 않는다. 화면도 늦게 온 응답을 스스로 버린다.</item>
    /// <item>대사를 만들지 못해도 실패를 알리지 않고 기본 대사를 돌려준다. 돌려줄 것이 없으면 대사 없는 반응을 돌려준다.</item>
    /// <item>화면이 실제로 띄운 대사만 "들려준 것"으로 남긴다. 그래서 completed는 띄웠는지를 돌려준다.</item>
    /// </list>
    /// </remarks>
    public interface ISpiritDialogueSource
    {
        /// <summary>그 정령에게 들려줄 이야기가 있는지. 없으면 화면이 이야기 듣기를 내놓지 않는다.</summary>
        bool HasStories(int relicId);

        /// <summary>
        /// 관리 플레이가 성공했음을 알린다. 작업대가 정산 결과를 받았을 때 부른다.
        /// 그 정령은 상세 화면을 다음에 열 때 인사 대신 감사를 전한다. 전하기 전에 다시 관리하면 한 번의 감사로 묶는다.
        /// </summary>
        /// <param name="before">정화를 시작할 때 알고 있던 정령의 상태(관리 전). 모르면 <see cref="SpiritDialogueState.Unknown"/>.</param>
        /// <param name="clarityAfter">정산 결과의 선명도(관리 뒤). 모르면 null.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">before가 null인 경우.</exception>
        void RememberCare(int relicId, SpiritDialogueState before, Clarity? clarityAfter);

        /// <summary>그 정령이 아직 전하지 못한 관리 감사가 있는지. 있으면 화면이 첫 대사로 감사(<see cref="SpiritDialogueInput.Care"/>)를 청한다.</summary>
        bool OwesThanks(int relicId);

        /// <summary>
        /// 최초 정화를 마쳐 정령이 처음 깨어났음을 알린다. 작업대가 그 정산 결과를 받았을 때 부른다.
        /// 그 정령은 상세 화면을 처음 열 때 인사 대신 깨워 준 감사를 전한다. 한 번 전하면 다시 전하지 않는다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        void RememberAwakening(int relicId);

        /// <summary>
        /// 그 정령이 아직 전하지 못한 처음 깨어남의 감사가 있는지. 있으면 화면이 첫 대사로
        /// 처음 깨어남(<see cref="SpiritDialogueInput.Awaken"/>)을 청한다. 관리 감사도 함께 남아 있으면 이것을 먼저 전한다.
        /// </summary>
        bool OwesAwakening(int relicId);

        /// <summary>
        /// 정령의 이름을 저장했음을 알린다. 작업대가 이름 저장의 성공 응답을 받았을 때 부른다.
        /// 그 정령은 상세 화면을 다음에 열 때 인사 대신 이름을 반긴다. 보이기 전에 다시 바꾸면 한 번의 반응으로 묶고,
        /// 그 결과 처음 이름과 같아졌으면 보일 것이 없어 남기지 않는다.
        /// </summary>
        /// <param name="previousName">바꾸기 전에 보이던 이름. 모르면 null.</param>
        /// <param name="name">저장된 이름. 기본 이름으로 되돌렸으면 기본 이름.</param>
        /// <param name="defaultName">기본 이름. 모르면 null.</param>
        /// <param name="reset">이름을 비워 보내 기본 이름으로 되돌렸는지.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        void RememberNaming(int relicId, string previousName, string name, string defaultName, bool reset);

        /// <summary>
        /// 그 정령이 아직 보이지 못한 이름 짓기 반응이 있는지. 있으면 화면이 첫 대사로
        /// 이름 짓기 반응(<see cref="SpiritDialogueInput.Name"/>)을 청한다. 처음 깨어남의 감사보다는 뒤, 관리 감사보다는 앞이다.
        /// </summary>
        bool OwesNaming(int relicId);

        /// <summary>
        /// 그 정령과 곧 이야기할 것임을 알린다. 화면을 열 때 부르고 기다리지 않는다. 대사를 모델로 만드는 구현은
        /// 이때 그 정령의 말투를 모델에 미리 읽혀, 이어지는 대사가 빨리 나오게 한다. 할 일이 없는 구현은 아무것도 하지 않는다.
        /// 실패해도 알리지 않는다. <see cref="Cancel"/>이 함께 멈춘다.
        /// </summary>
        void Prepare(int relicId);

        /// <summary>
        /// 그 정령과 앞으로 이야기할 수 있음을 알린다. 가진 정령을 알게 됐을 때 셸이 부르고 기다리지 않는다.
        /// 대사를 미리 만들어 두는 구현(기기 안의 모델)은 이때 그 정령의 인사·안부·감사 대사를 뒤에서 만들어 둔다.
        /// <see cref="Prepare"/>는 화면을 여는 순간의 준비이고, 이것은 그보다 한참 앞의 준비다. 할 일이 없는 구현은 아무것도 하지 않는다.
        /// </summary>
        /// <param name="state">알고 있는 정령의 상태. 모르는 값은 null로 둔다.</param>
        /// <param name="currentName">
        /// 지금 보이는 이름. 지어 준 이름이 없으면 기본 이름이다. 미리 만드는 이름 짓기 반응이 처음 지어 줌인지 바꿈·되돌림인지가 이것으로 갈린다.
        /// 모르면 null.
        /// </param>
        /// <param name="defaultName">기본 이름. 모르면 null.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        void Expect(int relicId, SpiritDialogueState state, string currentName, string defaultName);

        /// <summary>
        /// 그 정령의 이름을 곧 지어 줄 수 있음을 알린다. 이름을 고치는 화면을 열 때 부르고 기다리지 않는다.
        /// 대사를 미리 만들어 두는 구현(기기 안의 모델)은 이름을 치는 동안 이름 짓기 반응(<see cref="SpiritDialogueInput.Name"/>)의 대사를
        /// 뒤에서 만들어 둔다. 어떤 이름이 올지 모르므로 견본 이름으로 만들고, 실제 이름은 대사를 꺼낼 때 채운다.
        /// 같은 반응을 <see cref="Expect"/>가 로딩 때 이미 넣었더라도, 그 뒤 이름이 바뀌었거나 다 만들지 못했을 때를 위해 다시 넣는다.
        /// 할 일이 없는 구현은 아무것도 하지 않는다.
        /// </summary>
        /// <param name="state">알고 있는 정령의 상태. 모르면 <see cref="SpiritDialogueState.Unknown"/>.</param>
        /// <param name="currentName">지금 화면에 보이는 이름. 기본 이름이면 처음 지어 줌, 아니면 바꿈과 되돌림의 대사를 만든다. 모르면 null.</param>
        /// <param name="defaultName">기본 이름. 모르면 null.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        void ExpectNaming(int relicId, SpiritDialogueState state, string currentName, string defaultName);

        /// <summary>
        /// 홈에 놓인 정령을 알린다. 홈이 저장된 배치를 되살린 뒤 한 번, 그 뒤 정령을 놓거나 회수할 때마다 그때 놓인 것 전부를 넘긴다.
        /// 대사를 미리 만들어 두는 구현(기기 안의 모델)은 놓인 정령의 대사를 먼저 만든다. 정령과의 대화는 홈에 놓인 정령을 눌러 열기 때문이다.
        /// 한 번도 알리지 않으면 가진 정령이 모두 놓였다고 본다. 할 일이 없는 구현은 아무것도 하지 않는다.
        /// </summary>
        /// <param name="relicIds">놓인 정령의 relicId. 없으면 빈 목록.</param>
        /// <exception cref="ArgumentNullException">relicIds가 null인 경우.</exception>
        void SetPlacedSpirits(IEnumerable<int> relicIds);

        /// <summary>
        /// 대사를 미리 만들어 두는 구현인지. true일 때만 <see cref="Expect"/>가 일을 한다.
        /// 셸은 이 값이 true일 때만 정령마다 상세를 조회해 <see cref="Expect"/>에 넘길 상태를 채운다. 정리된 뒤에는 false다.
        /// </summary>
        bool MakesLinesAhead { get; }

        /// <summary>
        /// 대사 모델을 올리는 중인지. 타이틀 화면이 이 값이 false가 될 때까지(한도 안에서) 게임에 들이지 않는다.
        /// 모델이 없거나, 다 올렸거나, 올리지 못했거나, 정리된 뒤에는 false다. 미리 만든 대사가 다 찼는지는 말하지 않는다.
        /// </summary>
        bool ModelLoading { get; }

        /// <summary>
        /// 알린(<see cref="Expect"/>) 정령의 상황마다 미리 만든 대사가 1개씩 찰 때까지, 많아야 max만큼 기다린다. 돌려준 코루틴을 로딩 화면이 돌린다.
        /// 모델을 올리는 시간도 이 안에 든다. 다 차지 않아도 끝나고, 남은 상황은 뒤에서 계속 만든다.
        /// 부른 때까지 알린 정령만 센다. 미리 만들지 않는 구현(<see cref="MakesLinesAhead"/>가 false)이면 바로 끝난다.
        /// </summary>
        /// <param name="max">기다리는 가장 긴 시간.</param>
        /// <param name="progress">찬 비율(0~1)이 바뀔 때마다 화면 스레드에서 불린다. 필요 없으면 null.</param>
        /// <param name="finished">끝날 때 한 번, 결과를 사람이 읽는 한 줄로 불린다(로그용). 필요 없으면 null.</param>
        IEnumerator WaitForLines(TimeSpan max, Action<float> progress = null, Action<string> finished = null);

        /// <summary>대사를 요청한다. 돌려준 코루틴을 화면이 돌린다.</summary>
        /// <param name="relicId">도깨비가 깃든 유물의 relicId. 1부터 시작한다.</param>
        /// <param name="state">화면이 아는 정령의 상태. 모르면 <see cref="SpiritDialogueState.Unknown"/>.</param>
        /// <param name="completed">
        /// 대사가 준비되면 한 번 불린다. 취소되면 불리지 않는다.
        /// 화면이 그 대사를 띄웠으면 true, 늦게 와서 버렸으면 false를 돌려준다.
        /// </param>
        /// <param name="thinking">
        /// 대사를 만드느라 기다리게 될 때 그동안 말풍선에 띄울 글("음...")로 많아야 한 번 불린다. 바로 답하는 요청은 부르지 않는다.
        /// completed보다 뒤에 불리지 않는다. 필요 없으면 null.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state나 completed가 null인 경우.</exception>
        /// <exception cref="ArgumentException">input이 손님 관람(<see cref="SpiritDialogueInput.Visit"/>)인 경우. 그것은 <see cref="RequestVisit"/>으로 청한다.</exception>
        IEnumerator Request(int relicId, SpiritDialogueInput input, SpiritDialogueState state,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking = null);

        /// <summary>
        /// 친구 전시관의 도깨비에게 손님으로서 인사 대사를 요청한다(<see cref="SpiritDialogueInput.Visit"/>). 돌려준 코루틴을 화면이 돌린다.
        /// 도깨비는 처음 온 친구를 반기고, 최근 30일에 여러 번 온 친구는 알아본다.
        /// </summary>
        /// <remarks>
        /// 친구의 도깨비는 내 도깨비가 아니므로 내 도깨비와의 대화 기억을 읽지도 남기지도 않는다. 선명도도 친구에게 숨기는 정보라 넘기지 않는다.
        /// 같은 정령의 요청을 하나만 유지하는 것과 completed·thinking의 규칙은 <see cref="Request"/>와 같다.
        /// </remarks>
        /// <param name="relicId">친구의 도깨비가 깃든 유물의 relicId. 1부터 시작한다.</param>
        /// <param name="visitor">구경하는 손님(나)의 방문 기록. 모르면 <see cref="SpiritVisitor.Unknown"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">visitor나 completed가 null인 경우.</exception>
        IEnumerator RequestVisit(int relicId, SpiritVisitor visitor, Func<SpiritDialogueLine, bool> completed,
            Action<string> thinking = null);

        /// <summary>그 정령의 진행 중 요청을 버린다. 주인으로 청했든 손님으로 청했든 같다. 화면을 닫을 때 부른다. 진행 중 요청이 없으면 아무 일도 하지 않는다.</summary>
        void Cancel(int relicId);
    }
}
