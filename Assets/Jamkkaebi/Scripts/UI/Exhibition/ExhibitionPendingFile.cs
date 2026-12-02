using System;
using System.IO;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 보내지 못한 홈 배치(<see cref="ExhibitionPendingLayout"/>)를 기기의 계정별 파일에 남기고 읽고 지운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>파일 이름은 대화 기억 파일과 같은 계정 열쇠(<see cref="ServerAccount.FileKey"/>)로 가른다. 계정을 알 수 없으면 파일을 두지 않는다.</item>
    /// <item>임시 파일에 다 쓴 뒤 바꿔 넣는다. 쓰는 도중에 꺼져도 반쯤 쓰인 파일이 남지 않는다.</item>
    /// <item>읽기·쓰기·지우기의 파일 오류는 던지지 않고 경고만 남긴다. 이 파일은 안전망이라 실패해도 게임은 그대로 간다.</item>
    /// <item>로그아웃해도 지우지 않는다. 토큰이나 친구 코드는 담지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class ExhibitionPendingFile
    {
        /// <summary>검증용. 파일을 두는 폴더를 바꾼다. 테스트가 실제 플레이 기록 옆에 파일을 만들지 않게 한다.</summary>
        internal static string DirectoryOverride { get; set; }

        private readonly string _path;

        /// <param name="path">파일의 전체 경로.</param>
        /// <exception cref="ArgumentException">path가 비어 있는 경우.</exception>
        public ExhibitionPendingFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            _path = path;
        }

        /// <summary>그 계정의 파일 이름. 계정을 알 수 없으면(토큰이 없거나 읽을 수 없음) null.</summary>
        internal static string FileNameFor(JamkkaebiApiClient api)
        {
            string key = api == null ? null : ServerAccount.FileKey(api.AccountSubject);
            return key == null ? null : $"exhibition_pending_{key}.json";
        }

        /// <summary>
        /// 지금 계정의 파일. 계정을 알 수 없거나 편집 모드(에디터 테스트)이면 null이고, 그때는 남기지 않는다.
        /// </summary>
        public static ExhibitionPendingFile For(JamkkaebiApiClient api)
        {
            if (!Application.isPlaying) return null;
            string fileName = FileNameFor(api);
            if (fileName == null) return null;
            string directory = string.IsNullOrEmpty(DirectoryOverride) ? Application.persistentDataPath : DirectoryOverride;
            return new ExhibitionPendingFile(Path.Combine(directory, fileName));
        }

        /// <summary>남긴다. 앞서 남긴 것은 덮어쓴다.</summary>
        /// <returns>썼으면 true.</returns>
        /// <exception cref="ArgumentNullException">layout이 null인 경우.</exception>
        public bool Write(ExhibitionPendingLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            string temporary = _path + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(temporary, layout.ToJson(), new UTF8Encoding(false));
                if (File.Exists(_path)) File.Replace(temporary, _path, null);
                else File.Move(temporary, _path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"보내지 못한 홈 배치를 기기에 남기지 못했습니다. {error.GetType().Name}");
                return false;
            }
        }

        /// <summary>남긴 것을 읽는다. 글이 깨져 읽지 못하는 파일은 지운다.</summary>
        /// <returns>남긴 것이 있고 읽었으면 true.</returns>
        public bool TryRead(out ExhibitionPendingLayout layout)
        {
            layout = null;
            string text;
            try
            {
                if (!File.Exists(_path)) return false;
                text = File.ReadAllText(_path, Encoding.UTF8);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"기기에 남긴 홈 배치를 읽지 못했습니다. {error.GetType().Name}");
                return false;
            }
            try
            {
                layout = ExhibitionPendingLayout.Parse(text);
                return true;
            }
            catch (FormatException error)
            {
                Debug.LogWarning($"기기에 남긴 홈 배치가 깨져 버립니다. {error.Message}");
                Delete();
                return false;
            }
        }

        /// <summary>남긴 것을 지운다. 없으면 아무것도 하지 않는다.</summary>
        public void Delete()
        {
            try
            {
                if (File.Exists(_path)) File.Delete(_path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"기기에 남긴 홈 배치를 지우지 못했습니다. {error.GetType().Name}");
            }
        }

        /// <summary>남긴 것이 있는지.</summary>
        public bool Exists
        {
            get
            {
                try { return File.Exists(_path); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return false; }
            }
        }
    }
}
