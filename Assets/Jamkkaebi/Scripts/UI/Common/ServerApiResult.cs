using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Common
{
    public sealed class ServerApiResult
    {
        public bool Success { get; }
        public string Code { get; }
        public string Message { get; }
        public JToken Data { get; }
        public long Status { get; }
        /// <summary>
        /// 이 응답의 요청을 실제로 내보내기 직전의 시각 표시. 인증을 갱신하고 다시 보냈으면 다시 보낸 때다.
        /// 클라이언트에 표시를 찍는 함수가 없거나 요청을 내보내지 않고 만든 결과면 null.
        /// </summary>
        public Jamkkaebi.Scripts.Gameplay.Data.GameClock.RequestMark? Sent { get; internal set; }
        /// <summary>실패 응답의 필드별 사유(<c>errors: [{ field, reason }]</c>). 없으면 null.</summary>
        internal JToken Errors { get; set; }

        /// <summary>실패 응답이 그 필드에 적은 사유(사용자에게 그대로 보여도 되는 문장). 없으면 null.</summary>
        /// <param name="field">필드 이름. 예: <c>nickname</c>.</param>
        public string FieldReason(string field)
        {
            if (!(Errors is JArray errors)) return null;
            foreach (JToken error in errors)
            {
                if (error is JObject entry && entry["field"]?.Type == JTokenType.String && (string)entry["field"] == field
                    && entry["reason"]?.Type == JTokenType.String)
                {
                    string reason = (string)entry["reason"];
                    if (!string.IsNullOrWhiteSpace(reason)) return reason;
                }
            }
            return null;
        }

        /// <summary>성공 여부·응답 코드·메시지·선택 데이터와 HTTP 상태를 보관합니다.</summary>
        public ServerApiResult(bool success, string code, string message, JToken data = null, long status = 0)
        { Success = success; Code = code; Message = message; Data = data; Status = status; }
        /// <summary>HTTP 상태와 ApiResponse 필수 필드를 검증해 선택적인 data를 포함한 결과를 만듭니다.</summary>
        public static ServerApiResult Parse(string json, long status)
        {
            var envelope = JObject.Parse(json);
            if (envelope["success"]?.Type != JTokenType.Boolean || envelope["code"]?.Type != JTokenType.String)
                throw new System.FormatException("서버 응답 형식이 올바르지 않아요.");
            bool success = (bool)envelope["success"];
            if (success && (status < 200 || status >= 300)) throw new System.FormatException("HTTP 상태와 응답이 일치하지 않아요.");
            return new ServerApiResult(success, (string)envelope["code"], (string)envelope["message"], envelope["data"], status)
            {
                Errors = success ? null : envelope["errors"]
            };
        }
    }
}
