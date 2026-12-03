using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// 에디터 메뉴가 씬 하나를 고칠 때 쓰는 도우미. 지금 열려 있는 씬은 건드리지 않는다.
/// </summary>
/// <remarks>
/// 고칠 씬이 이미 열려 있으면 그 씬을 고치고 저장하지 않은 상태로 둔다(사용자가 하던 편집과 함께 저장하게).
/// 열려 있지 않으면 추가로 열어 고친 뒤 저장하고 닫는다.
/// </remarks>
public static class EditorSceneAccess
{
    /// <param name="path">씬 경로.</param>
    /// <param name="edit">씬을 고친다. false를 돌려주면 고치지 못한 것으로 보고 저장하지 않는다.</param>
    /// <returns>열려 있던 씬을 고쳐 사용자가 저장해야 하면 true, 직접 저장했거나 고치지 못했으면 false.</returns>
    public static bool Edit(string path, Func<Scene, bool> edit)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.path != path || !open.isLoaded) continue;
            if (!edit(open)) return false;
            EditorSceneManager.MarkSceneDirty(open);
            return true;
        }

        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            if (edit(scene))
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
        return false;
    }
}
