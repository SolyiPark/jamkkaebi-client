using System;
using System.IO;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>찍은 사진을 기기 갤러리에 저장한 결과.</summary>
    public enum GallerySaveResult
    {
        Saved = 0,
        /// <summary>사진 저장 권한을 받지 못했다.</summary>
        PermissionDenied = 1,
        /// <summary>권한은 있었지만 저장이 실패했다.</summary>
        Failed = 2
    }

    /// <summary>
    /// 촬영 모드에서 찍은 사진(PNG)을 기기 갤러리의 「잠깨비」 앨범에 저장한다. 기기에서는 NativeGallery 패키지가 권한을 묻고 저장한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>에디터에는 갤러리가 없어 NativeGallery가 파일을 쓰지 않는다. 그래서 에디터에서는 <see cref="EditorFolder"/>에 PNG로 쓴다.</item>
    /// <item>iOS 14부터는 권한 없이 저장하는 방식(NativeGallery의 PermissionFreeMode)이라 앨범 대신 기본 사진 보관함에 들어간다.</item>
    /// <item>결과는 저장이 끝난 뒤 한 번 알린다. 기기에서는 권한 창 때문에 다음 프레임 이후가 될 수 있다.
    /// 패키지가 쓰기 실패를 알리지 못해 결과가 오지 않을 수도 있으므로, 부르는 쪽은 제한 시간을 둔다.</item>
    /// </list>
    /// </remarks>
    public static class ScreenshotGallery
    {
        /// <summary>갤러리 앨범 이름.</summary>
        public const string Album = "잠깨비";

        /// <summary>에디터에서 사진을 쓰는 폴더(persistentDataPath/Screenshots).</summary>
        public static string EditorFolder => Path.Combine(Application.persistentDataPath, "Screenshots");

        /// <summary>저장할 파일 이름. 찍은 시각(기기 시각)으로 짓는다. 예: Jamkkaebi_20261206_153012.png</summary>
        public static string FileName(DateTime localTime) => $"Jamkkaebi_{localTime:yyyyMMdd_HHmmss}.png";

        /// <summary>PNG를 갤러리에 저장하고 결과를 알린다.</summary>
        /// <param name="png">저장할 PNG 바이트.</param>
        /// <param name="fileName">파일 이름(.png).</param>
        /// <param name="done">저장이 끝나면 한 번 부른다. 저장된 경로를 알면 함께 준다.</param>
        /// <exception cref="ArgumentException">png가 비었거나 fileName이 비었을 때.</exception>
        /// <exception cref="ArgumentNullException">done이 null인 경우.</exception>
        public static void Save(byte[] png, string fileName, Action<GallerySaveResult, string> done)
        {
            if (png == null || png.Length == 0) throw new ArgumentException("저장할 사진이 없습니다.", nameof(png));
            if (string.IsNullOrEmpty(fileName)) throw new ArgumentException("파일 이름이 없습니다.", nameof(fileName));
            if (done == null) throw new ArgumentNullException(nameof(done));
#if UNITY_EDITOR
            try
            {
                Directory.CreateDirectory(EditorFolder);
                string path = Path.Combine(EditorFolder, fileName);
                File.WriteAllBytes(path, png);
                Debug.Log("[촬영] 에디터라 갤러리 대신 파일로 저장했습니다: " + path);
                done(GallerySaveResult.Saved, path);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[촬영] 사진을 저장하지 못했습니다: " + error.Message);
                done(GallerySaveResult.Failed, null);
            }
#else
            // 결과는 한 번만 알린다. 아래에서 잡은 예외와 패키지의 늦은 콜백이 둘 다 오는 일을 막는다.
            bool reported = false;
            void Report(GallerySaveResult result, string path)
            {
                if (reported) return;
                reported = true;
                done(result, path);
            }
            void Fail(Exception error)
            {
                Debug.LogWarning("[촬영] 사진을 저장하지 못했습니다: " + error.Message);
                Report(GallerySaveResult.Failed, null);
            }
            // 권한을 묻는 일까지 NativeGallery가 한다. 권한이 없으면 success가 false로 온다.
            // 패키지는 권한 콜백 안에서 임시 파일을 쓰며 쓰기 실패(저장 공간 부족 등)를 알리지 않는다. 바로 던지는 예외는 여기서 잡고,
            // 끝내 결과가 오지 않는 경우는 촬영 모드가 제한 시간(ScreenshotMode.SaveTimeoutSeconds)으로 실패 처리한다.
            try
            {
                NativeGallery.RequestPermissionAsync(permission =>
                {
                    if (permission != NativeGallery.Permission.Granted)
                    {
                        Report(GallerySaveResult.PermissionDenied, null);
                        return;
                    }
                    try
                    {
                        NativeGallery.SaveImageToGallery(png, Album, fileName,
                            (success, path) => Report(success ? GallerySaveResult.Saved : GallerySaveResult.Failed, path));
                    }
                    catch (Exception error) { Fail(error); }
                }, NativeGallery.PermissionType.Write, NativeGallery.MediaType.Image);
            }
            catch (Exception error) { Fail(error); }
#endif
        }
    }
}
