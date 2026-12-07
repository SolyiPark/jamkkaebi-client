using System;
using System.Linq;
using System.Xml.Linq;
using Jamkkaebi.Editor.Build;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEditor;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 로그인에 필요한 빌드 쪽 조각을 확인한다: 매니페스트에 넣는 딥링크 항목, 빌드할 때 넣는 서버 주소, 빌드 씬 순서, 안내 글.
    /// </summary>
    /// <remarks>글과 설정만 본다. 실제 Android 빌드와 기기에서 브라우저가 앱으로 돌아오는지는 확인하지 않는다.</remarks>
    public sealed class LoginBuildTests
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        private const string Manifest = @"<?xml version=""1.0"" encoding=""utf-8""?>
<manifest xmlns:android=""http://schemas.android.com/apk/res/android"" package=""com.unity3d.player"">
  <uses-permission android:name=""android.permission.INTERNET"" />
  <application android:extractNativeLibs=""true"">
    <meta-data android:name=""unity.splash-mode"" android:value=""0"" />
    <activity android:name=""com.unity3d.player.UnityPlayerGameActivity"" android:launchMode=""singleTask"" android:exported=""true"">
      <intent-filter>
        <category android:name=""android.intent.category.LAUNCHER"" />
        <action android:name=""android.intent.action.MAIN"" />
      </intent-filter>
      <meta-data android:name=""unityplayer.UnityActivity"" android:value=""true"" />
    </activity>
    <activity android:name=""com.example.Other"" android:exported=""false"" />
  </application>
</manifest>";

        [TearDown]
        public void TearDown() => ServerConnection.BuiltInAddressOverride = null;

        private static XElement[] AuthFilters(string xml) =>
            XDocument.Parse(xml).Descendants("intent-filter")
                .Where(filter => filter.Elements("data").Any(data =>
                    (string)data.Attribute(Android + "scheme") == "jamkkaebi" && (string)data.Attribute(Android + "host") == "auth"))
                .ToArray();

        [Test]
        public void Manifest_AddsBrowsableAuthFilterToTheLauncherActivityOnly()
        {
            string updated = AndroidDeepLinkManifest.AddAuthIntentFilter(Manifest, out bool changed);

            Assert.That(changed, Is.True);
            XElement[] filters = AuthFilters(updated);
            Assert.That(filters, Has.Length.EqualTo(1));
            XElement filter = filters[0];
            Assert.That((string)filter.Parent.Attribute(Android + "name"), Is.EqualTo("com.unity3d.player.UnityPlayerGameActivity"));
            Assert.That(filter.Elements("action").Select(e => (string)e.Attribute(Android + "name")),
                Is.EquivalentTo(new[] { "android.intent.action.VIEW" }));
            Assert.That(filter.Elements("category").Select(e => (string)e.Attribute(Android + "name")),
                Is.EquivalentTo(new[] { "android.intent.category.DEFAULT", "android.intent.category.BROWSABLE" }));
        }

        [Test]
        public void Manifest_KeepsEverythingUnityWrote()
        {
            XDocument before = XDocument.Parse(Manifest);
            XDocument after = XDocument.Parse(AndroidDeepLinkManifest.AddAuthIntentFilter(Manifest, out _));

            // 더한 항목을 빼면 처음과 같다.
            foreach (XElement filter in after.Descendants("intent-filter").Where(f => f.Elements("data").Any()).ToList()) filter.Remove();
            Assert.That(XNode.DeepEquals(before.Root, after.Root), Is.True);
            Assert.That(after.Declaration, Is.Not.Null);
        }

        [Test]
        public void Manifest_AlreadyAdded_IsLeftAsIs()
        {
            string once = AndroidDeepLinkManifest.AddAuthIntentFilter(Manifest, out _);

            string twice = AndroidDeepLinkManifest.AddAuthIntentFilter(once, out bool changed);

            Assert.That(changed, Is.False);
            Assert.That(twice, Is.EqualTo(once));
            Assert.That(AuthFilters(twice), Has.Length.EqualTo(1));
        }

        [TestCase("<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application><activity android:name=\"a\" /></application></manifest>")]
        [TestCase("<manifest><application /></manifest>")]
        [TestCase("<manifest />")]
        [TestCase("이것은 XML이 아니다")]
        [TestCase("")]
        [TestCase(null)]
        public void Manifest_WithoutALauncherActivity_Throws(string xml)
        {
            Assert.Throws<InvalidOperationException>(() => AndroidDeepLinkManifest.AddAuthIntentFilter(xml, out _));
        }

        [TestCase("https://example.invalid", "https://example.invalid")]
        [TestCase("  https://example.invalid/  ", "https://example.invalid")]
        [TestCase("http://localhost:8080", "http://localhost:8080")]
        public void BuildAddress_ValidValue_IsNormalized(string value, string expected)
        {
            Assert.That(ServerAddressBuildStep.Normalize(value, out string error), Is.EqualTo(expected));
            Assert.That(error, Is.Null);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void BuildAddress_Empty_MeansNoAddressAndNoError(string value)
        {
            Assert.That(ServerAddressBuildStep.Normalize(value, out string error), Is.Null);
            Assert.That(error, Is.Null);
        }

        [TestCase("https://saved.invalid")]
        [TestCase(null)]
        public void BuildAddress_EnvironmentSet_WinsOverSaved(string saved)
        {
            // Act
            string value = ServerAddressBuildStep.Pick("https://env.invalid", saved, out ServerAddressBuildStep.AddressSource source);

            // Assert: 터미널에서 켠 Unity는 지금처럼 환경 변수를 쓴다
            Assert.That(value, Is.EqualTo("https://env.invalid"));
            Assert.That(source, Is.EqualTo(ServerAddressBuildStep.AddressSource.Environment));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void BuildAddress_EnvironmentBlank_UsesSaved(string environment)
        {
            // Act: Hub에서 켠 Unity처럼 환경 변수가 없다
            string value = ServerAddressBuildStep.Pick(environment, "https://saved.invalid", out ServerAddressBuildStep.AddressSource source);

            // Assert
            Assert.That(value, Is.EqualTo("https://saved.invalid"));
            Assert.That(source, Is.EqualTo(ServerAddressBuildStep.AddressSource.Saved));
        }

        [TestCase(null, null)]
        [TestCase("", "   ")]
        public void BuildAddress_BothBlank_MeansMockBuild(string environment, string saved)
        {
            // Act
            string value = ServerAddressBuildStep.Pick(environment, saved, out ServerAddressBuildStep.AddressSource source);

            // Assert
            Assert.That(value, Is.Null);
            Assert.That(source, Is.EqualTo(ServerAddressBuildStep.AddressSource.None));
        }

        [TestCase("example.invalid")]
        [TestCase("ftp://example.invalid")]
        [TestCase("https://user:pw@example.invalid")]
        [TestCase("https://example.invalid?x=1")]
        public void BuildAddress_Invalid_ReportsAnErrorWithoutTheValue(string value)
        {
            Assert.That(ServerAddressBuildStep.Normalize(value, out string error), Is.Null);
            Assert.That(error, Is.Not.Null);
            Assert.That(error, Does.Not.Contain("example.invalid"), "주소 값은 기록하지 않는다");
        }

        [TestCase("https://example.invalid", "https://example.invalid")]
        [TestCase("﻿https://example.invalid\r\n", "https://example.invalid")]
        [TestCase("  \n", null)]
        [TestCase(null, null)]
        public void BuiltInAddress_IsTrimmed(string text, string expected)
        {
            Assert.That(ServerConnection.ParseBuiltInAddress(text), Is.EqualTo(expected));
        }

        [Test]
        public void BuiltInAddress_IsNotReadInTheEditorUnlessOverridden()
        {
            Assert.That(ServerConnection.BuiltInAddress(), Is.Null);

            ServerConnection.BuiltInAddressOverride = () => " https://example.invalid ";

            Assert.That(ServerConnection.BuiltInAddress(), Is.EqualTo("https://example.invalid"));
        }

        [Test]
        public void Create_UsesTheBuiltInAddressWhenNothingElseIsSet()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable)))
                Assert.Ignore("서버 주소 환경 변수가 설정돼 있습니다.");
            ServerConnection.BuiltInAddressOverride = () => "https://example.invalid/";

            JamkkaebiApiClient client = ServerConnection.Create(null);

            Assert.That(client, Is.Not.Null);
            Assert.That(client.BaseUrl, Is.EqualTo("https://example.invalid"));
        }

        [Test]
        public void Create_InspectorAddressComesBeforeTheBuiltInAddress()
        {
            ServerConnection.BuiltInAddressOverride = () => "https://built-in.invalid";

            JamkkaebiApiClient client = ServerConnection.Create("https://inspector.invalid");

            Assert.That(client.BaseUrl, Is.EqualTo("https://inspector.invalid"));
        }

        [Test]
        public void BuildScenes_StartWithLoadingThenLoginThenShell()
        {
            string[] paths = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();

            Assert.That(paths.Take(3), Is.EqualTo(new[] { "Assets/Jamkkaebi/Scenes/Loading.unity", LoadingScreen.LoginScenePath, LoadingScreen.ShellScenePath }));
        }

        // 씬 글에서 컴포넌트의 서버 기본 주소 칸을 읽는다. 칸이 아직 저장되지 않았으면 기본값(빈 글)이다.
        private static string[] InspectorAddresses(string scenePath) =>
            System.IO.File.ReadAllLines(scenePath)
                .Select(line => line.Trim())
                .Where(line => line.StartsWith("_serverBaseUrl:", StringComparison.Ordinal))
                .Select(line => line.Substring("_serverBaseUrl:".Length).Trim().Trim('"', '\''))
                .DefaultIfEmpty("")
                .Distinct()
                .ToArray();

        [Test]
        public void Scenes_LoadingAndShellHoldTheSameInspectorAddress()
        {
            string[] loading = InspectorAddresses("Assets/Jamkkaebi/Scenes/Loading.unity");
            string[] shell = InspectorAddresses(LoadingScreen.ShellScenePath);

            // 값은 기록하지 않는다. 다르면 로딩 화면이 로그인을 건너뛰거나 셸과 다른 서버를 본다.
            Assert.That(loading.SequenceEqual(shell), Is.True,
                "Loading.unity의 LoadingScreen과 셸의 SharedRecords에 넣은 서버 기본 주소가 다릅니다.");
        }

        [Test]
        public void DecideNextScene_InspectorAddressWithoutAToken_GoesToLogin()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.AccessTokenVariable)))
                Assert.Ignore("토큰 환경 변수가 설정돼 있습니다.");
            ServerSession.Close();
            try
            {
                Assert.That(LoadingScreen.DecideNextScene("https://inspector.invalid"), Is.EqualTo(LoadingScreen.LoginScenePath));
                Assert.That(ServerSession.Api.BaseUrl, Is.EqualTo("https://inspector.invalid"), "셸이 이 클라이언트를 그대로 쓴다");
            }
            finally
            {
                ServerSession.Close();
            }
        }

        [Test]
        public void DecideNextScene_InspectorAddressComesBeforeTheBuiltInAddress()
        {
            ServerConnection.BuiltInAddressOverride = () => "https://built-in.invalid";
            ServerSession.Close();
            try
            {
                LoadingScreen.DecideNextScene("https://inspector.invalid");

                Assert.That(ServerSession.Api.BaseUrl, Is.EqualTo("https://inspector.invalid"));
            }
            finally
            {
                ServerSession.Close();
            }
        }

        [Test]
        public void Messages_EveryFailureHasItsOwnGuidance()
        {
            foreach (LoginFailure failure in Enum.GetValues(typeof(LoginFailure)))
            {
                string message = LoginMessages.For(failure, null);
                // 실패가 없으면 버튼만 보이도록 안내 문구를 비워 둡니다.
                if (failure == LoginFailure.None)
                {
                    Assert.That(message, Is.EqualTo(LoginMessages.Prompt), failure.ToString());
                    continue;
                }

                Assert.That(message, Is.Not.Null.And.Not.Empty, failure.ToString());
                Assert.That(message, Is.Not.EqualTo(LoginMessages.Prompt), failure.ToString());
            }

            Assert.That(LoginMessages.For(LoginFailure.Rejected, "서버의 안내"), Is.EqualTo("서버의 안내"));
            Assert.That(LoginMessages.For(LoginFailure.Unreachable, "서버의 안내"), Is.Not.EqualTo("서버의 안내"));
        }
    }
}
