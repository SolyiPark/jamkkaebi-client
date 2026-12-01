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
    /// <item>없는 필드는 기본값으로 읽힌다. recalled가 없는 예전 파일은 false로, toldStories가 없는 version 1 파일은 빈 목록으로 읽힌다.</item>
    /// </list>
    /// </remarks>
    [Serializable]
    public sealed class NpcMemorySaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public List<Spirit> spirits = new List<Spirit>();

        [Serializable]
        public sealed class Spirit
        {
            public int relicId;
            public List<Entry> memories = new List<Entry>();

            /// <summary>들려준 이야기의 번호. 들려준 순서(오래된 것부터)이고 0부터 센다. 오래된 기억을 정리해도 지우지 않는다.</summary>
            public List<int> toldStories = new List<int>();
        }

        [Serializable]
        public sealed class Entry
        {
            /// <summary>기억을 남긴 날. "yyyy-MM-dd".</summary>
            public string savedOn;
            public string actionId;
            public string summary;
            public bool recalled;
        }
    }
}
