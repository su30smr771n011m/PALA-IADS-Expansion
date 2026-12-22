using System;
using UnityEngine;

namespace Pala.Sites;

internal static class Fencing {
    // Inverno / Substation1. The 46 perimeter spans are two metres high.
    // Use the identical resources.assets material that the tower also binds.
    internal const float Half=4.975f;
    internal const float Seat=-.58f; // native top collider is 2.5 above the origin
    const int Steps=320;
    static readonly Mesh[] cache=new Mesh[2*Steps+1];
    static Material[] surface;

    internal static bool Resolve(Piece part,out Mesh mesh,out Material[] mats){
        mesh=null;mats=null;
        if(part==null||!part.Fence)return false;
        if(surface==null||!surface[0]){
            if(!Encyclopedia.Lookup.TryGetValue("guardTower1",out var tower)||!tower||!tower.unitPrefab||
               !tower.unitPrefab.TryGetComponent<MeshRenderer>(out var r))return false;
            foreach(var m in r.sharedMaterials)
                if(m&&m.name=="refinery"&&m.shader&&m.shader.isSupported){surface=new[]{m};break;}
            if(surface==null||!surface[0])return false;
        }
        mesh=Shape(0);
        mats=surface;
        return true;
    }

    internal static Mesh Graded(Mesh original,Quaternion rotation){
        if(!original||original!=cache[Steps])return original;
        var y=(rotation*Vector3.forward).y;
        if(Mathf.Abs(y)>.321f||Mathf.Abs((rotation*Vector3.right).y)>.001f)return original;
        return Shape(Mathf.Clamp(Mathf.RoundToInt(y*1000),-Steps,Steps));
    }

    static Mesh Shape(int grade){
        var stored=cache[Steps+grade];
        if(stored)return stored;
        // Correct projected length and keep the pickets upright. Both sides
        // carry the same UV at the same world point, with opposing normals.
        float s=grade*.001f,c=Mathf.Sqrt(1-s*s);
        Vector3 V(float z,float h)=>new Vector3(0,h*c,z/c+h*s);
        var a=V(-Half,.5f);var b=V(Half,.5f);var d=V(-Half,2.5f);var e=V(Half,2.5f);
        const float u0=.09617414f,u1=.24394761f,v0=.19008484f,v1=.29381752f;
        var uv=new[]{new Vector2(u1,v0),new Vector2(u0,v0),new Vector2(u0,v1),new Vector2(u1,v1)};
        var color=new Color32(255,255,255,255);
        var m=new Mesh{
            name="PALA substation fence",hideFlags=HideFlags.HideAndDontSave,
            vertices=new[]{a,b,e,d,a,b,e,d},
            uv=new[]{uv[0],uv[1],uv[2],uv[3],uv[0],uv[1],uv[2],uv[3]},
            colors32=new[]{color,color,color,color,color,color,color,color},
            triangles=new[]{0,3,2,0,2,1,4,5,6,4,6,7}
        };
        m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
        return cache[Steps+grade]=m;
    }
}
