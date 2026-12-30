// ============================================================
//  SandNavMeshMenu.cs  -  Assets/Editor/
//  RPG Scene Builder -> Bake Sand NavMesh
//  Bakes every SandGround of the open scene and saves the result with
//  the scene. Without it SandGround makes the NavMesh at every start.
//  Again after changing the dunes.
// ============================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SandNavMeshMenu
{
    [MenuItem("RPG Scene Builder/Bake Sand NavMesh")]
    private static void Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Sand NavMesh] Stop Play mode first.");
            return;
        }

        SandGround[] grounds = Object.FindObjectsByType<SandGround>();
        if (grounds.Length == 0)
        {
            Debug.LogWarning("[Sand NavMesh] There is no SandGround in this scene.");
            return;
        }

        foreach (SandGround ground in grounds)
        {
            ground.Build();
            SceneSetup.BakeNavMesh(ground.gameObject);
            EditorSceneManager.MarkSceneDirty(ground.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        bool saved = EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Sand NavMesh] Baked " + grounds.Length + " sand ground(s)" + (saved ? " and saved the scene." : ". Save the scene!"));
    }
}
