using System.Linq;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEditor;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 로딩 화면의 규칙과 설정을 확인한다: 진행 막대가 따르는 값, 배경 그림의 불투명도, 빌드가 로딩 씬에서 시작하는지,
    /// 로딩 씬이 전시관 배경과 글꼴을 물고 있는지. 실제로 셸로 넘어가는 흐름은 Play 테스트가 본다.
    /// </summary>
    public sealed class LoadingScreenTests
    {
        private const string LoadingScene = "Assets/Jamkkaebi/Scenes/Loading.unity";

        [Test]
        public void ProgressFollowsTheSlowerOfLoadingAndTheMinimumTime()
        {
            // 씬은 다 읽었는데(0.9) 시간이 덜 지났으면 시간을 따른다.
            Assert.That(LoadingScreen.Progress(0.9f, 0.75f, 1.5f), Is.EqualTo(0.5f).Within(0.001f));
            // 시간은 지났는데 씬을 덜 읽었으면 씬을 따른다.
            Assert.That(LoadingScreen.Progress(0.45f, 10f, 1.5f), Is.EqualTo(0.5f).Within(0.001f));
            // 둘 다 끝나야 다 찬다. 다 찬 때가 넘어가는 때다.
            Assert.That(LoadingScreen.Progress(0.9f, 1.5f, 1.5f), Is.EqualTo(1f));
            Assert.That(LoadingScreen.Progress(0.9f, 1.49f, 1.5f), Is.LessThan(1f));
            Assert.That(LoadingScreen.Progress(0.89f, 99f, 1.5f), Is.LessThan(1f));
        }

        [Test]
        public void ProgressStaysWithinZeroAndOne()
        {
            Assert.That(LoadingScreen.Progress(0f, 0f, 1.5f), Is.EqualTo(0f));
            Assert.That(LoadingScreen.Progress(-1f, -1f, 1.5f), Is.EqualTo(0f));
            Assert.That(LoadingScreen.Progress(5f, 99f, 1.5f), Is.EqualTo(1f));
            Assert.That(LoadingScreen.Progress(0.9f, 0f, 0f), Is.EqualTo(1f), "가장 짧은 시간이 없으면 씬 읽기만 본다");
        }

        [Test]
        public void BackgroundLayersUseTheSameOpacityAsTheExhibition()
        {
            for (int number = 1; number <= 8; number++)
                Assert.That(LoadingScreen.LayerOpacity(number), Is.EqualTo(1f), $"배경 {number}번");
            // 9번과 10번은 화면 앞을 덮는 옅은 층이다(ExhibitionArtworkSetup과 같은 값).
            Assert.That(LoadingScreen.LayerOpacity(9), Is.EqualTo(0.22f));
            Assert.That(LoadingScreen.LayerOpacity(10), Is.EqualTo(0.075f));
        }

        [Test]
        public void BuildStartsAtTheLoadingSceneAndTheShellFollows()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).ToArray();

            Assert.That(scenes.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(scenes[0].path, Is.EqualTo(LoadingScene), "빌드는 목록의 첫 씬에서 시작한다");
            // 로그인 씬이 그 사이에 있다. 로딩 화면이 서버 주소는 있는데 토큰이 없을 때 읽는다.
            Assert.That(scenes[1].path, Is.EqualTo(LoadingScreen.LoginScenePath));
            Assert.That(scenes[2].path, Is.EqualTo(LoadingScreen.ShellScenePath));
            Assert.That(scenes.Count(scene => scene.path == LoadingScreen.ShellScenePath), Is.EqualTo(1),
                "로딩 화면이 읽을 셸 씬이 빌드에 들어 있어야 한다");
        }

        [Test]
        public void LoadingSceneReferencesTheExhibitionBackgroundAndTheFont()
        {
            string[] dependencies = AssetDatabase.GetDependencies(LoadingScene, true);

            for (int number = 1; number <= 10; number++)
            {
                string artwork = $"Assets/Jamkkaebi/Art/Exhibition/Artwork{number:00}.png";
                Assert.That(dependencies, Does.Contain(artwork), "홈과 같은 배경 그림을 쓴다");
            }
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Fonts/NotoSansCJKkr-Regular.otf"));
            Assert.That(dependencies, Does.Contain("Assets/Jamkkaebi/Scripts/UI/Shell/LoadingScreen.cs"));
        }
    }
}
