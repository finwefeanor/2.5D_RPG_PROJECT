// ============================================================
//  RPGSceneBuilder.cs  -  Assets/Editor/
//  RPG Scene Builder -> Build / Rebuild / Clear Village
//
//  A greybox village (paths, houses, trees, rocks, fences, all
//  Unity primitives) with the REAL game in it: player, merchant,
//  UI, enemies and a baked NavMesh (SceneSetup).
//    Build   - new scene, or add the village to the open one
//    Rebuild - only the scenery + its NavMesh; characters stay
//    Clear   - deletes only the scenery (_RPGScene)
//  Colours: the materials in Assets/Materials/Village. They are
//  made once and then left alone, so you can change them.
// ============================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RPGSceneBuilder
{
    private const string RootName = "_RPGScene";
    private const string MaterialFolder = "Assets/Materials/Village";
    private const string GrassMaterial = "Assets/Materials/Grass_Mat.mat";

    // A mixed group north of the crossroads, single ones around the edge.
    private static readonly SceneSetup.Spot[] Enemies =
    {
        new SceneSetup.Spot("Enemy_0_with_sword", -2f, 12f),
        new SceneSetup.Spot("Enemy_0_with_sword", 2f, 12f),
        new SceneSetup.Spot("Enemy_1_Runner", 17f, 8f),
        new SceneSetup.Spot("Enemy_2_Zombie", -2f, -15.5f),
        new SceneSetup.Spot("Enemy_2_Zombie", 2f, -15.5f),
        new SceneSetup.Spot("Enemy_3_Knight", -17f, 8f),
        new SceneSetup.Spot("Enemy_4_Knight_Strong", 0f, 16f),
    };

    // -- Palette: name = material asset, colour = its first colour ------------
    private struct Paint
    {
        public string name;
        public Color colour;
        public Paint(string name, float r, float g, float b, float a = 1f)
        {
            this.name = name;
            this.colour = new Color(r, g, b, a);
        }
    }
    private static readonly Paint Floor = new Paint("Village_Floor", 0.75f, 0.70f, 0.60f);
    private static readonly Paint Wall = new Paint("Village_Wall", 0.55f, 0.50f, 0.42f);
    private static readonly Paint Roof = new Paint("Village_Roof", 0.60f, 0.25f, 0.20f);
    private static readonly Paint Door = new Paint("Village_Door", 0.45f, 0.30f, 0.15f);
    private static readonly Paint TreeTrunk = new Paint("Village_Tree_Trunk", 0.40f, 0.28f, 0.15f);
    private static readonly Paint TreeTop = new Paint("Village_Tree_Top", 0.20f, 0.50f, 0.18f);
    private static readonly Paint Chest = new Paint("Village_Chest", 0.65f, 0.50f, 0.20f);
    private static readonly Paint Water = new Paint("Village_Water", 0.20f, 0.45f, 0.75f, 0.75f);
    private static readonly Paint Path = new Paint("Village_Path", 0.80f, 0.72f, 0.55f);
    private static readonly Paint Fence = new Paint("Village_Fence", 0.55f, 0.42f, 0.28f);
    private static readonly Paint Rock = new Paint("Village_Rock", 0.55f, 0.53f, 0.50f);

    // =============================================================
    //  Menu
    // =============================================================
    [MenuItem("RPG Scene Builder/Build Village Scene", false, 1)]
    public static void BuildScene()
    {
        if (!SceneSetup.ChooseScene("Village Scene", "VillageScene")) return;

        Undo.SetCurrentGroupName("Build Village Scene");
        int undoGroup = Undo.GetCurrentGroup();

        DestroyVillage();
        BuildVillage();
        SceneSetup.AddLightAndCamera();
        SceneSetup.AddCore(new Vector3(0f, 0f, -4f), new Vector3(8.5f, 0f, -14f));   // merchant: beside the shop door
        SceneSetup.AddEnemies(Enemies);

        Undo.CollapseUndoOperations(undoGroup);
        SceneSetup.Finish("The village");
    }

    [MenuItem("RPG Scene Builder/Rebuild Village (scenery only)", false, 2)]
    public static void RebuildVillage()
    {
        DestroyVillage();
        BuildVillage();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[RPGSceneBuilder] Village rebuilt, characters untouched.");
    }

    [MenuItem("RPG Scene Builder/Clear Village (scenery only)", false, 3)]
    public static void ClearVillage()
    {
        if (!DestroyVillage()) Debug.Log("[RPGSceneBuilder] No village (" + RootName + ") in this scene.");
    }

    // Only makes sense with a village in the scene, and never during Play.
    [MenuItem("RPG Scene Builder/Rebuild Village (scenery only)", true)]
    [MenuItem("RPG Scene Builder/Clear Village (scenery only)", true)]
    private static bool HasVillage() => !Application.isPlaying && GameObject.Find(RootName) != null;

    private static bool DestroyVillage()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null) return false;
        Undo.DestroyObjectImmediate(root);
        return true;
    }

    // =============================================================
    //  Scenery
    // =============================================================
    private static void BuildVillage()
    {
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Village");

        BuildGround(root);
        BuildPaths(root);
        BuildWater(root);
        BuildBuildings(root);
        BuildTrees(root);
        BuildRocks(root);
        BuildFences(root);
        BuildChests(root);

        // One mesh per material when the game runs: far fewer draw calls.
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        SceneSetup.BakeNavMesh(root);   // houses, trees and fences are obstacles
    }

    // =============================================================
    //  Ground
    // =============================================================
    private static void BuildGround(GameObject root)
    {
        GameObject g = MakePrimitive(PrimitiveType.Plane, "Ground", Path, root);
        g.transform.localScale = new Vector3(4f, 1f, 4f);   // 40 x 40 m
        Material grass = AssetDatabase.LoadAssetAtPath<Material>(GrassMaterial);
        if (grass != null) g.GetComponent<Renderer>().sharedMaterial = grass;
    }

    // =============================================================
    //  Paths  - flat, slightly raised quads that act as dirt roads
    // =============================================================
    private static void BuildPaths(GameObject root)
    {
        var folder = Folder("Paths", root);

        // Horizontal path through the middle
        MakePath(folder, new Vector3(0, 0.01f, 0), new Vector3(40, 1, 3));
        // Vertical path
        MakePath(folder, new Vector3(0, 0.01f, 0), new Vector3(3, 1, 40));
    }

    private static void MakePath(GameObject folder, Vector3 pos, Vector3 scale)
    {
        var p = MakePrimitive(PrimitiveType.Plane, "Path", Path, folder);
        p.transform.position   = pos;
        p.transform.localScale = scale / 10f; // Plane is 10 units by default
        RemoveCollider(p);
    }

    // =============================================================
    //  Water
    // =============================================================
    private static void BuildWater(GameObject root)
    {
        var folder = Folder("Water", root);
        var w = MakePrimitive(PrimitiveType.Plane, "Pond", Water, folder);
        w.transform.position   = new Vector3(-12, 0.02f, -12);
        w.transform.localScale = new Vector3(0.8f, 1, 0.8f);
        RemoveCollider(w);
    }

    // =============================================================
    //  Buildings
    // =============================================================
    private static void BuildBuildings(GameObject root)
    {
        var folder = Folder("Buildings", root);

        // Inn  (larger building, top-right)
        MakeBuilding(folder, "Inn",     new Vector3( 10, 0,  10), new Vector3(6, 3, 5), true);
        // Blacksmith (smaller, left)
        MakeBuilding(folder, "Smithy",  new Vector3(-10, 0,  10), new Vector3(4, 2.5f, 4), false);
        // Shop
        MakeBuilding(folder, "Shop",    new Vector3( 10, 0, -10), new Vector3(5, 3, 4), true);
        // Small house
        MakeBuilding(folder, "House1",  new Vector3(-14, 0,  -5), new Vector3(4, 2, 3), false);
        MakeBuilding(folder, "House2",  new Vector3(-14, 0,   5), new Vector3(4, 2, 3), false);
    }

    private static void MakeBuilding(GameObject folder, string name,
                             Vector3 pos, Vector3 size, bool hasRoof)
    {
        var bldgRoot = Folder(name, folder);

        // Walls (one cube = whole building shell)
        var walls = MakePrimitive(PrimitiveType.Cube, "Walls", Wall, bldgRoot);
        walls.transform.position   = pos + Vector3.up * (size.y / 2f);
        walls.transform.localScale = size;

        // Floor (thin slab so we see inside from top-down)
        var floor = MakePrimitive(PrimitiveType.Cube, "Floor", Floor, bldgRoot);
        floor.transform.position   = pos + Vector3.up * 0.05f;
        floor.transform.localScale = new Vector3(size.x - 0.2f, 0.1f, size.z - 0.2f);

        // Roof
        if (hasRoof)
        {
            var roof = MakePrimitive(PrimitiveType.Cube, "Roof", Roof, bldgRoot);
            roof.transform.position   = pos + Vector3.up * (size.y + 0.3f);
            roof.transform.localScale = new Vector3(size.x + 0.4f, 0.4f, size.z + 0.4f);
        }

        // Door  (small dark rectangle on front face)
        var door = MakePrimitive(PrimitiveType.Cube, "Door", Door, bldgRoot);
        door.transform.position   = pos + new Vector3(0, 0.9f, -(size.z / 2f) - 0.01f);
        door.transform.localScale = new Vector3(1f, 1.8f, 0.1f);
    }

    // =============================================================
    //  Trees
    // =============================================================
    private static void BuildTrees(GameObject root)
    {
        var folder = Folder("Trees", root);

        var treePositions = new Vector3[]
        {
            new Vector3(-5,  0,  14), new Vector3( 5,  0,  14),
            new Vector3( 15, 0,   3), new Vector3( 15, 0,  -3),
            new Vector3(-15, 0,   3), new Vector3(-15, 0,  -3),
            new Vector3(-5,  0, -14), new Vector3( 5,  0, -14),
            new Vector3( 18, 0,  18), new Vector3(-18, 0,  18),
            new Vector3( 18, 0, -18), new Vector3(-18, 0, -18),
        };

        int i = 0;
        foreach (var pos in treePositions)
            MakeTree(folder, $"Tree_{i++}", pos);
    }

    private static void MakeTree(GameObject folder, string name, Vector3 pos)
    {
        var t = Folder(name, folder);

        // Trunk
        var trunk = MakePrimitive(PrimitiveType.Cylinder, "Trunk", TreeTrunk, t);
        trunk.transform.position   = pos + Vector3.up * 0.8f;
        trunk.transform.localScale = new Vector3(0.3f, 0.8f, 0.3f);

        // Foliage (sphere)
        var top = MakePrimitive(PrimitiveType.Sphere, "Foliage", TreeTop, t);
        top.transform.position   = pos + Vector3.up * 2.2f;
        top.transform.localScale = new Vector3(1.4f, 1.4f, 1.4f);
    }

    // =============================================================
    //  Rocks
    // =============================================================
    private static void BuildRocks(GameObject root)
    {
        var folder = Folder("Rocks", root);

        var rocks = new (Vector3 pos, Vector3 scale)[]
        {
            (new Vector3(-8,  0,  -8),  new Vector3(1.2f, 0.8f, 1.0f)),
            (new Vector3(-9,  0,  -7),  new Vector3(0.7f, 0.5f, 0.9f)),
            (new Vector3( 7,  0,   8),  new Vector3(1.4f, 0.9f, 1.1f)),
            (new Vector3(-17, 0,  12),  new Vector3(1.0f, 0.7f, 1.2f)),
        };

        int i = 0;
        foreach (var (pos, scale) in rocks)
        {
            var r = MakePrimitive(PrimitiveType.Sphere, $"Rock_{i++}", Rock, folder);
            r.transform.position   = pos + Vector3.up * (scale.y / 2f);
            r.transform.localScale = scale;
        }
    }

    // =============================================================
    //  Fences
    // =============================================================
    private static void BuildFences(GameObject root)
    {
        var folder = Folder("Fences", root);

        // A simple fence row along the top edge of the map
        for (int i = -9; i <= 9; i++)
        {
            if (i == 0) continue; // gate gap
            MakeFencePost(folder, new Vector3(i * 2, 0, 19));
        }
        // Fence along bottom edge
        for (int i = -9; i <= 9; i++)
        {
            if (i == 0) continue;
            MakeFencePost(folder, new Vector3(i * 2, 0, -19));
        }
    }

    private static void MakeFencePost(GameObject folder, Vector3 pos)
    {
        var post = MakePrimitive(PrimitiveType.Cube, "FencePost", Fence, folder);
        post.transform.position   = pos + Vector3.up * 0.6f;
        post.transform.localScale = new Vector3(0.15f, 1.2f, 0.15f);

        // Horizontal rail
        var rail = MakePrimitive(PrimitiveType.Cube, "Rail", Fence, folder);
        rail.transform.position   = pos + Vector3.up * 0.9f;
        rail.transform.localScale = new Vector3(2f, 0.1f, 0.1f);
    }

    // =============================================================
    //  Chests & interactables
    // =============================================================
    private static void BuildChests(GameObject root)
    {
        var folder = Folder("Chests", root);

        var chestPositions = new Vector3[]
        {
            new Vector3(6, 0, 12), new Vector3(-7, 0, 12), new Vector3(2, 0, -8),
        };

        int i = 0;
        foreach (var pos in chestPositions)
        {
            var chest = MakePrimitive(PrimitiveType.Cube, $"Chest_{i++}", Chest, folder);
            chest.transform.position   = pos + Vector3.up * 0.3f;
            chest.transform.localScale = new Vector3(0.7f, 0.6f, 0.5f);
        }
    }

    // =============================================================
    //  Helpers
    // =============================================================

    private static GameObject Folder(string name, GameObject parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    private static GameObject MakePrimitive(PrimitiveType type, string name, Paint paint, GameObject parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.GetComponent<Renderer>().sharedMaterial = GetMaterial(paint);
        return go;
    }

    // Flat decoration lying on the ground: the player walks on the ground itself.
    private static void RemoveCollider(GameObject go)
    {
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    // The asset, made on first use. An existing one is never changed.
    private static Material GetMaterial(Paint paint)
    {
        string path = MaterialFolder + "/" + paint.name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Village");
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", paint.colour);
        mat.SetFloat("_Smoothness", 0.15f);
        if (paint.colour.a < 1f) MakeTransparent(mat);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // What the "Surface Type: Transparent" dropdown of URP/Lit sets.
    private static void MakeTransparent(Material mat)
    {
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }
}
