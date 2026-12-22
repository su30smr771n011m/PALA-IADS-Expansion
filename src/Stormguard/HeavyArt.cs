using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using HeavySet = LocalStormguard.SupportArt.HeavySet;

namespace LocalStormguard;

// Animated and collapsed upperworks only. The hull, wheels and tracks are the
// same stretched carrier as Watchtower, built by the vehicle factory.
internal sealed class HeavyArt : MonoBehaviour
{
    [SerializeField] bool radar46;
    [SerializeField] Transform rotor;
    [SerializeField] MeshFilter[] filters;
    [SerializeField] float phase;
    [NonSerialized] HeavySet.Transition transition;

    internal Transform Rotor => rotor;
    HeavySet Data => HeavySet.Get(radar46);

    static Transform Child(Transform root,string name,Vector3 point)
    {
        var go=new GameObject(name) { layer=root.gameObject.layer };
        go.transform.SetParent(root,false);
        go.transform.localPosition=point;
        return go.transform;
    }

    internal static HeavyArt Attach(Transform vehicleRoot,bool radar46,Material urpLitDonor,float groundOffset)
    {
        var data=HeavySet.Get(radar46);
        data.Paint(urpLitDonor);
        SupportArtDeck.Apply(vehicleRoot);
        var art=Child(vehicleRoot,"HeavyArt",Vector3.down*groundOffset).gameObject.AddComponent<HeavyArt>();
        art.radar46=radar46;
        art.rotor=Child(art.transform,radar46?"Turntable":"Erector",Vector3.zero);
        art.filters=new MeshFilter[data.names.Length];
        for (int i=0;i<art.filters.Length;i++)
        {
            // The tilting rack is a rigid mesh. Its two hydraulic rods stay on
            // the bed and follow the independently sampled Blender constraints.
            bool carried=radar46 ? (i==2 || i==3) : (i==2 || i>=4);
            var part=Child(carried?art.rotor:art.transform,data.names[i],Vector3.zero);
            var filter=art.filters[i]=part.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh=data.Travel(i);
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=data.MaterialFor(i);
        }
        art.Pose(0f,0f,4);
        return art;
    }

    internal static void AttachWreck(Transform wreckRoot,bool radar46,Material wreckMaterial,float groundOffset)
    {
        var mesh=HeavySet.Get(radar46).wreck;
        var go=Child(wreckRoot,mesh.name,Vector3.down*groundOffset).gameObject;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=wreckMaterial;
    }

    // Standing lip centers, in launch order. The game creates its weapon
    // fixtures from the parked prefab, so these must be phase independent.
    internal Vector3 Muzzle(int index) => transform.localPosition+Data.mouths[index];

    internal void Pose(float fraction,float headingDegrees,int ammo)
    {
        var data=Data;
        phase=Mathf.Clamp01(fraction);
        if (transition==null) transition=new HeavySet.Transition();
        transition.Apply(data,filters,phase);
        if (radar46)
            rotor.localRotation=Quaternion.AngleAxis(headingDegrees,Vector3.up);
        else
        {
            var pose=data.At(phase);
            rotor.localPosition=pose.pivot;
            rotor.localRotation=pose.Tilt;
            int spent=4-Mathf.Clamp(ammo,0,4);
            for (int i=0;i<4;i++)
            {
                var caps=filters[i+4].gameObject;
                if (caps.activeSelf!=(i>=spent)) caps.SetActive(i>=spent);
            }
        }
    }

    // The emitter is on the outer face. The damage box includes the backing
    // and is centered further inward. Both follow the same pivot as the art.
    Quaternion Yaw => radar46 ? rotor.localRotation : Quaternion.identity;
    internal Vector3 Center
    {
        get
        {
            var p=Data.At(phase);
            return transform.localPosition+Yaw*(p.pivot+p.Tilt*p.face);
        }
    }

    internal void Bounds(out Vector3 center,out Quaternion rotation,out Vector3 size)
    {
        var p=Data.At(phase);
        var yaw=Yaw;
        rotation=yaw*p.Tilt;
        center=transform.localPosition+yaw*p.pivot+rotation*p.center;
        size=p.size;
    }

    void OnDestroy() { transition?.Dispose(); }
}

// Use the existing support vehicle mesh and motion decoder, including its
// range checks, tangent rotation, and shared immutable end poses.
internal sealed partial class SupportArt
{
    internal sealed class HeavySet
    {
        static readonly HeavySet[] heavy=new HeavySet[2];
        internal static HeavySet Get(bool radar)
        {
            int i=radar?0:1;
            return heavy[i] ?? (heavy[i]=new HeavySet(radar));
        }

        internal struct PoseKey
        {
            internal Vector3 pivot,center,size,face;
            internal float tilt;
            internal Quaternion Tilt => Quaternion.AngleAxis(tilt,Vector3.right);
        }
        struct Trim
        {
            internal Vector3 color;
            internal float metal,smooth;
        }

        readonly string label;
        readonly Group[] groups;
        readonly PoseKey[] keys;
        readonly Trim[] trim=new Trim[2];
        internal readonly string[] names;
        internal readonly Vector3[] mouths=new Vector3[4];
        internal readonly Mesh wreck;
        Material jacks,paint,rod,tip;

        static string PathFor(string file) => Path.Combine(Plugin.AssetFolder,"Heavy",file);

        HeavySet(bool radar)
        {
            label=radar?"T9K46":"T9K47";
            names=radar ? new[]{"Stabilizers","Cab and mast","Array and turntable","Pistons","Mast crown"}
                : new[]{"Stabilizers","Bed","Canisters","Pistons","L lower covers","R lower covers","L upper covers","R upper covers"};
            using var stream=File.OpenRead(PathFor(label+".bin"));
            using var r=new BinaryReader(stream);
            if (new string(r.ReadChars(4))!="PHG1" || r.ReadInt32()!=(radar?1:0) || r.ReadInt32()!=names.Length)
                throw new InvalidDataException("Expected PHG1 "+label);
            keys=new PoseKey[Count(r,2,LastFrame+1)];
            for (int i=0;i<mouths.Length;i++) mouths[i]=Vec(r);
            for (int i=0;i<keys.Length;i++)
                keys[i]=new PoseKey { pivot=Vec(r),tilt=r.ReadSingle(),center=Vec(r),size=Vec(r),face=Vec(r) };
            for (int i=0;i<trim.Length;i++)
                trim[i]=new Trim { color=Vec(r),metal=r.ReadSingle(),smooth=r.ReadSingle() };
            groups=new Group[names.Length];
            for (int i=0;i<groups.Length;i++) groups[i]=new Group(r,label+" "+names[i],false);
            wreck=new Group(r,label+" Collapsed",false).ready;
            if (stream.Position!=stream.Length) throw new InvalidDataException("Trailing art data for "+label);
        }

        internal PoseKey At(float phase)
        {
            float sample=phase*(keys.Length-1);
            int frame=(int)sample;
            var p=keys[frame];
            if (sample!=frame)
            {
                var q=keys[frame+1];
                p.pivot=Vector3.LerpUnclamped(p.pivot,q.pivot,sample-frame);
                p.tilt=Mathf.LerpAngle(p.tilt,q.tilt,sample-frame);
            }
            return p;
        }
        internal Mesh Travel(int index) => groups[index].packed;
        internal Material MaterialFor(int index) => index==0?jacks:index==3?rod:index==4 && tip?tip:paint;

        Texture2D Map(string suffix,bool linear)
        {
            var t=new Texture2D(2,2,TextureFormat.RGBA32,true,linear)
                { name=label+suffix,filterMode=FilterMode.Trilinear,anisoLevel=4 };
            if (!t.LoadImage(File.ReadAllBytes(PathFor(t.name+".png")),false))
                throw new InvalidDataException("Unreadable "+t.name);
            if (SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                t.Compress(false);
            t.Apply(true,true);
            Object.DontDestroyOnLoad(t);
            return t;
        }

        Material Surface(Material donor,string name,Texture2D color,Texture2D normal,Texture2D mask,Trim trim)
        {
            var m=new Material(donor) { name=label+" "+name };
            var c=trim.color;
            m.SetColor("_BaseColor",color?Color.white:new Color(c.x,c.y,c.z,1f).gamma);
            m.SetTexture("_BaseMap",color);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex",color);
            m.SetTexture("_BumpMap",normal);
            m.SetTexture("_MetallicGlossMap",mask);
            m.SetTexture("_OcclusionMap",mask);
            m.SetFloat("_BumpScale",.68f);
            m.SetFloat("_Metallic",mask?1f:trim.metal);
            m.SetFloat("_Smoothness",mask?1f:trim.smooth);
            m.SetFloat("_OcclusionStrength",.66f);
            m.SetFloat("_AlphaClip",0f);
            m.SetFloat("_Cull",0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            foreach (var keyword in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP"})
                if (mask) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
            Object.DontDestroyOnLoad(m);
            return m;
        }

        internal void Paint(Material donor)
        {
            if (paint) return;
            var watchtower=Load(Kind.Watchtower);
            watchtower.Paint(donor);
            jacks=watchtower.paint;
            rod=Surface(donor,"Steel",null,null,null,trim[0]);
            if (groups.Length==5) tip=Surface(donor,"Crown",null,null,null,trim[1]);
            // The two new atlases use one linear mask. R metallic, G AO, A smooth.
            paint=Surface(donor,"Equipment",Map("",false),Map("_N",true),Map("_MOS",true),default);
        }

        internal sealed class Transition
        {
            Scratch[] scratch;
            float last=-1f;

            internal void Apply(HeavySet data,MeshFilter[] filters,float phase)
            {
                if (phase==last) return;
                float sample=phase*(data.keys.Length-1);
                int frame=(int)sample;
                for (int i=0;i<filters.Length;i++)
                {
                    var g=data.groups[i];
                    Mesh mesh;
                    if (sample<=g.first || sample>=g.last)
                        mesh=sample<=g.first?g.packed:g.ready;
                    else
                    {
                        if (scratch==null) scratch=new Scratch[filters.Length];
                        var moving=scratch[i] ?? (scratch[i]=new Scratch(g,false));
                        moving.Set(g,frame,sample-frame);
                        mesh=moving.mesh;
                    }
                    if (filters[i].sharedMesh!=mesh) filters[i].sharedMesh=mesh;
                }
                last=phase;
            }
            internal void Dispose()
            {
                if (scratch==null) return;
                foreach (var s in scratch)
                    if (s!=null && s.mesh) Object.Destroy(s.mesh);
                scratch=null;
            }
        }
    }
}
