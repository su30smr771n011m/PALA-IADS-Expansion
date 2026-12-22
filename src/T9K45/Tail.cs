using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace LocalT9K45;

// Delay the native unfold request until the rear edge of the visual has exited
// its cell. Missile.DeployFins drives the actual animation and observer RPC.
[HarmonyPatch(typeof(Missile), nameof(Missile.DeployFins))]
internal static class Tail
{
    private sealed class Plan { public int schemaVersion; public Hinge[] fins; }
    private sealed class Hinge { public string name; public float[] pivot,axis; public float folded,extended; }

    internal static void Install(Missile missile, GameObject art)
    {
        var data = JsonConvert.DeserializeObject<Plan>(File.ReadAllText(Path.Combine(Plugin.Assets,"RAM57","rig.json")));
        var filters = art.GetComponentsInChildren<MeshFilter>(true);
        int triangles = filters.Sum(f=>f.sharedMesh.triangles.Length/3);
        if (data.schemaVersion!=1 || data.fins.Length!=4 || triangles>=1000)
            throw new InvalidDataException("Unexpected RAM-57 art or rig");
        var native = data.fins.Select(h=>
        {
            var p = filters.Single(f=>f.name==h.name).transform;
            if ((p.localPosition-Art.V(h.pivot)).sqrMagnitude > .000001f)
                throw new InvalidDataException("Unexpected hinge "+h.name);
            var fin = new Missile.FoldingFin();
            NativeAccess.Set(fin,"fin",p);
            NativeAccess.Set(fin,"foldAngle",Art.V(h.axis)*h.folded);
            NativeAccess.Set(fin,"deployAngle",Art.V(h.axis)*h.extended);
            NativeAccess.Set(fin,"deploySpeed",5f);
            p.localEulerAngles = Art.V(h.axis)*h.folded;
            return fin;
        }).ToArray();
        NativeAccess.Set(missile,"foldingFins",native);
        missile.gameObject.AddComponent<TailGate>().enabled = false;
        Plugin.Log.LogInfo("RAM-57 loaded: "+triangles+" triangles and "+native.Length+" folding fins.");
    }

    private static bool Prefix(Missile __instance)
    {
        if (!Round.Definition || __instance.definition!=Round.Definition || !__instance.owner ||
            __instance.owner.definition!=Vehicle.Definition) return true;
        return __instance.GetComponent<TailGate>().Allow(__instance);
    }
}

public sealed class TailGate : MonoBehaviour
{
    private Missile flight;
    private Vector3 offset, axis;
    private bool cleared;
    internal bool Allow(Missile m)
    {
        if (cleared) return true;
        if (!enabled)
        {
            flight = m;
            axis = transform.forward;
            offset = transform.position - m.owner.transform.position;
            enabled = true;
        }
        return false;
    }

    private void FixedUpdate()
    {
        if (!flight || flight.disabled) { enabled=false; return; }
        // Use relative positions so a change of floating origin cannot trigger it.
        if (flight.owner && Vector3.Dot(transform.position-flight.owner.transform.position-offset,axis)
            < 2.025f + Round.Length*.5f + .045f) return;
        cleared = true;
        enabled = false;
        flight.DeployFins();
    }
}
