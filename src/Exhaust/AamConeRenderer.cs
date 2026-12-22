// PALA IADS. Adapted from RValeWorks' Ifrit AAM-30 exhaust, 0.1.7.
// Copyright (c) 2026 RValeWorks. MIT. See LICENSE.Resolute.txt.
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Visual
{
    // Each pair samples one radial lookup. Fractional altitude or the
    // short boost/sustain handoff blends the adjacent pair additively.
    internal sealed class AamConeRenderer
    {
        static Mesh lateral,axial;
        static Texture2D[] profiles;
        static readonly int map=Shader.PropertyToID("_BaseMap"),tint=Shader.PropertyToID("_BaseColor");
        readonly Transform root;
        readonly MeshRenderer side,rear,nextSide,nextRear;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        bool active;
        float amount,blend;
        int low,high;
        internal MeshRenderer Core=>side;

        static Mesh MeshFor(AamVolume.Stack data,string name)
        {
            int count=data.vertices.Count/6;
            var positions=new Vector3[count];
            var uv=new Vector2[count];
            var colors=new Color[count];
            var v=data.vertices;
            for(int i=0;i<count;i++)
            {
                int j=i*6;
                positions[i]=new Vector3(v[j],v[j+1],v[j+2]);
                uv[i]=new Vector2(v[j+3],v[j+4]);
                colors[i]=new Color(1,1,1,v[j+5]);
            }
            var mesh=new Mesh {name=name,hideFlags=HideFlags.HideAndDontSave,
                vertices=positions,uv=uv,colors=colors,triangles=data.indices.ToArray()};
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal static void Prepare()
        {
            if(lateral && axial && profiles!=null && profiles[0]) return;
            lateral=MeshFor(AamVolume.Side(),"PALA radial slices");
            axial=MeshFor(AamVolume.Rear(),"PALA transverse slices");
            const int count=2*(AamVolume.Levels+1);
            var tables=new Texture2D[count];
            var bytes=new byte[AamVolume.W*AamVolume.H*4];
            using(var source=typeof(AamConeRenderer).Assembly.GetManifestResourceStream("Pala.Visual.Cone.bin"))
            using(var input=new GZipStream(source ?? throw new InvalidDataException("Pala.Visual.Cone.bin missing"),CompressionMode.Decompress))
            {
                for(int i=0;i<tables.Length;i++)
                {
                    int n=0;
                    while(n<bytes.Length)
                    {
                        int chunk=input.Read(bytes,n,bytes.Length-n);
                        if(chunk==0) throw new InvalidDataException("Truncated PALA cone texture");
                        n+=chunk;
                    }
                    var tex=new Texture2D(AamVolume.W,AamVolume.H,TextureFormat.RGBA32,false,true){
                        name="PALA cone "+i,hideFlags=HideFlags.HideAndDontSave,
                        wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
                    };
                    tex.LoadRawTextureData(bytes);
                    tex.Apply(false,true);
                    tables[i]=tex;
                }
                if(input.ReadByte()!=-1) throw new InvalidDataException("Unexpected PALA profile count");
            }
            profiles=tables;

        }

        internal AamConeRenderer(Transform owner)
        {
            root=owner;
            side=AamEffectResources.Render(root,"PALA core",lateral,AamEffectResources.Glow);
            rear=AamEffectResources.Render(root,"PALA envelope",axial,AamEffectResources.Glow);
            nextSide=AamEffectResources.Render(root,"PALA blend lateral",lateral,AamEffectResources.Glow);
            nextRear=AamEffectResources.Render(root,"PALA blend axial",axial,AamEffectResources.Glow);
            Hide();
        }

        internal void Show(float brightness,float hot,float expansion,int layer)
        {
            amount=brightness;
            AamVolume.Resolve(hot,expansion,out low,out high,out blend);
            if(side.gameObject.layer!=layer)
                side.gameObject.layer=rear.gameObject.layer=nextSide.gameObject.layer=nextRear.gameObject.layer=layer;
            if(active) return;
            side.enabled=rear.enabled=nextSide.enabled=nextRear.enabled=true;
            side.forceRenderingOff=rear.forceRenderingOff=nextSide.forceRenderingOff=nextRear.forceRenderingOff=true;
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            active=true;
        }

        void Draw(MeshRenderer part,int index,float gain)
        {
            bool skip=gain<.00001f;
            part.forceRenderingOff=skip;
            if(skip) return;
            block.SetTexture(map,profiles[index]);
            block.SetVector(tint,new Vector4(gain,gain,gain,1));
            part.SetPropertyBlock(block);
        }

        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!root || !side || !rear || !nextSide || !nextRear) { Hide(); return; }
            if(!camera || (camera.cullingMask & (1<<side.gameObject.layer))==0) return;
            Vector3 view=camera.orthographic ? -camera.transform.forward :
                camera.transform.position-root.TransformPoint(0,0,-.48f);
            Vector3 local=root.InverseTransformDirection(view).normalized;
            // A distant camera cannot resolve the slices. Fade them into the
            // separate soft spot as the 20-diameter core reaches a few pixels.
            // Evaluate projection per camera so optical zoom restores detail.
            float detail=1f;
            if(!camera.orthographic && camera.cameraType==CameraType.Game)
            {
                float depth=Vector3.Dot(root.position-camera.transform.position,camera.transform.forward);
                float pixels=MotorFlame.Radius*Mathf.Abs(root.lossyScale.x*camera.projectionMatrix.m11)
                    *camera.pixelHeight/Mathf.Max(.001f,depth);
                detail=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.07f,.22f,pixels));
            }
            // Daylight gain study, same profile from four bearings. Looking up
            // the nozzle stacks the bright regions, so ease off toward the axis.
            float gain=Mathf.SmoothStep(6f,3f,Mathf.InverseLerp(.65f,.98f,Mathf.Abs(local.z)));
            AamVolume.Gain(local.z,amount*detail*gain,out float s,out float r);
            if(s>0)
            {
                var rotation=Quaternion.AngleAxis(Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg,Vector3.forward);
                side.transform.localRotation=rotation;
                if(blend>0) nextSide.transform.localRotation=rotation;
            }
            Draw(side,low,s*(1-blend)); Draw(rear,low,r*(1-blend));
            Draw(nextSide,high,s*blend); Draw(nextRear,high,r*blend);
        }

        internal void Hide()
        {
            if(active) RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            active=false;
            if(side) side.enabled=false;
            if(rear) rear.enabled=false;
            if(nextSide) nextSide.enabled=false;
            if(nextRear) nextRear.enabled=false;
        }
    }
}

