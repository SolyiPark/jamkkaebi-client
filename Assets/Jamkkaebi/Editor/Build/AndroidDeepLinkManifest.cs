using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Jamkkaebi.Scripts.UI.Common;
using UnityEditor.Build;

namespace Jamkkaebi.Editor.Build
{
    /// <summary>
    /// Android 빌드의 매니페스트에서 앱을 여는 activity에 로그인에서 돌아오는 주소(<c>jamkkaebi://auth</c>)의 intent-filter를 더한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 매니페스트를 통째로 저장소에 두지 않고(Custom Main Manifest), Unity가 만든 매니페스트에 이 항목만 더한다.
    /// Unity 판이나 진입 방식(Activity·GameActivity)이 바뀌어도 나머지 내용은 Unity가 만든 그대로다.
    /// </item>
    /// <item>이미 들어 있으면 다시 넣지 않는다.</item>
    /// <item>앱을 여는 activity를 찾지 못하면 빌드를 멈춘다. 이 항목이 없으면 브라우저가 앱으로 돌아오지 못해 로그인할 수 없다.</item>
    /// </list>
    /// </remarks>
    public static class AndroidDeepLinkManifest
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        /// <summary>매니페스트 글에 intent-filter를 더한 글을 돌려준다.</summary>
        /// <param name="manifestXml">Unity가 만든 <c>AndroidManifest.xml</c>의 내용.</param>
        /// <param name="changed">더했으면 true. 이미 있어 그대로면 false.</param>
        /// <exception cref="InvalidOperationException">글을 읽지 못했거나 앱을 여는 activity가 없는 경우.</exception>
        public static string AddAuthIntentFilter(string manifestXml, out bool changed)
        {
            changed = false;
            XDocument document;
            try { document = XDocument.Parse(manifestXml ?? "", LoadOptions.PreserveWhitespace); }
            catch (System.Xml.XmlException error) { throw new InvalidOperationException("AndroidManifest.xml을 읽지 못했습니다. " + error.Message, error); }

            var launchers = document.Root?.Element("application")?.Elements("activity").Where(IsLauncher).ToList();
            if (launchers == null || launchers.Count == 0)
                throw new InvalidOperationException("AndroidManifest.xml에서 앱을 여는 activity(MAIN/LAUNCHER)를 찾지 못했습니다.");

            foreach (XElement activity in launchers)
            {
                if (activity.Elements("intent-filter").Any(HasAuthData)) continue;
                activity.Add(new XElement("intent-filter",
                    new XElement("action", new XAttribute(Android + "name", "android.intent.action.VIEW")),
                    new XElement("category", new XAttribute(Android + "name", "android.intent.category.DEFAULT")),
                    new XElement("category", new XAttribute(Android + "name", "android.intent.category.BROWSABLE")),
                    new XElement("data", new XAttribute(Android + "scheme", AuthDeepLink.Scheme), new XAttribute(Android + "host", AuthDeepLink.Host))));
                changed = true;
            }

            if (!changed) return manifestXml;
            string declaration = document.Declaration != null ? document.Declaration + Environment.NewLine : "";
            return declaration + document.ToString(SaveOptions.DisableFormatting);
        }

        private static bool IsLauncher(XElement activity) =>
            activity.Elements("intent-filter").Any(filter =>
                filter.Elements("action").Any(action => (string)action.Attribute(Android + "name") == "android.intent.action.MAIN") &&
                filter.Elements("category").Any(category => (string)category.Attribute(Android + "name") == "android.intent.category.LAUNCHER"));

        private static bool HasAuthData(XElement filter) =>
            filter.Elements("data").Any(data =>
                (string)data.Attribute(Android + "scheme") == AuthDeepLink.Scheme && (string)data.Attribute(Android + "host") == AuthDeepLink.Host);

        /// <summary>Gradle 프로젝트의 unityLibrary 모듈 매니페스트에 intent-filter를 더한다.</summary>
        /// <param name="unityLibraryPath">Unity가 넘겨 주는 unityLibrary 모듈의 경로.</param>
        /// <exception cref="BuildFailedException">매니페스트가 없거나 앱을 여는 activity가 없는 경우.</exception>
        public static void Apply(string unityLibraryPath)
        {
            string path = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(path)) throw new BuildFailedException("로그인 딥링크를 넣을 AndroidManifest.xml이 없습니다: " + path);
            try
            {
                string updated = AddAuthIntentFilter(File.ReadAllText(path), out bool changed);
                if (changed) File.WriteAllText(path, updated);
            }
            catch (InvalidOperationException error)
            {
                throw new BuildFailedException(error.Message);
            }
        }
    }

#if UNITY_ANDROID
    /// <summary>Unity가 Gradle 프로젝트를 만든 직후에 <see cref="AndroidDeepLinkManifest.Apply"/>를 부른다.</summary>
    internal sealed class AndroidDeepLinkManifestStep : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path) => AndroidDeepLinkManifest.Apply(path);
    }
#endif
}
