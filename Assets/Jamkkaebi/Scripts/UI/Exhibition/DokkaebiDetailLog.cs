using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비 상세 화면이 콘솔에 남기는 기록. 화면에 보이지 않는 일(재생할 동작이 없는 몸짓, 버려진 늦은 응답 등)을
    /// 같은 꼬리표로 남겨 에디터 콘솔이나 로그 파일에서 따라 읽을 수 있게 한다.
    /// </summary>
    /// <remarks>토큰과 세션 값은 넣지 않는다. 정령은 relicId로만 적는다.</remarks>
    public static class DokkaebiDetailLog
    {
        /// <summary>모든 줄 앞에 붙는 꼬리표. 로그에서 이 글자로 걸러 본다.</summary>
        public const string Tag = "[도깨비 상세]";

        /// <summary>기록을 대신 받을 곳. 테스트가 줄을 모을 때만 넣는다. null이면 Unity 콘솔에 쓴다.</summary>
        internal static Action<string> Sink { get; set; }

        public static void Write(string message)
        {
            string line = Tag + " " + message;
            if (Sink != null) Sink(line);
            else Debug.Log(line);
        }
    }
}
