using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// The stock orbit aims near the chassis origin and uses the transport radius.
// Keep that orbit and its user controls. Fit the deployed silhouette only after
// the browser has positioned the camera, never by changing the unit definition.
[HarmonyPatch(typeof(CameraEncyclopediaState),"MoveCamera")]
internal static class DisplayFraming
{
    static GameObject display;
    static MeshRenderer[] parts;
    static void Postfix(CameraStateManager __0)
    {
        if (!__0 || GameManager.gameState!=GameState.Encyclopedia) return;
        var browser=EncyclopediaBrowser.i;
        var obj=browser?browser.spawnedUnitObject:null;
        if (!obj || !__0.mainCamera) return;
        if (display != obj)
        {
            display=obj;
            parts=null;
            var unit=browser.GetSpawnedUnit();
            if (!unit || !(unit.GetComponent<SupportVehicle>() || unit.GetComponent<HeavyRig>())) return;
            parts=obj.GetComponentsInChildren<MeshRenderer>(true);
        }
        if (parts==null) return;
        var camera=__0.mainCamera;
        var t=__0.transform;
        var center=obj.transform.position;
        // Protect the text panel at the foot of the screen and the side tabs.
        // Fixed reference FOV leaves deliberate user zoom intact.
        float half=Mathf.Tan(Mathf.Deg2Rad*25f);
        float top=half*.88f, bottom=half*.51f, side=half*Mathf.Max(.5f,camera.aspect)*.70f;
        float s=-t.forward.y,c=Mathf.Sqrt(Mathf.Max(0f,1f-s*s));
        float upper=float.NegativeInfinity,lower=float.PositiveInfinity,distance=0;
        // Project an enclosing circle at each height. It is slightly wider than
        // the model end-on, but the camera does not pump as the player orbits.
        foreach(var part in parts)
        {
            if (!part || !part.enabled || part.forceRenderingOff || !part.gameObject.activeInHierarchy) continue;
            var box=part.localBounds;
            var m=part.localToWorldMatrix;
            for(int i=0;i<8;i++)
            {
                var e=box.extents;
                var p=m.MultiplyPoint3x4(box.center+new Vector3((i&1)==0?e.x:-e.x,(i&2)==0?e.y:-e.y,(i&4)==0?e.z:-e.z))-center;
                float r=Mathf.Sqrt(p.x*p.x+p.z*p.z);
                upper=Mathf.Max(upper,(c+top*s)*p.y+Mathf.Abs(s-top*c)*r);
                lower=Mathf.Min(lower,(c-bottom*s)*p.y-Mathf.Abs(s+bottom*c)*r);
                distance=Mathf.Max(distance,s*p.y+r*Mathf.Sqrt(c*c+1f/(side*side)));
            }
        }
        if (upper<lower || distance<=0) return;
        distance=Mathf.Max(distance,(upper-lower)/(top+bottom));
        var shift=.5f*(upper+lower+(bottom-top)*distance);
        var desired=center-t.forward*distance+t.up*shift;
        if (distance<65 && desired.y>center.y+.2f)t.position=desired;
    }
}
