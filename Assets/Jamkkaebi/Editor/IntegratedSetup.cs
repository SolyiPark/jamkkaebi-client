using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>빌드 씬 전체의 Missing Script와 끊어진 참조를 검사하는 에디터 도구입니다.</summary>
public static class IntegratedSetup
{
    /// <summary>
    /// 빌드에 켜 둔 씬을 차례로 열어 Missing Script와 끊어진 오브젝트 참조가 있으면 예외를 발생시키고, 끝나면 셸 씬을 다시 엽니다.
    /// </summary>
    /// <exception cref="Exception">Missing Script나 끊어진 참조를 찾으면 발생합니다.</exception>
    public static void ValidateScenes()
    {
        foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var scene = EditorSceneManager.OpenScene(entry.path);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0)
                    throw new Exception("Missing script in " + entry.path + ": " + transform.name);
                foreach (var component in transform.GetComponents<Component>())
                {
                    var serialized = new SerializedObject(component);
                    var property = serialized.GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference &&
                            property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                            throw new Exception("Missing reference in " + entry.path + ": " + transform.name + "/" + property.propertyPath);
                }
            }
        }
        EditorSceneManager.OpenScene(PrototypeSetup.Shell);
        Debug.Log("INTEGRATED_SCENE_REFERENCES_VALID");
    }
}
