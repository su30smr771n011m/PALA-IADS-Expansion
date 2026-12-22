using System;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.SavedMission;

namespace Pala.Sites;

// All dimensions below are local to the engine's registered scenery. Keep
// its box collider, grass removal, selection, faction rules and persistence.
// Only instances with a matching preset key AND member name receive the skin.
internal sealed class HouseSkin : MonoBehaviour {
    static readonly List<HouseSkin> instances=new();
    MeshFilter filter;
    MeshRenderer display;
    Mesh before, custom;
    Material[] original, applied;
    Unit owner;
    string label;
    internal void Show(Unit unit,Piece part,Mesh shape,Material[] surface){
        if(!filter){
            owner=unit;
            filter=GetComponent<MeshFilter>();display=GetComponent<MeshRenderer>();
            before=filter.sharedMesh;original=display.sharedMaterials;
            instances.Add(this);
        }
        if(filter.sharedMesh!=before && filter.sharedMesh!=custom)return;
        label=part.Name;custom=shape;
        // A new map may provide a new local window material for a cached mesh.
        if(filter.sharedMesh==shape && applied==surface)return;
        filter.sharedMesh=shape;display.sharedMaterials=surface;applied=surface;
    }
    internal static void Prune(){
        for(int i=instances.Count-1;i>=0;i--){
            var skin=instances[i];
            if(!skin){instances.RemoveAt(i);continue;}
            var s=skin.owner?skin.owner.SavedUnit:null;
            if(s!=null && Surfaces.Read(s,out var p,out _,out var k)&&(p.Pieces[k].House||p.Pieces[k].Fence)&&p.Pieces[k].Name==skin.label)continue;
            skin.Restore();
        }
    }
    void Restore(){
        if(filter && display && filter.sharedMesh==custom){
            filter.sharedMesh=before;display.sharedMaterials=original;applied=null;
        }
    }
    void OnDestroy(){instances.Remove(this);}
}

internal static class Architecture {
    static readonly Dictionary<string,Mesh> library=new();
    static Material[] stock, annex;
    // The same highrise sheet is used on the naval map's single-storey suburban
    // houses. Only borrow the loaded renderer's material. Its mesh, scene
    // building index, collision and destruction components stay with the map.
    static MapSettings donorMap;
    static Material[] rooms;
    static void ForgetMap(){
        if(donorMap)donorMap.BeforeDestroy-=ForgetMap;
        donorMap=null;
        if(rooms!=null && rooms[1])UnityEngine.Object.Destroy(rooms[1]);
        rooms=null;
    }
    static bool RoomWindows(string name){
        if(name=="Checkpoint" || name=="Kitchen" || name=="Canteen")return false;
        var map=LevelInfo.i?LevelInfo.i.LoadedMapSettings:null;
        if(!map)return false;
        if(map==donorMap)return rooms!=null && rooms[1];
        ForgetMap();
        donorMap=map;
        map.BeforeDestroy+=ForgetMap;
        // Once per map, including cameras with a distant or inactive city LOD.
        // No per-renderer material instantiation, Resources load or file lookup.
        var slots=new List<Material>(6);
        foreach(var r in map.GetComponentsInChildren<MeshRenderer>(true)){
            if(!r)continue;
            r.GetSharedMaterials(slots);
            foreach(var m in slots){
                if(!m || !m.shader || !m.shader.isSupported || !m.HasProperty("_BaseMap"))continue;
                var tex=m.GetTexture("_BaseMap");
                if(!tex || tex.width!=2048 || tex.height!=512 || tex.name!="highrise_b")continue;
                if(m.name!="highrise" && m.name!="highrise (Instance)")continue;
                // The old parallax offset on the city wall could sweep across
                // the entire crop at street height. The new jambs cast the shadow.
                var windows=new Material(m){name="PALA rooms",hideFlags=HideFlags.HideAndDontSave};
                windows.DisableKeyword("_PARALLAXMAP");
                windows.SetFloat("_Parallax",0);
                windows.SetFloat("_Smoothness",.55f);
                windows.SetColor("_BaseColor",new Color(.63f,.70f,.73f,1));
                windows.SetColor("_EmissionColor",new Color(.11f,.105f,.082f,1));
                rooms=new[]{annex[0],windows,annex[2],annex[3]};
                return true;
            }
        }
        return false;
    }
    internal static bool Resolve(Piece part,out Mesh mesh,out Material[] mats){
        if(part.Fence)return Fencing.Resolve(part,out mesh,out mats);
        mesh=null;mats=null;
        if(stock==null || !stock[0] || !stock[1] || !stock[2]){
            if(!Encyclopedia.Lookup.TryGetValue("guardTower1",out var tower)||!tower||!tower.unitPrefab||
                !tower.unitPrefab.TryGetComponent<MeshRenderer>(out var renderer))return false;
            Material trim=null,glass=null;
            foreach(var m in renderer.sharedMaterials){
                if(!m)continue;
                if(m.name.StartsWith("buildings_trim1",StringComparison.Ordinal))trim=m;
                if(m.name.StartsWith("refinery",StringComparison.Ordinal))glass=m;
            }
            if(!trim||!glass)return false;
            // Keep the stock maps and attach the paint only to local
            // materials. Factory whites clip completely in bright afternoon light.
            Material Colorway(string label,Color color){
                var m=new Material(trim){name=label,hideFlags=HideFlags.HideAndDontSave};
                m.SetColor("_BaseColor",color);return m;
            }
            stock=new[]{Colorway("PALA plaster",new Color(.58f,.555f,.494f,1)),glass,
                         Colorway("PALA olive metal",new Color(.105f,.145f,.115f,1))};
            var metal=Colorway("PALA standing seam",new Color(.255f,.30f,.295f,1));
            metal.SetFloat("_Smoothness",.29f);
            var glasslite=new Material(glass){name="PALA service glazing",hideFlags=HideFlags.HideAndDontSave};
            if(glasslite.HasProperty("_SmoothnessFactor"))glasslite.SetFloat("_SmoothnessFactor",.53f);
            annex=new[]{Colorway("PALA lime",new Color(.59f,.579f,.55f,1)),glasslite,
                      metal,Colorway("PALA masonry",new Color(.412f,.45f,.427f,1))};
            ForgetMap();
        }
        bool residential=RoomWindows(part.Name);
        mats=residential?rooms:part.Name=="Checkpoint"?stock:annex;
        // Separate UVs for the original refinery fallback, even when a map
        // finishes loading between creation of the preview and the scene unit.
        var key=residential?part.Name+"/rooms":part.Name;
        if(!library.TryGetValue(key,out mesh)||!mesh)library[key]=mesh=new Shell().Build(part,residential);
        return true;
    }
    internal static void Apply(Unit unit,Piece part){
        if(!unit || !unit.TryGetComponent<MeshRenderer>(out var r) || !unit.TryGetComponent<MeshFilter>(out var f) ||
            !Resolve(part,out var shape,out var surface))return;
        if(!unit.TryGetComponent<HouseSkin>(out var instance)){
            if(!f.sharedMesh || !r.sharedMaterial || !r.sharedMaterial.name.StartsWith(part.Fence?"buildings_trim1":"Containers",StringComparison.Ordinal))return;
            instance=unit.gameObject.AddComponent<HouseSkin>();
        }
        instance.Show(unit,part,part.Fence?Fencing.Graded(shape,unit.transform.rotation):shape,surface);
    }
    // UV bands measured on the native depot, concrete walls, plant and
    // control tower. Keep native texture maps including normal and metal.
    sealed class Shell {
        readonly List<Vector3> xyz=new();
        readonly List<Color32> paint=new();
        readonly List<Vector2> uv=new();
        readonly List<int>[] faces={new(),new(),new(),new()};
        static readonly Vector3 Y=Vector3.up,X=Vector3.right,Z=Vector3.forward;
        const float End=6.095f;
        readonly struct Band {
            internal readonly float Low,High,Start,PerMetre;
            internal readonly int Slot;
            internal Band(float a,float b,float c,float d,int slot=0){Low=a;High=b;Start=c;PerMetre=d;Slot=slot;}
        }
        static readonly Band Slab=new(.637f,.797f,.05f,.051f), Sill=new(.402f,.496f,.06f,.063f),
            Tin=new(.907f,.995f,.108f,.04f), Base=new(.512f,.610f,.02f,.061f),
            Lip=new(.827f,.883f,.037f,.066f), Shade=new(.275f,.36f,.492f,.05f),
            Glass=new(.643f,.763f,.0125f,.052f,1), Door=new(.906f,.986f,.158f,.1f,2),
            Slats=new(.258f,.371f,.10f,.105f,2);
        void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,Band band,float width=0,float phase=0){
            int i=xyz.Count;
            xyz.Add(a);xyz.Add(b);xyz.Add(c);xyz.Add(d);
            var f=faces[band.Slot];
            bool normal=Vector3.Dot(Vector3.Cross(b-a,d-a),outward)>0;
            f.Add(i);f.Add(i+(normal?1:2));f.Add(i+(normal?2:1));
            f.Add(i);f.Add(i+(normal?2:3));f.Add(i+(normal?3:2));
            float u=band.Start+phase;
            float v=u+(width>0?width:(b-a).magnitude*band.PerMetre);
            uv.Add(new Vector2(u,band.Low));uv.Add(new Vector2(v,band.Low));
            uv.Add(new Vector2(v,band.High));uv.Add(new Vector2(u,band.High));
            for(int j=0;j<4;j++)paint.Add(new Color32(255,255,255,255));
        }
        void Wall(Vector3 normal,float offset,float left,float right,float bottom,float top,Band b,float width=0,float phase=0){
            var side=Vector3.Cross(normal,Y);
            Vector3 a=normal*offset+side*left+Y*bottom;
            Vector3 r=side*(right-left),h=Y*(top-bottom);
            Panel(a,a+r,a+r+h,a+h,normal,b,width,phase);
        }
        void Roof(float xmin,float xmax,float zmin,float zmax,float lo,float hi,Band band,bool underside=false){
            var a=X*xmin+Y*lo+Z*zmin;var b=X*xmin+Y*lo+Z*zmax;
            Vector3 up=X*(xmax-xmin)+Y*(hi-lo);
            Panel(a,b,b+up,a+up,underside?-Y:Y,band);
        }
        void Block(float x1,float x2,float z1,float z2,float y1,float y2,Band side,Band top,bool soffit=false){
            Wall(X,x2,z1,z2,y1,y2,side);
            Wall(-X,-x1,-z2,-z1,y1,y2,side);
            Wall(Z,z2,-x2,-x1,y1,y2,side);
            Wall(-Z,-z1,x1,x2,y1,y2,side);
            Roof(x1,x2,z1,z2,y2,y2,top);
            if(soffit)Roof(x1,x2,z1,z2,y1,y1,Shade,true);
        }
        // Existing sentry hut retained at the guardTower1 paint and scale.
        void Checkpoint(){
            const float depth=1.219f,over=.11f,top=1.295f,eave=top-.14f;
            float head=eave,y=grade;
            void FrontGate(Vector3 n,float a,float b){
                if(b-a<.005f)return;
                float bottom=y+.89f,high=head-.24f;
                Wall(n,depth,a,b,y,bottom,Sill);
                Wall(n,depth,a,b,high,head,Slab);
                int count=Mathf.Max(1,Mathf.RoundToInt((b-a)/2.44f));
                float pitch=(b-a)/count;
                for(int j=0;j<count;j++){
                    float m=a+(j+.5f)*pitch,side=pitch*.40f;
                    Wall(n,depth,a+j*pitch,m-side,bottom,high,Slab);
                    Wall(n,depth,m-side,m+side,bottom,high,Glass,.077f,(j%3)*.08984f);
                    Wall(n,depth,m+side,a+(j+1)*pitch,bottom,high,Slab);
                }
            }
            const float centre=-4.876f,half=.63f,margin=End/5f,w=half+.34f;
            float h=Mathf.Min(2.31f,eave-y-.26f);
            FrontGate(X,-End,centre-margin);
            Wall(X,depth,centre-margin,centre-half,y,head,Slab);
            Wall(X,depth,centre+half,centre+margin,y,head,Slab);
            Wall(X,depth,centre-half,centre+half,y,y+h,Door,.094f);
            float latch=centre+(half-.12f);
            Wall(X,depth+.019f,latch-.04f,latch+.04f,y+.92f,y+1.21f,Lip);
            Wall(X,depth,centre-half,centre+half,y+h,head,Slab);
            FrontGate(X,centre+margin,End);
            Block(depth-.035f,depth+.82f,centre-w,centre+w,y+h,y+h+.135f,Lip,Tin,true);
            Block(depth-.015f,depth+.78f,centre-w,centre+w,y-.40f,y+.19f,Base,Slab);
            FrontGate(-X,-End,End);
            for(int sign=-1;sign<=1;sign+=2){
                var n=Z*sign;
                Wall(n,End,-depth,depth,grade,eave,Slab);
                Wall(n,End+.005f,-.61f,.61f,eave-.99f,eave-.48f,Slats);
                Wall(n,End,-depth,depth,grade-1,grade,Base);
                Wall(X*sign,depth,-End,End,grade-1,grade,Base);
                Wall(X*sign,depth+over,-End-over,End+over,eave,eave+.14f,Lip);
                for(int edge=-1;edge<=1;edge+=2){
                    var a=n*(End+over)+Y*eave+X*edge*(depth+over);
                    var b=n*(End+over)+Y*eave;
                    Panel(a,b,b+.14f*Y,a+.14f*Y,n,Lip);
                }
            }
            Roof(-depth-over,0,-End-over,End+over,eave+.14f,top,Tin);
            Roof(0,depth+over,-End-over,End+over,top,eave+.14f,Tin);
            Roof(-depth-over,depth+over,-End-over,End+over,eave,eave,Shade,true);
        }
        // From the depot trim sheet. Use the plain concrete interior on
        // returns, the low weathered band on decks, folded steel on roofs.
        static readonly Band Skin=new(.666f,.785f,.015f,.044f),
            Course=new(.505f,.603f,.255f,.044f),
            Cap=new(.825f,.878f,.16f,.043f,3),
            Skirt=new(.513f,.596f,.057f,.039f,3),
            Flat=new(.021f,.184f,.11f,.035f,2),
            Seam=new(.908f,.994f,.019f,.033f,2),
            Reveal=new(.813f,.869f,.017f,.048f,3),
            Grille=new(.354f,.391f,.017f,.080f,2),
            Leaf=new(.659f,.774f,.357f,.055f,2);
        const float D=3.763f, Top=3.886f, E=End+.19f, Rim=D+.19f;
        bool map;
        float grade;
        void Fill(Vector3 n,float d,float a,float b,float lo,float hi,Band band){
            if(hi>lo+.001f && b>a+.001f)
                Wall(n,d,a,b,lo,hi,band,0,(a+End)*band.PerMetre);
        }
        // A real reveal casts a small sill shadow, even with parallax off.
        // A group shares four returns instead of one surround per pane.
        void Recess(Vector3 n,float d,float a,float b,float y,float top,float step){
            var side=Vector3.Cross(n,Y);
            var p=d*n+side*a+Y*y;
            var w=side*(b-a);var h=Y*(top-y);var r=-n*step;
            Panel(p,p+w,p+w+r,p+r,Y,Reveal);
            Panel(p+h,p+h+w,p+h+w+r,p+h+r,-Y,Reveal);
            Panel(p,p+r,p+r+h,p+h,side,Reveal);
            Panel(p+w,p+w+r,p+w+r+h,p+w+h,-side,Reveal);
        }
        void Glaze(Vector3 n,float d,float a,float b,float lo,float hi,int pattern,bool deep){
            if(deep){Recess(n,d,a,b,lo,hi,.105f);d-=.105f;}
            // Cut on authored mullions. Keep service panels, AC units
            // and neighbouring bays out of the glass at normal mip.
            if(map){
                int i=pattern%3;
                float x=i==0?518f:i==1?758f:841f;
                float y=(i==0?7:i==1?2:5)*51.2f;
                bool triple=b-a>2.91f;
                Wall(n,d,a,b,lo,hi,new Band(1-(y+31)/512f,1-(y+8.8f)/512f,x/2048f,0,1),
                    (triple?65:45)/2048f);
            }else{
                bool wide=b-a>2.05f;
                float start=wide?389f:427f;
                // Two rows of panes and the original horizontal meeting rail.
                Wall(n,d,a,b,lo,hi,new Band(1-631/2048f,1-551/2048f,start/2048f,0,1),
                    (wide?167:90)/2048f);
            }
        }
        void Run(Vector3 n,float d,float a,float b,float lo,float hi,int count,float width,
                 float sill,float lintel,int pattern,bool deep=true,bool vent=false){
            if(count==0){Fill(n,d,a,b,lo,hi,Skin);return;}
            Fill(n,d,a,b,lo,sill,Skin);
            Fill(n,d,a,b,lintel,hi,Skin);
            float pitch=(b-a)/count;
            float cursor=a;
            for(int j=0;j<count;j++){
                float left=a+(j+.5f)*pitch-width*.5f;
                Fill(n,d,cursor,left,sill,lintel,Skin);
                cursor=left+width;
                if(vent)Fill(n,d,left,cursor,sill,lintel,Grille);
                else Glaze(n,d,left,cursor,sill,lintel,pattern+j,deep);
            }
            Fill(n,d,cursor,b,sill,lintel,Skin);
        }
        // Where a porch or a step meets a wall, omit the hidden back plane.
        void Apron(float l,float r,float x,float lo,float hi,Band edge,Band top,bool soffit){
            Fill(X,x,l,r,lo,hi,edge);
            Wall(Z,r,-x,-D,lo,hi,edge);
            Wall(-Z,-l,D,x,lo,hi,edge);
            Roof(D,x,l,r,hi,hi,top);
            if(soffit)Roof(D,x,l,r,lo,lo,Shade,true);
        }
        void Lobby(float centre,float surround,float half,float head,float shadeLeft,float shadeRight,
                   float projection,bool doubleDoor,bool gallery=false){
            float floor=grade+.16f,stop=floor+2.08f;
            float a=centre-half,b=centre+half;
            float r=D-.21f;
            Fill(X,D,centre-surround,a,grade-1,head,Course);
            Fill(X,D,b,centre+surround,grade-1,head,Course);
            Fill(X,D,a,b,stop,head,Course);
            Recess(X,D,a,b,floor,stop,.21f);
            Fill(X,r,a,b,floor,stop,Leaf);
            if(doubleDoor)Fill(X,r+.012f,centre-.025f,centre+.025f,floor,stop,Cap);
            float latch=doubleDoor?centre+.109f:b-.135f;
            Fill(X,r+.024f,latch-.04f,latch+.04f,floor+.89f,floor+1.19f,Lip);
            Fill(X,D,a,b,grade-1,floor,Skirt);
            Apron(centre-surround,centre+surround,D+.76f,grade-.40f,floor,Skirt,Sill,false);
            float soffit=stop+(gallery?.39f:.19f);
            Apron(shadeLeft,shadeRight,D+projection,soffit,soffit+.16f,Cap,Flat,true);
            if(gallery){
                // Line up the covered walk with the solid piers between the
                // sleeping bays. Keep the step clear along the entire approach.
                float middle=(centre+surround+End)/2;
                Block(D+.47f,D+.69f,middle-.11f,middle+.11f,grade-.36f,soffit,Course,Sill);
                Block(D+.47f,D+.69f,End-.36f,End-.14f,grade-.36f,soffit,Course,Sill);
            }
        }
        // Each entrance replaces a real gap in its wall, including the
        // foundation. Keep the same local +X approaches and door centres.
        void StreetBase(float a,float b,float h){
            Fill(X,D,-End,a,grade-1,grade+h,Skirt);
            Fill(X,D,b,End,grade-1,grade+h,Skirt);
            Fill(-X,D,-End,End,grade-1,grade+h,Skirt);
            Fill(Z,End,-D,D,grade-1,grade+h,Skirt);
            Fill(-Z,End,-D,D,grade-1,grade+h,Skirt);
        }
        void Parapet(float height,float gutter,float toe){
            // A single annulus and a lower, inset deck keep the coping
            // silhouette continuous at every corner.
            for(int s=-1;s<=1;s+=2){
                Fill(X*s,Rim,-E,E,toe,height,Cap);
                Fill(-X*s,-D,-End,End,gutter,height,Reveal);
                Fill(Z*s,E,-Rim,Rim,toe,height,Cap);
                Fill(-Z*s,-End,-D,D,gutter,height,Reveal);
            }
            Roof(-D,D,-End,End,gutter,gutter,Flat);
            Roof(-Rim,-D,-E,E,height,height,Lip);
            Roof(D,Rim,-E,E,height,height,Lip);
            Roof(-D,D,-E,-End,height,height,Lip);
            Roof(-D,D,End,E,height,height,Lip);
            Roof(-Rim,Rim,-E,E,toe,toe,Shade,true);
        }
        void Office(bool main){
            float deck=Top-.39f,head=Top-.56f;
            float storey=(head-grade)/2;
            float level=grade+storey;
            float door=main?0:-4.876f,half=main?1.46f:1.08f;
            float l=door-half,r=door+half;
            StreetBase(l,r,.48f);
            for(int j=0;j<2;j++){
                float y=grade+storey*j;
                float lo=j==0?grade+.48f:level+.065f,hi=j==0?level-.065f:head;
                float sill=y+1.02f,lintel=y+2.37f;
                // Waiting room and offices above. Personnel has its own
                // stair at the end, with the upper landing facing the entry.
                if(main){
                    Run(X,D,-End,l,lo,hi,1,3.19f,sill,lintel,1+j);
                    Run(X,D,r,End,lo,hi,1,3.19f,sill,lintel,2+j);
                }else{
                    Fill(X,D,-End,l,lo,hi,Skin);
                    Run(X,D,r,End,lo,hi,3,2.20f,sill,lintel,2+j);
                }
                if(j==1){
                    // A deep upper landing sits directly over the outer doors.
                    float t=main?.98f:.72f;
                    Fill(X,D,l,door-t,lo,hi,Course);
                    Fill(X,D,door+t,r,lo,hi,Course);
                    Fill(X,D,door-t,door+t,lo,lo+.25f,Skirt);
                    Fill(X,D,door-t,door+t,lintel+.12f,hi,Course);
                    Recess(X,D,door-t,door+t,lo+.25f,lintel+.12f,.26f);
                    Glaze(X,D-.26f,door-t,door+t,lo+.25f,lintel+.12f,0,false);
                    Fill(X,D-.231f,door-t,door+t,sill+.18f,sill+.26f,Cap);
                }
                Run(-X,D,-End,End,lo,hi,main?4:3,main?2.04f:2.52f,sill,lintel,j,false);
                Run(Z,End,-D,D,lo,hi,2,2.10f,sill,lintel,j,false);
                if(main)Run(-Z,End,-D,D,lo,hi,2,2.1f,sill,lintel,1+j,false);
                else Run(-Z,End,-D,D,lo,hi,1,2.31f,sill+.36f,lintel,1+j);
            }
            Lobby(door,half,main?.98f:.63f,level-.065f,
                main?-2.18f:-End,main?2.18f:-3.56f,main?1.32f:.82f,main);
            for(int s=-1;s<=1;s+=2){
                Fill(X*s,D,-End,End,level-.065f,level+.065f,Cap);
                Fill(Z*s,End,-D,D,level-.065f,level+.065f,Cap);
            }
            Parapet(Top,deck,head);
            if(main){
                Block(-2.82f,-.71f,-4.82f,-1.63f,deck,Top+.715f,Course,Flat);
                Block(-2.92f,-.61f,-4.92f,-1.53f,Top+.715f,Top+.83f,Cap,Seam);
                Fill(X,-.686f,-4.64f,-1.87f,Top+.065f,Top+.52f,Grille);
            }
        }
        // Keep roof slopes, rake caps and the eaves on the very same ridge.
        // The gable vertices stop at the soffit rather than intruding through it.
        void Pitched(float ridge,float pitch){
            float edge=Top-pitch-.15f;
            float rate=pitch/(Rim-ridge);
            float slope=pitch/(Rim+ridge);
            Roof(-Rim,ridge,-E,E,edge+.15f,Top,Seam);
            Roof(ridge,Rim,-E,E,Top,edge+.15f,Seam);
            for(int s=-1;s<=1;s+=2){
                Vector3 n=s*Z;
                Vector3 start=n*E-X*Rim+Y*edge,mid=n*E+X*ridge+Y*(edge+pitch),end=n*E+X*Rim+Y*edge;
                Panel(start,mid,mid+.15f*Y,start+.15f*Y,n,Cap);
                Panel(mid,end,end+.15f*Y,mid+.15f*Y,n,Cap);
                Fill(X*s,Rim,-E,E,edge,edge+.15f,Cap);
                Fill(X*s,D,-End,End,edge,edge+(s>0?rate:slope)*.19f,Course);
                // The upper wall is a trapezoid at either side of the ridge.
                var l=n*End-X*D+Y*edge;var c=n*End+X*ridge+Y*edge;var r=n*End+X*D+Y*edge;
                Panel(l,c,c+Y*pitch,l+Y*(slope*.19f),n,Course);
                Panel(c,r,r+Y*(rate*.19f),c+Y*pitch,n,Course);
            }
            Roof(-Rim,ridge,-E,E,edge,edge+pitch,Shade,true);
            Roof(ridge,Rim,-E,E,edge+pitch,edge,Shade,true);
        }
        void LowWing(string name){
            bool mess=name=="Canteen",plant=name=="Kitchen",bunk=name=="Barracks";
            float pitch=mess?.23f:plant?.44f:bunk?.47f:.68f;
            float ridge=mess?-.64f:plant?1.69f:bunk?-1.32f:0;
            float head=Top-pitch-.15f;
            float sill=grade+(mess?.46f:plant?.82f:.58f);
            float door=mess?4.06f:-4.876f,half=mess?1.30f:1.08f;
            float l=door-half,r=door+half;
            StreetBase(l,r,sill-grade);
            float y=grade+.99f,h=grade+2.34f;
            if(mess){
                // Three glazed dining bays turn the corner. The raised
                // roof monitor vents the occupied length of the hall.
                Run(X,D,-End,l,sill,head,3,2.57f,y-.13f,h+.29f,1);
                Fill(X,D,r,End,sill,head,Skin);
                Run(-Z,End,-D,D,sill,head,2,2.56f,y-.13f,h+.29f,0);
                Run(Z,End,-D,D,sill,head,1,2.35f,y+.45f,h,0);
                Run(-X,D,-End,End,sill,head,4,2.11f,y-.13f,h+.29f,0,false);
                float lift=Top+.67f;
                Block(-1.8f,.39f,-4.98f,3.04f,Top-.16f,lift,Cap,Flat);
                Fill(X,.405f,-4.71f,2.77f,Top+.085f,lift-.105f,Grille);
                Block(-1.94f,.53f,-5.11f,3.17f,lift,Top+.81f,Cap,Seam);
            }else{
                Fill(X,D,-End,l,sill,head,Skin);
                if(plant){
                    // Pass windows face the mess. A pair of vents and an
                    // offset extraction stack share the service end.
                    Run(X,D,r,2.50f,sill,head,2,2.27f,y+.57f,h+.14f,1);
                    Run(X,D,2.50f,End,sill,head,1,2.01f,y+.19f,h+.14f,0,false,true);
                    Run(-X,D,-End,End,sill,head,2,2.62f,y+.91f,h+.22f,0,false,true);
                    Run(-Z,End,-D,D,sill,head,1,2.74f,y+.63f,h+.14f,0);
                    Run(Z,End,-D,D,sill,head,1,2.53f,y+.14f,h+.21f,0,false,true);
                    Block(.82f,1.90f,3.12f,4.42f,Top-.27f,Top+.67f,Cap,Flat);
                    Block(.71f,2.01f,3.01f,4.53f,Top+.67f,Top+.81f,Cap,Seam);
                    Fill(X,1.917f,3.19f,4.35f,Top+.17f,Top+.61f,Grille);
                }else{
                    // A communal bunk room opens onto a long covered walk.
                    Run(X,D,r,End,sill,head,bunk?2:3,bunk?3.68f:2.19f,y,h,bunk?0:1);
                    Run(-X,D,-End,End,sill,head,bunk?3:4,bunk?3.03f:2.17f,y,h,bunk?1:0,false);
                    Run(Z,End,-D,D,sill,head,bunk?1:2,bunk?3.18f:2.03f,y,h,2,false);
                    Run(-Z,End,-D,D,sill,head,1,2.23f,y+.85f,h+.19f,1,false,bunk);
                }
            }
            Lobby(door,half,mess?.98f:.63f,head,mess?2.67f:-End,mess||bunk?End:plant?-3.46f:-3.60f,.82f,mess,bunk);
            Pitched(ridge,pitch);
        }
        internal Mesh Build(Piece part,bool residential){
            string name=part.Name;
            grade=-part.Foundation;
            map=residential;
            if(name=="Checkpoint"){
                Checkpoint();
            }else if(name=="Headquarters" || name=="Personnel")Office(name=="Headquarters");
            else LowWing(name);
            var mesh=new Mesh{name="PALA house "+name};
            mesh.SetVertices(xyz);mesh.SetUVs(0,uv);mesh.SetColors(paint);mesh.subMeshCount=name=="Checkpoint"?3:4;
            for(int i=0;i<mesh.subMeshCount;i++)mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            foreach(var v in mesh.normals)if(v.sqrMagnitude<.4f)throw new InvalidOperationException("Invalid surface "+name);
            return mesh;
        }
    }
}


