using System;
using System.Linq;
using Pala.Visual;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalT9K45;

// The parked RAM-57 gets its own command receiver before Missile.Awake.
// Stock launchers and the SAM_Radar1 definition retain the original seeker.
internal static class Round
{
    internal const string Key = "local_t9k45_ram57";
    internal const string Donor = "SAM_Radar1";
    internal const float Range = 30000f;
    internal const float Interval = 1.5f;
    internal const float Fuel = 105f;
    internal const float BurnSeconds = 7f;
    internal const float GameThrust = 36775f;
    internal const float Casing = 25f;
    internal const float Dart = 40f;
    // Fin area affects both lift and drag. The drag curve is independent.
    // Keep the coast loading of the previous 102 kg in-game body.
    internal const float CoastAreaScale = Dart / 102f;
    internal const float ArmDelay = 0.7f;
    internal const float Length = 3.92f;
    internal static MissileDefinition Definition;
    internal static WeaponInfo Info;

    internal static void Build(Encyclopedia enc, Transform parent, GameObject visual)
    {
        if (!parent || parent.gameObject.activeInHierarchy || !visual)
            throw new ArgumentException("RAM-57 requires a parked prefab root and its visual");
        var donor = enc.missiles.FirstOrDefault(d => d && d.jsonKey == Donor);
        if (!donor || !donor.unitPrefab || !donor.unitPrefab.GetComponent<SARHSeeker>())
            throw new InvalidOperationException("Missing native SAM_Radar1 SARH template");
        var source = donor.unitPrefab.GetComponent<Missile>();
        var def = Object.Instantiate(donor);
        WeaponInfo info = null;
        GameObject prefab = null;
        try
        {
            prefab = Object.Instantiate(donor.unitPrefab, parent, false);
            prefab.name = def.name = def.jsonKey = Key;
            prefab.transform.localPosition = Vector3.zero;
            prefab.transform.localRotation = Quaternion.identity;
            prefab.transform.localScale = Vector3.one;
            prefab.SetActive(true);
            var round = prefab.GetComponent<Missile>();
            var seeker = prefab.GetComponent<SARHSeeker>();
            def.unitName = def.code = "RAM-57";
            def.description = "Thunderclap guides this command missile by radar out to 30 km. It coasts if jamming or beam-on chaff breaks the track and can resume guidance on the same target.";
            def.unitPrefab = prefab;
            def.length = Length;
            def.width = def.height = 0.233345f;
            def.mass = source.GetMass();
            def.roleIdentity = new RoleIdentity { antiAir = 1f, antiMissile = 1f };
            def.IsObstacle = false;
            def.dontAutomaticallyAddToEncyclopedia = false;
            def.ShowInEncyclopedia = true;
            NativeAccess.Set(def, "cachedMass", null, typeof(MissileDefinition));
            NativeAccess.Set(def, "disabled", false, typeof(UnitDefinition));
            NativeAccess.Set(def, "isEventContent", false, typeof(UnitDefinition));
            round.definition = def;
            info = Object.Instantiate(source.GetWeaponInfo());
            info.name = Key + "_info";
            info.weaponName = info.shortName = def.unitName;
            info.description = def.description;
            info.weaponPrefab = prefab;
            info.massPerRound = def.mass;
            info.effectiveness = def.roleIdentity;
            info.fireInterval = Interval;
            info.muzzleVelocity = 0f;
            info.hideInDisplay = false;
            info.useWeaponDoors = false;
            var requirements = info.targetRequirements;
            requirements.maxRange = Range;
            // Aryx reads the donor SAM price floor after CombatAI. A launcher
            // defending itself must be able to consider even a low-cost threat.
            // Keep the price override on this point-defence clone alone.
            requirements.minValue = 0f;
            requirements.lineOfSight = true;
            info.targetRequirements = requirements;
            NativeAccess.Set(round, "info", info);
            // Keep the native Missile turn-rate and speed-dependent axis limits.
            NativeAccess.Set(round, "gLimit", 35f);
            // Clone managed entries from the local prefab, so all Unity references
            // still point at the cloned effects, not at the parked donor's children.
            var warhead = NativeAccess.CopyManaged(NativeAccess.Get(round, "warhead"));
            NativeAccess.Set(warhead, "Armed", false);
            NativeAccess.Set(round, "warhead", warhead);
            Object.DestroyImmediate(seeker);
            var receiver = prefab.AddComponent<CommandReceiver>();
            receiver.Configure(round);
            if (prefab.GetComponents<MissileSeeker>().Length != 1)
                throw new InvalidOperationException("Unexpected additional RAM-57 seeker");
            ConfigureMotor(round);
            NativeAccess.Set(round,"dragCurve",LocalStormguard.RoundDrag.Ram57((AnimationCurve)NativeAccess.Get(round,"dragCurve")));
            info.maxSpeed = round.GetTopSpeed(0f, 0f);
            var collider = prefab.GetComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.center = Vector3.zero;
            collider.height = Length;
            collider.radius = .114f;
            prefab.GetComponent<Rigidbody>().mass = def.mass;
            // This donor has only one body renderer at the root. Disabling all
            // Renderers would also turn off the native ParticleSystemRenderers.
            var body = prefab.GetComponent<MeshRenderer>();
            body.enabled = false;
            body.forceRenderingOff = true;
            prefab.GetComponent<MeshFilter>().sharedMesh = null;
            var art = Object.Instantiate(visual, prefab.transform, false);
            art.name = "RAM-57";
            art.transform.localPosition = Vector3.zero;
            art.transform.localRotation = Quaternion.identity;
            art.transform.localScale = Vector3.one;
            art.SetActive(true);
            Tail.Install(round,art);
            SpentBooster.Install(round,art);
            foreach (var t in art.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = prefab.layer;
            Plugin.ConfigureIdentities(prefab, Key);
            Object.DontDestroyOnLoad(def);
            Object.DontDestroyOnLoad(info);
            Definition = def;
            Info = info;
        }
        catch
        {
            if (prefab) Object.Destroy(prefab);
            if (info) Object.Destroy(info);
            Object.Destroy(def);
            throw;
        }
    }

    private static void ConfigureMotor(Missile round)
    {
        // RAM-45 has a launch puff, a vertical-launch wait, then a seven-second
        // particle/audio sequence. Start the puff and the whole sequence together.
        var donorStages = (Array)NativeAccess.Get(round, "motors");
        if (donorStages.Length != 2)
            throw new InvalidOperationException("RAM-45 motor layout changed");
        var start = donorStages.GetValue(0);
        var run = NativeAccess.CopyManaged(donorStages.GetValue(1));
        if (Mathf.Abs(round.GetMass() - (Fuel + Casing + Dart)) > .01f)
            throw new InvalidOperationException("Unexpected launch mass for RAM-57");
        if (Mathf.Abs((float)NativeAccess.Get(run, "burnTime") - BurnSeconds) > .001f)
            throw new InvalidOperationException("RAM-45 motor FX duration changed");
        var puff = (ParticleSystem[])NativeAccess.Get(start, "particleSystems");
        var particles = (ParticleSystem[])NativeAccess.Get(run, "particleSystems");
        NativeAccess.Set(run, "particleSystems", particles.Concat(puff).Distinct().ToArray());
        NativeAccess.Set(run, "delayTimer", 0f);
        NativeAccess.Set(run, "thrust", GameThrust);
        NativeAccess.Set(run, "fuelMass", Fuel);
        var stages = Array.CreateInstance(donorStages.GetType().GetElementType(), 1);
        stages.SetValue(run, 0);
        NativeAccess.Set(round, "motors", stages);
        // Translate the two emitter roots once. Their nested trails, one-shot
        // children and light already inherit the movement. Preserve camera offset.
        var fire = round.transform.Find("FireParticles");
        var smoke = round.transform.Find("smokeParticles");
        if (!fire || !smoke)
            throw new InvalidOperationException("RAM-45 exhaust roots changed");
        var delta = Vector3.back * (Length * .5f) - fire.localPosition;
        fire.localPosition += delta;
        smoke.localPosition += delta;
        // RAM57_Booster has a 52 mm inner radius at the aft lip. Keep the
        // light on the round so the discarded shell cannot copy a lit mesh.
        var nozzle = new GameObject("RAM-57 nozzle") { layer = round.gameObject.layer }.transform;
        nozzle.SetParent(round.transform, false);
        nozzle.localPosition = Vector3.back * (Length * .5f);
        var sprite = fire.GetComponent<ParticleSystemRenderer>();
        if (sprite)
            MotorPresentation.Fit(round, nozzle, .052f, round.transform,
                MotorPresentation.SeparatingBooster, 0, sprite);
        // The stretched donor sprites separate into white dashes at speed.
        // Keep the launch burst and the distance-sampled smoke, leaving the
        // independent midground billboard layer off on the 57 only.
        var core=smoke.GetComponent<ParticleSystem>();
        if(core)
        {
            var emit=core.emission;
            emit.enabled=false;
        }
        // Native distance-sampled ribbon survives booster separation. Its
        // particles must finish fading before the 20-second effects cleanup.
        foreach(var writer in smoke.GetComponentsInChildren<TrailEmitter>(true))
            MotorPresentation.Smoke(writer);
        var cam = round.transform.Find("missileCam");
        if (cam) cam.localPosition += delta;
    }
}
