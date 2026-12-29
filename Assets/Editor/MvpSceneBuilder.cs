// ============================================================
//  MvpSceneBuilder.cs  -  Assets/Editor/
//  RPG Scene Builder -> Build MVP Scene
//
//  The smallest playable scene: a flat grass field with a baked
//  NavMesh, the player, the merchant, all UI and four enemies.
//  Good for testing one thing without the load of a full scene.
//  More enemies: RPG Scene Builder -> Encounter Builder.
//
//  Safe to run on a scene that has some of this already: only
//  what is missing gets added.
// ============================================================
using UnityEditor;
using UnityEngine;

public static class MvpSceneBuilder
{
    private const string GroundMaterial = "Assets/Materials/Grass_Mat.mat";
    private const float GroundSize = 60f;   // metres

    // Far enough apart (detectRange) to meet them one after the other.
    private static readonly SceneSetup.Spot[] Enemies =
    {
        new SceneSetup.Spot("Enemy_0_with_sword", -6f, 9f),
        new SceneSetup.Spot("Enemy_1_Runner", 9f, 10f),
        new SceneSetup.Spot("Enemy_2_Zombie", -13f, 3f),
        new SceneSetup.Spot("Enemy_3_Knight", 1f, 18f),
    };

    [MenuItem("RPG Scene Builder/Build MVP Scene", false, 0)]
    public static void BuildMvpScene()
    {
        if (!SceneSetup.ChooseScene("MVP Scene", "MvpScene")) return;

        Undo.SetCurrentGroupName("Build MVP Scene");
        int undoGroup = Undo.GetCurrentGroup();

        EnsureGround();
        SceneSetup.AddLightAndCamera();
        SceneSetup.AddCore(new Vector3(0f, 0f, -4f), new Vector3(6f, 0f, -6f));
        SceneSetup.AddEnemies(Enemies);

        Undo.CollapseUndoOperations(undoGroup);
        SceneSetup.Finish("The MVP scene");
    }

    private static void EnsureGround()
    {
        if (GameObject.Find("Ground") != null) return;   // it has its own size and NavMesh

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(GroundSize / 10f, 1f, GroundSize / 10f);   // the plane mesh is 10 m
        Material grass = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterial);
        if (grass != null) ground.GetComponent<Renderer>().sharedMaterial = grass;
        else Debug.LogWarning("[MvpSceneBuilder] " + GroundMaterial + " not found, the ground stays grey.");

        Undo.RegisterCreatedObjectUndo(ground, "Create Ground");
        SceneSetup.BakeNavMesh(ground);
    }
}
