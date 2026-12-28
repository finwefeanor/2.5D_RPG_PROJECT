// ============================================================
//  FrozenLook.cs  -  Assets/Scripts/
//  Added to an enemy by CombatFeedback when a hit freezes it.
//  Nothing to place in the editor.
//
//  Visual only - Enemy decides how long it is frozen (IsFrozen),
//  this shows it:
//    - an ice coat climbs over the body: one EXTRA material
//      (RPG/Frost Coat) on the enemy's renderers, taken off again
//      at the end, so the enemy's own materials stay untouched
//    - spikes grow around the feet
//    - just before the end the ice cracks, then it bursts
//      (also when the enemy dies frozen)
//  The held pose is CombatFeedback's job (animator speed).
//  Materials and burst effect: HitFeedbackDefinition.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class FrozenLook : MonoBehaviour
{
    private const float CoverTime = 0.22f;   // seconds from the feet to the head
    private const float CrackTime = 0.4f;    // the cracks light up this long before the end
    private const int FootSpikes = 7;

    private static readonly int CoverId = Shader.PropertyToID("_Cover");
    private static readonly int CrackId = Shader.PropertyToID("_Crack");
    private static readonly int FeetId = Shader.PropertyToID("_FeetY");
    private static readonly int HeightId = Shader.PropertyToID("_BodyHeight");
    private static readonly int GrowId = Shader.PropertyToID("_Grow");

    private struct Coated
    {
        public Renderer renderer;
        public Material[] before;
    }

    private Enemy enemy;
    private HitFeedbackDefinition look;
    private readonly List<Coated> coated = new List<Coated>();
    private Material coat;          // own copy: every enemy has its own cover / crack
    private Material spikeMaterial;
    private Mesh spikeMesh;
    private GameObject spikes;
    private float startedAt;
    private bool showing;

    // A second freeze while frozen just goes on: Enemy.IsFrozen lasts longer.
    public static void Show(Enemy enemy, HitFeedbackDefinition look)
    {
        if (enemy == null || look == null) return;
        FrozenLook frozen = enemy.GetComponent<FrozenLook>();
        if (frozen == null) frozen = enemy.gameObject.AddComponent<FrozenLook>();
        if (!frozen.showing) frozen.Begin(enemy, look);
    }

    private void Begin(Enemy enemy, HitFeedbackDefinition look)
    {
        this.enemy = enemy;
        this.look = look;
        this.startedAt = Time.time;
        this.showing = true;
        this.enabled = true;

        if (look.frostCoat != null) PutOnCoat();
        if (look.iceSpikes != null) GrowSpikes();
        Refresh();
    }

    private float Height => enemy.BodyHeight > 0f ? enemy.BodyHeight : 2f;

    // Body + weapon. Particles (stun stars) and UI are left alone.
    private void PutOnCoat()
    {
        coat = new Material(look.frostCoat);
        coat.SetFloat(HeightId, Height);

        foreach (Renderer r in enemy.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
            Material[] before = r.sharedMaterials;
            if (before.Length == 0) continue;

            // One material more than the mesh has parts = the mesh is drawn once more with it.
            Material[] withCoat = new Material[before.Length + 1];
            before.CopyTo(withCoat, 0);
            withCoat[before.Length] = coat;
            r.sharedMaterials = withCoat;
            coated.Add(new Coated { renderer = r, before = before });
        }
    }

    // Not a child: the enemy's scale and pose don't bend the ice. Refresh keeps it at the feet.
    private void GrowSpikes()
    {
        float radius = Mathf.Max(0.25f, enemy.BodyRadius);
        IceMesh ice = new IceMesh();
        for (int i = 0; i < FootSpikes; i++)
        {
            float angle = (i + Random.Range(-0.3f, 0.3f)) / FootSpikes * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float length = Height * Random.Range(0.18f, 0.4f);
            ice.AddSpike(outward * (radius * Random.Range(0.6f, 0.9f)), Vector3.up + outward * Random.Range(0.3f, 0.7f),
                         length, length * 0.2f, Random.Range(0f, 0.6f));
        }
        spikeMesh = ice.Build("FrozenFeet");
        spikeMaterial = new Material(look.iceSpikes);

        spikes = new GameObject("FrozenFeet", typeof(MeshFilter), typeof(MeshRenderer));
        spikes.GetComponent<MeshFilter>().sharedMesh = spikeMesh;
        MeshRenderer r = spikes.GetComponent<MeshRenderer>();
        r.sharedMaterial = spikeMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // After Enemy.Update: a frozen enemy can still slide (knockback).
    void LateUpdate()
    {
        if (!showing) return;
        if (enemy == null || !enemy.IsFrozen) Burst();
        else Refresh();
    }

    private void Refresh()
    {
        float cover = Mathf.Clamp01((Time.time - startedAt) / CoverTime);
        if (coat != null)
        {
            coat.SetFloat(CoverId, cover);
            coat.SetFloat(FeetId, enemy.transform.position.y);
            coat.SetFloat(CrackId, 1f - Mathf.Clamp01((enemy.FrozenUntil - Time.time) / CrackTime));
        }
        if (spikes != null)
        {
            spikes.transform.position = enemy.transform.position;
            spikeMaterial.SetFloat(GrowId, cover);
        }
    }

    private void Burst()
    {
        if (enemy != null && look != null && look.thawVfx != null)
        {
            GameObject burst = Instantiate(look.thawVfx, enemy.transform.position + Vector3.up * (Height * 0.5f),
                                           Quaternion.identity);
            Destroy(burst, 2f);
        }
        TakeOff();
        enabled = false;   // stays on the enemy for the next freeze
    }

    private void TakeOff()
    {
        showing = false;
        foreach (Coated c in coated)
            if (c.renderer != null) c.renderer.sharedMaterials = c.before;
        coated.Clear();

        if (spikes != null) Destroy(spikes);
        if (spikeMesh != null) Destroy(spikeMesh);
        if (spikeMaterial != null) Destroy(spikeMaterial);
        if (coat != null) Destroy(coat);
    }

    void OnDestroy()
    {
        if (showing) TakeOff();
    }
}
