using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using NuclearOption.MissionEditorScripts.Buttons;
using Object = UnityEngine.Object;

namespace Pala.Sites;

// Visuals only. A native unit clone runs Awake before its colliders can be
// disabled. Read the packed prefab's meshes, never its gameplay components.
internal sealed class Preview : IDisposable
{
    const HideFlags Private = HideFlags.HideAndDontSave;
    static readonly Color Mint = new Color32(160,225,172,255);
    static readonly Color Alert = new Color32(255,159,99,255);

    readonly List<Member> members = new();
    readonly List<Material> owned = new();
    readonly Dictionary<Material, Material> tints = new();
    GameObject world, ui;
    Transform paths;
    Mesh ink;
    Material bank, machine, invalid;
    TextMeshProUGUI caption;
    RectTransform plaque, focus;
    Image accent;
    int lastBad = int.MinValue;
    bool disposed;
    readonly Plan plan;
    internal Preview(Plan from){plan=from;}

    sealed class Member
    {
        internal UnitDefinition definition;
        internal Transform root;
        internal MeshFilter fence;
        internal Mesh flat;
        internal readonly List<Part> parts = new();
        internal bool red;
        internal void Highlight(bool on)
        {
            if (red==on) return;
            red=on;
            foreach (Part part in parts)
                if (part.renderer) part.renderer.sharedMaterials=on ? part.alarm : part.normal;
        }
    }

    sealed class Part
    {
        internal MeshRenderer renderer;
        internal Material[] normal,alarm;
    }

    static GameObject Child(string name, Transform parent)
    {
        var go=new GameObject(name){hideFlags=Private};
        go.transform.SetParent(parent,false);
        return go;
    }

    static MeshRenderer Display(GameObject go,Mesh mesh)
    {
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>();
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.receiveShadows=false;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        return r;
    }

    Material Own(Shader shader,string label)
    {
        var mat=new Material(shader){name="PALA preview "+label,hideFlags=Private};
        owned.Add(mat);
        return mat;
    }

    Material Solid(string label, Color diffuse, Color glow)
    {
        var m=Own(Shader.Find("Universal Render Pipeline/Lit"),label);
        m.SetColor("_BaseColor",diffuse);
        m.SetFloat("_Smoothness",.15f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor",glow);
        m.enableInstancing=true;
        return m;
    }

    // Reference the stock albedo, normals, AO, detail layers and net cutouts.
    // The bank's EarthCover is normally tinted by a terrain sampler on Awake.
    // A subdued green stands in for that sample on this renderer-only preview.
    Material Surface(Material source,Material fallback)
    {
        if (!source) return fallback;
        if (!source.HasProperty("_BaseColor")) return source;
        if (tints.TryGetValue(source,out var found)) return found;
        var mat=new Material(source){hideFlags=Private};
        owned.Add(mat);
        bool vehicle=fallback==machine;
        Color baseColor=source.GetColor("_BaseColor");
        if (!vehicle && source.name.StartsWith("EarthCover",StringComparison.Ordinal))
            baseColor=new Color32(96,123,91,255);
        else if (!vehicle && source.name.StartsWith("Dirt",StringComparison.Ordinal))
            baseColor=new Color32(117,113,82,255);
        else baseColor*=vehicle ? new Color(.85f,1f,.94f,1) : new Color(.68f,.76f,.68f,1);
        mat.SetColor("_BaseColor",baseColor);
        if (mat.HasProperty("_EmissionColor"))
        {
            // Retain the vehicle's shape in shadow without blowing out sunlit faces.
            if (vehicle) mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",vehicle ? new Color(.009f,.038f,.023f) : Color.black);
        }
        tints.Add(source,mat);
        return mat;
    }

    static Transform Branch(Transform original,Dictionary<Transform,Transform> created)
    {
        if (created.TryGetValue(original,out var t)) return t;
        t=Child(original.name,Branch(original.parent,created)).transform;
        t.localPosition=original.localPosition;
        t.localRotation=original.localRotation;
        t.localScale=original.localScale;
        created.Add(original,t);
        return t;
    }

    static bool ActivePart(Transform child,Transform root)
    {
        // The registration host and the prefab root may both be inactive.
        while (child!=root)
        {
            if (!child.gameObject.activeSelf) return false;
            child=child.parent;
        }
        return true;
    }

    Member Build(UnitDefinition def,int index)
    {
        var item=new Member{definition=def,root=Child(def ? def.jsonKey : "Missing",world.transform).transform};
        if (!def || !def.unitPrefab) return item;
        Mesh skin;Material[] materials;
        if(((plan.Pieces[index].House||plan.Pieces[index].Fence) && Architecture.Resolve(plan.Pieces[index],out skin,out materials))||
            (plan.Pieces[index].Deck && Viaduct.Resolve(out skin,out materials))){
            var display=Display(item.root.gameObject,skin);
            var cover=new Part{renderer=display,normal=materials,alarm=new Material[materials.Length]};
            for(int i=0;i<materials.Length;i++)cover.alarm[i]=invalid;
            if(plan.Pieces[index].Fence){item.fence=display.GetComponent<MeshFilter>();item.flat=skin;}
            display.sharedMaterials=materials;
            item.parts.Add(cover);
            return item;
        }
        var prefab=def.unitPrefab.transform;
        item.root.localScale=prefab.localScale;
        var nodes=new Dictionary<Transform,Transform>{{prefab,item.root}};
        var lower=new HashSet<Renderer>();
        foreach (var g in prefab.GetComponentsInChildren<LODGroup>(true))
        {
            var levels=g.GetLODs();
            for (int i=1;i<levels.Length;++i) foreach (var r in levels[i].renderers) if (r) lower.Add(r);
            if (levels.Length>0) foreach (var r in levels[0].renderers) if (r) lower.Remove(r);
        }
        foreach (var source in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!source.enabled || source.forceRenderingOff || lower.Contains(source) ||
                source.gameObject.layer==18 || !ActivePart(source.transform,prefab)) continue;
            var f=source.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh) continue;
            var mats=source.sharedMaterials;
            if (mats.Length==0 || !Array.Exists(mats,m=>m)) continue;
            var target=Branch(source.transform,nodes);
            var p=new Part{
                renderer=Display(target.gameObject,f.sharedMesh),
                normal=new Material[mats.Length], alarm=new Material[mats.Length]
            };
            var baseMaterial=def is VehicleDefinition ? machine : bank;
            for (int i=0;i<mats.Length;i++)
            {
                p.normal[i]=Surface(mats[i],baseMaterial);
                p.alarm[i]=invalid;
            }
            p.renderer.sharedMaterials=p.normal;
            item.parts.Add(p);
        }
        return item;
    }

    void Create()
    {
        world=Child("PALA site preview",Datum.origin);
        bank=Solid("earthworks",new Color32(53,72,54,255),Color.black);
        machine=Solid("vehicle",new Color32(68,86,74,255),new Color(.009f,.038f,.023f));
        invalid=Solid("obstruction",new Color32(188,64,31,255),new Color(.18f,.026f,.007f));
        var line=Own(Shader.Find("Universal Render Pipeline/Particles/Unlit"),"lanes");
        line.renderQueue=3000;
        line.SetTexture("_BaseMap",Texture2D.whiteTexture);
        line.SetColor("_BaseColor",Color.white);
        line.SetFloat("_Surface",1f);
        line.SetFloat("_Blend",0f);
        line.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        line.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        line.SetFloat("_ZWrite",0f);
        line.SetFloat("_Cull",0f);
        line.SetFloat("_ColorMode",0f);
        line.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        line.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        ink=new Mesh{name="PALA guide",hideFlags=Private};
        ink.MarkDynamic();
        paths=Child("Approaches",world.transform).transform;
        Display(paths.gameObject,ink).sharedMaterial=line;
        CreateUI();
    }

    // Project guide knots only when they actually change. A long straight leg
    // needs intermediate samples too. Missing terrain breaks the polyline.
    readonly List<Vector3> vertices=new(2048);
    readonly List<Color32> colors=new(2048);
    readonly List<int> indices=new(4096);
    readonly List<Vector3> run=new(128);
    readonly List<Vector3> previous=new(256);
    readonly List<int> lengths=new(16);
    Vector3 start;
    Quaternion heading;
    bool hasRoads;

    bool Same(Vector3 origin,Quaternion yaw,IReadOnlyList<Vector3[]> roads)
    {
        if (!hasRoads || !start.Equals(origin) || !heading.Equals(yaw) ||
            (roads?.Count??0)!=lengths.Count || !paths.position.Equals(origin)) return false;
        int point=0;
        for (int i=0;i<lengths.Count;i++)
        {
            var road=roads[i];
            if ((road?.Length??0)!=lengths[i]) return false;
            for (int j=0;j<lengths[i];j++) if (!previous[point++].Equals(road[j])) return false;
        }
        return true;
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
    {
        int k=vertices.Count;
        vertices.Add(a-start); vertices.Add(b-start); vertices.Add(c-start); vertices.Add(d-start);
        colors.Add(color); colors.Add(color); colors.Add(color); colors.Add(color);
        indices.Add(k); indices.Add(k+1); indices.Add(k+2);
        indices.Add(k); indices.Add(k+2); indices.Add(k+3);
    }

    static Vector3 Side(Vector3 a,Vector3 b)=>Vector3.Cross(Vector3.up,b-a).normalized;

    void Flush()
    {
        Vector3 left=default,right=default;
        for (int i=0;i<run.Count;i++)
        {
            var pos=run[i];
            var a=i==0 ? Vector3.zero : Side(run[i-1],pos);
            var b=i+1==run.Count ? Vector3.zero : Side(pos,run[i+1]);
            var side=(a+b).normalized;
            float dot=Vector3.Dot(side,i==0?b:a);
            side*=1.72f/Mathf.Max(.68f,dot);
            if (i>0)
            {
                Quad(left,right,pos+side,pos-side,new Color32(31,62,45,156));
                Quad(left,left+(right-left)*.105f,pos-side*.79f,pos-side,new Color32(155,224,171,187));
                Quad(right-(right-left)*.105f,right,pos+side,pos+side*.79f,new Color32(155,224,171,187));
            }
            left=pos-side;
            right=pos+side;
        }
        run.Clear();
    }

    void Guide(Vector3 origin,Quaternion yaw,IReadOnlyList<Vector3[]> roads)
    {
        if (Same(origin,yaw,roads)) return;
        hasRoads=false;
        start=origin;
        heading=yaw;
        paths.position=origin;
        previous.Clear(); lengths.Clear(); vertices.Clear(); colors.Clear(); indices.Clear(); run.Clear();
        int count=roads?.Count??0;
        for (int i=0;i<count;i++)
        {
            var road=roads[i];
            lengths.Add(road?.Length??0);
            if (road==null) continue;
            previous.AddRange(road);
            for (int j=0;j<road.Length;j++)
            {
                var b=road[j]; var a=j==0 ? b : road[j-1];
                float len=Vector3.ProjectOnPlane(b-a,Vector3.up).magnitude;
                int n=Mathf.Clamp(Mathf.CeilToInt(len/5f),1,30);
                for (int k=1;k<=n;k++)
                {
                    var at=Vector3.LerpUnclamped(a,b,(float)k/n);
                    if (!Tracks.TryGround(at,out var h)) { Flush(); continue; }
                    var p=h.point+Vector3.up*.32f;
                    if (run.Count==0 || (p-run[run.Count-1]).sqrMagnitude>.0025f) run.Add(p);
                }
            }
            Flush();
        }
        // A small heading chevron beyond the stock placement cursor.
        var nose=yaw*Vector3.forward;
        var port=yaw*Vector3.left;
        var point=origin+nose*6f+Vector3.up*.60f;
        for (int s=-1;s<=1;s+=2)
        {
            var arm=point+port*(2.1f*s)-nose*2f;
            Quad(point,arm,arm-nose*.65f,point-nose*.65f,Mint);
        }
        ink.Clear();
        if (vertices.Count>65535) ink.indexFormat=IndexFormat.UInt32;
        ink.SetVertices(vertices);
        ink.SetColors(colors);
        ink.SetTriangles(indices,0,true);
        hasRoads=true;
    }

    // A small, independent overlay, with no GraphicRaycaster or selectable
    // objects. Neither the stock panel nor the active placement owner is edited.
    static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform)){hideFlags=Private,layer=5};
        RectTransform t=(RectTransform)go.transform;
        t.SetParent(parent,false);
        t.anchorMin=t.anchorMax=anchor;
        t.sizeDelta=size;
        t.anchoredPosition=Vector2.zero;
        return t;
    }

    static Image Fill(RectTransform t,Color color)
    {
        var image=t.gameObject.AddComponent<Image>();
        image.raycastTarget=false;
        image.color=color;
        return image;
    }

    void CreateUI()
    {
        var panel=Object.FindFirstObjectByType<NewUnitPanel>();
        var host=panel ? panel.GetComponentInParent<Canvas>() : null;
        if (host) host=host.rootCanvas;
        // Inherit the editor UI's scale, render camera and visibility. All
        // descendants opt out of hit testing. Never write the parent canvas.
        var screen=Rect("PALA placement guide",host ? host.transform : null,Vector2.zero,Vector2.zero);
        ui=screen.gameObject;
        if (host)
        {
            screen.anchorMax=Vector2.one;
            screen.offsetMin=screen.offsetMax=Vector2.zero;
        }
        else
        {
            var canvas=ui.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=10;
            var scale=ui.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);
            scale.matchWidthOrHeight=.65f;
        }
        plaque=Rect("Status",screen,new Vector2(.5f,0f),new Vector2(420,38));
        plaque.anchoredPosition=new Vector2(0,79);
        Fill(plaque,new Color32(39,45,42,231));
        var stripe=Rect("State",plaque,new Vector2(0,.5f),new Vector2(4,38));
        stripe.pivot=new Vector2(0,.5f);
        accent=Fill(stripe,Mint);
        var text=Rect("Hint",plaque,Vector2.one*.5f,Vector2.zero);
        text.anchorMin=Vector2.zero;
        text.anchorMax=Vector2.one;
        text.offsetMin=new Vector2(16,0);
        text.offsetMax=new Vector2(-12,0);
        caption=text.gameObject.AddComponent<TextMeshProUGUI>();
        var sample=panel ? panel.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (sample && sample.font) caption.font=sample.font;
        caption.richText=false;
        caption.raycastTarget=false;
        caption.fontSize=18;
        caption.alignment=TextAlignmentOptions.Center;
        caption.textWrappingMode=TextWrappingModes.NoWrap;
        caption.overflowMode=TextOverflowModes.Ellipsis;

        // Brackets remain readable over water or when a hill hides the mesh.
        focus=Rect("Obstruction",screen,Vector2.one*.5f,new Vector2(44,44));
        for (int x=0;x<2;x++) for (int y=0;y<2;y++)
        {
            var pivot=new Vector2(x,y);
            for(int arm=0;arm<2;arm++)
            {
                var t=Rect("Corner",focus,pivot,arm==0?new Vector2(13,3):new Vector2(3,13));
                t.pivot=pivot;
                Fill(t,Alert);
            }
        }
        focus.gameObject.SetActive(false);
    }

    void Feedback(int badIndex,Vector3 point,string hint)
    {
        if (!ui) return;
        bool bad=badIndex!=-1;
        hint??=string.Empty;
        if (lastBad!=badIndex || !string.Equals(caption.text,hint,StringComparison.Ordinal))
        {
            lastBad=badIndex;
            caption.color=bad ? Alert : Color.white;
            accent.color=bad ? Alert : Mint;
            caption.text=hint;
            plaque.sizeDelta=new Vector2(Mathf.Clamp(caption.GetPreferredValues(hint).x+46,150,1050),38);
            plaque.gameObject.SetActive(hint.Length>0);
        }
        var owner=CameraStateManager.i;
        var camera=bad && owner ? owner.mainCamera : null;
        Vector3 v=camera ? camera.WorldToViewportPoint(point) : Vector3.zero;
        bool show=v.z>0 && v.x>=0 && v.x<=1 && v.y>=0 && v.y<=1;
        if (show)
        {
            focus.anchorMin=focus.anchorMax=new Vector2(v.x,v.y);
            focus.anchoredPosition=Vector2.zero;
        }
        if (focus.gameObject.activeSelf!=show) focus.gameObject.SetActive(show);
    }

    internal void Draw(Vector3 origin, Quaternion yaw, IReadOnlyList<UnitDefinition> definitions,
        IReadOnlyList<Vector3> positions, IReadOnlyList<Quaternion> rotations,
        IReadOnlyList<Vector3[]> roads, int badIndex, string hint)
    {
        if (disposed) return;
        if (!world) Create();
        int count=Math.Min(definitions?.Count??0,Math.Min(positions?.Count??0,rotations?.Count??0));
        for (int i=members.Count-1;i>=count;i--)
        {
            Retire(members[i].root.gameObject);
            members.RemoveAt(i);
        }
        for (int i=0;i<count;i++)
        {
            var d=definitions[i];
            if (i==members.Count) members.Add(Build(d,i));
            else if (members[i].definition!=d)
            {
                Retire(members[i].root.gameObject);
                members[i]=Build(d,i);
            }
            var m=members[i];
            m.root.SetPositionAndRotation(positions[i],rotations[i]);
            if(m.fence)m.fence.sharedMesh=Fencing.Graded(m.flat,rotations[i]);
            m.Highlight(i==badIndex);
        }
        Guide(origin,yaw,roads);
        Feedback(badIndex,badIndex>=0 && badIndex<count ? positions[badIndex] : origin,hint);
    }

    static void Retire(GameObject go)
    {
        if (!go) return;
        go.SetActive(false);
        Object.Destroy(go);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        Retire(world);
        Retire(ui);
        if (ink) Object.Destroy(ink);
        foreach (var material in owned) if (material) Object.Destroy(material);
        owned.Clear(); members.Clear(); tints.Clear();
    }
}
