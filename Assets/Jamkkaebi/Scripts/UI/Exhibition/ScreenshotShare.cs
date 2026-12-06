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
    /// <item>공유 시트에는 파일 경로를 넘겨야 해서, 사진을 앱 임시 폴더(<see cref="Application.temporaryCachePath"/>)에 쓰고 넘긴다.
    /// 같은 이름으로 덮어 쓰므로 임시 파일이 쌓이지 않는다.</item>
    /// <item>에디터에는 공유 시트가 없어 아무것도 띄우지 않고 로그만 남긴다. 테스트는 <see cref="ScreenshotMode.ShareToApps"/>를 대역으로 바꾼다.</item>
    /// <item>공유 시트는 결과(어느 앱으로 보냈는지)를 믿을 만하게 알려 주지 않으므로 결과를 받지 않는다.</item>
    /// </list>
    /// </remarks>
    public static class ScreenshotShare
    {
        /// <summary>공유할 때 쓰는 임시 파일 이름.</summary>
        public const string TempFileName = "Jamkkaebi_share.png";

        /// <summary>PNG를 임시 파일로 쓰고 공유 시트를 띄운다.</summary>
        /// <param name="png">공유할 PNG 바이트.</param>
        /// <param name="fileName">원래 파일 이름. 기기에서는 쓰지 않고 로그에만 남긴다.</param>
        /// <exception cref="ArgumentException">png가 비었을 때.</exception>
        /// <exception cref="IOException">임시 파일을 쓰지 못했을 때.</exception>
        public static void Share(byte[] png, string fileName)
        {
            if (png == null || png.Length == 0) throw new ArgumentException("공유할 사진이 없습니다.", nameof(png));
#if UNITY_EDITOR
            Debug.Log("[촬영] 에디터에는 공유 시트가 없어 띄우지 않습니다: " + fileName);
#else
            string path = Path.Combine(Application.temporaryCachePath, TempFileName);
            File.WriteAllBytes(path, png);
            new NativeShare().AddFile(path, "image/png").Share();
#endif
        }
    }
}
