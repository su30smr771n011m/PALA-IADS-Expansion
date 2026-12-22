using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pala.Sites;

// The saved footprint is a stock stack. Its top remains at exactly the same
// local height before the visual swap, during play and in an unmodified editor.
// The intact stock box supports the vehicle even before the site has loaded.
internal sealed class Viaduct : MonoBehaviour {
    internal const float Top=3.8865f,Foot=.80f,Toe=29f;
    const float HalfWidth=5.25f, HalfRamp=3.08f;
    static readonly List<Viaduct> active=new();
    static Mesh shape;
    static Material[] surfaces;
    static readonly List<(Vector3 center,Vector3 size,Quaternion pose)> boxes=new();
    readonly List<BoxCollider> extras=new();
    MeshFilter filter;
    MeshRenderer display;
    BoxCollider floor;
    Mesh original;
    Vector3 center,extent;
    Material[] originalMaterials;
    Unit owner;
    bool fitted;
    internal static void Apply(Unit u){
        if(!u||!Resolve(out var roof,out var surface))return;
        if(!u.TryGetComponent<Viaduct>(out var a)){
            if(!u.TryGetComponent<BoxCollider>(out var c)||!u.TryGetComponent<MeshFilter>(out var f)||
               !u.TryGetComponent<MeshRenderer>(out var r)||!r.sharedMaterial||!r.sharedMaterial.name.StartsWith("Containers",StringComparison.Ordinal))return;
            if(Mathf.Abs(c.center.y+c.size.y*.5f-Top)>.045f)return;
            a=u.gameObject.AddComponent<Viaduct>();
            a.owner=u;a.filter=f;a.display=r;a.floor=c;
            a.center=c.center;a.extent=c.size;
            a.original=f.sharedMesh;a.originalMaterials=r.sharedMaterials;
            active.Add(a);
        }
        if(!a.filter||!a.floor||!a.display||a.fitted||a.filter.sharedMesh!=a.original)return;
        a.fitted=true;
        a.floor.center=new Vector3(0,Top-.31f,0);
        a.floor.size=new Vector3(2*HalfWidth,.62f,14);
        if(a.extras.Count==0){
            foreach(var data in boxes){
                var obj=new GameObject("PALA deck support"){layer=u.gameObject.layer,hideFlags=HideFlags.DontSave};
                obj.transform.SetParent(u.transform,false);
                obj.transform.localPosition=data.center;
                obj.transform.localRotation=data.pose;
                var next=obj.AddComponent<BoxCollider>();next.size=data.size;
                next.sharedMaterial=a.floor.sharedMaterial;
                a.extras.Add(next);
            }
        }
        foreach(var col in a.extras)if(col)col.enabled=true;
        a.filter.sharedMesh=roof;a.display.sharedMaterials=surface;
    }
    internal static void Prune(){
        for(int i=active.Count-1;i>=0;i--){
            var a=active[i];
            if(!a){active.RemoveAt(i);continue;}
            if(!a.fitted)continue;
            var s=a.owner?a.owner.SavedUnit:null;
            if(s!=null && Surfaces.Read(s,out var plan,out _,out var k)&&plan.Pieces[k].Deck)continue;
            if(a.floor){a.floor.center=a.center;a.floor.size=a.extent;}
            foreach(var col in a.extras)if(col)col.enabled=false;
            if(a.filter&&a.filter.sharedMesh==shape){a.filter.sharedMesh=a.original;a.display.sharedMaterials=a.originalMaterials;}
            a.fitted=false;
        }
    }
    void OnDestroy(){active.Remove(this);}
    static Material Stock(string key,string title){
        if(Encyclopedia.Lookup.TryGetValue(key,out var d)&&d&&d.unitPrefab&&d.unitPrefab.TryGetComponent<MeshRenderer>(out var r))
            foreach(var m in r.sharedMaterials)if(m&&m.name.StartsWith(title,StringComparison.Ordinal))return m;
        return null;
    }
    internal static bool Resolve(out Mesh deck,out Material[] mats){
        deck=null;mats=null;
        if(surfaces==null||!surfaces[0]||!surfaces[1]||!surfaces[2]){
            var trim=Stock("ConcreteWall1x5","buildings_trim1");
            var pavement=Stock("fuelTank1","concrete_paving");
            if(!trim||!pavement)return false;
            Material Shade(Material m,string id,Color color){
                var owned=new Material(m){name="PALA stand "+id,hideFlags=HideFlags.HideAndDontSave};
                owned.SetColor("_BaseColor",color);return owned;
            }
            surfaces=new[]{Shade(trim,"concrete",new Color(.51f,.50f,.46f,1)),
                Shade(pavement,"paving",new Color(.51f,.51f,.48f,1)),Shade(trim,"rail",new Color(.58f,.62f,.60f,1))};
        }
        if(!shape){boxes.Clear();shape=new Span().Build();}
        deck=shape;mats=surfaces;return true;
    }
    sealed class Span {
        readonly List<Vector3> vertices=new();
        readonly List<Vector2> tex=new();
        readonly List<int>[] faces={new(),new(),new()};
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
        void Panel(Vector3 a,Vector3 across,Vector3 high,int sub){
            int b=vertices.Count;
            vertices.Add(a);vertices.Add(a+across);vertices.Add(a+across+high);vertices.Add(a+high);
            var t=faces[sub];t.Add(b);t.Add(b+1);t.Add(b+2);t.Add(b);t.Add(b+2);t.Add(b+3);
            // buildings_trim1 has ribbed sheeting above V=.90. The rail
            // belongs on the continuous steel band at the foot of the map.
            // Use the inner face of the cast panel for the curb and beam.
            float u=sub==0?.165f:.08f;
            float v=sub==1?0:sub==2?.065f:.665f;
            float h=sub==1?high.magnitude/11f:Mathf.Min(.105f,high.magnitude/14f);
            float w=sub==0?Mathf.Min(.061f,across.magnitude/18f):across.magnitude/(sub==1?11:14);
            tex.Add(new Vector2(u,v));tex.Add(new Vector2(u+w,v));
            tex.Add(new Vector2(u+w,v+h));tex.Add(new Vector2(u,v+h));
        }
        // Slab first, pier and beam webs next, rail silhouette last.
        void Box(Vector3 ctr,Vector3 size,int skin,Quaternion rot=default,bool solid=false){
            if(rot.Equals(default(Quaternion)))rot=Quaternion.identity;
            var x=rot*X*size.x;var y=rot*Y*size.y;var z=rot*Z*size.z;
            var a=ctr-(x+y+z)*.5f;
            Panel(a+z,x,y,skin);Panel(a+x,-x,y,skin);
            Panel(a,z,y,skin);Panel(a+x+z,-z,y,skin);
            Panel(a+y+z,x,-z,skin);Panel(a,x,z,skin);
            if(solid)boxes.Add((ctr,size,rot));
        }
        void Run(Vector3 start,Vector3 end,float width,float depth,int skin,bool solid=false){
            var delta=end-start;
            var pose=Quaternion.LookRotation(delta,Vector3.up);
            Box((start+end)*.5f-pose*Y*(depth*.5f),new Vector3(width,depth,delta.magnitude),skin,pose,solid);
        }
        void Rail(Vector3 start,Vector3 end,int count){
            for(int i=0;i<=count;i++)
                Box(Vector3.Lerp(start,end,i/(float)count)+Y*.542f,new Vector3(.067f,1.084f,.067f),2);
            foreach(float rise in new[]{.55f,1.09f})Run(start+Y*rise,end+Y*rise,.073f,.068f,2);
            Run(start+Y*.155f,end+Y*.155f,.18f,.18f,0,true);
        }
        void Pier(float x,float z,float crown,float thick){
            const float floor=-2.67f;
            Box(new Vector3(x,(floor+crown)/2,z),new Vector3(thick,crown-floor,thick),0,solid:true);
        }
        internal Mesh Build(){
            var basePoint=Y*Top;
            var toe=-Toe*Z-Y*Foot;
            var crest=-7*Z+basePoint;
            Box(basePoint-.385f*Y,new Vector3(2*HalfWidth,.47f,14),0);
            Box(basePoint-.075f*Y,new Vector3(2*HalfWidth,.15f,14),1);
            Run(toe,crest,HalfRamp*2,.45f,1,true);
            foreach(float z in new[]{-5.82f,0,5.82f}){
                Box(new Vector3(0,Top-.83f,z),new Vector3(9.67f,.46f,1.05f),0);
                foreach(int side in new[]{-1,1})Pier(side*4.06f,z,Top-1,.86f);
            }
            for(int j=1;j<4;j++){
                var at=Vector3.Lerp(toe,crest,.25f*j);
                Box(at-.59f*Y,new Vector3(5.8f,.38f,.77f),0);
                foreach(int side in new[]{-1,1})Pier(side*2.31f,at.z,at.y-.7f,.65f);
            }
            foreach(int side in new[]{-1,1}){
                var x=side*(HalfWidth-.11f)*X;
                var w=side*(HalfRamp-.11f)*X;
                Rail(crest+x,basePoint+x+7*Z,6);
                Rail(crest+x,crest+w,1);
                Rail(toe+w,crest+w,9);
            }
            Rail(basePoint-5.14f*X+6.9f*Z,basePoint+5.14f*X+6.9f*Z,5);
            var m=new Mesh{name="PALA raised platform",hideFlags=HideFlags.HideAndDontSave};
            m.SetVertices(vertices);m.SetUVs(0,tex);m.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)m.SetTriangles(faces[i],i,false);
            m.RecalculateBounds();m.RecalculateNormals();m.RecalculateTangents();return m;
        }
    }
}
