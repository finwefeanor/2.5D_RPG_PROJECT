using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// RPG Scene Builder -> Generate Item Icons
// Renders an icon for every ItemData and assigns it to ItemData.icon, so the inventory and the
// shop show pictures instead of colour squares. Safe to run again (overwrites the PNGs, same GUIDs).
//  - Weapons / shields: the item's equipPrefab, seen face-on (the camera looks along the model's
//    thinnest axis, long axis up).
//  - Head / chest pieces (no equipPrefab): the piece on the first allowed class's visual prefab
//    (CharacterVisual.headPiece / chestPiece), front three-quarter view.
//  - A non-white outfitColor tints the icon (Ice_Staff = a blue staff).
// Transparent background: each icon is rendered twice, on black and on white, and the alpha is
// taken from the difference - works the same in any render pipeline.
// Output: Assets/Icons/Items/<item asset name>.png, imported as Sprite.
public static class ItemIconGenerator
{
    private const string Folder = "Assets/Icons/Items";
    private const int Size = 256;

    [MenuItem("RPG Scene Builder/Generate Item Icons", false, 24)]
    private static void GenerateAll()
    {
        EnsureFolder(Folder);
        int made = 0, skipped = 0;

        PreviewRenderUtility pru = new PreviewRenderUtility();
        try
        {
            SetupStage(pru);
            foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
            {
                ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null) continue;
                if (MakeIcon(pru, item)) made++;
                else skipped++;
            }
        }
        finally
        {
            pru.Cleanup();
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Generate Item Icons: " + made + " icons in " + Folder +
                  (skipped > 0 ? ", " + skipped + " items skipped (no model to render - see warnings)" : ""));
    }

    private static void SetupStage(PreviewRenderUtility pru)
    {
        Camera cam = pru.camera;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 100f;

        pru.lights[0].intensity = 1.3f;
        pru.lights[0].transform.rotation = Quaternion.Euler(35f, 30f, 0f);
        pru.lights[1].intensity = 0.7f;
        pru.lights[1].transform.rotation = Quaternion.Euler(330f, 210f, 0f);
        pru.ambientColor = new Color(0.4f, 0.4f, 0.42f, 1f);
    }

    // -- One item -------------------------------------------------------

    private static bool MakeIcon(PreviewRenderUtility pru, ItemData item)
    {
        GameObject instance = null;
        try
        {
            List<Renderer> renderers;
            Vector3 viewDir, up;
            instance = BuildSubject(item, out renderers, out viewDir, out up);
            if (instance == null || renderers.Count == 0)
            {
                Debug.LogWarning("Generate Item Icons: nothing to render for " + item.name +
                                 " (no equipPrefab, and no head / chest piece on its class visual).", item);
                return false;
            }
            pru.AddSingleGO(instance);

            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            FrameCamera(pru.camera, b, viewDir, up);

            Texture2D onBlack = Shoot(pru, Color.black);
            Texture2D onWhite = Shoot(pru, Color.white);
            Texture2D icon = Matte(onBlack, onWhite, item.outfitColor);
            Object.DestroyImmediate(onBlack);
            Object.DestroyImmediate(onWhite);

            string path = Folder + "/" + item.name + ".png";
            File.WriteAllBytes(path, icon.EncodeToPNG());
            Object.DestroyImmediate(icon);
            ImportAsSprite(path);

            item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            EditorUtility.SetDirty(item);
            return true;
        }
        finally
        {
            if (instance != null) Object.DestroyImmediate(instance);
        }
    }

    // The object to photograph, which renderers count, and the camera direction.
    private static GameObject BuildSubject(ItemData item, out List<Renderer> renderers, out Vector3 viewDir, out Vector3 up)
    {
        renderers = new List<Renderer>();
        viewDir = Vector3.forward;
        up = Vector3.up;

        if (item.equipPrefab != null)
        {
            GameObject go = Object.Instantiate(item.equipPrefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
            renderers.RemoveAll(r => r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer);
            if (renderers.Count == 0) return go;

            // Face-on: look along the thinnest axis, keep the longest axis up.
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            Vector3 e = b.extents;
            Vector3 thin = e.x <= e.y && e.x <= e.z ? Vector3.right : (e.y <= e.z ? Vector3.up : Vector3.forward);
            Vector3 longest = e.x >= e.y && e.x >= e.z ? Vector3.right : (e.y >= e.z ? Vector3.up : Vector3.forward);
            Vector3 third = Vector3.Cross(thin, longest);
            viewDir = (-thin + 0.25f * third + 0.15f * longest).normalized;   // a little turned, a little from above
            up = longest;
            return go;
        }

        if (item.slot != EquipSlot.Head && item.slot != EquipSlot.Chest) return null;
        if (item.allowedClasses == null || item.allowedClasses.Length == 0 ||
            item.allowedClasses[0] == null || item.allowedClasses[0].visualPrefab == null) return null;

        GameObject body = Object.Instantiate(item.allowedClasses[0].visualPrefab.gameObject);
        body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        CharacterVisual visual = body.GetComponent<CharacterVisual>();
        GameObject piece = visual == null ? null : (item.slot == EquipSlot.Head ? visual.headPiece : visual.chestPiece);
        if (piece == null) return body;

        // Show only the piece.
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        for (Transform t = piece.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            renderers.Add(r);
        }
        viewDir = new Vector3(-0.35f, -0.3f, -1f).normalized;   // the model faces +Z: look at its front
        up = Vector3.up;
        return body;
    }

    private static void FrameCamera(Camera cam, Bounds b, Vector3 viewDir, Vector3 up)
    {
        float reach = b.extents.magnitude;
        cam.transform.position = b.center - viewDir * (reach * 4f + 1f);
        cam.transform.rotation = Quaternion.LookRotation(viewDir, up);

        float half = 0.01f;
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 local = cam.transform.InverseTransformPoint(corner) - cam.transform.InverseTransformPoint(c);
            half = Mathf.Max(half, Mathf.Abs(local.x), Mathf.Abs(local.y));
        }
        cam.orthographicSize = half * 1.12f;
        cam.farClipPlane = reach * 10f + 10f;
    }

    private static Texture2D Shoot(PreviewRenderUtility pru, Color background)
    {
        pru.camera.backgroundColor = background;
        pru.BeginStaticPreview(new Rect(0f, 0f, Size, Size));
        pru.Render(true);   // true = use the active render pipeline (URP materials)
        return pru.EndStaticPreview();
    }

    // alpha = 1 - (white - black); colour = black / alpha. Then the optional tint.
    private static Texture2D Matte(Texture2D onBlack, Texture2D onWhite, Color tint)
    {
        int w = Mathf.Min(onBlack.width, onWhite.width), h = Mathf.Min(onBlack.height, onWhite.height);
        Color[] bk = onBlack.GetPixels(0, 0, w, h);
        Color[] wt = onWhite.GetPixels(0, 0, w, h);
        Color[] outPx = new Color[w * h];
        bool tinted = tint != Color.white;

        for (int i = 0; i < outPx.Length; i++)
        {
            float diff = ((wt[i].r - bk[i].r) + (wt[i].g - bk[i].g) + (wt[i].b - bk[i].b)) / 3f;
            float a = Mathf.Clamp01(1f - diff);
            if (a < 0.004f) { outPx[i] = new Color(0f, 0f, 0f, 0f); continue; }
            Color col = new Color(Mathf.Clamp01(bk[i].r / a), Mathf.Clamp01(bk[i].g / a), Mathf.Clamp01(bk[i].b / a), a);
            if (tinted) col = new Color(col.r * tint.r, col.g * tint.g, col.b * tint.b, a);
            outPx[i] = col;
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(outPx);
        tex.Apply();
        return tex;
    }

    private static void ImportAsSprite(string path)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.maxTextureSize = Size * 2;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
