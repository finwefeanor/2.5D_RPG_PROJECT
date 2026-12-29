using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

// RPG Scene Builder -> Encounter Builder
// Place a group of enemies with one click: pick the mix (prefab + count), a formation and a
// radius, then "Place at Scene View centre". The group goes under a new "Encounter_N" object,
// snapped to the ground (and onto the NavMesh when one is baked). Ctrl+Z removes the whole group.
// A cyan circle in the Scene view shows where the next group will land.
// No walls / arena: players can roam and escape (arena layouts can come later).
public class EncounterBuilderWindow : EditorWindow
{
    public enum Formation { Cluster, Circle, Line }
    public enum Facing { Random, Centre, Camera }

    [Serializable]
    public class Entry
    {
        public GameObject prefab;
        public int count = 1;
    }

    private static readonly string[] DefaultPrefabs =
    {
        "Assets/Prefabs/Core/Enemy_0_with_sword.prefab",
        "Assets/Prefabs/Core/Enemy_1_Runner.prefab",
        "Assets/Prefabs/Core/Enemy_2_Zombie.prefab",
        "Assets/Prefabs/Core/Enemy_3_Knight.prefab",
        "Assets/Prefabs/Core/Enemy_4_Knight_Strong.prefab",
        "Assets/Prefabs/Core/Enemy_0_with_sword_Boss_Variant.prefab",
    };
    private static readonly int[] DefaultCounts = { 3, 1, 2, 0, 0, 0 };

    [SerializeField] private List<Entry> entries = new List<Entry>();
    [SerializeField] private Formation formation = Formation.Cluster;
    [SerializeField] private Facing facing = Facing.Random;
    [SerializeField] private float radius = 5f;
    [SerializeField] private float minSpacing = 1.5f;
    [SerializeField] private LayerMask groundMask = ~(1 << 2);   // everything except Ignore Raycast
    [SerializeField] private bool snapToNavMesh = true;
    [SerializeField] private bool showPreview = true;
    [SerializeField] private int seed = 0;                       // 0 = new random layout each click

    private Vector2 scroll;

    [MenuItem("RPG Scene Builder/Encounter Builder", false, 40)]
    private static void Open() => GetWindow<EncounterBuilderWindow>("Encounter Builder");

    private void OnEnable()
    {
        if (entries.Count == 0) LoadDefaultMix();
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void LoadDefaultMix()
    {
        entries.Clear();
        for (int i = 0; i < DefaultPrefabs.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPrefabs[i]);
            if (prefab != null) entries.Add(new Entry { prefab = prefab, count = DefaultCounts[i] });
        }
    }

    // ---------------------------------------------------------------- GUI

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("Enemy mix", EditorStyles.boldLabel);
        int removeAt = -1;
        for (int i = 0; i < entries.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            entries[i].prefab = (GameObject)EditorGUILayout.ObjectField(entries[i].prefab, typeof(GameObject), false);
            entries[i].count = Mathf.Max(0, EditorGUILayout.IntField(entries[i].count, GUILayout.Width(40)));
            if (GUILayout.Button("-", GUILayout.Width(22))) entries[i].count = Mathf.Max(0, entries[i].count - 1);
            if (GUILayout.Button("+", GUILayout.Width(22))) entries[i].count++;
            if (GUILayout.Button("X", GUILayout.Width(22))) removeAt = i;
            EditorGUILayout.EndHorizontal();
        }
        if (removeAt >= 0) entries.RemoveAt(removeAt);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add enemy type")) entries.Add(new Entry());
        if (GUILayout.Button("Default mix")) LoadDefaultMix();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("Total", TotalCount().ToString());

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Layout", EditorStyles.boldLabel);
        formation = (Formation)EditorGUILayout.EnumPopup(
            new GUIContent("Formation", "Cluster = random inside the circle. Circle = evenly on the ring. " +
                                        "Line = across the camera view, radius = half its length."), formation);
        facing = (Facing)EditorGUILayout.EnumPopup(
            new GUIContent("Facing", "Random yaw, toward the group centre, or toward the Scene camera."), facing);
        radius = Mathf.Max(0.5f, EditorGUILayout.FloatField(new GUIContent("Radius (m)"), radius));
        if (formation == Formation.Cluster)
            minSpacing = Mathf.Max(0.3f, EditorGUILayout.FloatField(
                new GUIContent("Min spacing (m)", "Cluster only: no two enemies closer than this."), minSpacing));
        seed = EditorGUILayout.IntField(new GUIContent("Seed", "0 = a new random layout every click. " +
                                                       "Any other number = the same layout every time."), seed);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Placement", EditorStyles.boldLabel);
        groundMask = LayerMaskField(new GUIContent("Ground layers", "What the downward ray may land on."), groundMask);
        snapToNavMesh = EditorGUILayout.Toggle(
            new GUIContent("Snap to NavMesh", "Move each enemy onto the nearest baked NavMesh point (within 2 m)."), snapToNavMesh);
        showPreview = EditorGUILayout.Toggle(new GUIContent("Show preview circle"), showPreview);
        if (showPreview) SceneView.RepaintAll();

        EditorGUILayout.Space();
        GUI.enabled = TotalCount() > 0;
        if (GUILayout.Button("Place at Scene View centre", GUILayout.Height(36))) Place();
        GUI.enabled = true;
        EditorGUILayout.HelpBox("The Scene view centre is the point the Scene camera orbits around " +
                                "(F on a selected object moves it there). Ctrl+Z removes the last group.",
                                MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    private int TotalCount()
    {
        int total = 0;
        foreach (Entry e in entries)
            if (e.prefab != null) total += e.count;
        return total;
    }

    private static LayerMask LayerMaskField(GUIContent label, LayerMask mask)
    {
        int field = EditorGUILayout.MaskField(label,
            UnityEditorInternal.InternalEditorUtility.LayerMaskToConcatenatedLayersMask(mask),
            UnityEditorInternal.InternalEditorUtility.layers);
        return UnityEditorInternal.InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(field);
    }

    // ---------------------------------------------------------------- scene preview

    private void OnSceneGUI(SceneView view)
    {
        if (!showPreview || view != SceneView.lastActiveSceneView) return;
        if (!TryGetCentre(out Vector3 centre, out _)) return;

        Handles.color = new Color(0f, 1f, 1f, 0.9f);
        Handles.DrawWireDisc(centre, Vector3.up, formation == Formation.Line ? 0.4f : radius);
        if (formation == Formation.Line)
        {
            Vector3 right = CameraRight();
            Handles.DrawLine(centre - right * radius, centre + right * radius);
        }
        Handles.Label(centre + Vector3.up * 0.5f, "Encounter (" + TotalCount() + ")");
    }

    // ---------------------------------------------------------------- placing

    private bool TryGetCentre(out Vector3 centre, out Camera cam)
    {
        centre = Vector3.zero;
        cam = null;
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv == null) return false;
        cam = sv.camera;
        centre = GroundPoint(sv.pivot);
        return true;
    }

    private Vector3 GroundPoint(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, groundMask,
                            QueryTriggerInteraction.Ignore))
            return hit.point;
        return p;
    }

    private static Vector3 CameraRight()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        Vector3 right = sv != null ? sv.camera.transform.right : Vector3.right;
        right.y = 0f;
        return right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
    }

    private void Place()
    {
        if (!TryGetCentre(out Vector3 centre, out Camera cam))
        {
            Debug.LogWarning("Encounter Builder: no Scene view open.");
            return;
        }

        Random.State oldState = Random.state;
        Random.InitState(seed != 0 ? seed : Environment.TickCount);

        List<GameObject> spawnList = BuildSpawnList();
        List<Vector3> points = MakePoints(centre, spawnList.Count);

        GameObject group = new GameObject(NextGroupName());
        group.transform.position = centre;
        Undo.RegisterCreatedObjectUndo(group, "Place Encounter");

        int offNavMesh = 0;
        for (int i = 0; i < spawnList.Count; i++)
        {
            Vector3 pos = GroundPoint(points[i]);
            if (snapToNavMesh)
            {
                if (NavMesh.SamplePosition(pos, out NavMeshHit navHit, 2f, NavMesh.AllAreas)) pos = navHit.position;
                else offNavMesh++;
            }

            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(spawnList[i], group.scene);
            Undo.RegisterCreatedObjectUndo(enemy, "Place Encounter");
            enemy.transform.SetParent(group.transform, true);
            enemy.transform.SetPositionAndRotation(pos, FacingFor(pos, centre, cam));
            enemy.name = spawnList[i].name + "_" + (i + 1);
        }

        Random.state = oldState;
        Selection.activeGameObject = group;
        Debug.Log("Encounter Builder: placed " + spawnList.Count + " enemies in " + group.name +
                  (offNavMesh > 0 ? " (" + offNavMesh + " not on a NavMesh - bake it, or they won't move)" : ""));
    }

    // Prefabs in placing order. Cluster / Circle shuffle the mix so types are spread out.
    private List<GameObject> BuildSpawnList()
    {
        var list = new List<GameObject>();
        foreach (Entry e in entries)
            if (e.prefab != null)
                for (int i = 0; i < e.count; i++) list.Add(e.prefab);

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    private List<Vector3> MakePoints(Vector3 centre, int count)
    {
        var points = new List<Vector3>();
        switch (formation)
        {
            case Formation.Circle:
            {
                float start = Random.Range(0f, 360f);
                for (int i = 0; i < count; i++)
                {
                    float a = (start + i * 360f / count) * Mathf.Deg2Rad;
                    points.Add(centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius);
                }
                break;
            }
            case Formation.Line:
            {
                Vector3 right = CameraRight();
                for (int i = 0; i < count; i++)
                {
                    float t = count == 1 ? 0.5f : i / (float)(count - 1);
                    points.Add(centre + right * Mathf.Lerp(-radius, radius, t));
                }
                break;
            }
            default:   // Cluster: random inside the circle, keeping minSpacing (best effort)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector3 best = centre;
                    float bestGap = -1f;
                    for (int tries = 0; tries < 30; tries++)
                    {
                        Vector2 r = Random.insideUnitCircle * radius;
                        Vector3 p = centre + new Vector3(r.x, 0f, r.y);
                        float gap = float.MaxValue;
                        foreach (Vector3 q in points) gap = Mathf.Min(gap, Vector3.Distance(p, q));
                        if (gap > bestGap) { best = p; bestGap = gap; }
                        if (gap >= minSpacing) break;
                    }
                    points.Add(best);
                }
                break;
            }
        }
        return points;
    }

    private Quaternion FacingFor(Vector3 pos, Vector3 centre, Camera cam)
    {
        Vector3 dir;
        switch (facing)
        {
            case Facing.Centre: dir = centre - pos; break;
            case Facing.Camera: dir = cam != null ? cam.transform.position - pos : Vector3.forward; break;
            default: return Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
    }

    private static string NextGroupName()
    {
        int n = 1;
        while (GameObject.Find("Encounter_" + n) != null) n++;
        return "Encounter_" + n;
    }
}
