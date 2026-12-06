using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>설정창의 추가 파일(대사 모델) 줄에 보일 값. 기기 판정과 받는 일의 진행에서 만든다.</summary>
    public readonly struct SettingsModelRow
    {
        public NpcModelStatus Status { get; }

        /// <summary>줄 아래에 보일 상태 글.</summary>
        public string Line { get; }

        /// <summary>버튼 글자. 버튼이 없으면 null.</summary>
        public string Action { get; }

        private SettingsModelRow(NpcModelStatus status, string line, string action)
        {
            Status = status;
            Line = line;
            Action = action;
        }

        /// <summary>AI 대화가 꺼져 있어 받지 않은 모델을 받을 수 없을 때의 상태 글.</summary>
        public const string AiDialogueOffLine = "AI 대화를 켜면 받을 수 있어요";

        /// <summary>줄에 보일 값을 만든다.</summary>
        /// <param name="verdict">셸의 스위치로 읽은 기기 판정(<see cref="NpcDeviceSlm.Decide"/>).</param>
        /// <param name="job">이번 실행에서 받는 일. 없으면 null.</param>
        /// <param name="aiDialogue">설정의 AI 대화. 꺼져 있으면 받지 않은 모델을 받게 하지 않고, 받는 중이던 것도 멈춘 것으로 보인다(받아 둔 것은 지울 수 있다).</param>
        public static SettingsModelRow Create(NpcDeviceSlmVerdict verdict, ModelDownloadJob job, bool aiDialogue = true)
        {
            // AI 대화를 끄면 받는 중이던 것도 멈추므로(전송이 설정을 따른다) 받는 중으로 보이지 않는다.
            if (!aiDialogue && verdict == NpcDeviceSlmVerdict.ModelMissing)
                return new SettingsModelRow(NpcModelStatus.Unavailable, AiDialogueOffLine, null);
            if (job != null && !job.Finished)
            {
                int percent = Mathf.Clamp(Mathf.FloorToInt(job.Progress * 100), 0, 99);
                return new SettingsModelRow(NpcModelStatus.Downloading, $"받는 중이에요 ({percent}%)", null);
            }
            switch (verdict)
            {
                case NpcDeviceSlmVerdict.Ready:
                    return new SettingsModelRow(NpcModelStatus.Ready, "받아 두었어요 (약 1.5GB)", "지우기");
                case NpcDeviceSlmVerdict.ModelMissing:
                    bool failed = job != null && !job.Succeeded;
                    return new SettingsModelRow(NpcModelStatus.Missing,
                        failed ? "받지 못했어요. 다시 받아 주세요." : "받지 않았어요 (약 1.5GB)", failed ? "다시 받기" : "받기");
                default:
                    return new SettingsModelRow(NpcModelStatus.Unavailable, "이 기기에서는 쓸 수 없어요", null);
            }
        }

        /// <summary>받기를 눌렀을 때 바로 받지 못하는 이유. 받을 수 있으면(<see cref="ModelDownloadStep.Resume"/>) null.</summary>
        public static string BlockedNotice(ModelDownloadStep step)
        {
            switch (step)
            {
                case ModelDownloadStep.Resume: return null;
                case ModelDownloadStep.NoSpace: return "저장 공간이 모자라요. 2GB 이상 비운 뒤 받아 주세요.";
                case ModelDownloadStep.Offline: return "인터넷에 연결되지 않았어요.";
                case ModelDownloadStep.WaitForWifi: return "Wi-Fi에서만 받기가 켜져 있어요. Wi-Fi에 연결한 뒤 받아 주세요.";
                default: return "지금은 받을 수 없어요.";
            }
        }
    }
}
