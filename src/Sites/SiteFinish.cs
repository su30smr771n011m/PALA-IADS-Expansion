using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace Pala.Sites;

// The near bank receives marks on rendering layer 2. Its stock far mesh
// has a single pale material on layer 1. Keep both meshes and all native
// distance thresholds. Replace just the finish on these saved instances.
internal sealed class SiteFinish {
    static readonly Dictionary<Unit,SiteFinish> surfaces=new();
    static readonly List<Unit> removed=new();
    static readonly int Tint=Shader.PropertyToID("_BaseColor");
    static readonly MaterialPropertyBlock scratch=new();
    const int Size=32;
    static readonly Color[] pixels=new Color[Size*Size];
    readonly MeshRenderer near;
    readonly Material[] normal;
    readonly Color[] colors;
    readonly uint layers;
    MeshRenderer far;
    Material prior,shade;
    uint farLayers;
    Texture2D swatch;
    bool present;
    float stain;
    Color soil;
    readonly bool bank,round;
    readonly Vector3 offset;

    internal static void Begin(){
        foreach(var s in surfaces.Values)s.present=false;
    }
    internal static void Finish(){
        removed.Clear();
        foreach(var p in surfaces){
            if(p.Key && p.Value.present)continue;
            p.Value.Release();
            removed.Add(p.Key);
        }
        foreach(var k in removed)surfaces.Remove(k);
        removed.Clear();
    }
    internal static void Clear(){
        foreach(var s in surfaces.Values)s.Release();
        surfaces.Clear();removed.Clear();
    }
    internal static void Fit(Unit unit,Piece piece){
        if(!unit || !(piece.Bay||piece.Deck||piece.Key=="guardTower1"||piece.Key=="hesco5"))return;
        if(!unit.TryGetComponent<MeshRenderer>(out var view))return;
        if(!surfaces.TryGetValue(unit,out var f)){
            f=new SiteFinish(view,piece);
            surfaces.Add(unit,f);
        }
        f.present=true;
        if(f.bank){
            var c=Read(view,f.normal[0],0);
            if(!f.swatch||!Same(c,f.soil)){
                f.colors[0]=c;
                f.Paint(c);
            }
        }
        if(f.stain>0)f.Apply();
    }
    static bool Same(Color a,Color b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)<.005f;
    static Color Read(Renderer r,Material m,int index){
        if(!m||!m.HasProperty(Tint))return Color.clear;
        scratch.Clear();r.GetPropertyBlock(scratch,index);
        return scratch.HasColor(Tint)?scratch.GetColor(Tint):m.GetColor(Tint);
    }
    SiteFinish(MeshRenderer view,Piece p){
        near=view;normal=near.sharedMaterials;layers=near.renderingLayerMask;
        colors=new Color[normal.Length];
        Shader lit=null;
        for(int j=0;j<normal.Length;j++){
            colors[j]=Read(near,normal[j],j);
            if(normal[j]&&normal[j].shader&&normal[j].shader.name=="Universal Render Pipeline/Lit")lit=normal[j].shader;
        }
        offset=p.Deck?Vector3.up*Viaduct.Top:p.Bay?Vector3.up*1.4f:Vector3.zero;
        bank=p.Bay&&normal.Length>0&&normal[0]&&normal[0].name.StartsWith("EarthCover",StringComparison.Ordinal);
        round=p.Key=="Hulldown2";
        near.renderingLayerMask|=2;
        if(!lit||!near.TryGetComponent<LODGroup>(out var group))return;
        var levels=group.GetLODs();
        if(levels.Length!=2||levels[1].renderers.Length!=1)return;
        far=levels[1].renderers[0] as MeshRenderer;
        if(!far||far==near||!far.sharedMaterial||far.sharedMaterial.shader.name!="Shader Graphs/LOD")return;
        prior=far.sharedMaterial;farLayers=far.renderingLayerMask;
        shade=new Material(lit){name="PALA "+p.Key+" distant",hideFlags=HideFlags.HideAndDontSave};
        shade.SetFloat("_Smoothness",.06f);
        if(bank)Paint(colors[0]);
        else shade.SetColor(Tint,p.Key=="guardTower1"?new Color(.35f,.37f,.38f):new Color(.60f,.58f,.55f));
        far.sharedMaterial=shade;
        far.renderingLayerMask=near.renderingLayerMask;
    }
    // Both stock distance meshes have the pad near the middle of UV0.
    // A small, mipmapped two-tone swatch keeps the inset legible without
    // sending the full gabion mesh through the far pass.
    void Paint(Color c){
        if(!shade)return;
        soil=c;
        const int size=Size;
        if(!swatch){
            swatch=new Texture2D(size,size,TextureFormat.RGBA32,true,false){
                name="PALA earth and aggregate",hideFlags=HideFlags.HideAndDontSave,
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            shade.SetTexture("_BaseMap",swatch);
            shade.SetColor(Tint,Color.white);
        }
        var gravel=Char(new Color(.54f,.51f,.49f),stain);
        c=Ash(c,stain);
        var outside=new Color(c.r*.9f,c.g*.89f,c.b*.88f);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            float u=Mathf.Abs((x+.5f)/size-.5f),v=Mathf.Abs((y+.5f)/size-.5f);
            float r=round?Mathf.Sqrt(u*u+v*v):Mathf.Max(u*.94f,v*1.11f);
            pixels[y*size+x]=Color.Lerp(gravel,outside,Mathf.InverseLerp(.18f,.24f,r));
        }
        swatch.SetPixels(pixels);
        swatch.Apply();
    }
    static Color Ash(Color c,float t){
        // The terrain blast map outlasts the transient projector. Its dry
        // grey soil is much lighter than the fresh mark above it.
        float v=Mathf.Clamp(c.grayscale*.88f,.12f,.43f);
        return Color.Lerp(c,new Color(v*1.05f,v,v*.935f,c.a),t);
    }
    static Color Char(Color c,float t){
        var coal=new Color(.235f,.219f,.205f,c.a);
        return Color.Lerp(c,coal,t);
    }
    void Write(Renderer r,int j,Color c){
        if(!r||c.a<=0)return;
        scratch.Clear();r.GetPropertyBlock(scratch,j);
        scratch.SetColor(Tint,c);r.SetPropertyBlock(scratch,j);
    }
    void Apply(){
        for(int j=0;j<colors.Length;j++){
            var c=colors[j];
            if(c.a>0)Write(near,j,bank&&j==0?Ash(c,stain):Char(c,stain));
        }
        if(swatch&&shade)Paint(soil);
        else if(shade&&far)Write(far,0,Char(shade.GetColor(Tint),stain));
    }
    void Release(){
        if(near){
            near.renderingLayerMask=layers;
            if(stain>0&&normal.Length>0&&near.sharedMaterial==normal[0])
                for(int j=0;j<colors.Length;j++)Write(near,j,colors[j]);
        }
        if(far&&shade&&far.sharedMaterial==shade){
            far.sharedMaterial=prior;far.renderingLayerMask=farLayers;
            if(stain>0)far.SetPropertyBlock(null,0);
        }
        if(shade)Object.Destroy(shade);
        if(swatch)Object.Destroy(swatch);
    }
    // Preserve a subdued residue in both detail levels. Fine local detail
    // stays the stock projector's responsibility and expires with its queue.
    internal static void Mark(GameObject effect){
        if(surfaces.Count==0||MissionEditor.i||!effect||!effect.TryGetComponent<DecalProjector>(out var decal))return;
        if(!GameAssets.i||!GameAssets.i.scorchMarkDecal||
            !effect.name.StartsWith(GameAssets.i.scorchMarkDecal.name,StringComparison.Ordinal))return;
        float size=Mathf.Min(decal.size.x,decal.size.y);
        if(!(size>=8))return;
        float strength=Mathf.Lerp(.43f,.93f,Mathf.InverseLerp(40,220,size));
        float radius=size*.35f;
        var at=effect.transform.position;
        foreach(var s in surfaces.Values){
            if(!s.near||strength<=s.stain)continue;
            var delta=s.near.transform.TransformPoint(s.offset)-at;
            if(delta.sqrMagnitude>radius*radius)continue;
            float amount=strength*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1,delta.magnitude/radius)));
            if(amount<=s.stain+.01f)continue;
            s.stain=amount;
            s.Apply();
        }
    }
}

[HarmonyPatch(typeof(EffectManager),nameof(EffectManager.AddEffect))]
static class SiteMark {
    static bool warned;
    static void Postfix(GameObject __0){
        try{SiteFinish.Mark(__0);}
        catch(Exception e){
            if(!warned)SitesPlugin.Log?.LogWarning("Keeping stock ground marks. "+e.Message);
            warned=true;
        }
    }
}
