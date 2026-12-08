using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Jamkkaebi.Scripts.Gameplay.Diagnostics
{
    /// <summary>
    /// 개발 빌드에서 로딩과 도깨비 대사의 진행을 남기는 기록. 화면의 로그 창이 읽고, 같은 내용을 파일에도 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// <see cref="Start"/>를 부르기 전에는 꺼져 있고, 그때의 <see cref="Write"/>는 아무 일도 하지 않는다.
    /// 출시 빌드와 편집 모드 테스트는 켜지 않는다.
    /// </item>
    /// <item>대사 모델은 다른 스레드에서 올라온다. 그래서 어느 스레드에서 불러도 된다.</item>
    /// <item>최근 <see cref="Capacity"/>줄만 메모리에 둔다. 파일에는 모두 남는다.</item>
    /// <item>파일은 실행마다 하나씩 만들고, 오래된 것부터 지워 <see cref="KeptFiles"/>개만 둔다. 쓰지 못하면 파일 기록만 그만둔다.</item>
    /// <item>토큰·계정 식별자는 적지 않는다. 적는 쪽이 지킨다.</item>
    /// </list>
    /// </remarks>
    public static class DevLog
    {
        /// <summary>로딩 화면의 단계.</summary>
        public const string Loading = "로딩";

        /// <summary>대사 모델을 올리는 일.</summary>
        public const string Model = "모델";

        /// <summary>대사를 미리 만들어 두는 일.</summary>
        public const string Prefetch = "비축";

        /// <summary>말을 걸어 나온 대사.</summary>
        public const string Dialogue = "대사";

        /// <summary>메모리에 두는 줄 수.</summary>
        public const int Capacity = 200;

        /// <summary>남겨 두는 기록 파일 수.</summary>
        public const int KeptFiles = 10;

        /// <summary>기록 파일 이름의 앞부분. 뒤에 시작한 시각과 <c>.txt</c>가 붙는다.</summary>
        public const string FilePrefix = "debug_log_";

        private static readonly object Gate = new object();
        private static readonly List<DevLogEntry> Entries = new List<DevLogEntry>();
        // 갈래마다 가장 최근 줄. 메모리의 줄이 밀려 나가도 남는다.
        private static readonly Dictionary<string, DevLogEntry> LastByCategory = new Dictionary<string, DevLogEntry>();
        private static readonly Stopwatch Clock = new Stopwatch();
        private static string _filePath;

        /// <summary>기록하는 중인지.</summary>
        public static bool Enabled { get; private set; }

        /// <summary>줄이 늘 때마다 1씩 오른다. 화면이 다시 그릴지 정할 때 본다.</summary>
        public static int Version { get; private set; }

        /// <summary>줄을 받아 따로 남길 곳(Unity 콘솔). 다른 스레드에서 불릴 수 있다.</summary>
        public static Action<string> Mirror { get; set; }

        /// <summary>이번 실행의 기록 파일. 파일에 쓰지 않으면 null.</summary>
        public static string FilePath
        {
            get
            {
                lock (Gate) return _filePath;
            }
        }

        /// <summary>기록을 시작한 뒤 흐른 시간(초). 꺼져 있으면 0.</summary>
        public static double Seconds => Clock.Elapsed.TotalSeconds;

        /// <summary>
        /// 기록을 시작한다. 이미 시작했으면 아무 일도 하지 않는다.
        /// </summary>
        /// <param name="directory">기록 파일을 둘 폴더. null이나 빈 값이면 파일에 쓰지 않는다.</param>
        /// <param name="now">파일 이름에 넣을 시각.</param>
        public static void Start(string directory, DateTime now)
        {
            lock (Gate)
            {
                if (Enabled) return;
                Enabled = true;
                Clock.Restart();
                _filePath = string.IsNullOrEmpty(directory) ? null : OpenFile(directory, now);
            }
        }

        /// <summary>기록을 끄고 메모리의 줄을 버린다. 파일은 그대로 둔다. 검증용.</summary>
        public static void Stop()
        {
            lock (Gate)
            {
                Enabled = false;
                Clock.Reset();
                Entries.Clear();
                LastByCategory.Clear();
                _filePath = null;
                Version++;
            }
        }

        /// <summary>한 줄을 남긴다. 꺼져 있으면 아무 일도 하지 않는다.</summary>
        /// <exception cref="ArgumentNullException">category나 message가 null인 경우.</exception>
        public static void Write(string category, string message)
        {
            if (category == null) throw new ArgumentNullException(nameof(category));
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (!Enabled) return;

            string line;
            lock (Gate)
            {
                if (!Enabled) return;
                var entry = new DevLogEntry(Clock.Elapsed.TotalSeconds, category, message);
                Entries.Add(entry);
                if (Entries.Count > Capacity) Entries.RemoveAt(0);
                LastByCategory[category] = entry;
                Version++;
                line = entry.ToString();
                Append(line);
            }
            Mirror?.Invoke(line);
        }

        /// <summary>메모리에 있는 줄을 오래된 것부터 복사해 돌려준다.</summary>
        public static IReadOnlyList<DevLogEntry> Snapshot()
        {
            lock (Gate) return Entries.ToArray();
        }

        /// <summary>그 갈래의 가장 최근 줄. 없으면 null. 메모리의 줄(<see cref="Capacity"/>)에서 밀려 나간 뒤에도 돌려준다.</summary>
        public static DevLogEntry Last(string category)
        {
            if (category == null) return null;
            lock (Gate) return LastByCategory.TryGetValue(category, out DevLogEntry entry) ? entry : null;
        }

        // 새 파일을 정하고 오래된 파일을 지운다. 하지 못하면 null을 돌려주어 파일 없이 기록한다.
        private static string OpenFile(string directory, DateTime now)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string[] old = Directory.GetFiles(directory, FilePrefix + "*.txt");
                // 이름에 시각이 들어 있어 이름 순서가 곧 오래된 순서다.
                Array.Sort(old, StringComparer.Ordinal);
                for (int i = 0; i <= old.Length - KeptFiles; i++) File.Delete(old[i]);
                return Path.Combine(directory, FilePrefix + now.ToString("yyyyMMdd_HHmmss") + ".txt");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // Gate 안에서 부른다.
        private static void Append(string line)
        {
            if (_filePath == null) return;
            try
            {
                File.AppendAllText(_filePath, line + "\n", Encoding.UTF8);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                _filePath = null;
            }
        }
    }
}
