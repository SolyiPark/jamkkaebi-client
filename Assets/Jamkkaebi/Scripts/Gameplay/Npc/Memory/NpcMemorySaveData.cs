using System;
using System.Collections.Generic;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 대화 기억 파일의 모양. JsonUtility로 읽고 쓰려고 public 필드와 List만 쓴다. 필드 이름이 곧 JSON 키다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>version 1: 정령마다 대화 기억(memories)만 있다.</item>
    /// <item>version 2: 정령마다 들려준 이야기 번호(toldStories)를 더했다.</item>
    /// <item>version 3: 정령마다 아직 전하지 못한 관리 감사(thanks)를 더했다.</item>
    /// <item>version 4: 정령마다 아직 전하지 못한 처음 깨어남의 감사(awakenThanks)를 더했다.</item>
    /// <item>version 5: 정령마다 아직 보이지 못한 이름 짓기 반응(naming)을 더했다.</item>
    /// <item>version 6: 기억마다 남긴 날이 기기 시계의 날짜인지(deviceDated)를 더했다. 없는 version 1~5 파일은 서버 날짜로 읽힌다.</item>
    /// <item>없는 필드는 기본값으로 읽힌다. recalled가 없는 예전 파일은 false로, toldStories가 없는 version 1 파일은 빈 목록으로,
    /// thanks가 없는 version 1·2 파일과 awakenThanks가 없는 version 1~3 파일은 감사할 것이 없는 것으로,
    /// naming이 없는 version 1~4 파일은 보일 반응이 없는 것으로 읽힌다.</item>
    /// </list>
    /// </remarks>
    [Serializable]
    public sealed class NpcMemorySaveData
    {
        public const int CurrentVersion = 6;

        public int version = CurrentVersion;
        public List<Spirit> spirits = new List<Spirit>();

        [Serializable]
        public sealed class Spirit
        {
            public int relicId;
            public List<Entry> memories = new List<Entry>();

            /// <summary>들려준 이야기의 번호. 들려준 순서(오래된 것부터)이고 0부터 센다. 오래된 기억을 정리해도 지우지 않는다.</summary>
            public List<int> toldStories = new List<int>();

            /// <summary>아직 전하지 못한 관리 감사. 없으면 pending이 false다(JsonUtility는 없는 객체를 구분하지 못해 표시로 가린다).</summary>
            public Thanks thanks = new Thanks();

            /// <summary>
            /// 아직 전하지 못한 처음 깨어남의 감사가 있는지. 관리 감사(thanks)와 함께 남을 수 있어 그 안의 kind가 아니라 따로 둔다
            /// (최초 정화를 마치고 상세 화면을 열기 전에 관리까지 한 경우).
            /// </summary>
            public bool awakenThanks;

            /// <summary>아직 보이지 못한 이름 짓기 반응. 없으면 pending이 false다.</summary>
            public Naming naming = new Naming();
        }

        [Serializable]
        public sealed class Naming
        {
            /// <summary>보일 반응이 있는지. false면 나머지 값은 쓰지 않는다.</summary>
            public bool pending;

            /// <summary>바꾸기 전에 보이던 이름. 모르면 빈 글.</summary>
            public string previousName;

            /// <summary>저장된 이름. 모르면 빈 글.</summary>
            public string name;

            /// <summary>기본 이름. 모르면 빈 글.</summary>
            public string defaultName;

            /// <summary>이름을 비워 보내 기본 이름으로 되돌렸는지.</summary>
            public bool reset;
        }

        [Serializable]
        public sealed class Thanks
        {
            /// <summary>전할 감사가 있는지. false면 나머지 값은 쓰지 않는다.</summary>
            public bool pending;

            /// <summary>어떤 정화의 감사인지. 지금은 관리 플레이("care")뿐이다. 모르는 값이면 읽을 때 버린다.</summary>
            public string kind;

            /// <summary>관리 전 선명도. "CLEAR"·"FADED"·"RESEALED". 모르면 빈 글.</summary>
            public string clarityBefore;

            /// <summary>관리 전의 마지막 정화 시각(UTC, 왕복 형식 "o"). 모르면 빈 글.</summary>
            public string lastPurifiedAtBefore;

            /// <summary>관리 뒤 선명도. 모르면 빈 글.</summary>
            public string clarityAfter;
        }

        [Serializable]
        public sealed class Entry
        {
            /// <summary>기억을 남긴 날. "yyyy-MM-dd".</summary>
            public string savedOn;
            public string actionId;
            public string summary;
            public bool recalled;

            /// <summary>서버 날짜를 받기 전에 남겨 savedOn이 기기 시계의 날짜인지. 서버 날짜를 받으면 고쳐 적고 false가 된다.</summary>
            public bool deviceDated;
        }
    }
}
