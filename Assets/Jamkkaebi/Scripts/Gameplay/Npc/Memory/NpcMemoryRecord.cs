using System;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 기기에 저장하는 대화 기억 하나. 대사 패키지의 MemoryEntry에는 날짜 없이 "며칠 전"만 있어서,
    /// 저장한 날을 따로 남겨 두고 읽을 때마다 며칠 전인지 다시 센다.
    /// </summary>
    public sealed class NpcMemoryRecord
    {
        /// <summary>기억을 남긴 날(서버 today 기준, 시각 없음). <see cref="DeviceDated"/>면 기기 시계의 날짜다.</summary>
        public DateTime SavedOn { get; private set; }

        /// <summary>
        /// 서버 날짜를 받기 전에 남겨, 남긴 날이 기기 시계의 날짜인지. 기기 시계는 틀릴 수 있어 서버 날짜를 받으면 고쳐 적는다
        /// (<see cref="NpcMemoryStore.Redate"/>). 고쳐 적기 전에는 오래된 기억 정리의 기준으로 쓰지 않는다.
        /// </summary>
        public bool DeviceDated { get; private set; }

        /// <summary>그때 고른 행동. 대사 패키지의 NpcActions 값.</summary>
        public string ActionId { get; }

        /// <summary>대사 원문이 아닌 요약.</summary>
        public string Summary { get; }

        /// <summary>꺼냈음 표시. 한 번 true가 되면 되돌리지 않는다.</summary>
        public bool Recalled { get; private set; }

        public NpcMemoryRecord(DateTime savedOn, string actionId, string summary, bool recalled, bool deviceDated = false)
        {
            SavedOn = savedOn.Date;
            ActionId = actionId;
            Summary = summary;
            Recalled = recalled;
            DeviceDated = deviceDated;
        }

        /// <summary>남긴 날을 서버 날짜 기준으로 고쳐 적는다. 그 뒤로는 기기 시계의 날짜가 아니다.</summary>
        internal void Redate(DateTime savedOn)
        {
            SavedOn = savedOn.Date;
            DeviceDated = false;
        }

        internal void MarkRecalled()
        {
            Recalled = true;
        }
    }
}
