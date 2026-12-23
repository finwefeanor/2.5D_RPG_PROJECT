using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// RPG Scene Builder -> Build Combat VFX
// One click, safe to run again. Builds the particle prefabs of the VFX pass and puts them on
// the ability / dash / feedback assets (Unity writes the prefabs, no hand-written YAML):
//   Blink      VFX_Blink_Out / _In       -> Blink_Mage
//   Slashes    VFX_Slash_Arc / _Stab     -> Attack_1H_*
//   Dust       VFX_LandingDust, _DashDust, _SummonDust -> Skill_Leap*, Dash_*, Ranged_Magic_Summon
//   Fire / ice VFX_FireCast, _FireImpact, _IceCast, _IceImpact -> staff attacks, HitFeedback,
//              plus embers + smoke on VFX_Fireball and crystals + mist on VFX_Iceball
//   Stun       VFX_StunStars             -> HitFeedback_Default
// Running it again rebuilds these prefabs: tweak a look HERE (or duplicate the prefab first).
public static class VfxBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/VFX/";
    private const string TextureFolder = "Assets/Textures/VFX/";
    private const string MaterialFolder = "Assets/Materials/Vfx";
    private const string AbilityFolder = "Assets/Data_Abilities/";
    private const string BaseMaterial = "Assets/Materials/Vfx_Spark_Mat.mat";

    private static Material glow, ring, beam, star, shard, smoke, slash;

    private static readonly Color Violet = new Color(0.55f, 0.3f, 1f, 1f);
    private static readonly Color PaleBlue = new Color(0.65f, 0.85f, 1f, 1f);
    private static readonly Color FireYellow = new Color(1f, 0.8f, 0.3f, 1f);
    private static readonly Color FireRed = new Color(1f, 0.3f, 0.05f, 1f);
    private static readonly Color IceWhite = new Color(0.85f, 0.97f, 1f, 1f);
    private static readonly Color IceBlue = new Color(0.3f, 0.7f, 1f, 1f);
    private static readonly Color DustLight = new Color(0.72f, 0.64f, 0.5f, 0.55f);
    private static readonly Color DustDark = new Color(0.5f, 0.42f, 0.32f, 0.45f);

    [MenuItem("RPG Scene Builder/Build Combat VFX", false, 31)]
    private static void Run()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial) == null)
        {
            Debug.LogError("VFX builder: missing " + BaseMaterial);
            return;
        }

        PrepareMaterials();

        GameObject blinkOut = Save("VFX_Blink_Out", BlinkOut);
        GameObject blinkIn = Save("VFX_Blink_In", BlinkIn);
        GameObject slashArc = Save("VFX_Slash_Arc", go => Slash(go, SlashVfx.Shape.Arc));
        GameObject slashStab = Save("VFX_Slash_Stab", go => Slash(go, SlashVfx.Shape.Thrust));
        GameObject landing = Save("VFX_LandingDust", LandingDust);
        GameObject dashDust = Save("VFX_DashDust", DashDust);
        GameObject summonDust = Save("VFX_SummonDust", SummonDust);
        GameObject fireCast = Save("VFX_FireCast", go => Cast(go, FireYellow, FireRed));
        GameObject iceCast = Save("VFX_IceCast", go => Cast(go, IceWhite, IceBlue));
        GameObject fireImpact = Save("VFX_FireImpact", FireImpact);
        GameObject iceImpact = Save("VFX_IceImpact", IceImpact);
        GameObject stun = Save("VFX_StunStars", StunStars);

        UpgradeProjectile("VFX_Fireball", fireImpact, FireTrail);
        UpgradeProjectile("VFX_Iceball", iceImpact, IceTrail);

        SetDash("Blink_Mage", blinkOut, blinkIn);
        SetDash("Dash_Barbarian", dashDust, null);
        SetDash("Dash_Rogue", dashDust, null);

        SetAbility("Attack_1H_Slice", slashArc, 0.95f, 0f);
        SetAbility("Attack_1H_SliceDiagonal", slashArc, 0.9f, -35f);
        SetAbility("Attack_1H_BladeChop", slashArc, 0.9f, -75f);
        SetAbility("Attack_1H_Chop", slashArc, 0.9f, -75f);
        SetAbility("Attack_1H_Stab", slashStab, 0.8f, 0f);
        SetAbility("Skill_Leap", landing, 0.08f, 0f);
        SetAbility("Skill_Leap_2", landing, 0.08f, 0f);
        SetAbility("Attack_Staff_Fireball", fireCast, 1f, 0f);
        SetAbility("Attack_Staff_Iceball", iceCast, 1f, 0f);

        AbilityDefinition summon = Load<AbilityDefinition>(AbilityFolder + "Ranged_Magic_Summon.asset");
        if (summon != null)
        {
            summon.summonVfx = summonDust;
            EditorUtility.SetDirty(summon);
        }

        HitFeedbackDefinition feedback = Load<HitFeedbackDefinition>("Assets/Data_Feedback/HitFeedback_Default.asset");
        if (feedback != null)
        {
            feedback.fireSpark = fireImpact;
            feedback.iceSpark = iceImpact;
            feedback.stunVfx = stun;
            EditorUtility.SetDirty(feedback);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("VFX builder: done - 12 prefabs built, fireball / iceball upgraded, assets wired.");
    }

    // Only the Rogue's Shadow Step: leaves every other prefab (and your tweaks) alone.
    [MenuItem("RPG Scene Builder/Build Shadow Step VFX", false, 32)]
    private static void BuildShadowStep()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial) == null)
        {
            Debug.LogError("VFX builder: missing " + BaseMaterial);
            return;
        }

        PrepareMaterials();
        GameObject trail = Save("VFX_ShadowTrail", ShadowTrail);
        GameObject stab = Save("VFX_Slash_Shadow", go =>
        {
            Slash(go, SlashVfx.Shape.Thrust);
            SlashVfx slashVfx = go.GetComponent<SlashVfx>();
            slashVfx.edgeColor = new Color(0.85f, 0.8f, 1f, 1f);
            slashVfx.bodyColor = new Color(0.4f, 0.3f, 0.95f, 0.6f);
            slashVfx.length = 1.9f;
        });

        SetAbility("Skill_ShadowStep", stab, 0.8f, 0f);
        AbilityDefinition step = Load<AbilityDefinition>(AbilityFolder + "Skill_ShadowStep.asset");
        if (step != null)
        {
            step.stepVfx = trail.GetComponent<ShadowTrailVfx>();
            EditorUtility.SetDirty(step);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("VFX builder: Shadow Step done - 2 prefabs built, Skill_ShadowStep wired.");
    }

    private static void PrepareMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "VFX");
        glow = MakeMaterial("Vfx_Glow_Add", "T_Vfx_Glow", true);
        ring = MakeMaterial("Vfx_Ring_Add", "T_Vfx_Ring", true);
        beam = MakeMaterial("Vfx_Beam_Add", "T_Vfx_Beam", true);
        star = MakeMaterial("Vfx_Star_Blend", "T_Vfx_Star", false);
        shard = MakeMaterial("Vfx_Shard_Blend", "T_Vfx_Shard", false);
        smoke = MakeMaterial("Vfx_Smoke_Blend", "T_Vfx_Smoke", false);
        slash = MakeMaterial("Vfx_Slash_Add", null, true);
    }

    // -- Effects ---------------------------------------------------------

    // Pale motes that melt into indigo smoke. ShadowTrailVfx places them along the path.
    private static void ShadowTrail(GameObject root)
    {
        ParticleSystem motes = NewSystem(root, "Motes", glow, 0.25f, 0.55f, 0.16f, 0.34f,
                                         new Color(0.82f, 0.8f, 1f, 1f), new Color(0.6f, 0.58f, 0.95f, 0.9f));
        ParticleSystem mist = NewSystem(root, "Smoke", smoke, 0.7f, 1.1f, 0.5f, 0.85f,
                                        new Color(0.3f, 0.28f, 0.52f, 0.5f), new Color(0.13f, 0.12f, 0.27f, 0.55f));
        Grow(mist, 0.6f, 1.5f);
        ParticleSystem.MainModule main = mist.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ShadowTrailVfx trail = root.AddComponent<ShadowTrailVfx>();
        trail.motes = motes;
        trail.smoke = mist;
    }

    // Leaving: everything rushes INTO the spot and is gone.
    private static void BlinkOut(GameObject root)
    {
        Ring(root, "Implode", Violet, 2.8f, 0.2f, 0.22f);
        Beam(root, PaleBlue, 0.22f);

        ParticleSystem motes = Burst(root, "Motes In", glow, 26, 0.18f, 0.28f, 0.1f, 0.22f, PaleBlue, Violet);
        Sphere(motes, 1.3f);
        Speed(motes, -5.5f, -4f);   // negative = toward the centre
        motes.transform.localPosition = Vector3.up * 0.9f;

        Smoke(root, "Void", 5, new Color(0.16f, 0.08f, 0.3f, 0.6f), new Color(0.3f, 0.15f, 0.5f, 0.45f),
              0.35f, 0.8f, 1.3f, 0.35f, 0.9f);
    }

    // Arriving: a ring opens and light falls apart into motes that drift up.
    private static void BlinkIn(GameObject root)
    {
        Ring(root, "Open", Violet, 0.3f, 3f, 0.3f);
        Beam(root, PaleBlue, 0.3f);

        ParticleSystem flash = Burst(root, "Flash", glow, 1, 0.14f, 0.14f, 2.4f, 2.4f, PaleBlue, PaleBlue);
        flash.transform.localPosition = Vector3.up * 0.9f;

        ParticleSystem motes = Burst(root, "Motes Out", glow, 26, 0.35f, 0.65f, 0.08f, 0.2f, PaleBlue, Violet);
        Sphere(motes, 0.35f);
        Speed(motes, 1.5f, 4f);
        Drag(motes, 0.15f);
        Gravity(motes, -0.15f);
        motes.transform.localPosition = Vector3.up * 0.9f;

        Smoke(root, "Void", 4, new Color(0.16f, 0.08f, 0.3f, 0.5f), new Color(0.3f, 0.15f, 0.5f, 0.35f),
              0.4f, 0.8f, 1.4f, 0.5f, 0.5f);
    }

    private static void Slash(GameObject root, SlashVfx.Shape shape)
    {
        root.AddComponent<MeshFilter>();
        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = slash;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        root.AddComponent<SlashVfx>().shape = shape;
    }

    private static void LandingDust(GameObject root)
    {
        Ring(root, "Shockwave", new Color(0.9f, 0.8f, 0.6f, 0.8f), 0.8f, 5.5f, 0.32f);

        ParticleSystem dust = Smoke(root, "Dust", 20, DustLight, DustDark, 0.7f, 0.8f, 1.5f, 0.6f, 0f);
        Circle(dust, 0.6f);
        Speed(dust, 3.5f, 5.5f);
        Drag(dust, 0.2f);

        ParticleSystem clods = Burst(root, "Clods", smoke, 14, 0.4f, 0.7f, 0.12f, 0.25f,
                                     new Color(0.35f, 0.27f, 0.18f, 1f), new Color(0.5f, 0.4f, 0.28f, 1f));
        Cone(clods, 50f, 0.5f);
        Speed(clods, 3f, 6f);
        Gravity(clods, 1.6f);
    }

    // Kicked up behind the feet (the prefab faces the dash direction).
    private static void DashDust(GameObject root)
    {
        ParticleSystem dust = Smoke(root, "Dust", 9, DustLight, DustDark, 0.5f, 0.5f, 1f, 0.3f, 0.15f);
        ParticleSystem.ShapeModule s = dust.shape;
        s.enabled = true;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 28f;
        s.radius = 0.25f;
        s.rotation = new Vector3(-15f, 180f, 0f);   // backwards, a little up
        Speed(dust, 1.5f, 3.5f);
        Drag(dust, 0.18f);
    }

    private static void SummonDust(GameObject root)
    {
        Color green = new Color(0.45f, 1f, 0.55f, 1f);
        Ring(root, "Grave Ring", green, 0.4f, 2.4f, 0.45f);

        ParticleSystem dust = Smoke(root, "Grave Dust", 12, new Color(0.35f, 0.32f, 0.3f, 0.6f),
                                    new Color(0.2f, 0.26f, 0.2f, 0.5f), 0.9f, 0.7f, 1.4f, 0.4f, 0.2f);
        Circle(dust, 0.4f);
        Speed(dust, 0.8f, 2f);
        Drag(dust, 0.12f);

        ParticleSystem souls = Burst(root, "Souls", glow, 16, 0.6f, 1.1f, 0.08f, 0.2f, green,
                                     new Color(0.2f, 0.8f, 0.7f, 1f));
        Circle(souls, 0.5f);
        Speed(souls, 0f, 0.3f);
        Gravity(souls, -0.35f);
    }

    // The flash at the staff's tip.
    private static void Cast(GameObject root, Color bright, Color deep)
    {
        Burst(root, "Flash", glow, 1, 0.14f, 0.14f, 1.3f, 1.3f, bright, bright);
        ParticleSystem sparks = Burst(root, "Sparks", glow, 10, 0.15f, 0.3f, 0.08f, 0.18f, bright, deep);
        Cone(sparks, 35f, 0.1f);   // cones open along +Z = the shot
        Speed(sparks, 2f, 5f);
    }

    // Fire: a ball of flame, embers that fall, dark smoke that stays.
    private static void FireImpact(GameObject root)
    {
        Burst(root, "Flash", glow, 1, 0.12f, 0.12f, 2.4f, 2.4f, FireYellow, FireYellow);

        ParticleSystem flames = Burst(root, "Flames", glow, 14, 0.2f, 0.4f, 0.5f, 1f, FireYellow, FireRed);
        Sphere(flames, 0.2f);
        Speed(flames, 1f, 3f);
        Gravity(flames, -0.3f);

        ParticleSystem embers = Burst(root, "Embers", glow, 18, 0.35f, 0.7f, 0.07f, 0.15f, FireYellow, FireRed);
        Sphere(embers, 0.15f);
        Speed(embers, 3f, 7f);
        Gravity(embers, 1.2f);

        Smoke(root, "Smoke", 4, new Color(0.12f, 0.1f, 0.1f, 0.5f), new Color(0.25f, 0.2f, 0.18f, 0.4f),
              0.8f, 0.7f, 1.2f, 0.2f, 0.1f);
    }

    // Ice: hard shards thrown out, a cold ring, pale mist that sinks.
    private static void IceImpact(GameObject root)
    {
        Burst(root, "Flash", glow, 1, 0.1f, 0.1f, 1.8f, 1.8f, IceWhite, IceWhite);

        ParticleSystem shards = Burst(root, "Shards", shard, 14, 0.35f, 0.6f, 0.22f, 0.42f, IceWhite, IceBlue);
        Sphere(shards, 0.1f);
        Speed(shards, 3.5f, 7f);
        Gravity(shards, 1.8f);
        Spin(shards, 360f);

        ParticleSystem mist = Smoke(root, "Mist", 7, new Color(0.8f, 0.95f, 1f, 0.45f),
                                    new Color(0.5f, 0.8f, 1f, 0.35f), 0.7f, 0.7f, 1.2f, 0.3f, 0f);
        Speed(mist, 0.5f, 1.5f);
        Gravity(mist, 0.06f);
    }

    // Stars circling over the head. Loops until CombatFeedback removes it.
    private static void StunStars(GameObject root)
    {
        ParticleSystem ps = Burst(root, "Stars", star, 4, 30f, 30f, 0.34f, 0.34f,
                                  new Color(1f, 0.9f, 0.3f, 1f), new Color(1f, 0.75f, 0.2f, 1f));
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;   // follow the head
        main.startSpeed = 0f;
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = false;

        ParticleSystem.ShapeModule s = ps.shape;
        s.enabled = true;
        s.shapeType = ParticleSystemShapeType.Circle;
        s.radius = 0.45f;
        s.radiusThickness = 0f;
        s.arcMode = ParticleSystemShapeMultiModeValue.BurstSpread;   // evenly spaced
        s.rotation = new Vector3(90f, 0f, 0f);                       // flat, around Y

        ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.Local;
        v.orbitalY = 6f;
    }

    private static ParticleSystem[] FireTrail(GameObject root)
    {
        ParticleSystem embers = Trail(root, "Extra Embers", glow, 5f, 0.3f, 0.6f, 0.06f, 0.14f, FireYellow, FireRed);
        Sphere(embers, 0.15f);
        Speed(embers, 0.3f, 1.2f);
        Gravity(embers, 0.5f);

        ParticleSystem puff = Trail(root, "Extra Smoke", smoke, 2.2f, 0.4f, 0.7f, 0.3f, 0.55f,
                                    new Color(0.15f, 0.12f, 0.12f, 0.4f), new Color(0.3f, 0.22f, 0.2f, 0.3f));
        Grow(puff, 0.6f, 1.5f);
        Gravity(puff, -0.08f);
        return new[] { embers, puff };
    }

    private static ParticleSystem[] IceTrail(GameObject root)
    {
        // Crystals tumbling around the core: the ice ball reads as solid, the fireball as flame.
        ParticleSystem crystals = Trail(root, "Extra Crystals", shard, 0f, 0.25f, 0.4f, 0.4f, 0.6f, IceWhite, IceBlue);
        ParticleSystem.MainModule main = crystals.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        ParticleSystem.EmissionModule emission = crystals.emission;
        emission.rateOverTime = 14f;
        Sphere(crystals, 0.12f);
        Speed(crystals, 0f, 0f);
        Spin(crystals, 240f);

        ParticleSystem flakes = Trail(root, "Extra Flakes", shard, 3f, 0.4f, 0.7f, 0.1f, 0.2f, IceWhite, IceBlue);
        Sphere(flakes, 0.2f);
        Speed(flakes, 0.1f, 0.6f);
        Gravity(flakes, 0.7f);
        Spin(flakes, 300f);

        ParticleSystem mist = Trail(root, "Extra Mist", smoke, 2f, 0.4f, 0.7f, 0.35f, 0.6f,
                                    new Color(0.8f, 0.95f, 1f, 0.3f), new Color(0.5f, 0.8f, 1f, 0.22f));
        Grow(mist, 0.6f, 1.6f);
        return new[] { crystals, flakes, mist };
    }

    // -- Particle building blocks ------------------------------------------

    private static ParticleSystem NewSystem(GameObject root, string name, Material material, float life0, float life1,
                                            float size0, float size1, Color c0, Color c1)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
        main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // Everything fades out at the end of its life.
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.4f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(g);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 5f;
        return ps;
    }

    private static ParticleSystem Burst(GameObject root, string name, Material material, int count, float life0,
                                        float life1, float size0, float size1, Color c0, Color c1)
    {
        ParticleSystem ps = NewSystem(root, name, material, life0, life1, size0, size1, c0, c1);
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        return ps;
    }

    // Left behind by a moving projectile: particles per metre.
    private static ParticleSystem Trail(GameObject root, string name, Material material, float perMetre, float life0,
                                        float life1, float size0, float size1, Color c0, Color c1)
    {
        ParticleSystem ps = NewSystem(root, name, material, life0, life1, size0, size1, c0, c1);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverDistance = perMetre;
        return ps;
    }

    // Soft puffs that grow, turn and thin out.
    private static ParticleSystem Smoke(GameObject root, string name, int count, Color c0, Color c1, float life,
                                        float size0, float size1, float radius, float height)
    {
        ParticleSystem ps = Burst(root, name, smoke, count, life * 0.7f, life, size0, size1, c0, c1);
        Sphere(ps, radius);
        Speed(ps, 0.2f, 0.8f);
        Grow(ps, 0.6f, 1.4f);
        ParticleSystem.MainModule main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ps.transform.localPosition = Vector3.up * height;
        return ps;
    }

    // One flat ring on the ground, from size0 to size1.
    private static void Ring(GameObject root, string name, Color c, float size0, float size1, float life)
    {
        float max = Mathf.Max(size0, size1);
        ParticleSystem ps = Burst(root, name, ring, 1, life, life, max, max, c, c);
        Grow(ps, size0 / max, size1 / max);
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    // One upright column of light that gets thinner.
    private static void Beam(GameObject root, Color c, float life)
    {
        ParticleSystem ps = Burst(root, "Beam", beam, 1, life, life, 1f, 1f, c, c);
        ParticleSystem.MainModule main = ps.main;
        main.startSize3D = true;
        main.startSizeX = 1.5f;
        main.startSizeY = 4f;
        main.startSizeZ = 1f;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.separateAxes = true;
        size.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
        size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.1f));
        size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.VerticalBillboard;
        ps.transform.localPosition = Vector3.up * 1.5f;
    }

    private static void Sphere(ParticleSystem ps, float radius) => SetShape(ps, ParticleSystemShapeType.Sphere, radius, 0f);
    private static void Cone(ParticleSystem ps, float angle, float radius) => SetShape(ps, ParticleSystemShapeType.Cone, radius, angle);

    // Flat on the ground, particles run outward.
    private static void Circle(ParticleSystem ps, float radius)
    {
        SetShape(ps, ParticleSystemShapeType.Circle, radius, 0f);
        ParticleSystem.ShapeModule s = ps.shape;
        s.rotation = new Vector3(90f, 0f, 0f);
    }

    private static void SetShape(ParticleSystem ps, ParticleSystemShapeType type, float radius, float angle)
    {
        ParticleSystem.ShapeModule s = ps.shape;
        s.enabled = true;
        s.shapeType = type;
        s.radius = radius;
        if (type == ParticleSystemShapeType.Cone) s.angle = angle;
    }

    private static void Speed(ParticleSystem ps, float a, float b)
    {
        ParticleSystem.MainModule main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(a, b);
    }

    private static void Gravity(ParticleSystem ps, float g)
    {
        ParticleSystem.MainModule main = ps.main;
        main.gravityModifier = g;
    }

    private static void Drag(ParticleSystem ps, float dampen)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule m = ps.limitVelocityOverLifetime;
        m.enabled = true;
        m.limit = 0.3f;
        m.dampen = dampen;
    }

    private static void Grow(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule m = ps.sizeOverLifetime;
        m.enabled = true;
        // Fast at first, then settling.
        float top = Mathf.Max(from, to);
        AnimationCurve curve = new AnimationCurve(new Keyframe(0f, from / top, 0f, 2f * (to - from) / top),
                                                  new Keyframe(1f, to / top, 0f, 0f));
        m.size = new ParticleSystem.MinMaxCurve(top, curve);
    }

    private static void Spin(ParticleSystem ps, float degreesPerSecond)
    {
        ParticleSystem.MainModule main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.RotationOverLifetimeModule m = ps.rotationOverLifetime;
        m.enabled = true;
        float rad = degreesPerSecond * Mathf.Deg2Rad;
        m.z = new ParticleSystem.MinMaxCurve(-rad, rad);
    }

    // -- Assets ----------------------------------------------------------

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogWarning("VFX builder: not found, skipped - " + path);
        return asset;
    }

    // A copy of the project's additive spark material with our own texture.
    private static Material MakeMaterial(string name, string texture, bool additive)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            AssetDatabase.CopyAsset(BaseMaterial, path);
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        m.SetTexture("_BaseMap", texture != null ? LoadTexture(texture) : null);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Cull", 0f);   // both sides: rings and slashes are seen from any angle
        if (!additive)
        {
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D LoadTexture(string name)
    {
        string path = TextureFolder + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("VFX builder: texture not found - " + path);
            return null;
        }
        if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static GameObject Save(string name, Action<GameObject> build)
    {
        GameObject go = new GameObject(name);
        try
        {
            build(go);
            return PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + name + ".prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // Adds the extra trails to an existing projectile prefab and its impact effect. Children
    // from an earlier run ("Extra ...") are replaced, everything else is left alone.
    private static void UpgradeProjectile(string name, GameObject impact, Func<GameObject, ParticleSystem[]> addTrails)
    {
        string path = PrefabFolder + name + ".prefab";
        if (Load<GameObject>(path) == null) return;

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                if (child.name.StartsWith("Extra ")) UnityEngine.Object.DestroyImmediate(child.gameObject);

            ParticleSystem[] added = addTrails(root);
            ArrowProjectile projectile = root.GetComponent<ArrowProjectile>();
            if (projectile == null)
            {
                Debug.LogWarning("VFX builder: no ArrowProjectile on " + path);
                return;
            }

            SerializedObject so = new SerializedObject(projectile);
            so.FindProperty("impactEffect").objectReferenceValue = impact;

            // The list ArrowProjectile detaches on impact, so the trails burn out in the air.
            SerializedProperty list = so.FindProperty("particles");
            List<ParticleSystem> all = new List<ParticleSystem>();
            for (int i = 0; i < list.arraySize; i++)
            {
                ParticleSystem old = list.GetArrayElementAtIndex(i).objectReferenceValue as ParticleSystem;
                if (old != null) all.Add(old);
            }
            all.AddRange(added);
            list.arraySize = all.Count;
            for (int i = 0; i < all.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetAbility(string name, GameObject vfx, float height, float roll)
    {
        AbilityDefinition a = Load<AbilityDefinition>(AbilityFolder + name + ".asset");
        if (a == null) return;
        a.contactVfx = vfx;
        a.contactVfxHeight = height;
        a.contactVfxRoll = roll;
        EditorUtility.SetDirty(a);
    }

    private static void SetDash(string name, GameObject vfx, GameObject arrive)
    {
        DashDefinition d = Load<DashDefinition>(AbilityFolder + name + ".asset");
        if (d == null) return;
        d.vfx = vfx;
        d.arriveVfx = arrive;
        d.vfxLifetime = 1.5f;
        EditorUtility.SetDirty(d);
    }
}
