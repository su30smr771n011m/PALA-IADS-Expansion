using System.IO;
using UnityEngine;

namespace LocalT9K45;

// The single powered section already consumes fuel, plays its effects and
// burns out in Missile.Motor. VLSBooster would block that motor and duplicate
// its thrust. Use its detached-debris behaviour without creating a second unit.
[DefaultExecutionOrder(80)]
public sealed class SpentBooster : MonoBehaviour
{
    [SerializeField] private Missile flight;
    [SerializeField] private Transform casing;
    [SerializeField] private MeshRenderer skin;
    [SerializeField] private CapsuleCollider envelope;
    [SerializeField] private Vector3 rearPivot;
    [SerializeField] private Bounds dartBounds;
    private bool powered;

    internal static void Install(Missile missile, GameObject art)
    {
        var dart=art.transform.Find("RAM57");
        var rear=dart ? dart.Find("RAM57_Booster") : null;
        if (!rear || rear.childCount!=4 || rear.localPosition!=Vector3.zero)
            throw new InvalidDataException("Missing RAM-57 booster assembly");
        var front=dart.GetComponent<MeshFilter>().sharedMesh.bounds;
        var aft=rear.GetComponent<MeshFilter>().sharedMesh.bounds;
        if (Mathf.Abs(front.min.z-aft.max.z)>.00001f || Mathf.Abs(front.max.z-aft.min.z-Round.Length)>.00001f)
            throw new InvalidDataException("RAM-57 separation joint mismatch");
        var stage=missile.gameObject.AddComponent<SpentBooster>();
        stage.flight=missile;
        stage.casing=rear;
        stage.skin=rear.GetComponent<MeshRenderer>();
        stage.envelope=missile.GetComponent<CapsuleCollider>();
        stage.rearPivot=aft.center;
        stage.dartBounds=front;
    }

    private void FixedUpdate()
    {
        if(!flight || flight.disabled || GameManager.gameState==GameState.Encyclopedia){
            enabled=false;
            return;
        }
        if (!flight.isActiveAndEnabled || !flight.rb || flight.timeSinceSpawn<=0f) return;
        float remaining=flight.GetRemainingBurnTime();
        if (remaining>0f) {
            powered|=flight.EngineOn();
            return;
        }
        if (!powered || !(remaining<=0f)) return;
        enabled=false;

        // Match the collision envelope to the remaining body. Retain the native
        // mass frame and cached steering inertia on the net-simulated root.
        var rb=flight.rb;
        var com=rb.centerOfMass;
        var inertia=rb.inertiaTensor;
        var axes=rb.inertiaTensorRotation;
        // The native motor has already spent the propellant this tick.
        // Separate once, even when the rear renderer is culled. Do not
        // mutate the template's mass or its shared aerodynamic curves.
        rb.mass=Round.Dart;
        NativeAccess.Set(flight,"finArea",flight.GetFinArea()*Round.CoastAreaScale);
        NativeAccess.Set(flight,"currentFinArea",
            (float)NativeAccess.Get(flight,"currentFinArea")*Round.CoastAreaScale);
        envelope.center=dartBounds.center;
        envelope.height=dartBounds.size.z;
        envelope.radius=.063f;
        rb.centerOfMass=com;
        rb.inertiaTensorRotation=axes;
        rb.inertiaTensor=inertia;
        foreach (var trail in flight.GetComponentsInChildren<TrailEmitter>())
            if(trail)trail.StopTrail();

        bool show=skin && skin.enabled && !skin.forceRenderingOff && casing.gameObject.activeInHierarchy;
        if (show) {
            // Keep the missile's original folding-fin references valid. Copy
            // only the rear renderer hierarchy, in its actual deployment pose.
            var debris=new GameObject("RAM-57 spent booster");
            Destroy(debris,10f);
            debris.transform.SetPositionAndRotation(rb.position+rb.rotation*rearPivot,rb.rotation);
            var shell=Instantiate(casing,debris.transform,false);
            shell.localPosition=-rearPivot;
            var piece=debris.AddComponent<Rigidbody>();
            piece.mass=Round.Casing;
            piece.interpolation=RigidbodyInterpolation.Interpolate;
            piece.linearDamping=.1f;
            piece.angularDamping=.01f;
            piece.useGravity=true;
            piece.linearVelocity=rb.linearVelocity;
            piece.angularVelocity=rb.angularVelocity+rb.rotation*new Vector3(.42f,-.16f,0f);
        }
        casing.gameObject.SetActive(false);
    }
}
