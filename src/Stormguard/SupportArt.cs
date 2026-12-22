using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalStormguard;

/// <summary>
/// The support bodies use the Study 07 rigid animation. Only fold motion
/// changes vertex data. A deployed scanner turns on an ordinary transform.
/// The upperworks need one draw for Relay or three for Watchtower (including
/// the masked net), even though the latter has 179 separate moving pieces.
/// </summary>
internal sealed partial class SupportArt : MonoBehaviour
{
    const int LastFrame = 168;
    internal enum Kind { Relay, Watchtower, Lookout, Static }
    static readonly Package[] cache = new Package[4];
    static string Folder => Path.Combine(Plugin.AssetFolder,"Support");
    [SerializeField] Kind kind;
    [SerializeField] MeshFilter[] filters;
    [NonSerialized] Scratch[] scratch;
    [NonSerialized] int lastFrame = -1;
    [NonSerialized] float lastBlend;

    // The MSV supplies continuous travel. Keep Relay's discrete ladder key.
    float Sample(float phase)
    {
        float sample=Mathf.Clamp01(phase)*LastFrame;
        return kind==Kind.Relay ? Mathf.Round(sample) : sample;
    }
    internal Transform Rotor => kind==Kind.Watchtower ? filters[1].transform : null;

    static Transform Child(Transform root,string name,Vector3 point)
    {
        var go = new GameObject(name) { layer = root.gameObject.layer };
        go.transform.SetParent(root,false);
        go.transform.localPosition = point;
        return go.transform;
    }

    internal static SupportArt Attach(Transform vehicleRoot,Kind model,Material urpLitDonor,float groundOffset)
    {
        var pkg = Load(model);
        pkg.Paint(urpLitDonor);
        var art = Child(vehicleRoot,"SupportArt",Vector3.down * groundOffset).gameObject.AddComponent<SupportArt>();
        art.kind = model;
        art.filters = new MeshFilter[pkg.groups.Length];
        for (int i=0;i<art.filters.Length;++i)
        {
            var part = Child(art.transform,pkg.groups[i].ready.name,i==0?Vector3.zero:pkg.pivot).gameObject;
            var f = art.filters[i] = part.AddComponent<MeshFilter>();
            f.sharedMesh = pkg.groups[i].packed;
            part.AddComponent<MeshRenderer>().sharedMaterials = i==0 ? new[]{pkg.paint} : new[]{pkg.paint,pkg.net};
        }
        if (model==Kind.Watchtower || model==Kind.Lookout) SupportArtDeck.Apply(vehicleRoot);
        return art;
    }

    internal static void AttachWreck(Transform wreckRoot,Kind model,Material wreckMaterial,float groundOffset)
    {
        var mesh = Load(model).wreck;
        var go = Child(wreckRoot,mesh.name,Vector3.down * groundOffset).gameObject;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = wreckMaterial;
    }

    // Relay center is local to its cabin. Watchtower center is in the
    // hull-aligned pivot frame. Apply the same yaw as the visual rotor.
    internal void GetBox(float fraction,out Vector3 center,out Quaternion tilt,out Vector3 size)
    {
        var boxes=Load(kind).boxes;
        float sample=Sample(fraction);
        int frame=(int)sample;
        var a=boxes[frame];
        if (sample==frame)
        {
            center=a.center; tilt=a.tilt; size=a.size;
            return;
        }
        var b=boxes[frame+1];
        float t=sample-frame;
        center=Vector3.LerpUnclamped(a.center,b.center,t);
        tilt=Quaternion.SlerpUnclamped(a.tilt,b.tilt,t);
        size=Vector3.LerpUnclamped(a.size,b.size,t);
    }

    internal void Pose(float deploy01,float yawDegrees)
    {
        if (kind==Kind.Watchtower) Rotor.localRotation = Quaternion.AngleAxis(yawDegrees,Vector3.up);
        float sample=Sample(deploy01);
        int frame=(int)sample;
        float blend=sample-frame;
        if (frame==lastFrame && blend==lastBlend) return;
        var parts = Load(kind).groups;
        for (int i=0;i<parts.Length;++i)
        {
            var item = parts[i];
            // Both ends are immutable, shared and safe across prefab clones.
            // Deployed and travelling instances never upload vertex data.
            // The feet finish before the array starts moving. Share the still
            // group even during the other group's travel, in both directions.
            if (sample<=item.first || sample>=item.last)
            {
                var end=sample<=item.first ? item.packed : item.ready;
                if (filters[i].sharedMesh!=end) filters[i].sharedMesh=end;
                continue;
            }
            if (scratch==null) scratch = new Scratch[parts.Length];
            var state = scratch[i] ?? (scratch[i]=new Scratch(item,false));
            state.Set(item,frame,blend);
            if (filters[i].sharedMesh!=state.mesh) filters[i].sharedMesh = state.mesh;
        }
        lastFrame = frame;
        lastBlend = blend;
    }

    void OnDestroy()
    {
        if (scratch==null) return;
        foreach (var entry in scratch)
            if (entry!=null && entry.mesh) Object.Destroy(entry.mesh);
        scratch=null;
    }

    static Package Load(Kind model)
    {
        int index = (int)model;
        if (cache[index]==null)
            cache[index] = new Package(model.ToString(), model==Kind.Watchtower?2:1);
        return cache[index];
    }

    static int Count(BinaryReader r,int low,int high)
    {
        var x=r.ReadInt32();
        if (x<low || x>high) throw new InvalidDataException("Bad support art count "+x);
        return x;
    }
    static Vector3 Vec(BinaryReader r) => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    static Vector4 Four(BinaryReader r) => new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

    struct Box
    {
        internal Vector3 center,size;
        internal Quaternion tilt;
    }

    sealed class Package
    {
        internal readonly Box[] boxes=new Box[LastFrame+1];
        internal readonly Group[] groups;
        internal readonly Vector3 pivot;
        internal readonly Mesh wreck;
        internal Material paint, net;
        readonly string label;

        internal Package(string name,int count)
        {
            label=name;
            using (var table=new BinaryReader(File.OpenRead(Path.Combine(Folder,name+".box.bin"))))
            {
                for (int i=0;i<boxes.Length;i++)
                    boxes[i]=new Box { center=Vec(table),tilt=Quaternion.AngleAxis(table.ReadSingle(),Vector3.right),size=Vec(table) };
            }
            using var stream=File.OpenRead(Path.Combine(Folder,name+".bin"));
            using var r=new BinaryReader(stream);
            if (new string(r.ReadChars(4))!="PAS1" || r.ReadInt32()!=count)
                throw new InvalidDataException("Expected PAS1 "+name);
            pivot=Vec(r);
            groups=new Group[count];
            for (int i=0;i<count;i++)
                groups[i]=new Group(r,label+(i==0?" Body":" Array"),i==1);
            wreck = new Group(r,label+" Collapsed",false).ready;
            if (stream.Position!=stream.Length) throw new InvalidDataException("Trailing art data for "+label);
        }

        Texture2D Map(string channel,bool linear,bool compress=true)
        {
            var map=new Texture2D(2,2,TextureFormat.RGBA32,true,linear)
                {name=label+"_"+channel,filterMode=FilterMode.Trilinear,anisoLevel=4};
            if (!map.LoadImage(File.ReadAllBytes(Path.Combine(Folder,map.name+".png")),false))
                throw new InvalidDataException("Unreadable "+map.name);
            if (compress && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                map.Compress(false);
            map.Apply(true,true);
            Object.DontDestroyOnLoad(map);
            return map;
        }

        internal void Paint(Material donor)
        {
            if (paint && (groups.Length==1 || net)) return;
            if (!donor) throw new InvalidDataException("Expected ground material donor");
            var m=new Material(donor) {name=label+" equipment"};
            m.SetColor("_BaseColor",Color.white);
            m.SetTexture("_BaseMap",Map("BaseColor",false));
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex",m.GetTexture("_BaseMap"));
            m.SetTexture("_BumpMap",Map("Normal",true));
            // Match the existing family material path. Both mask PNGs were painted
            // in sRGB. Smoothness in alpha stays linear on import.
            m.SetTexture("_MetallicGlossMap",Map("MetalSmooth",false));
            m.SetTexture("_OcclusionMap",Map("AO",false));
            m.SetFloat("_BumpScale",1f);
            m.SetFloat("_Smoothness",1f);
            m.SetFloat("_OcclusionStrength",1f);
            m.SetFloat("_AlphaClip",0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            // The small tabs and folding edges have visible undersides.
            m.SetFloat("_Cull",0f);
            Object.DontDestroyOnLoad(m);
            paint=m;
            if (groups.Length==1) return;
            var screen=new Material(donor) {name=label+" screen"};
            screen.SetColor("_BaseColor",Color.white);
            screen.SetTexture("_BaseMap",Map("Screen",false,false));
            if (screen.HasProperty("_MainTex")) screen.SetTexture("_MainTex",screen.GetTexture("_BaseMap"));
            screen.SetTexture("_BumpMap",null);
            screen.SetTexture("_MetallicGlossMap",null);
            screen.SetTexture("_OcclusionMap",null);
            screen.DisableKeyword("_NORMALMAP");
            screen.DisableKeyword("_METALLICSPECGLOSSMAP");
            screen.DisableKeyword("_OCCLUSIONMAP");
            screen.SetFloat("_Metallic",.28f);
            screen.SetFloat("_Smoothness",.32f);
            screen.SetFloat("_AlphaClip",1f);
            // Match the stock camonet's URP cutout state. With MSAA the
            // shader can rely on alpha-to-coverage to open the gaps.
            screen.SetFloat("_AlphaToMask",1f);
            screen.SetFloat("_BlendModePreserveSpecular",0f);
            screen.SetFloat("_Cutoff",.5f);
            screen.SetFloat("_Cull",0f);
            screen.EnableKeyword("_ALPHATEST_ON");
            screen.SetOverrideTag("RenderType","TransparentCutout");
            screen.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            Object.DontDestroyOnLoad(screen);
            net=screen;
        }
    }

    // Transforms are relative to the deployed mesh. The first and last
    // duplicates on either side of each joint's movement are omitted.
    sealed class Motion
    {
        internal readonly int start, end, first;
        readonly struct Key
        {
            internal readonly Vector3 position;
            internal readonly Quaternion rotation;
            internal readonly float scale;
            internal Key(Vector3 p,Vector4 q,float s)
            {
                position=p; rotation=new Quaternion(q.x,q.y,q.z,q.w); scale=s;
            }
        }
        readonly Key[] frames;
        internal int Last => first+frames.Length-1;

        // Interpolate the part transform once. Interpolating each vertex
        // independently would shrink a rotating panel between samples.
        internal Matrix4x4 At(int frame,float t)
        {
            int k=frame-first;
            var a=frames[Mathf.Clamp(k,0,frames.Length-1)];
            if (t==0f || k<0 || k>=frames.Length-1)
                return Matrix4x4.TRS(a.position,a.rotation,Vector3.one*a.scale);
            var b=frames[k+1];
            return Matrix4x4.TRS(Vector3.LerpUnclamped(a.position,b.position,t),
                Quaternion.SlerpUnclamped(a.rotation,b.rotation,t),
                Vector3.one*Mathf.LerpUnclamped(a.scale,b.scale,t));
        }
        internal Motion(BinaryReader r,int size)
        {
            start=Count(r,0,size-1);
            end=start+Count(r,1,size-start);
            first=Count(r,0,LastFrame);
            frames=new Key[Count(r,1,LastFrame+1-first)];
            for (int i=0;i<frames.Length;i++)
            {
                var p=Vec(r);
                var q=Four(r);
                float s=r.ReadSingle();
                if (s<0 || s>1.001f || Mathf.Abs(q.sqrMagnitude-1f)>.0001f)
                    throw new InvalidDataException("Invalid support joint");
                // Only the stair visibility key has non-unit scale.
                frames[i]=new Key(p,q,s);
            }
        }
    }

    sealed class Group
    {
        internal readonly Mesh ready,packed;
        internal readonly Vector3[] v,n;
        internal readonly Vector4[] t;
        internal readonly Motion[] motion;
        internal readonly int first=LastFrame, last=0;

        static int[] Faces(BinaryReader r,int size,int minimum)
        {
            int n=Count(r,minimum,180000);
            if (n%3!=0) throw new InvalidDataException("Incomplete triangle");
            var tri=new int[n];
            for (int i=0;i<n;i++) tri[i]=Count(r,0,size-1);
            return tri;
        }

        internal Group(BinaryReader r,string name,bool net)
        {
            int size=Count(r,3,65535);
            v=new Vector3[size]; n=new Vector3[size];
            var uv=new Vector2[size];
            for (int i=0;i<size;i++)
            {
                v[i]=Vec(r);
                n[i]=Vec(r);
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            }
            var body=Faces(r,size,3);
            var mesh=Faces(r,size,0);
            if ((mesh.Length>0)!=net) throw new InvalidDataException("Bad screen on "+name);
            motion=new Motion[Count(r,0,512)];
            for (int i=0;i<motion.Length;i++)
            {
                var part=motion[i]=new Motion(r,size);
                first=Math.Min(first,part.first);
                last=Math.Max(last,part.Last);
            }
            ready=new Mesh {name=name,vertices=v,normals=n,uv=uv,uv2=uv,subMeshCount=net?2:1};
            ready.SetTriangles(body,0,false);
            if (net) ready.SetTriangles(mesh,1,false);
            ready.RecalculateBounds();
            ready.RecalculateTangents();
            t=ready.tangents;
            Object.DontDestroyOnLoad(ready);
            if (motion.Length==0) {packed=ready;return;}
            var rest=new Scratch(this,true);
            rest.Set(this,0);
            packed=rest.mesh;
            Object.DontDestroyOnLoad(packed);
        }
    }

    sealed class Scratch
    {
        internal readonly Mesh mesh;
        readonly Vector3[] v,n;
        readonly Vector4[] t;

        internal Scratch(Group item,bool packed)
        {
            mesh=Object.Instantiate(item.ready);
            mesh.name=item.ready.name+(packed?" Travel":" Transition");
            if (!packed) mesh.MarkDynamic();
            v=(Vector3[])item.v.Clone();
            n=(Vector3[])item.n.Clone();
            t=(Vector4[])item.t.Clone();
        }

        internal void Set(Group item,int frame,float blend=0f)
        {
            foreach (var segment in item.motion)
            {
                var m=segment.At(frame,blend);
                for (int i=segment.start;i<segment.end;i++)
                {
                    v[i]=m.MultiplyPoint3x4(item.v[i]);
                    n[i]=m.MultiplyVector(item.n[i]);
                    Vector3 tangent=m.MultiplyVector(item.t[i]);
                    t[i]=new Vector4(tangent.x,tangent.y,tangent.z,item.t[i].w);
                }
            }
            mesh.vertices=v;
            mesh.normals=n;
            mesh.tangents=t;
            mesh.RecalculateBounds();
        }
    }
}
