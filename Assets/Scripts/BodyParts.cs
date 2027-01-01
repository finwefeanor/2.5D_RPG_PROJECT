// ============================================================
//  BodyParts.cs  -  Assets/Scripts/
//  Puts parts of another KayKit character on this one. The meshes of
//  the other character are drawn on THIS skeleton, bone by bone (same
//  bone names), so they follow every animation; nothing is copied into
//  the prefab.
//    Enemies: Look = a BodyPartSet, on the enemy root.
//    Player:  CharacterVisualController adds it and calls Wear.
//  Also shows in the editor (prefab and scene view), but saves nothing
//  there: the added parts are DontSave and the own parts are only
//  switched off for drawing.
//
//  Runs early (-200), so HitReaction and the others find the parts.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[DefaultExecutionOrder(-200)]
public class BodyParts : MonoBehaviour
{
    [Tooltip("What it wears from the start. Empty = its own body.")]
    [SerializeField] private BodyPartSet look;

    private BodyPartSet worn;
    private readonly List<GameObject> added = new List<GameObject>();
    private readonly List<Renderer> hidden = new List<Renderer>();

    void OnEnable() => Wear(look);
    void OnDisable() => TakeOff();

    // Editor only: another set was dragged into the field.
    void Update()
    {
        if (!Application.isPlaying && worn != look) Wear(look);
    }

    // null = back to the own body.
    public void Wear(BodyPartSet set)
    {
        if (worn == set) return;
        TakeOff();
        worn = set;
        if (set == null || set.from == null) return;

        // Before the new parts are added: these are the own ones.
        Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (!bones.ContainsKey(t.name)) bones.Add(t.name, t);

        foreach (Renderer own in GetComponentsInChildren<Renderer>(true))
        {
            if (!BodyPartSet.Lists(set.hides, own.name)) continue;
            own.forceRenderingOff = true;
            hidden.Add(own);
        }

        foreach (Renderer part in set.from.GetComponentsInChildren<Renderer>(true))
            if (BodyPartSet.Lists(set.parts, part.name)) Add(part, bones);
    }

    private void TakeOff()
    {
        foreach (GameObject part in added) Remove(part);
        added.Clear();

        foreach (Renderer own in hidden)
            if (own != null) own.forceRenderingOff = false;
        hidden.Clear();
        worn = null;
    }

    private void Remove(GameObject part)
    {
        if (part == null) return;
        if (Application.isPlaying)
        {
            Destroy(part);
            return;
        }
#if UNITY_EDITOR
        // Not while this object itself is just being switched off or deleted.
        if (gameObject.activeInHierarchy) DestroyImmediate(part);
        else UnityEditor.EditorApplication.delayCall += () => { if (part != null) DestroyImmediate(part); };
#endif
    }

    private void Add(Renderer part, Dictionary<string, Transform> bones)
    {
        GameObject go = new GameObject(part.name);
        go.layer = gameObject.layer;
        if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
        added.Add(go);

        Renderer copy = part is SkinnedMeshRenderer skin ? AddSkinned(go, skin, bones) : AddRigid(go, part, bones);
        if (copy == null) return;

        copy.sharedMaterials = part.sharedMaterials;
        if (worn.material != null) copy.sharedMaterial = worn.material;
    }

    // Bends with several bones: arms, body, cape. Also the heads.
    private Renderer AddSkinned(GameObject go, SkinnedMeshRenderer part, Dictionary<string, Transform> bones)
    {
        go.transform.SetParent(transform, false);

        Transform[] theirs = part.bones;
        Transform[] ours = new Transform[theirs.Length];
        for (int i = 0; i < theirs.Length; i++) ours[i] = Find(theirs[i], bones);

        SkinnedMeshRenderer copy = go.AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh = part.sharedMesh;
        copy.bones = ours;
        copy.rootBone = Find(part.rootBone, bones);
        copy.localBounds = part.localBounds;
        return copy;
    }

    // Sits on one bone as it is: the horned helmet.
    private Renderer AddRigid(GameObject go, Renderer part, Dictionary<string, Transform> bones)
    {
        MeshFilter mesh = part.GetComponent<MeshFilter>();
        Transform bone = Find(part.transform.parent, bones);
        if (mesh == null || bone == null) return null;

        go.transform.SetParent(bone, false);
        go.transform.localPosition = part.transform.localPosition;
        go.transform.localRotation = part.transform.localRotation;
        go.transform.localScale = part.transform.localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
        return go.AddComponent<MeshRenderer>();
    }

    private Transform Find(Transform theirs, Dictionary<string, Transform> bones)
    {
        if (theirs == null) return null;
        if (bones.TryGetValue(theirs.name, out Transform ours)) return ours;
        Debug.LogWarning($"BodyParts on {name}: no bone '{theirs.name}'. Does {worn.from.name} have the same skeleton?", this);
        return transform;
    }
}
