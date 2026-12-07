using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Common.Audio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 탭 씬과 미니게임 씬의 뿌리에 그 화면의 배경음(<see cref="SceneMusic"/>)이 붙어 있는지 확인한다(메뉴 Jamkkaebi/Audio/Setup Scene Music).
    /// </summary>
    /// <remarks>
    /// 홈·친구는 따로 곡이 없어 대표곡이 이어진다. 모두 꺼질 때 멈추지 않아야(Stop On Disable 꺼짐) 다음 화면의 같은 곡이 끊기지 않는다.
    /// 이미 열려 있는 씬은 그대로 보고 닫지 않는다.
    /// </remarks>
    public sealed class SceneMusicSceneTests
    {
        [TestCase("Assets/Jamkkaebi/Scenes/Home.unity", MusicTrack.MainTheme)]
        [TestCase("Assets/Jamkkaebi/Scenes/Workbench.unity", MusicTrack.Workbench)]
        [TestCase("Assets/Jamkkaebi/Scenes/Collection.unity", MusicTrack.Collection)]
        [TestCase("Assets/Jamkkaebi/Scenes/Friends.unity", MusicTrack.MainTheme)]
        [TestCase("Assets/Jamkkaebi/Scenes/Minigame.unity", MusicTrack.Minigame)]
        public void SceneRoot_HasItsMusic(string path, MusicTrack track)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var found = new List<SceneMusic>();
                foreach (GameObject top in scene.GetRootGameObjects())
                    found.AddRange(top.GetComponentsInChildren<SceneMusic>(true));

                Assert.That(found.Count, Is.EqualTo(1), "한 씬에 배경음은 하나다");
                SceneMusic music = found[0];
                Assert.That(music.transform.parent, Is.Null, "씬 뿌리에 붙인다(셸은 탭 뿌리에서 찾는다)");
                Assert.That(music.Track, Is.EqualTo(track));
                Assert.That(StopOnDisable(music), Is.False, "꺼질 때 멈추지 않는다");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool StopOnDisable(SceneMusic music)
        {
            FieldInfo field = typeof(SceneMusic).GetField("_stopOnDisable", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null);
            return (bool)field.GetValue(music);
        }
    }
}
