namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 상자 열기가 실패했을 때 그것이 "서버가 거절함"인지 알려 주는 백엔드. 거절이면 서버는 뽑지 않았으므로 그 요청 번호를 버려도 된다.
    /// 응답을 받지 못했거나 읽지 못한 실패는 서버가 이미 뽑았을 수 있어, 같은 요청 번호로 다시 보내야 한다.
    /// </summary>
    public interface IBoxOpenRefusal
    {
        /// <summary>가장 최근에 끝난 상자 열기가 서버의 거절로 실패했는지.</summary>
        bool LastOpenBoxRefused { get; }
    }
}
