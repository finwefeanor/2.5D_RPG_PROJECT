using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Tools -> RPG -> Clip Muscle Edit
// Pick a ClipMusclePreset (a recipe: source clip + muscle edits + output name + loop + attack
// events). The window copies the source Humanoid clip, changes its muscle curves
// (value * scale + offset), previews the result live on a skeleton in the Scene view, and
// saves it as a standalone .anim.
// - Loop / root-motion settings are copied from the source FBX's import settings.
// - Saving over an existing .anim keeps its GUID, so controllers using it stay linked.
// - The preview uses AnimationMode: nothing in the scene is changed, the pose snaps back
//   on Stop Preview, when the window closes, or when Play mode starts.
public class ClipMuscleEditWindow : EditorWindow
{
    private const string AttackSound = "PlayAttackSound";
    private const string AttackDamage = "DealAttackDamage";

    [SerializeField] private ClipMusclePreset preset;
    [SerializeField] private GameObject previewTarget;
    [SerializeField] private string outputFolder = "Assets/Animators/Zombie";

    private float previewTime;            // seconds into the clip
    private bool playing;
    private double lastTick;
    private AnimationClip previewClip;    // in-memory copy, rebuilt when anything changes
    private bool dirty = true;
    private SerializedObject presetObject;
    private Vector2 scroll;
    private Vector3 previewStartPos;      // where the character stood before the preview began
    private Quaternion previewStartRot;
    private bool resetRequested;          // buttons that change the asset directly run after Apply
    private bool zeroRequested;

    private static string[] muscleNames;

    private AnimationClip Source => preset != null ? preset.sourceClip : null;

    [MenuItem("Tools/RPG/Clip Muscle Edit")]
    private static void Open() => GetWindow<ClipMuscleEditWindow>("Clip Muscle Edit");

    // Body / arm / leg / head muscles. Fingers are left out (KayKit hands have none).
    private static string[] MuscleNames
    {
        get
        {
            if (muscleNames == null)
                muscleNames = HumanTrait.MuscleName.Where(n => !IsFinger(n)).ToArray();
            return muscleNames;
        }
    }

    private static bool IsFinger(string n) =>
        n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") ||
        n.Contains("Ring") || n.Contains("Little");

    private void OnEnable()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Undo.undoRedoPerformed += OnUndoRedo;
        dirty = true;
    }

    private void OnDisable()
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        Undo.undoRedoPerformed -= OnUndoRedo;
        StopPreview();
        if (previewClip != null) DestroyImmediate(previewClip);
    }

    private void OnUndoRedo()
    {
        dirty = true;
        Repaint();
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) StopPreview();
    }

    // ---------------------------------------------------------------- GUI

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            EditorGUILayout.HelpBox("Preview works in Edit mode only.", MessageType.Info);

        DrawPresetField();
        if (preset != null)
        {
            if (presetObject == null || presetObject.targetObject != preset)
                presetObject = new SerializedObject(preset);
            presetObject.Update();

            DrawRecipe();
            EditorGUILayout.Space();
            DrawPreviewTarget();
            EditorGUILayout.Space();
            DrawMuscleEdits();
            EditorGUILayout.Space();
            DrawAttackEvents();

            if (presetObject.ApplyModifiedProperties()) dirty = true;   // also records Undo
            ApplyDirectRequests();

            EditorGUILayout.Space();
            DrawTimeline();
            EditorGUILayout.Space();
            DrawSave();
        }

        EditorGUILayout.EndScrollView();

        if (dirty && Source != null)
        {
            dirty = false;
            if (previewClip == null)
                previewClip = new AnimationClip { name = "MusclePreview", hideFlags = HideFlags.HideAndDontSave };
            FillClip(previewClip);
            previewTime = Mathf.Clamp(previewTime, 0f, previewClip.length);
            Sample();
        }
    }

    private void DrawPresetField()
    {
        EditorGUILayout.LabelField("Preset (recipe)", EditorStyles.boldLabel);
        ClipMusclePreset newPreset = (ClipMusclePreset)EditorGUILayout.ObjectField(
            new GUIContent("Preset", "One preset per generated clip, e.g. ZombieMuscles_Walk. " +
                                     "Create one with Create -> RPG -> Clip Muscle Preset."),
            preset, typeof(ClipMusclePreset), false);
        if (newPreset != preset)
        {
            preset = newPreset;
            presetObject = null;
            previewTime = 0f;
            dirty = true;
        }
        if (preset == null)
            EditorGUILayout.HelpBox("Pick a preset, e.g. Assets/Animators/Zombie/ZombieMuscles_Walk.", MessageType.Info);
    }

    private void DrawRecipe()
    {
        EditorGUILayout.PropertyField(presetObject.FindProperty("sourceClip"),
            new GUIContent("Source clip", "The ORIGINAL clip, e.g. Skeletons_Walking inside its FBX."));
        EditorGUILayout.PropertyField(presetObject.FindProperty("outputName"), new GUIContent("Output name"));
        EditorGUILayout.PropertyField(presetObject.FindProperty("loop"), new GUIContent("Loop"));

        AnimationClip src = Source;
        if (src != null && !src.isHumanMotion)
            EditorGUILayout.HelpBox("This clip is not Humanoid - it has no muscle curves to edit.", MessageType.Warning);
        if (src != null && AssetDatabase.GetAssetPath(src).EndsWith(".anim"))
            EditorGUILayout.HelpBox("The source is a standalone .anim. If it was made with this tool, its muscle " +
                                    "edits get applied a second time - use the original FBX clip.", MessageType.Warning);
        if (src != null)
        {
            AnimationClipSettings s = SourceSettings(src);
            EditorGUILayout.LabelField("Source", Mathf.RoundToInt(src.length * src.frameRate) + " frames, loop " +
                                       (s.loopTime ? "on" : "off") + ", root locked: rot " + YesNo(s.loopBlendOrientation) +
                                       " / Y " + YesNo(s.loopBlendPositionY) + " / XZ " + YesNo(s.loopBlendPositionXZ),
                                       EditorStyles.miniLabel);
        }
    }

    private static string YesNo(bool b) => b ? "yes" : "no";

    private void DrawPreviewTarget()
    {
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        GameObject newTarget = (GameObject)EditorGUILayout.ObjectField(
            new GUIContent("Preview on", "Any Humanoid character in the open scene, e.g. a skeleton model."),
            previewTarget, typeof(GameObject), true);
        if (GUILayout.Button("Use Selection", GUILayout.Width(100)) && Selection.activeGameObject != null)
            newTarget = Selection.activeGameObject;
        if (newTarget != previewTarget)
        {
            StopPreview();               // put the old target back first
            previewTarget = newTarget;
            dirty = true;
        }
        EditorGUILayout.EndHorizontal();

        if (previewTarget != null && TargetAnimator() == null)
            EditorGUILayout.HelpBox("No Humanoid Animator on this object or its children.", MessageType.Warning);
    }

    private void DrawMuscleEdits()
    {
        EditorGUILayout.LabelField("Muscle edits  (value * scale + offset)", EditorStyles.boldLabel);

        SerializedProperty edits = presetObject.FindProperty("edits");
        string[] names = MuscleNames;
        int removeAt = -1;

        for (int i = 0; i < edits.arraySize; i++)
        {
            SerializedProperty edit = edits.GetArrayElementAtIndex(i);
            SerializedProperty muscle = edit.FindPropertyRelative("muscle");
            SerializedProperty bothSides = edit.FindPropertyRelative("bothSides");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            int index = System.Array.IndexOf(names, muscle.stringValue);
            int picked = EditorGUILayout.Popup(index, names);
            if (picked != index && picked >= 0) muscle.stringValue = names[picked];
            bothSides.boolValue = EditorGUILayout.ToggleLeft(
                new GUIContent("Both sides", "Also apply to the Left / Right counterpart."),
                bothSides.boolValue, GUILayout.Width(85));
            if (GUILayout.Button("X", GUILayout.Width(22))) removeAt = i;
            EditorGUILayout.EndHorizontal();
            if (index < 0)
                EditorGUILayout.HelpBox("Unknown muscle '" + muscle.stringValue + "' - pick one above.", MessageType.Warning);

            EditorGUILayout.Slider(edit.FindPropertyRelative("offset"), -1.5f, 1.5f, "Offset");
            EditorGUILayout.Slider(edit.FindPropertyRelative("scale"), 0f, 3f, "Scale");
            EditorGUILayout.EndVertical();
        }

        if (removeAt >= 0) edits.DeleteArrayElementAtIndex(removeAt);

        if (GUILayout.Button("Add muscle"))
        {
            edits.arraySize++;
            SerializedProperty added = edits.GetArrayElementAtIndex(edits.arraySize - 1);
            added.FindPropertyRelative("offset").floatValue = 0f;
            added.FindPropertyRelative("scale").floatValue = 1f;
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent("Reset to defaults", "The zombie baseline from ClipMusclePreset.ResetEdits().")))
            resetRequested = true;
        if (GUILayout.Button(new GUIContent("Zero all", "Offset 0 / scale 1 on every row = the original clip.")))
            zeroRequested = true;
        EditorGUILayout.EndHorizontal();
    }

    // These change the asset directly, so they run AFTER the SerializedObject is applied
    // (otherwise ApplyModifiedProperties would write the old slider values back over them).
    private void ApplyDirectRequests()
    {
        if (!resetRequested && !zeroRequested) return;

        Undo.RecordObject(preset, resetRequested ? "Reset Muscle Preset" : "Zero Muscle Preset");
        if (resetRequested)
        {
            preset.ResetEdits();
        }
        else
        {
            foreach (ClipMusclePreset.MuscleEdit e in preset.edits)
            {
                e.offset = 0f;
                e.scale = 1f;
            }
        }
        resetRequested = false;
        zeroRequested = false;
        EditorUtility.SetDirty(preset);
        presetObject.Update();
        dirty = true;
    }

    private void DrawAttackEvents()
    {
        EditorGUILayout.LabelField("Attack events", EditorStyles.boldLabel);
        AnimationClip src = Source;
        string current = src == null ? "-" : string.Join(", ",
            AnimationUtility.GetAnimationEvents(src)
                .Select(e => e.functionName + " @ " + (e.time / Mathf.Max(0.01f, src.length)).ToString("F2")));
        EditorGUILayout.LabelField("Source events (copied)", string.IsNullOrEmpty(current) ? "none" : current);

        SerializedProperty write = presetObject.FindProperty("writeAttackEvents");
        EditorGUILayout.PropertyField(write, new GUIContent("Write attack events",
            "Replace PlayAttackSound + DealAttackDamage with one pair at the contact time."));
        if (write.boolValue)
        {
            SerializedProperty contact = presetObject.FindProperty("contactTime");
            EditorGUILayout.PropertyField(contact, new GUIContent("Contact (normalized)"));
            if (src != null && GUILayout.Button("Contact = current preview time"))
                contact.floatValue = Mathf.Clamp01(previewTime / Mathf.Max(0.01f, src.length));
        }
    }

    private void DrawTimeline()
    {
        AnimationClip src = Source;
        if (src == null) return;
        float length = Mathf.Max(0.01f, src.length);
        int frames = Mathf.Max(1, Mathf.RoundToInt(length * src.frameRate));

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(playing ? "Pause" : "Play", GUILayout.Width(60)))
        {
            playing = !playing;
            lastTick = EditorApplication.timeSinceStartup;
        }
        EditorGUI.BeginChangeCheck();
        previewTime = EditorGUILayout.Slider(previewTime, 0f, length);
        if (EditorGUI.EndChangeCheck())
        {
            playing = false;
            Sample();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField("Frame", Mathf.RoundToInt(previewTime / length * frames) + " / " + frames +
                                   "   (normalized " + (previewTime / length).ToString("F2") + ")");

        if (GUILayout.Button("Stop Preview (restore the pose)")) StopPreview();
    }

    private void DrawSave()
    {
        EditorGUILayout.LabelField("Save", EditorStyles.boldLabel);
        outputFolder = EditorGUILayout.TextField("Folder", outputFolder);

        string outputName = preset.outputName;
        string path = OutputPath();
        bool exists = AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null;
        string sourcePath = Source != null ? AssetDatabase.GetAssetPath(Source) : "";
        bool overwritesSource = sourcePath == path;

        if (string.IsNullOrEmpty(outputName))
            EditorGUILayout.HelpBox("Set the Output name in the recipe.", MessageType.Info);
        if (overwritesSource)
            EditorGUILayout.HelpBox("The source clip IS the output clip. Pick the original clip " +
                                    "(e.g. Skeletons_Walking inside its FBX) as the source.", MessageType.Error);

        GUI.enabled = Source != null && !string.IsNullOrEmpty(outputName) &&
                      outputFolder.StartsWith("Assets") && !overwritesSource;
        if (GUILayout.Button(exists ? "Save (overwrite " + outputName + ".anim)" : "Save as " + outputName + ".anim"))
            Save();
        GUI.enabled = true;
    }

    // ---------------------------------------------------------------- preview

    private Animator TargetAnimator()
    {
        if (previewTarget == null) return null;
        Animator anim = previewTarget.GetComponentInChildren<Animator>();
        return anim != null && anim.isHuman ? anim : null;
    }

    private void Sample()
    {
        Animator anim = TargetAnimator();
        if (anim == null || previewClip == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        Transform t = anim.transform;
        if (!AnimationMode.InAnimationMode())
        {
            // Remember where the character stands BEFORE the first sample moves it.
            previewStartPos = t.position;
            previewStartRot = t.rotation;
            AnimationMode.StartAnimationMode();
        }

        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(anim.gameObject, previewClip, previewTime);
        AnimationMode.EndSampling();

        // Humanoid clips carry the root position / rotation in clip space (around the world
        // origin), and sampling writes it straight onto the transform. Re-base it on where the
        // character stood. AnimationMode already recorded the transform, so Stop Preview
        // still restores the original values.
        Vector3 rootPos = t.position;
        Quaternion rootRot = t.rotation;
        t.SetPositionAndRotation(previewStartPos + previewStartRot * rootPos, previewStartRot * rootRot);

        SceneView.RepaintAll();
    }

    private void StopPreview()
    {
        playing = false;
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        SceneView.RepaintAll();
    }

    private void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - lastTick);
        lastTick = now;
        if (!playing || previewClip == null) return;

        float length = Mathf.Max(0.01f, previewClip.length);
        previewTime = (previewTime + dt) % length;   // loop
        Sample();
        Repaint();
    }

    // ---------------------------------------------------------------- clip building

    // Loop / root-motion settings. For a clip inside an FBX they live in the FBX import
    // settings (ModelImporterClipAnimation), not in the clip, so read them from there.
    private static AnimationClipSettings SourceSettings(AnimationClip src)
    {
        AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(src);
        ModelImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(src)) as ModelImporter;
        if (importer == null) return s;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        ModelImporterClipAnimation c = clips.FirstOrDefault(x => x.name == src.name);
        if (c == null) return s;

        s.loopTime = c.loopTime;
        s.loopBlend = c.loopPose;
        s.loopBlendOrientation = c.lockRootRotation;
        s.loopBlendPositionY = c.lockRootHeightY;
        s.loopBlendPositionXZ = c.lockRootPositionXZ;
        s.keepOriginalOrientation = c.keepOriginalOrientation;
        s.keepOriginalPositionY = c.keepOriginalPositionY;
        s.keepOriginalPositionXZ = c.keepOriginalPositionXZ;
        s.heightFromFeet = c.heightFromFeet;
        s.mirror = c.mirror;
        s.cycleOffset = c.cycleOffset;
        s.orientationOffsetY = c.rotationOffset;
        s.level = c.heightOffset;
        return s;
    }

    // Writes source curves + muscle edits + settings + events into clip (replacing its content).
    private void FillClip(AnimationClip clip)
    {
        AnimationClip src = Source;

        // Read EVERYTHING from the source first: if source and target were the same clip,
        // clearing first would wipe the data we are about to read.
        float length = Mathf.Max(0.01f, src.length);
        float frameRate = src.frameRate;
        List<EditorCurveBinding> bindings = AnimationUtility.GetCurveBindings(src).ToList();
        List<AnimationCurve> curves = bindings.Select(b => AnimationUtility.GetEditorCurve(src, b)).ToList();
        AnimationClipSettings settings = SourceSettings(src);
        List<AnimationEvent> events = AnimationUtility.GetAnimationEvents(src).ToList();

        // Now remove whatever the target had (null curve = remove).
        EditorCurveBinding[] old = AnimationUtility.GetCurveBindings(clip);
        if (old.Length > 0) AnimationUtility.SetEditorCurves(clip, old, new AnimationCurve[old.Length]);

        foreach (ClipMusclePreset.MuscleEdit edit in preset.edits)
        {
            if (edit == null || string.IsNullOrEmpty(edit.muscle)) continue;
            ApplyEdit(edit.muscle, edit, bindings, curves, length);
            string other = Counterpart(edit.muscle);
            if (edit.bothSides && other != null) ApplyEdit(other, edit, bindings, curves, length);
        }

        clip.frameRate = frameRate;
        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());

        settings.startTime = 0f;
        settings.stopTime = length;
        if (preset.loop == ClipMusclePreset.LoopMode.Loop) settings.loopTime = true;
        else if (preset.loop == ClipMusclePreset.LoopMode.NoLoop) settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (preset.writeAttackEvents)
        {
            events.RemoveAll(e => e.functionName == AttackSound || e.functionName == AttackDamage);
            float t = Mathf.Clamp01(preset.contactTime) * length;   // AnimationClip events are in seconds
            events.Add(new AnimationEvent { functionName = AttackSound, time = t });
            events.Add(new AnimationEvent { functionName = AttackDamage, time = t });
        }
        AnimationUtility.SetAnimationEvents(clip, events.OrderBy(e => e.time).ToArray());
    }

    private static void ApplyEdit(string muscle, ClipMusclePreset.MuscleEdit edit,
                                  List<EditorCurveBinding> bindings, List<AnimationCurve> curves, float length)
    {
        int i = bindings.FindIndex(b => b.type == typeof(Animator) && b.path == "" && b.propertyName == muscle);
        if (i < 0)
        {
            // Not animated in the source: the muscle rests at 0, so the result is a flat offset.
            bindings.Add(EditorCurveBinding.FloatCurve("", typeof(Animator), muscle));
            curves.Add(AnimationCurve.Constant(0f, length, edit.offset));
            return;
        }

        AnimationCurve src = curves[i];
        Keyframe[] keys = src.keys;
        for (int k = 0; k < keys.Length; k++)
        {
            Keyframe key = keys[k];
            key.value = key.value * edit.scale + edit.offset;
            key.inTangent *= edit.scale;     // the offset moves the curve, the scale also steepens it
            key.outTangent *= edit.scale;
            keys[k] = key;
        }
        curves[i] = new AnimationCurve(keys) { preWrapMode = src.preWrapMode, postWrapMode = src.postWrapMode };
    }

    // "Left Arm Front-Back" <-> "Right Arm Front-Back"; null for centre muscles (spine, head...).
    private static string Counterpart(string muscle)
    {
        if (muscle.StartsWith("Left ")) return "Right " + muscle.Substring(5);
        if (muscle.StartsWith("Right ")) return "Left " + muscle.Substring(6);
        return null;
    }

    // ---------------------------------------------------------------- saving

    private string OutputPath() => outputFolder.TrimEnd('/') + "/" + preset.outputName + ".anim";

    private void Save()
    {
        EnsureFolder(outputFolder.TrimEnd('/'));
        string path = OutputPath();

        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
        {
            FillClip(existing);              // same asset, same GUID - controllers stay linked
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AnimationClip clip = new AnimationClip { name = preset.outputName };
            FillClip(clip);
            AssetDatabase.CreateAsset(clip, path);
        }

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<AnimationClip>(path));
        Debug.Log("Clip Muscle Edit: saved " + path + " from " + Source.name + " (" + preset.name + ")");
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
