using System;
using System.IO;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 개발용. 미리 만든 도깨비 대사를 다음 실행 때 비우게 한다. 대사 모델은 그대로 두고 "미리 만든 대사가 하나도 없는 첫 실행"을 다시 만든다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 실행 중에는 지우지 않는다. 대사 생성기가 메모리의 대사를 앱이 내려갈 때 파일에 다시 쓰기 때문이다.
    /// 설정의 버튼은 표시 파일만 남기고(<see cref="Request"/>), 다음에 셸이 대사 생성기를 만들기 직전에 지운다(<see cref="Apply"/>).
    /// </item>
    /// <item>
    /// 함께 지우는 것: 미리 만든 대사 파일과 그 임시 파일, 모델이 도깨비의 말투 설명을 읽어 둔 기억 폴더(<see cref="StateDirectoryName"/>).
    /// 기억 폴더가 남아 있으면 첫 실행보다 빨리 만들어져 시간을 잴 수 없다.
    /// </item>
    /// <item>대화 기억(이야기 순서, 감사)과 대사 모델 파일은 건드리지 않는다.</item>
    /// </list>
    /// </remarks>
    public static class PrefetchedLinesReset
    {
        /// <summary>다음 실행 때 비우라는 표시 파일의 이름.</summary>
        public const string MarkerName = "npc_lines.clear";

        /// <summary>모델이 읽어 둔 기억을 두는 폴더 이름. 대사 생성기 패키지(LlmUnityRuntime)가 정한 이름이다.</summary>
        public const string StateDirectoryName = "npc_kv";

        /// <summary>다음 실행 때 비우기로 돼 있는지.</summary>
        public static bool Pending(string directory) =>
            !string.IsNullOrEmpty(directory) && File.Exists(Path.Combine(directory, MarkerName));

        /// <summary>다음 실행 때 비우게 표시한다.</summary>
        /// <param name="directory">미리 만든 대사 파일이 있는 폴더.</param>
        /// <returns>표시했으면 true. 폴더를 모르거나 쓰지 못했으면 false.</returns>
        public static bool Request(string directory)
        {
            if (string.IsNullOrEmpty(directory)) return false;
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, MarkerName), string.Empty);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>표시가 있으면 미리 만든 대사와 모델의 기억을 지우고 표시를 없앤다. 대사 생성기를 만들기 전에 부른다.</summary>
        /// <param name="directory">표시 파일과 기억 폴더가 있는 폴더.</param>
        /// <param name="linesPath">미리 만든 대사 파일. 모르면 null.</param>
        /// <returns>지웠으면 true. 표시가 없거나 지우지 못했으면 false(지우지 못하면 표시를 남겨 다음에 다시 한다).</returns>
        public static bool Apply(string directory, string linesPath)
        {
            if (!Pending(directory)) return false;
            try
            {
                if (!string.IsNullOrEmpty(linesPath))
                {
                    File.Delete(linesPath);
                    File.Delete(linesPath + ".tmp");
                }
                string states = Path.Combine(directory, StateDirectoryName);
                if (Directory.Exists(states)) Directory.Delete(states, true);
                File.Delete(Path.Combine(directory, MarkerName));
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
