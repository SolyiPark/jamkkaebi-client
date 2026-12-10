using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)에서 프로필 바가 화면의 누르기를 받는지, 설정 버튼을 누르면 설정창이, 프로필 그림을 누르면 계정 창이
    /// 셸 화면 맨 위에 떠 아래의 탭 화면과 하단 탭을 가리는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 그래서 로그아웃은 감춰져 있다. 로그아웃의 흐름은 <see cref="SettingsPanelTests"/>가 본다.</item>
    /// <item>누르기는 셸의 EventSystem이 화면 좌표에서 찾은 맨 위 객체로 보낸다. 실제 손가락 입력과 기기의 화면 비율을 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AccountPanelShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private string _memoryPath;
        private SoundLibrary _silent;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            SoundManager.UseLibraryForTests(null);
            GameSettings.UseForTests(null);
            if (_silent) Object.DestroyImmediate(_silent);
            _silent = null;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            _memoryPath = null;
            // 셸이 탭 씬보다 먼저 내려가면 카메라에 걸린 렌더 텍스처를 해제하며 오류를 남긴다. 먼저 떼어 둔다.
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                camera.targetTexture = null;
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var loaded = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != empty) loaded.Add(SceneManager.GetSceneAt(i));
            foreach (var scene in loaded)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shell_SettingsButtonOpensTheSettingsPanelOverTheTabs()
        {
            yield return LoadShell();
            var host = Object.FindFirstObjectByType<TabHost>();

            var settings = host.GetComponent<SettingsPanel>();
            Assert.That(settings, Is.Not.Null, "셸이 설정창을 붙인다");
            Assert.That(host.GetComponent<SessionExpiryWatcher>(), Is.Not.Null, "셸이 로그인이 풀리는 것을 지켜보는 컴포넌트를 붙인다");
            var bar = host.profileBar.GetComponent<ProfileBar>();
            Assert.That(bar.isActiveAndEnabled, Is.True, "시작 탭(홈)에는 프로필 바가 보인다");

            // 탭 화면이 상태를 바꾸는 요청(정화 시작 등)의 응답을 기다리는 동안에는 눌러도 뜨지 않는다.
            host.ActiveRoot.SetCommandPending(true);
            bar.Click();
            Assert.That(settings.IsOpen, Is.False, "응답으로 판이 시작된 뒤 로그아웃이 그 판을 끊지 않게 한다");
            host.ActiveRoot.SetCommandPending(false);

            // 프로필 바 자리의 누르기는 바가 받는다. 바가 탭 화면 위에 겹쳐도 그 아래로 가지 않는다.
            Vector2 barPoint = Center((RectTransform)bar.transform);
            GameObject barTop = TopAt(barPoint);
            Assert.That(barTop, Is.Not.Null, "프로필 바 자리에서 누르기를 받는 것이 없다");
            Assert.That(barTop.transform.IsChildOf(bar.transform), Is.True, "프로필 바 자리의 맨 위: " + barTop.name);

            // 설정 버튼 한가운데의 맨 위 객체가 설정 버튼(또는 그 자식)이어야 누르기가 바로 간다.
            Assert.That(bar.settings, Is.Not.Null, "프로필 바에 설정 버튼이 있다");
            yield return ClickAt(bar.settings.gameObject);

            Assert.That(settings.IsOpen, Is.True);
            Assert.That(host.GetComponent<AccountPanel>().IsOpen, Is.False, "설정 버튼은 계정 창을 열지 않는다");
            Assert.That(settings.Shown.CanSignOut, Is.False, "모의 모드에서는 로그아웃을 감춘다");
            yield return AssertCovers(host, bar, "Settings Panel");

            settings.Close();
            Assert.That(settings.IsOpen, Is.False);
            yield return null;
            Assert.That(TopAt(barPoint).transform.IsChildOf(bar.transform), Is.True, "닫으면 프로필 바가 다시 눌린다");
        }

        /// <summary>화면 좌표로 그 버튼 한가운데를 누른다. 그 자리의 맨 위 객체가 그 버튼이어야 한다.</summary>
        private static IEnumerator ClickAt(GameObject button)
        {
            Vector2 point = Center((RectTransform)button.transform);
            GameObject top = TopAt(point);
            Assert.That(top, Is.Not.Null, button.name + " 자리에서 누르기를 받는 것이 없다");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(top), Is.SameAs(button),
                button.name + " 자리의 맨 위: " + top.name);
            ExecuteEvents.ExecuteHierarchy(top, new PointerEventData(EventSystem.current) { position = point },
                ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        /// <summary>창이 떠 있는 동안 탭 화면·하단 탭·프로필 바 자리의 누르기를 창이 받는지 본다.</summary>
        private static IEnumerator AssertCovers(TabHost host, ProfileBar bar, string panelName)
        {
            // 새로 켠 UI는 캔버스가 한 번 그려진 뒤부터 누르기를 받는다(그리기 전에는 깊이가 정해지지 않는다).
            yield return null;
            yield return null;
            foreach (RectTransform below in new[] { host.DisplayRect, host.toolbar, (RectTransform)bar.transform })
            {
                GameObject hit = TopAt(Center(below));
                Assert.That(hit, Is.Not.Null, below.name + " 자리에서 누르기를 받는 것이 없다");
                Assert.That(HasAncestorNamed(hit.transform, panelName), Is.True, below.name + " 자리의 맨 위: " + hit.name);
            }
        }

        /// <summary>
        /// 셸이 탭 씬보다 먼저 내려가도(로그아웃으로 로딩 씬을 다시 부를 때의 순서) 탭 카메라에 걸린 렌더 텍스처를
        /// 해제하며 오류를 남기지 않는지 확인한다. 예상 못 한 로그가 있으면(수준과 상관없이) 테스트가 실패한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ShellUnloadedBeforeTheTabs_DetachesTheTabCameras()
        {
            yield return LoadShell();
            var host = Object.FindFirstObjectByType<TabHost>();
            Camera tabCamera = host.ActiveRoot.sceneCamera;
            Assert.That(tabCamera.targetTexture, Is.Not.Null, "탭 카메라는 셸의 렌더 텍스처에 그린다");

            Scene shell = host.gameObject.scene;
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(shell);
            yield return null;

            Assert.That(tabCamera, Is.Not.Null, "탭 씬은 아직 떠 있다");
            Assert.That(tabCamera.targetTexture, Is.Null, "셸이 내려가며 탭 카메라에서 텍스처를 뗀다");
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>실제 셸 씬을 모의 모드로 띄우고 탭이 준비될 때까지 기다린다.</summary>
        private IEnumerator LoadShell()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable)))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            // 소리 없는 라이브러리를 쓴다. 소리가 나는 채로 셸(AudioListener)이 내려가면 "리스너가 없다" 로그가 남아
            // 예상 못 한 로그가 없음을 보는 검사가 실패한다. 이 테스트들은 소리를 보지 않는다(소리는 SoundManagerTests가 본다).
            _silent = ScriptableObject.CreateInstance<SoundLibrary>();
            SoundManager.UseLibraryForTests(_silent);
            // AI 대화를 끈 설정을 쓴다. 셸 씬은 기기 안의 대사 모델 스위치가 켜져 있어, 그 모델을 쓸 수 없는 에디터에서는
            // 셸을 띄울 때마다 쓰지 않는 까닭(UnsupportedPlatform)을 일반 로그로 남긴다. 예상 못 한 로그가 없음을 보는 검사
            // (LogAssert.NoUnexpectedReceived)는 수준과 상관없이 처리하지 않은 로그를 모두 실패로 본다.
            // 이 테스트들은 대사를 보지 않는다. 설정은 기기(PlayerPrefs)에 남기지 않는 저장소에 둔다.
            var settings = new GameSettings(new MemoryPreferenceStore());
            settings.SetAiDialogue(false);
            GameSettings.UseForTests(settings);
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;

            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            if (SharedRecords.Current.UsesServer) Assert.Ignore("셸이 서버 모드로 떴습니다. 이 테스트는 모의 모드에서만 돕니다.");
        }

        private static Vector2 Center(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            // Overlay 캔버스의 월드 좌표는 화면 좌표와 같다.
            return (corners[0] + corners[2]) * 0.5f;
        }

        private static GameObject TopAt(Vector2 screenPoint)
        {
            Assert.That(EventSystem.current, Is.Not.Null, "셸의 EventSystem이 있어야 한다");
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPoint }, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        private static bool HasAncestorNamed(Transform from, string name)
        {
            for (Transform current = from; current; current = current.parent)
                if (current.name == name) return true;
            return false;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }
    }
}
