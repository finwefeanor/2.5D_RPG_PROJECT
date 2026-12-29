// ============================================================
//  SceneSetup.cs  -  Assets/Editor/
//
//  Shared by the two scene builders (MvpSceneBuilder = small flat
//  test scene, RPGSceneBuilder = village). Everything a playable
//  scene needs apart from its ground and scenery:
//    - new scene or the open one, light, camera, post-processing
//    - the core prefabs (player, merchant, GameManager, UI)
//    - a baked NavMesh and a few enemies on it
//
//  It only SPAWNS. Nothing is wired here: every reference between
//  prefabs resolves at runtime (GameManager.Instance.Player,
//  GameEvents, ...Refs). A script that would need wiring should
//  resolve itself instead.
//
//  Look of a new scene: change the values here (light) or on the
//  prefabs / script defaults (camera, GlobalVolume).
// ============================================================
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class SceneSetup
{
    public const string CorePath = "Assets/Prefabs/Core/";

    // One enemy to place: prefab name in Prefabs/Core and where it stands.
    public struct Spot
    {
        public string prefab;
        public Vector3 position;

        public Spot(string prefab, float x, float z)
        {
            this.prefab = prefab;
            this.position = new Vector3(x, 0f, z);
        }
    }

    // UI + managers: no position needed.
    private static readonly string[] Managers =
    {
        "GameManager",
        "ShopCanvas",
        "PlayerHealthBarCanvas",
        "PauseMenuCanvas",
        "HUDCanvas",
    };

    // -----------------------------------------------------------------------
    // Which scene
    // -----------------------------------------------------------------------

    // Asks: a new scene file, or add to the open scene. False = cancelled.
    public static bool ChooseScene(string what, string suggestedName)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[SceneSetup] Stop Play mode first.");
            return false;
        }

        int answer = EditorUtility.DisplayDialogComplex(
            "Build " + what,
            "New scene: makes a new, empty scene file and builds there. Your open scene is not touched.\n\n" +
            "Open scene: adds what is missing to '" + SceneManager.GetActiveScene().name + "'.",
            "New scene", "Cancel", "Open scene");
        if (answer == 1) return false;
        if (answer == 2) return true;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        string path = EditorUtility.SaveFilePanelInProject(
            "New scene", suggestedName, "unity", "Name of the new scene", "Assets/Scenes");
        if (string.IsNullOrEmpty(path)) return false;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetAmbient();
        EditorSceneManager.SaveScene(scene, path);   // now: the NavMesh asset goes next to it
        return true;
    }

    public static void Finish(string what)
    {
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[SceneSetup] " + what + " is ready in '" + scene.name + "'. Save it (Ctrl+S) and press Play.");
    }

    // -----------------------------------------------------------------------
    // Light, camera, volume, event system
    // -----------------------------------------------------------------------

    // The same look as newTestingScene.
    private static void SetAmbient()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.137f, 0.118f, 0.035f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
    }

    public static void AddLightAndCamera()
    {
        if (Object.FindAnyObjectByType<Light>() == null)
        {
            GameObject go = new GameObject("Directional Light");
            Light sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.78f;
            sun.color = new Color(0.783f, 0.783f, 0.783f);
            go.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            Undo.RegisterCreatedObjectUndo(go, "Create Light");
        }

        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
        }

        if (Object.FindAnyObjectByType<Volume>() == null) Spawn("GlobalVolume");

        AddCamera();
    }

    // An existing camera keeps its settings. A new one takes the defaults of TopDownCameraController.
    private static void AddCamera()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            if (cam.GetComponent<TopDownCameraController>() == null)
                Undo.AddComponent<TopDownCameraController>(cam.gameObject);
            return;
        }

        GameObject go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        go.tag = "MainCamera";
        cam = go.GetComponent<Camera>();
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.19f, 0.3f, 0.47f);
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;   // else the volume (bloom) does nothing

        // Only for the Game view before Play: the controller places it itself.
        TopDownCameraController follow = go.AddComponent<TopDownCameraController>();
        go.transform.SetPositionAndRotation(follow.offset, Quaternion.Euler(follow.pitchAngle, 0f, 0f));
        Undo.RegisterCreatedObjectUndo(go, "Create Camera");
    }

    // -----------------------------------------------------------------------
    // Prefabs
    // -----------------------------------------------------------------------

    // Player, merchant, managers, UI. What is already in the scene stays as it is.
    public static void AddCore(Vector3 playerAt, Vector3 merchantAt)
    {
        ItemDatabaseAutoFill.RefreshDatabase();   // new items / classes since the last time

        foreach (string manager in Managers) Spawn(manager);

        GameObject player = Spawn("Player");
        if (player != null) player.transform.position = playerAt;

        GameObject merchant = Spawn("Merchant");
        if (merchant != null)
        {
            // The merchant's pivot is above its feet: keep the prefab's height.
            merchant.transform.position = merchantAt + Vector3.up * merchant.transform.position.y;
            merchant.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // looks at the camera
        }
    }

    // All in one group, so it can be deleted in one go. Skipped when the scene has enemies already.
    public static void AddEnemies(Spot[] spots)
    {
        if (Object.FindAnyObjectByType<Enemy>() != null)
        {
            Debug.Log("[SceneSetup] The scene has enemies already - none added (use the Encounter Builder for more).");
            return;
        }

        GameObject group = new GameObject("Enemies");
        Undo.RegisterCreatedObjectUndo(group, "Create Enemies");
        for (int i = 0; i < spots.Length; i++)
        {
            GameObject prefab = LoadCore(spots[i].prefab);
            if (prefab == null) continue;

            Vector3 at = spots[i].position;
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 3f, NavMesh.AllAreas)) at = hit.position;
            else Debug.LogWarning("[SceneSetup] " + spots[i].prefab + " is not on the NavMesh and won't move.");

            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            enemy.name = spots[i].prefab + "_" + (i + 1);
            enemy.transform.SetParent(group.transform, true);
            enemy.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
        }
    }

    // The new instance, or null when the scene has one already (renamed ones count too).
    private static GameObject Spawn(string prefabName)
    {
        GameObject prefab = LoadCore(prefabName);
        if (prefab == null) return null;

        string path = AssetDatabase.GetAssetPath(prefab);
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != prefabName && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) != path) continue;
            Debug.Log("[SceneSetup] '" + prefabName + "' is in the scene already - skipped.");
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = prefabName;
        Undo.RegisterCreatedObjectUndo(instance, "Spawn " + prefabName);
        return instance;
    }

    private static GameObject LoadCore(string prefabName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorePath + prefabName + ".prefab");
        if (prefab == null) Debug.LogError("[SceneSetup] Prefab not found: " + CorePath + prefabName + ".prefab");
        return prefab;
    }

    // -----------------------------------------------------------------------
    // NavMesh
    // -----------------------------------------------------------------------

    // Bakes this object and its children. Call it before the characters are placed.
    public static void BakeNavMesh(GameObject ground)
    {
        NavMeshSurface surface = ground.GetComponent<NavMeshSurface>();
        if (surface == null) surface = ground.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();

        string path = NavMeshPath(ground);
        if (path == null || surface.navMeshData == null) return;   // unsaved scene: the data stays inside it
        string folder = Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
        AssetDatabase.CreateAsset(surface.navMeshData, path);
    }

    // Where Unity puts baked data too: a folder with the scene's name, next to the scene.
    private static string NavMeshPath(GameObject ground)
    {
        string scene = SceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(scene)) return null;
        string folder = Path.ChangeExtension(scene, null);
        return folder + "/NavMesh-Built-" + ground.name + ".asset";
    }
}
