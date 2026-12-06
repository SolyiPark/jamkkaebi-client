using System;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>대사 모델을 받을지에 대한 플레이어의 선택. 기기에 남는다.</summary>
    public enum ModelDownloadChoice
    {
        /// <summary>아직 고르지 않았거나 "나중에"를 골랐다. 다음에 앱을 켤 때 다시 묻는다.</summary>
        Undecided = 0,

        /// <summary>"받기"를 골랐다. 다 받을 때까지 앱을 켤 때마다 묻지 않고 이어 받는다.</summary>
        Accepted = 1,

        /// <summary>"다시 묻지 않기"를 골랐다. 묻지도 받지도 않는다.</summary>
        NeverAsk = 2
    }

    /// <summary>로딩 화면이 대사 모델에 대해 할 일.</summary>
    public enum ModelDownloadStep
    {
        /// <summary>아무것도 하지 않는다. 대상 기기가 아니거나, 이미 받았거나, 다시 묻지 않기로 했다.</summary>
        Skip = 0,

        /// <summary>받을지 묻는다.</summary>
        Ask = 1,

        /// <summary>묻지 않고 이어 받는다. 앞서 "받기"를 골랐다.</summary>
        Resume = 2,

        /// <summary>저장 공간이 모자라 이번에는 받지 않는다.</summary>
        NoSpace = 3,

        /// <summary>인터넷에 닿지 않아 이번에는 받지 않는다.</summary>
        Offline = 4,

        /// <summary>Wi-Fi에서만 받기로 했는데 모바일 데이터로 닿아 있어 이번에는 묻지도 받지도 않는다.</summary>
        WaitForWifi = 5
    }

    /// <summary>판정에 쓰는 지금 상황. 테스트가 값을 정해 넣을 수 있게 판정과 읽기를 나눴다.</summary>
    public sealed class ModelDownloadSituation
    {
        /// <summary>이 기기에서 기기 안의 모델을 쓸지의 판정. 모델 파일만 없는 경우(ModelMissing)에만 내려받기를 다룬다.</summary>
        public NpcDeviceSlmVerdict Verdict { get; set; }

        public ModelDownloadChoice Choice { get; set; }

        /// <summary>모델을 둘 저장소의 여유 공간(바이트). 알 수 없으면 null이고 그때는 공간을 따지지 않는다.</summary>
        public long? FreeBytes { get; set; }

        /// <summary>받다 만 파일의 크기(바이트). 없으면 0.</summary>
        public long PartBytes { get; set; }

        /// <summary>인터넷에 닿는지.</summary>
        public bool Online { get; set; }

        /// <summary>모바일 데이터로 닿는지. 물을 때 그 사실을 함께 알린다.</summary>
        public bool MobileData { get; set; }

        /// <summary>Wi-Fi에서만 받기로 했는지(<see cref="Jamkkaebi.Scripts.UI.Common.GameSettings.ModelWifiOnly"/>).</summary>
        public bool WifiOnly { get; set; }
    }

    /// <summary>
    /// 로딩 화면이 대사 모델(1.5GB)을 받을지 묻거나 이어 받을지 정한다.
    /// </summary>
    /// <remarks>
    /// 조건을 채운 기기에서만 다룬다. 스위치가 꺼져 있거나, 메모리가 모자라거나, Android 기기가 아니면 이 흐름 전체를 건너뛴다.
    /// 플레이어가 "받기"를 고르기 전에는 한 바이트도 받지 않는다.
    /// </remarks>
    public static class ModelDownloadOffer
    {
        /// <summary>내려받기를 시작하려면 있어야 하는 여유 공간(바이트). 모델 1.52GB에 여유를 더한 2GB다.</summary>
        public const long MinFreeBytes = 2L * 1024 * 1024 * 1024;

        private const string ChoiceKey = "jamkkaebi.npcModelDownload.choice";

        /// <summary>검증용. 선택을 기기 대신 여기서 읽는다.</summary>
        internal static Func<ModelDownloadChoice> ChoiceReader { get; set; }

        /// <summary>검증용. 선택을 기기 대신 여기에 쓴다.</summary>
        internal static Action<ModelDownloadChoice> ChoiceWriter { get; set; }

        /// <summary>지금 상황에서 할 일. 위에서부터 처음 걸리는 것을 돌려준다.</summary>
        /// <exception cref="ArgumentNullException">situation이 null인 경우.</exception>
        public static ModelDownloadStep Decide(ModelDownloadSituation situation)
        {
            if (situation == null) throw new ArgumentNullException(nameof(situation));
            // 모델 파일만 없는 기기가 대상이다. 다른 이유로 못 쓰는 기기에 1.5GB를 받게 하지 않는다.
            if (situation.Verdict != NpcDeviceSlmVerdict.ModelMissing) return ModelDownloadStep.Skip;
            if (situation.Choice == ModelDownloadChoice.NeverAsk) return ModelDownloadStep.Skip;
            if (situation.FreeBytes.HasValue && situation.FreeBytes.Value < RequiredFreeBytes(situation.PartBytes))
                return ModelDownloadStep.NoSpace;
            if (!situation.Online) return ModelDownloadStep.Offline;
            if (situation.WifiOnly && situation.MobileData) return ModelDownloadStep.WaitForWifi;
            return situation.Choice == ModelDownloadChoice.Accepted ? ModelDownloadStep.Resume : ModelDownloadStep.Ask;
        }

        /// <summary>받는 도중에 멈출 이유. AI 대화를 껐으면 그 이유를, 아니면 <see cref="WifiOnlyStop"/>를 돌려준다.</summary>
        public static string SettingsStop(bool aiDialogue, bool wifiOnly, NetworkReachability reach) =>
            aiDialogue ? WifiOnlyStop(wifiOnly, reach) : "AI 대화를 꺼서 받던 것을 멈췄습니다. 다시 켜면 이어 받습니다.";

        /// <summary>받는 도중에 멈출 이유. Wi-Fi에서만 받기인데 모바일 데이터로 닿아 있으면 그 이유를, 아니면 null을 돌려준다.</summary>
        public static string WifiOnlyStop(bool wifiOnly, NetworkReachability reach) =>
            wifiOnly && reach == NetworkReachability.ReachableViaCarrierDataNetwork
                ? "Wi-Fi에서만 받기로 해서 모바일 데이터로는 받지 않고 멈췄습니다. Wi-Fi에서 이어 받습니다."
                : null;

        /// <summary>이미 받은 만큼은 빼고, 지금 있어야 하는 여유 공간(바이트).</summary>
        public static long RequiredFreeBytes(long partBytes) => MinFreeBytes - Math.Max(0, Math.Min(partBytes, NpcDeviceSlm.ModelSizeBytes));

        /// <summary>기기에 남겨 둔 선택. 남긴 것이 없거나 모르는 값이면 <see cref="ModelDownloadChoice.Undecided"/>.</summary>
        public static ModelDownloadChoice LoadChoice()
        {
            if (ChoiceReader != null) return ChoiceReader();
            int saved = PlayerPrefs.GetInt(ChoiceKey, (int)ModelDownloadChoice.Undecided);
            return Enum.IsDefined(typeof(ModelDownloadChoice), saved) ? (ModelDownloadChoice)saved : ModelDownloadChoice.Undecided;
        }

        /// <summary>선택을 기기에 남긴다. 토큰 같은 민감한 값이 아니라 PlayerPrefs에 둔다.</summary>
        public static void SaveChoice(ModelDownloadChoice choice)
        {
            if (ChoiceWriter != null)
            {
                ChoiceWriter(choice);
                return;
            }
            PlayerPrefs.SetInt(ChoiceKey, (int)choice);
            PlayerPrefs.Save();
        }

        /// <summary>물을 때 보일 글.</summary>
        /// <param name="mobileData">모바일 데이터로 닿아 있는지.</param>
        public static string Question(bool mobileData)
        {
            const string question = "도깨비가 더 다양하게 말하도록\n추가 파일(약 1.5GB)을 받을까요?";
            return mobileData ? question + "\n\n지금 모바일 데이터를 쓰고 있어요.\nWi-Fi에서 받는 것을 권해요." : question;
        }
    }
}
