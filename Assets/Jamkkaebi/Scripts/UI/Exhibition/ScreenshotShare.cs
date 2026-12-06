using System;
using System.IO;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 촬영 모드에서 찍은 사진(PNG)을 OS 공유 시트로 넘긴다(Android Intent.ACTION_SEND, iOS UIActivityViewController).
    /// 카카오톡 등 기기에 깔린 앱을 모두 고를 수 있다. 기기에서는 NativeShare 패키지가 띄운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>공유 시트에는 파일 경로를 넘겨야 해서, 사진을 앱 임시 폴더(<see cref="Folder"/>)에 공유마다 다른 이름으로 쓰고 넘긴다.
    /// Android의 NativeShare는 복사본이 아니라 그 경로를 열므로, 받는 앱이 읽기 전에 다음 공유가 덮어쓰지 않게 하기 위해서다.
    /// 받는 앱이 늦게 읽을 수 있어 바로 지우지 않고, 공유할 때마다 <see cref="KeepHours"/>보다 오래된 파일만 지운다.</item>
    /// <item>에디터에는 공유 시트가 없어 아무것도 띄우지 않고 로그만 남긴다. 테스트는 <see cref="ScreenshotMode.ShareToApps"/>를 대역으로 바꾼다.</item>
    /// <item>공유 시트를 띄운 뒤의 결과는 받지 않는다. NativeShare의 <c>NotShared</c>는 사용자가 시트를 그냥 닫은 것과 구분되지 않고
    /// Android에서는 대개 <c>Unknown</c>이라, 「공유하지 못했어요」의 근거가 되지 못한다. 그 안내는 시트를 띄우기 전의 실패(파일 쓰기, 호출 예외)에만 쓴다.</item>
    /// </list>
    /// </remarks>
    public static class ScreenshotShare
    {
        /// <summary>공유한 임시 파일을 남겨 두는 시간(시간).</summary>
        public const double KeepHours = 24;

        /// <summary>공유할 사진을 쓰는 임시 폴더(temporaryCachePath/Share).</summary>
        public static string Folder => Path.Combine(Application.temporaryCachePath, "Share");

        /// <summary>
        /// 공유할 사진의 임시 파일 경로. 같은 초에 여러 번 공유해도 겹치지 않게 원래 이름 뒤에 고유한 꼬리를 붙인다.
        /// </summary>
        public static string UniquePath(string folder, string fileName)
        {
            string stem = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(fileName) ? "Jamkkaebi" : fileName);
            return Path.Combine(folder, $"{stem}_{Guid.NewGuid():N}.png");
        }

        /// <summary>폴더에서 지금보다 keepHours 넘게 지난 파일을 지운다. 지우지 못한 파일은 다음에 다시 시도한다.</summary>
        /// <returns>지운 파일 수.</returns>
        public static int DeleteOld(string folder, DateTime nowUtc, double keepHours)
        {
            if (!Directory.Exists(folder)) return 0;
            int deleted = 0;
            foreach (string file in Directory.GetFiles(folder))
            {
                try
                {
                    if ((nowUtc - File.GetLastWriteTimeUtc(file)).TotalHours < keepHours) continue;
                    File.Delete(file);
                    deleted++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return deleted;
        }

        /// <summary>PNG를 임시 파일로 쓰고 공유 시트를 띄운다.</summary>
        /// <param name="png">공유할 PNG 바이트.</param>
        /// <param name="fileName">원래 파일 이름. 임시 파일 이름의 앞부분이 된다.</param>
        /// <exception cref="ArgumentException">png가 비었을 때.</exception>
        /// <exception cref="IOException">임시 파일을 쓰지 못했을 때.</exception>
        public static void Share(byte[] png, string fileName)
        {
            if (png == null || png.Length == 0) throw new ArgumentException("공유할 사진이 없습니다.", nameof(png));
#if UNITY_EDITOR
            Debug.Log("[촬영] 에디터에는 공유 시트가 없어 띄우지 않습니다: " + fileName);
#else
            DeleteOld(Folder, DateTime.UtcNow, KeepHours);
            Directory.CreateDirectory(Folder);
            string path = UniquePath(Folder, fileName);
            File.WriteAllBytes(path, png);
            new NativeShare().AddFile(path, "image/png").Share();
#endif
        }
    }
}
