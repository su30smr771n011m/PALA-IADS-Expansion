using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalStormguard;

// Separate definition and prefab. Only the D model carries a HeavyLoft component.
internal static class HeavyRound
{
    internal const string Key = "local_ram97";
    internal const float Length = 7.625f;
    internal const float Ignition = 0.42f;
    internal const float MaxRange = 150000f;
    internal const float MinRange = 8000f;
    internal const float Interval = 4f;
    private const string Code = "RAM-97";
    private const float Mass = 1000f;
    private const float Price = 3f;

    internal static MissileDefinition Build(Encyclopedia enc, Transform parent)
    {
        if (!parent || parent.gameObject.activeInHierarchy)
            throw new InvalidOperationException("RAM-97 requires an inactive template root.");
        var ram45=enc.missiles.First(d=>d && d.jsonKey=="SAM_Radar1" && d.unitPrefab);
        StockMeter.Tolerance=(float)NativeAccess.Get(ram45.unitPrefab.GetComponent<SARHSeeker>(),"jamTolerance");
        var donor = enc.missiles.First(d => d && d.jsonKey == "AAM2");
        var def = Object.Instantiate(donor);
        def.name = def.jsonKey = Key;
        def.unitName = def.code = Code;
        def.description = "Turntable or Lookout illuminates the target. After interference clears, guidance resumes on a fresh radar return. The radar can redirect the missile once before final approach.";
        def.bogeyName = "Missile";
        def.dontAutomaticallyAddToEncyclopedia = false;
        def.IsObstacle = false;
        def.value = Price;
        def.mass = Mass;
        def.radarSize = 0.35f;
        def.width = def.height = 0.598f;
        def.length = Length;
        def.ShowInEncyclopedia = true;
        // Spawner reads this for the display trolley, not for live release.
        def.spawnOffset = Vector3.up * (def.height * 0.5f);
        def.roleIdentity = new RoleIdentity { antiAir = 1f };
        def.typeIdentity = new TypeIdentity(0f, 0f, 1f, 0f, 0f);
        NativeAccess.Set(def, "cachedMass", null, typeof(MissileDefinition));
        NativeAccess.Set(def, "disabled", false, typeof(UnitDefinition));
        NativeAccess.Set(def, "isEventContent", false, typeof(UnitDefinition));

        var go = Object.Instantiate(donor.unitPrefab, parent, false);
        go.name = Key;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.SetActive(true);
        def.unitPrefab = go;
        var body = go.GetComponent<Missile>();
        body.definition = def;
        body.boosterIsAttached = false;

        var info = Object.Instantiate(donor.unitPrefab.GetComponent<Missile>().GetWeaponInfo());
        info.name = Key + "_info";
        info.weaponName = info.shortName = Code;
        info.description = def.description;
        info.weaponPrefab = go;
        info.massPerRound = Mass;
        info.costPerRound = Price;
        info.fireInterval = Interval;
        info.muzzleVelocity = 0f;
        info.missile = true;
        info.gun = info.bomb = info.nuclear = info.energy = info.hideInDisplay = false;
        info.overHorizon = false;
        info.effectiveness = def.roleIdentity;
        info.pK = 0.95f;
        info.blastDamage = 70f;
        info.pierceDamage = 180f;
        // The TEL validates a supporting T9K46 before release. A vertical launch
        // transform is not itself the antenna, so it needs no boresight gate.
        info.targetRequirements = new TargetRequirements
        {
            minRange = MinRange, maxRange = MaxRange,
            minAltitude = 0f, maxAltitude = 24000f, maxSpeed = 850f,
            lineOfSight = false, minAlignment = -1f
        };
        NativeAccess.Set(body, "info", info);
        NativeAccess.Set(body, "mass", Mass);
        NativeAccess.Set(body, "torque", 2.1f);
        NativeAccess.Set(body, "gLimit", 24f);
        NativeAccess.Set(body, "maxTurnRate", 48f);
        NativeAccess.Set(body, "finArea", 0.9f);
        NativeAccess.Set(body, "dragCurve", RoundDrag.Scale((AnimationCurve)NativeAccess.Get(body,"dragCurve"),BalanceRules.Drag97));
        NativeAccess.Set(body, "foldingFins", Array.Empty<Missile.FoldingFin>());
        foreach (var name in new[] { "armorProperties", "warhead", "PIDFactors", "proxyFuse" })
            NativeAccess.Set(body, name, NativeAccess.CopyManaged(NativeAccess.Get(body, name)));
        NativeAccess.Set(NativeAccess.Get(body, "warhead"), "Armed", false);
        NativeAccess.Set(body, "blastYield", info.blastDamage);
        WardFactory.LargeAirburst(body);
        NativeAccess.Set(body, "pierceDamage", info.pierceDamage);
        NativeAccess.Set(body, "impactFuse", true);
        NativeAccess.Set(body, "impactFuseDelay", 0f);
        var motors = (Array)NativeAccess.CopyManaged(NativeAccess.Get(body, "motors"));
        if (motors.Length != 2)
            throw new InvalidOperationException("The AAM2 prefab no longer has the expected motor pair.");
        ConfigureMotor(motors.GetValue(0), 182000f, 5f, 360f, Ignition);
        // Original RAM-97 sustainer before the balance pass.
        // ConfigureMotor(motors.GetValue(1), 40000f, 18f, 280f, 0f);
        ConfigureMotor(motors.GetValue(1), 44000f, 18f, 280f, 0f);
        NativeAccess.Set(body, "motors", motors);
        info.maxSpeed = body.GetTopSpeed(0f, 10000f);

        // Only the inactive RAM-97 clone changes seeker. The RAM-68 and
        // its ARH donor keep their existing components and control paths.
        Object.DestroyImmediate(go.GetComponent<ARHSeeker>());
        var seeker = go.AddComponent<HeavySeeker>();
        NativeAccess.Set(body,"seeker",seeker);
        NativeAccess.Set(seeker, "missile", body, typeof(MissileSeeker));
        go.AddComponent<HeavyLoft>();
        seeker.proximityFuse = seeker.triggerMissileWarning = true;
        InstallArt(go);
        RoundPlumes.Heavy(go.transform,motors);
        // Centre of the inner D nozzle lip. Keep the particle systems themselves
        // alive for the two smoke writers, downwash and the motor audio.
        var aperture=new GameObject("RAM-97 aperture"){layer=go.layer}.transform;
        aperture.SetParent(go.transform,false);
        aperture.localPosition=Vector3.back*(Length*.5f);
        var effects=go.transform.Find("Effects");
        Pala.Visual.MotorPresentation.Fit(body,aperture,.1853f,effects,1,0,
            effects.Find("FireParticlesBooster").GetComponent<ParticleSystemRenderer>(),
            effects.Find("fireParticlesSustainer").GetComponent<ParticleSystemRenderer>());
        Plugin.ConfigureIdentities(go, Key);
        Object.DontDestroyOnLoad(def);
        Object.DontDestroyOnLoad(info);
        return def;
    }

    private static void ConfigureMotor(object motor, float power, float duration, float fuel, float delay)
    {
        // Reuse each cloned motor's own audio, plume, light and trail references.
        NativeAccess.Set(motor, "thrust", power);
        NativeAccess.Set(motor, "burnTime", duration);
        NativeAccess.Set(motor, "fuelMass", fuel);
        NativeAccess.Set(motor, "delayTimer", delay);
        NativeAccess.Set(motor, "activated", false);
        NativeAccess.Set(motor, "burnRate", 0f);
    }

    private static void InstallArt(GameObject go)
    {
        var capsule = go.GetComponent<CapsuleCollider>();
        capsule.direction = 2;
        capsule.radius = 0.267f;
        capsule.height = Length;
        capsule.center = Vector3.zero;
        var rb = go.GetComponent<Rigidbody>();
        rb.mass = Mass;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Stock AAM2 has a single root renderer. Only replace its shell.
        var skin = go.GetComponent<MeshRenderer>();
        var donor = skin.sharedMaterials.First(m => m && m.shader &&
            m.shader.name == "Universal Render Pipeline/Lit" && m.HasProperty("_BaseMap") &&
            (m.name.StartsWith("Missiles", StringComparison.Ordinal) || m.name.StartsWith("Weapons", StringComparison.Ordinal)));
        skin.enabled = false;
        skin.forceRenderingOff = true;
        go.GetComponent<MeshFilter>().sharedMesh = null;
        var folder = Path.Combine(Plugin.AssetFolder, "RAM97");
        var art = VisualLoader.LoadFromFolder(folder, "RAM-97 D", go.transform, Plugin.Log, (row, owned) =>
        {
            var paint = WardFactory.Paint(folder, row, owned, donor);
            paint.name = "RAM-97 enamel";
            return paint;
        });
        foreach (var tr in art.GetComponentsInChildren<Transform>(true))
            tr.gameObject.layer = go.layer;
        go.AddComponent<HeavyRoundSurfaces>().Bind(art.transform);

        // Both rear plumes are referenced by the original motor records.
        // Keep their authored light and secondary smoke offsets in local space.
        foreach (var motor in new[] { "Effects/FireParticlesBooster", "Effects/fireParticlesSustainer" })
        {
            var plume = go.transform.Find(motor);
            plume.localPosition = Vector3.back * (Length * 0.5f);
            var trail = plume.GetComponentInChildren<TrailEmitter>(true);
            if (trail && trail.transform != plume)
                trail.transform.localPosition = Vector3.zero;
        }
        var camera = go.transform.Find("missileCam");
        if (camera) camera.localPosition = Vector3.back * (Length * 0.5f + 1.35f);
    }
}

// The dark tail and long strakes each use four copies of a packed mesh.
internal sealed class HeavyRoundSurfaces : MonoBehaviour
{
    private const int Rows = 2, Sides = 4;
    [SerializeField] private Transform[] leaves;
    private Missile body;

    internal void Bind(Transform art)
    {
        leaves = new Transform[Rows * Sides];
        for (int i = 0; i < leaves.Length; i++)
        {
            leaves[i] = art.Find("Leaf " + i / Sides + "." + i % Sides);
            if (!leaves[i]) throw new InvalidDataException("RAM-97 folding surface " + i + " missing");
        }
    }

    private void Awake() => body = GetComponent<Missile>();

    private void LateUpdate()
    {
        if (!body || !body.enabled || body.disabled || body.timeSinceSpawn < 0.32f) return;
        float frame = 1f + (body.timeSinceSpawn - 0.32f) * 120f;
        for (int row = 0; row < Rows; row++)
        {
            float delta = Mathf.SmoothStep(0f, 89.5f, (frame - 4f - 5f * row) / 46f);
            for (int side = 0; side < Sides; side++)
                leaves[Sides * row + side].localRotation = Quaternion.AngleAxis(delta - 90f * side, Vector3.forward);
        }
        if (frame >= 61f) enabled = false;
    }
}
