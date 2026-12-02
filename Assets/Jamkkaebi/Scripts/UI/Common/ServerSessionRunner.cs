using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 서버 세션이 맡은 코루틴(재발급, 로그인 교환)을 돌리는 빈 컴포넌트.
    /// 세션이 씬과 함께 내려가지 않는 객체에 붙여 쓴다. 씬에 직접 두지 않는다.
    /// </summary>
    internal sealed class ServerSessionRunner : MonoBehaviour
    {
    }
}
