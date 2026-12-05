#if UNITY_ANDROID
namespace Jamkkaebi.Editor.Build
{
    /// <summary>Unity가 Gradle 프로젝트를 만든 직후에 <see cref="AndroidDeepLinkManifest.Apply"/>를 부른다.</summary>
    /// <remarks>Android 빌드 지원 모듈의 인터페이스를 쓰므로 빌드 대상이 Android일 때만 컴파일한다.</remarks>
    internal sealed class AndroidDeepLinkManifestStep : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path) => AndroidDeepLinkManifest.Apply(path);
    }
}
#endif
