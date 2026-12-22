// PALA IADS. Adapted from RValeWorks' Ifrit AAM-30 exhaust, 0.1.7.
// Copyright (c) 2026 RValeWorks. MIT. See LICENSE.Resolute.txt.
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Visual
{
    // One soft, depth-tested patch on the burning nozzle. Size is computed
    // per perspective view so a zoom camera can resolve the original plume
    // while the pilot's wide view still sees the light.
    internal sealed class AamDistantGlow
    {
        static Mesh quad;
        static Material material;
        static int tint;
        readonly MeshRenderer light, core;
        readonly Transform owner;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        float amount,hot;
        bool listening;

        internal static void Prepare(Transform effects)
        {
            if (quad && material) return;
            var native=effects ? effects.Find("FireParticlesBooster") : null;
            var particles=native ? native.GetComponent<ParticleSystemRenderer>() : null;
            var source=particles ? particles.sharedMaterial : null;
            // Keep the stock cloud-aware additive variant when available. A
            // custom donor with different blending uses our existing shader.
            bool stock=source && source.IsKeywordEnabled("_EMISSION") && source.HasProperty("_EmissionColor")
                && source.HasProperty("_BaseMap") && source.HasProperty("_DstBlend") && source.HasProperty("_SrcBlend")
                && source.GetFloat("_DstBlend")==(float)BlendMode.One
                && source.GetFloat("_SrcBlend")==(float)BlendMode.SrcAlpha;
            material=new Material(stock ? source : AamEffectResources.Glow) {
                name="PALA distant exhaust",hideFlags=HideFlags.HideAndDontSave
            };
            tint=Shader.PropertyToID(stock ? "_EmissionColor" : "_BaseColor");
            if(stock)
            {
                material.SetColor("_BaseColor",Color.black);
                material.SetTexture("_EmissionMap",Texture2D.whiteTexture);
                // The original metre-long soft fade can erase the nozzle
                // against its own casing when viewed from behind.
                if(material.HasProperty("_SoftParticleFadeParams"))
                    material.SetVector("_SoftParticleFadeParams",new Vector4(0,40,0,0));
            }
            int n=AamGlowProfile.Size;
            var mask=new Texture2D(n,n,TextureFormat.RGBA32,false,true) {
                name="PALA nozzle falloff",hideFlags=HideFlags.HideAndDontSave,
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                pixels[y*n+x]=new Color32(255,255,255,AamGlowProfile.Alpha(x,y));
            mask.SetPixels32(pixels);
            mask.Apply(false,true);
            material.SetTexture("_BaseMap",mask);
            material.SetTextureScale("_BaseMap",Vector2.one);
            material.SetTextureOffset("_BaseMap",Vector2.zero);
            quad=new Mesh {
                name="PALA glow plane",hideFlags=HideFlags.HideAndDontSave,
                vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),
                               new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0)},
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
                colors=new[]{Color.white,Color.white,Color.white,Color.white},
                triangles=new[]{0,1,2,0,2,3}
            };
            quad.RecalculateBounds();
        }

        internal AamDistantGlow(Transform root,MeshRenderer plume)
        {
            owner=root;
            core=plume;
            light=AamEffectResources.Render(root,"PALA distant glow",quad,material);
            light.enabled=false;
            light.transform.localPosition=Vector3.forward*AamGlowProfile.CenterZ;
        }

        internal void Show(float brightness,float blend,int layer)
        {
            amount=brightness;
            hot=blend;
            if(light.gameObject.layer!=layer) light.gameObject.layer=layer;
            if(listening) return;
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            listening=true;
        }

        internal void Hide()
        {
            if(listening) RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            listening=false;
            if(light) light.enabled=false;
        }

        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!light || !core || !owner) { Hide(); return; }
            if(!core.enabled || !camera || camera.orthographic || camera.cameraType!=CameraType.Game ||
               (camera.cullingMask & (1<<light.gameObject.layer))==0)
            {
                light.enabled=false;
                return;
            }
            Transform face=light.transform,eye=camera.transform;
            Vector3 delta=face.position-eye.position;
            float range=delta.magnitude;
            float depth=Vector3.Dot(delta,eye.forward);
            float aspect=Vector3.Dot(delta,owner.forward)/Mathf.Max(.001f,range);
            float intensity=AamGlowProfile.Sample(depth,range,Mathf.Abs(camera.projectionMatrix.m11),
                camera.pixelHeight,MotorFlame.Radius*Mathf.Abs(owner.lossyScale.x),aspect,amount,hot,out float span);
            if(intensity<=0f) { light.enabled=false; return; }
            face.rotation=eye.rotation;
            face.localScale=Vector3.one*(span/Mathf.Max(.001f,Mathf.Abs(owner.lossyScale.x)));
            block.SetVector(tint,new Vector4(intensity,.80f*intensity,.49f*intensity,1));
            light.SetPropertyBlock(block);
            light.enabled=true;
        }
    }
}
