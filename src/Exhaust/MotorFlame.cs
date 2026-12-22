// PALA IADS. Adapted from RValeWorks' Ifrit AAM-30 exhaust, 0.1.7.
// Copyright (c) 2026 RValeWorks. MIT. See LICENSE.Resolute.txt.
// Stage gain logic adapted from Resolute 0.8.4 LanceExhaustStage.
// Copyright (c) 2026 RValeWorks, MIT. See LICENSE.Resolute.txt.
using UnityEngine;


namespace Pala.Visual
{
    internal sealed class MotorFlame : System.IDisposable
    {
        internal const float Radius=.068f;
        const int Sides=20;
        readonly Transform owner,anchor;
        bool disposed;
        internal bool Visible => volume.Core && volume.Core.enabled;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        readonly MeshRenderer liner,cavity;
        static Mesh outlet;
        readonly AamConeRenderer volume;
        readonly AamDistantGlow distant;
        float previousHot=-1f,previousLight=-1f;
        int layer=-1;
        // Reuse the AAM-30's normalised throat and volume. The caller supplies
        // the actual aperture centre, +Z forward and radius in its local units.
        internal static void Prepare(Transform stockEffects)
        {
            AamEffectResources.Prepare();
            AamConeRenderer.Prepare();
            AamDistantGlow.Prepare(stockEffects);
            if(!outlet) outlet=Recess();
        }

        internal MotorFlame(Transform nozzle,float apertureRadius)
        {
            if(!nozzle) throw new System.ArgumentNullException(nameof(nozzle));
            if(!(apertureRadius>0) || float.IsInfinity(apertureRadius))
                throw new System.ArgumentOutOfRangeException(nameof(apertureRadius));
            Prepare(null);
            anchor=nozzle;
            var root=new GameObject("PALA motor flame").transform;
            owner=root;
            root.SetParent(nozzle,false);
            root.localScale=Vector3.one*(apertureRadius/Radius);
            root.gameObject.layer=nozzle.gameObject.layer;
            liner=AamEffectResources.Render(root,"PALA cavity",outlet,AamEffectResources.Backing);
            cavity=AamEffectResources.Render(root,"PALA cavity glow",outlet,AamEffectResources.Glow);
            volume=new AamConeRenderer(root);
            distant=new AamDistantGlow(root,volume.Core);
            Hide();
        }

        private static Mesh Recess()
        {
            // Follow the reference nozzle wall inward from its 68 mm
            // mouth. Keep the outer lip and its metal finish visible when lit.
            var points=new Vector3[Sides*3];
            var colors=new Color[points.Length];
            for(int i=0;i<Sides;i++)
            {
                float a=i*(2f*Mathf.PI/Sides);
                var xy=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0f);
                points[i]=xy*.066f+Vector3.forward*(-.001f);
                points[i+Sides]=xy*.059f+Vector3.forward*(.021f);
                points[i+2*Sides]=xy*.001f+Vector3.forward*(.090f);
                colors[i]=new Color(.32f,.32f,.32f,1);
                colors[i+Sides]=new Color(.71f,.71f,.71f,1);
                colors[i+2*Sides]=Color.white;
            }
            var mesh=new Mesh {name="PALA inset throat",hideFlags=HideFlags.HideAndDontSave,vertices=points,colors=colors,triangles=Triangles(3)};
            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] Triangles(int cells)
        {
            var indices=new int[(cells-1)*Sides*6];
            int cursor=0;
            for(int j=0;j<cells-1;j++)
                for(int i=0;i<Sides;i++)
                {
                    int a=j*Sides+i,b=j*Sides+(i+1)%Sides;
                    indices[cursor++]=a; indices[cursor++]=b; indices[cursor++]=b+Sides;
                    indices[cursor++]=a; indices[cursor++]=b+Sides; indices[cursor++]=a+Sides;
                }
            return indices;
        }

        void Gain(MeshRenderer r,Color tint,float gain)
        {
            block.Clear();
            block.SetColor("_BaseColor",new Color(tint.r*gain,tint.g*gain,tint.b*gain,1f));
            r.SetPropertyBlock(block);
            r.enabled=true;
        }
        internal void Update(float brightness,float hot,float expansion)
        {
            if(disposed) return;
            if(!owner || !anchor || !(brightness>0f)) { Hide(); return; }
            float amount=brightness;
            hot=Mathf.Clamp01(hot);
            expansion=Mathf.Clamp01(expansion);
            if(layer!=anchor.gameObject.layer)
            {
                layer=owner.gameObject.layer=anchor.gameObject.layer;
                liner.gameObject.layer=cavity.gameObject.layer=layer;
            }
            bool stageChanged=hot!=previousHot;
            distant.Show(amount*1.4f,hot,layer);
            volume.Show(amount,hot,expansion,layer);
            if(stageChanged || previousLight!=amount)
            {
                Gain(liner,Color.white,.06f);
                Gain(cavity,new Color(1f,.92f,.74f),Mathf.Lerp(2.25f,3.2f,hot)*amount);
                previousLight=amount;
                previousHot=hot;
            }
        }
        internal void Hide()
        {
            distant.Hide();
            if(liner)liner.enabled=false;
            if(cavity)cavity.enabled=false;
            volume.Hide();
            previousLight=-1f;
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            Hide();
            if(owner) Object.Destroy(owner.gameObject);
        }
    }
}
