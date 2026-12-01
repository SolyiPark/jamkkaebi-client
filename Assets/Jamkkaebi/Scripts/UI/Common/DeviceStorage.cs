using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>기기 저장소의 여유 공간을 읽는다.</summary>
    public static class DeviceStorage
    {
        /// <summary>그 경로가 놓인 저장소의 여유 공간(바이트).</summary>
        /// <returns>
        /// 여유 공간. Android 기기가 아니거나 읽지 못하면 null이다. Unity에는 여유 공간을 읽는 공통 기능이 없어 Android에서만 읽는다.
        /// null을 받은 쪽은 공간을 따지지 않는다.
        /// </returns>
        public static long? FreeBytes(string path)
        {
            if (Application.platform != RuntimePlatform.Android || string.IsNullOrEmpty(path)) return null;
            try
            {
                using (var stat = new AndroidJavaObject("android.os.StatFs", path))
                    return stat.Call<long>("getAvailableBytes");
            }
            catch (Exception error)
            {
                // 읽지 못해도 게임은 진행한다. 내려받기는 공간을 모르는 채로 시작하고, 모자라면 받다가 실패한다.
                Debug.LogWarning("저장소의 여유 공간을 읽지 못했습니다. " + error.Message);
                return null;
            }
        }
    }
}
