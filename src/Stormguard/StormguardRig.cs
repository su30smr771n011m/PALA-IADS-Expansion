using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal sealed class StormguardRig : MonoBehaviour
{
	public GroundVehicle Vehicle;

	public Turret Turret;
	public Radar Scanner;
	private IdleSearch search;
	private float idleAfter;
	private float supportUntil, nextLook;
	private GlobalPosition lastLook;
	private bool supporting;
	// The stock idle Turret turns off its update until a target appears.
	internal bool Searching => isActiveAndEnabled && Turret && Turret.gameObject.activeInHierarchy &&
		deployment>=.999f && Mount && Mount.hitPoints>0 && !Mount.IsDetached() &&
		!supporting && Time.time>=idleAfter && (!Vehicle.rb || Vehicle.rb.linearVelocity.sqrMagnitude<.25f);

	public MissileLauncher Launcher;

	public UnitPart Mount;

	public UnitPart Rack;

	public Transform Pack;

	public Transform[] Hydraulics;

	public GameObject[] Caps;

	public Renderer Tracks;

	public Renderer[] ArtRenderers;

	private Material[] templateMaterials;

	private readonly MaterialPropertyBlock trackBlock = new MaterialPropertyBlock();

	private float deployment;

	private float lastEngagement;

	private float trackOffset;

	private Vector4 trackBaseST;

	private int previousAmmo = -1;

	private HotLaunchEffect backblast;

    // Unit.startPosition and startRotation are absent in Nuclear Option 0.35.1.
    private GlobalPosition launchOrigin035;
    private Quaternion launchRotation035;
    private Missile departing;

	private WardErGuidance departureGuide;

	private Vector3 heldBearing;

	private static readonly AccessTools.FieldRef<Turret, Unit> Target = AccessTools.FieldRefAccess<Turret, Unit>("target");

	private static readonly AccessTools.FieldRef<Turret, float> Traverse = AccessTools.FieldRefAccess<Turret, float>("traverseAngle");

	private static readonly AccessTools.FieldRef<MissileLauncher, int> Cell = AccessTools.FieldRefAccess<MissileLauncher, int>("currentCell");

	internal bool HoldingDeparture
	{
		get
		{
			if (departing == null || departing.disabled)
			{
				backblast?.StopEmission();
				return false;
			}
			if (departureGuide != null && departureGuide.Cleared)
			{
				ClearDeparture();
				return false;
			}
			if (Vector3.Dot(departing.GlobalPosition() - launchOrigin035 - departing.startingVelocity * departing.timeSinceSpawn, launchRotation035 * Vector3.forward) >= 4.95f)
			{
				ClearDeparture();
				return false;
			}
			return true;
		}
	}

	internal bool Transporting => Vehicle != null && !Vehicle.enabled;

    internal bool CanFire
	{
		get
		{
			if (Vehicle != null && Vehicle.enabled && !Vehicle.disabled && !HoldingDeparture && deployment >= 0.999f && Turret != null && Launcher != null && Mount != null && Rack != null && Mount.hitPoints > 0f && Rack.hitPoints > 0f && !Mount.IsDetached())
			{
				return !Rack.IsDetached();
			}
			return false;
		}
	}

	internal float Deployment => deployment;

	private void ClearDeparture()
	{
		backblast?.StopEmission();
		departing = null;
		departureGuide = null;
	}

	private void Awake()
	{
		if (Tracks != null)
		{
			Material sharedMaterial = Tracks.sharedMaterial;
			Vector2 textureScale = sharedMaterial.GetTextureScale("_BaseMap");
			Vector2 textureOffset = sharedMaterial.GetTextureOffset("_BaseMap");
			trackBaseST = new Vector4(textureScale.x, textureScale.y, textureOffset.x, textureOffset.y);
		}
		backblast = HotLaunchEffect.Create(Pack);
		if(Scanner) search=new IdleSearch(Vehicle,Scanner,storm:this);
		WardLink.Guards.Add(this);
		templateMaterials = new Material[ArtRenderers.Length];
		for (int i = 0; i < templateMaterials.Length; i++)
		{
			templateMaterials[i] = ArtRenderers[i].sharedMaterial;
		}
	}

	// Idle scanning is independent of the native target selector. Once it has
	// assigned the second round the selector can legitimately return null.
	// Follow the report at ordinary search speed until another assignment,
	// a stale report, or the handover to the missile's own sensor.
	private bool SupportHeading(out float angle)
	{
		angle=0f;
		if(Time.time>=supportUntil || deployment<.999f || !Mount || Mount.hitPoints<=0 ||
		   Mount.IsDetached() || !Scanner || !Scanner.activated || !Scanner.IsOperational())return false;
		if(Time.time>=nextLook)
		{
			nextLook=Time.time+.15f;
			supporting=RelayCoordination.SupportPoint(Vehicle,out lastLook);
		}
		if(!supporting)return false;
		var local=Turret.transform.parent.InverseTransformDirection(lastLook-Turret.transform.GlobalPosition());
		angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
		return true;
	}

	private void FixedUpdate()
	{
		if (Vehicle == null || Vehicle.disabled || Turret == null || Launcher == null)
		{
			return;
		}
		// RpcAirdrop disables the vehicle but not this sibling behaviour.
        // Never start a scan, traverse or deploy while the game owns the drop.
        if (Transporting)
        {
            supporting=false;
            nextLook=0f;
            Launcher.Safety = true;
            if (deployment != 0f)
            {
                deployment = 0f;
                ApplyPose(0f);
            }
            Traverse(Turret) = 0f;
            Turret.transform.localRotation = Quaternion.identity;
            return;
        }
        Unit unit = Target(Turret);
		bool flag = unit != null && !unit.disabled && Launcher.GetAmmoLoaded() > 0;
		if (flag)
		{
			lastEngagement = Time.time;
		}
		bool flag2 = Vehicle.rb == null || Vehicle.rb.linearVelocity.sqrMagnitude < 0.25f;
		bool holdingDeparture = HoldingDeparture;
		float num = Mathf.MoveTowards(target: ((holdingDeparture | flag2 | flag) || Time.time - lastEngagement < 4f) ? 1f : 0f, current: deployment, maxDelta: Time.fixedDeltaTime / 2f);
		if (num != deployment)
		{
			deployment = num;
			ApplyPose(deployment);
		}
		Launcher.Safety = !CanFire;
		bool owned=IdleSearch.PlayerOrStowed(Turret);
		if(holdingDeparture || flag || owned) idleAfter=Time.time+1f;
		if(holdingDeparture || flag || owned || !flag2)
		{
			supporting=false;
			nextLook=0f;
		}
		if (holdingDeparture)
		{
			HoldBearing();
		}
		else if (!flag && !owned)
		{
			float num2 = (flag2 ? (Mathf.Repeat(Traverse(Turret) + 30f * Time.fixedDeltaTime + 180f, 360f) - 180f) : Mathf.MoveTowardsAngle(Traverse(Turret), 0f, 130f * Time.fixedDeltaTime));
			if(flag2)
			{
				supporting=SupportHeading(out float zone);
				if(supporting || (search!=null && Searching && search.Heading(out zone)))
					num2=Mathf.DeltaAngle(0f,Mathf.MoveTowardsAngle(Traverse(Turret),zone,30f*Time.fixedDeltaTime));
			}
			Traverse(Turret) = num2;
			Turret.transform.localRotation = Quaternion.Euler(0f, num2, 0f);
		}
		int ammoLoaded = Launcher.GetAmmoLoaded();
		if (previousAmmo >= 0 && ammoLoaded > previousAmmo)
		{
			int num3 = ammoLoaded - previousAmmo;
			for (int i = 0; i < Caps.Length; i++)
			{
				if (num3 <= 0)
				{
					break;
				}
				int num4 = (Cell(Launcher) + i) % Caps.Length;
				if (!Caps[num4].activeSelf)
				{
					Caps[num4].SetActive(value: true);
					num3--;
				}
			}
		}
		previousAmmo = ammoLoaded;
	}

	private void LateUpdate()
	{
		if (!(Vehicle == null) && Vehicle.enabled && !(Tracks == null) && !(Vehicle.rb == null) && !Vehicle.disabled)
		{
			float num = Vector3.Dot(Vehicle.rb.linearVelocity, Vehicle.transform.forward);
			trackOffset = Mathf.Repeat(trackOffset - num * 0.2f * Time.deltaTime, 1f);
			Tracks.GetPropertyBlock(trackBlock);
			Vector4 value = trackBaseST;
			value.w += trackOffset;
			trackBlock.SetVector("_BaseMap_ST", value);
			trackBlock.SetVector("_MainTex_ST", value);
			Tracks.SetPropertyBlock(trackBlock);
		}
	}

	internal void ApplyPose(float amount)
	{
		if (Stormguard.Rig != null && !(Pack == null))
		{
			Apply(Pack, "Launcher", amount);
			Transform[] hydraulics = Hydraulics;
			foreach (Transform obj in hydraulics)
			{
				Apply(obj, obj.name, amount);
			}
		}
	}

	private static void Apply(Transform transform, string name, float amount)
	{
		float num = Mathf.Clamp01(amount) * 10f;
		int num2 = Mathf.Min(9, (int)num);
		Stormguard.Pose pose = Stormguard.Rig.poses[num2][name];
		Stormguard.Pose pose2 = Stormguard.Rig.poses[num2 + 1][name];
		transform.localPosition = Vector3.Lerp(Stormguard.V(pose.position), Stormguard.V(pose2.position), num - (float)num2);
		transform.localRotation = Quaternion.Slerp(Q(pose.rotation), Q(pose2.rotation), num - (float)num2);
	}

	private static Quaternion Q(float[] q)
	{
		return new Quaternion(q[0], q[1], q[2], q[3]);
	}

	internal void Fired(int cell)
	{
		if (cell >= 0 && cell < Caps.Length)
		{
			Caps[cell].SetActive(value: false);
			if (backblast != null)
			{
				backblast.Fire(Stormguard.V(Stormguard.Rig.tubes[cell].rear));
			}
		}
	}

	internal void HoldFor(Missile missile)
	{
		if (!(missile == null) && !(missile.definition.jsonKey != "vks_ward_er"))
		{
			departing = missile;
			if(Vehicle && Vehicle.IsServer && Vehicle.LocalSim)
			{
				supportUntil=Time.time+WardErPolicy.GuidanceLifeSeconds;
				nextLook=0f;
			}
            // The launch transform is exactly 2.5 m behind the open cap.
            missile.GetComponent<Pala.Visual.MotorPresentation>()?.SetLip(
                missile.transform.position+missile.transform.forward*2.5f,missile.transform.forward);
            launchOrigin035 = missile.GlobalPosition();
        launchRotation035 = missile.transform.rotation;
			departureGuide = missile.GetComponent<WardErGuidance>();
			heldBearing = Turret.transform.forward;
			lastEngagement = Time.time;
			Launcher.Safety = true;
		}
	}

	internal void HoldBearing()
	{
		if (!(Turret == null))
		{
			Vector3 vector = Turret.transform.parent.InverseTransformDirection(heldBearing);
			float num = Mathf.Atan2(vector.x, vector.z) * 57.29578f;
			Traverse(Turret) = num;
			Turret.transform.localRotation = Quaternion.Euler(0f, num, 0f);
		}
	}

	internal int NextLoadedCell(int start)
	{
		for (int i = 0; i < Caps.Length; i++)
		{
			if (Caps[(start + i) % Caps.Length].activeSelf)
			{
				return (start + i) % Caps.Length;
			}
		}
		return start;
	}

	private void OnDestroy()
	{
		search?.Remove();
		WardLink.Guards.Remove(this);
		if (templateMaterials == null)
		{
			return;
		}
		for (int i = 0; i < templateMaterials.Length; i++)
		{
			if (ArtRenderers[i] != null && ArtRenderers[i].sharedMaterial != templateMaterials[i])
			{
				Object.Destroy(ArtRenderers[i].sharedMaterial);
			}
		}
	}
}
