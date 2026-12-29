using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// RPG Scene Builder -> Build Zombie Variant + Enemy Colours
// One click, safe to run again:
//  1. gives every enemy prefab its own tinted body material (Assets/Materials/Enemies),
//     so base / runner / boss / zombie are easy to tell apart (they share one skeleton model).
//     Enemy_4_Knight_Strong is a variant of Enemy_3_Knight and takes the Knight's material;
//  2. creates Enemy_2_Zombie if it is missing, a Prefab Variant of Enemy_0_with_sword:
//     no sword, no cloak, ZombieAnimationController (Zombie_Walk / _Idle / _Attack), slow walk.
//     An existing zombie only gets its colour: your tuned values stay.
// Unity writes the prefabs (nested-prefab object IDs can't be hand-written safely).
// The zombie values here are only a starting point - tune them on the prefab afterwards.
public static class EnemyVariantBuilder
{
    private const string BasePath   = "Assets/Prefabs/Core/Enemy_0_with_sword.prefab";
    private const string RunnerPath = "Assets/Prefabs/Core/Enemy_1_Runner.prefab";
    private const string BossPath   = "Assets/Prefabs/Core/Enemy_0_with_sword_Boss_Variant.prefab";
    private const string KnightPath = "Assets/Prefabs/Core/Enemy_3_Knight.prefab";
    private const string ZombiePath = "Assets/Prefabs/Core/Enemy_2_Zombie.prefab";

    private const string MatFolder  = "Assets/Materials/Enemies/";
    private const string ZombieController = "Assets/Animators/Zombie/ZombieAnimationController.overrideController";

    [MenuItem("RPG Scene Builder/Build Zombie Variant + Enemy Colours", false, 33)]
    private static void Build()
    {
        Material baseMat   = LoadMat("Enemy_Base_Mat");
        Material runnerMat = LoadMat("Enemy_Runner_Mat");
        Material bossMat   = LoadMat("Enemy_Boss_Mat");
        Material zombieMat = LoadMat("Enemy_Zombie_Mat");
        Material knightMat = LoadMat("Enemy_Knight_Mat");
        RuntimeAnimatorController zombieAnim = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ZombieController);
        if (baseMat == null || runnerMat == null || bossMat == null || zombieMat == null || knightMat == null || zombieAnim == null)
        {
            Debug.LogError("EnemyVariantBuilder: a material in " + MatFolder + " or " + ZombieController + " is missing.");
            return;
        }

        // Base first: the variants are saved after it, with their own colour on top.
        EditPrefab(BasePath,   root => SetBodyMaterial(root, baseMat));
        EditPrefab(RunnerPath, root => SetBodyMaterial(root, runnerMat));
        EditPrefab(BossPath,   root => SetBodyMaterial(root, bossMat));

        EditPrefab(KnightPath, root => SetBodyMaterial(root, knightMat));

        if (AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath) == null)
        {
            CreateZombieVariant();
            EditPrefab(ZombiePath, root => SetupZombie(root, zombieMat, zombieAnim));
        }
        else EditPrefab(ZombiePath, root => SetBodyMaterial(root, zombieMat));

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath));
        Debug.Log("EnemyVariantBuilder: colours applied, " + ZombiePath + " ready.");
    }

    private static Material LoadMat(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>(MatFolder + name + ".mat");

    private static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning("EnemyVariantBuilder: " + path + " not found, skipped.");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // An instance of the base prefab saved under a new path becomes a Prefab Variant of it.
    private static void CreateZombieVariant()
    {
        GameObject baseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(baseAsset);
        instance.name = "Enemy_2_Zombie";
        PrefabUtility.SaveAsPrefabAsset(instance, ZombiePath);
        Object.DestroyImmediate(instance);
    }

    // Every skinned body part (skull, ribs, arms, legs, cloak...) except the eyes.
    private static void SetBodyMaterial(GameObject root, Material mat)
    {
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.gameObject.name.Contains("Eye")) continue;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.Contains("Eye")) continue;
                mats[i] = mat;
            }
            r.sharedMaterials = mats;
        }
    }

    private static void SetupZombie(GameObject root, Material mat, RuntimeAnimatorController controller)
    {
        root.name = "Enemy_2_Zombie";
        SetBodyMaterial(root, mat);

        // No sword (claws), no cloak (the raised arms cut through it).
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root.transform) continue;
            if (t.name == "Skeleton_Blade" || t.name.Contains("Cloak")) t.gameObject.SetActive(false);
        }

        Enemy enemy = root.GetComponent<Enemy>();
        if (enemy == null)
        {
            Debug.LogError("EnemyVariantBuilder: no Enemy component on the zombie root.");
            return;
        }

        SerializedObject so = new SerializedObject(enemy);
        Animator animator = so.FindProperty("animator").objectReferenceValue as Animator;
        if (animator != null) animator.runtimeAnimatorController = controller;
        else Debug.LogWarning("EnemyVariantBuilder: Enemy.animator is empty - assign ZombieAnimationController by hand.");

        // Slow, tough-ish, hits a bit harder than the base skeleton. Tune on the prefab.
        var values = new Dictionary<string, float>
        {
            { "maxHealth",      60f },
            { "attackDamage",   3f },
            { "attackIndex",    0f },
            { "attackRecovery", 0.9f },
            { "turnSpeed",      200f },
            { "detectRange",    5f },
            { "moveSpeed",      0.9f },
            { "moveClipSpeed",  0.7f },    // Skeletons_Walking covers ~0.7 m/s at speed 1
            { "goldReward",     6f },
        };
        foreach (KeyValuePair<string, float> kv in values)
        {
            SerializedProperty p = so.FindProperty(kv.Key);
            if (p == null) { Debug.LogWarning("EnemyVariantBuilder: Enemy has no field " + kv.Key); continue; }
            if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(kv.Value);
            else p.floatValue = kv.Value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
