using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ManagerOfDungeon.EditorTools
{
    /// <summary>
    /// 메뉴 'Manager of Dungeon/연출/코어 파괴 미리보기' (2026-12-04).
    /// - Play 중: 지금 씬에 미리보기를 띄우거나(이미 있으면) 처음부터 다시 재생한다.
    /// - Play 전: 이 폴더의 미리보기 씬(CoreBreachPreview.unity)을 열고(없으면 만들고) Play한다.
    ///   지금 씬에 저장하지 않은 변경이 있으면 저장할지 먼저 묻는다.
    /// </summary>
    static class CoreBreachMenu
    {
        const string ScenePath = "Assets/_Game/Scripts/Effects/CoreBreach/CoreBreachPreview.unity";

        [MenuItem("Manager of Dungeon/연출/코어 파괴 미리보기")]
        static void Preview()
        {
            if (Application.isPlaying)
            {
                var existing = Object.FindAnyObjectByType<CoreBreachPreview>();
                if (existing != null)
                    existing.Replay();
                else
                    new GameObject("CoreBreachPreview").AddComponent<CoreBreachPreview>();
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("CoreBreachPreview").AddComponent<CoreBreachPreview>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            EditorApplication.isPlaying = true;
        }
    }
}
