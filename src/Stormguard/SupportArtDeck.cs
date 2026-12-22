using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LocalStormguard;

// The stretched chassis exposes the stock Boltstrike's baked bearing mark.
// Run the Study 04 projection once, before cloning the support vehicles.
// No native texture or copy of the Blender reference deck ships in the pack.
internal static class SupportArtDeck
{
    static Transform prepared;
    static Material originalPaint, cleanPaint;

    internal static void Apply(Transform root, bool relay=false)
    {
        var paint=relay ? originalPaint : cleanPaint;
        if (!paint) return;
        var tile=root.Find("Hull/Hull__Boltstrike_Green");
        if (tile) tile.GetComponent<MeshRenderer>().sharedMaterial=paint;
    }

    internal static void Prepare(Transform root)
    {
        if (root==prepared || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
        var tile=root.Find("Hull/Hull__Boltstrike_Green");
        if (!tile) return;
        var m=tile.GetComponent<MeshFilter>().sharedMesh;
        if (!m || !m.isReadable || m.vertexCount!=2144*3) return;
        var v=m.vertices;
        var uv=m.uv;
        // The two sides use the same mirrored atlas region. Work once.
        for (int k=8*3;k<13*3;k++)
            if (Mathf.Abs(v[k].y-2.0804f)>.001f || v[k].x>.001f) return;
        var body=tile.GetComponent<MeshRenderer>();
        originalPaint=body.sharedMaterial;
        var paint=new Material(originalPaint) {name="Watchtower carrier"};
        Texture2D ringAO=null;
        foreach (string key in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
        {
            if (!paint.HasProperty(key) || !(paint.GetTexture(key) is Texture2D source)) continue;
            var map=Project(source,key,v,uv,ref ringAO);
            paint.SetTexture(key,map);
            if (key=="_BaseMap" && paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex",map);
        }
        Object.DontDestroyOnLoad(paint);
        cleanPaint=paint;
        var seated=new Material(paint) {name="Stormguard carrier"};
        if (ringAO) seated.SetTexture("_OcclusionMap",ringAO);
        Object.DontDestroyOnLoad(seated);
        body.sharedMaterial=seated;
        prepared=root;
    }

    static float Det(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;
    static float Fade(float v,float a,float b)
    {
        var t=Mathf.Clamp01((v-a)/(b-a));
        return t*t*(3f-2f*t);
    }

    static Texture2D Project(Texture2D source,string key,Vector3[] positions,Vector2[] uv,ref Texture2D ringAO)
    {
        bool srgb=source.isDataSRGB;
        var result=new Texture2D(source.width,source.height,TextureFormat.RGBA32,true,!srgb) {
            name="Watchtower deck "+key,filterMode=FilterMode.Trilinear,anisoLevel=4};
        var previous=RenderTexture.active;
        var write=GL.sRGBWrite;
        var rt=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32,
            srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
        try
        {
            GL.sRGBWrite=srgb && QualitySettings.activeColorSpace==ColorSpace.Linear;
            Graphics.Blit(source,rt);
            RenderTexture.active=rt;
            result.ReadPixels(new Rect(0,0,result.width,result.height),0,0,false);
        }
        finally
        {
            GL.sRGBWrite=write;
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(rt);
        }
        int w=source.width,h=source.height;
        var original=result.GetPixels32();
        var output=(Color32[])original.Clone();
        var seated=key=="_OcclusionMap" ? (Color32[])original.Clone() : null;
        Color32 Sample(float a,float b)
        {
            int x=Mathf.Clamp((int)(a*w/1024f),0,w-1);
            int y=Mathf.Clamp((int)(b*h/1024f),0,h-1);
            return original[x+y*w];
        }
        for (int y=h*20/1024;y<=h*287/1024;++y)
        for (int x=w*15/1024;x<=w*148/1024;++x)
        {
            var p=new Vector2((x+.5f)/w,(y+.5f)/h);
            float u=p.x*1024f,v=p.y*1024f;
            float weight=Fade(u,15,40)*Fade(v,20,56)*Fade(v,287,261);
            for (int k=24;k<39;k+=3)
            {
                Vector2 a=uv[k+1]-uv[k],b=uv[k+2]-uv[k],c=p-uv[k];
                float den=Det(a,b);
                if (Mathf.Abs(den)<1e-8f) continue;
                float s=Det(c,b)/den,t=Det(a,c)/den;
                // Leave a two-texel gutter on the mirrored seam so filtering
                // cannot bring the old dark atlas edge back onto the centreline.
                float gutter=k==27 && v>84 && v<263 ? .014f : 0f;
                if (s<0 || t<0 || s+t>1+gutter) continue;
                var q=positions[k]*(1-s-t)+positions[k+1]*s+positions[k+2]*t;
                if (q.x>0) q.x=-q.x;
                var near=Sample(17+Mathf.PingPong(q.x*65+q.z*3+139,26),145+q.z*43+q.x*3.1f);
                var far=Sample(17+Mathf.PingPong(q.x*50-q.z*5.3f,26),98-q.z*39+q.x*6);
                var patch=Color32.Lerp(near,far,Fade(Mathf.PerlinNoise(q.x*2.1f,q.z*2.1f),.37f,.64f));
                output[y*w+x]=Color32.Lerp(original[y*w+x],patch,weight);
                if (seated!=null)
                {
                    // Hull__TELAR_Native has a 1.55 m radius at z=-1.15 m.
                    // Keep its contact shade in the URP occlusion channel.
                    float radius=new Vector2(q.x,q.z+1.15f).magnitude;
                    var pixel=output[y*w+x];
                    pixel.g=(byte)Mathf.RoundToInt(pixel.g*Mathf.Lerp(.32f,1f,Fade(radius,1.54f,1.69f)));
                    seated[y*w+x]=pixel;
                }
                break;
            }
        }
        result.SetPixels32(output);
        result.Apply(true,true);
        Object.DontDestroyOnLoad(result);
        if (seated!=null)
        {
            ringAO=new Texture2D(w,h,TextureFormat.RGBA32,true,!srgb) {
                name="Stormguard bearing AO",filterMode=FilterMode.Trilinear,anisoLevel=4};
            ringAO.SetPixels32(seated);
            ringAO.Apply(true,true);
            Object.DontDestroyOnLoad(ringAO);
        }
        return result;
    }
}
