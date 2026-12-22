using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalStormguard;

internal static partial class Stormguard
{
    // Repaint the installed Boltstrike's colour map once, before creating the variants.
    // Keep the native surface maps, glass, running gear, lamps and markings.
    private static Material FamilyPaint(Material source, List<Object> owned)
    {
        var original = source.GetTexture("_BaseMap");
        if (!original) throw new InvalidOperationException("Boltstrike has no chassis colour map");
        var result = new Material(source) { name = "Stormguard_Boltstrike_Green" };
        owned.Add(result);
        Object.DontDestroyOnLoad(result);
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return result;
        var map = new Texture2D(original.width,original.height,TextureFormat.RGBA32,true,false) {
            name = "PALA_Green", filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        owned.Add(map);
        Object.DontDestroyOnLoad(map);
        var previous = RenderTexture.active;
        bool write = GL.sRGBWrite;
        var target = RenderTexture.GetTemporary(map.width,map.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(original,target);
            RenderTexture.active = target;
            map.ReadPixels(new Rect(0,0,map.width,map.height),0,0,false);
        }
        finally
        {
            GL.sRGBWrite = write;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
        var pixels = map.GetPixels32();
        for (int i=0; i<pixels.Length; i++)
        {
            var c = pixels[i];
            if (c.r<=c.g || c.g<=c.b) continue;
            float hue = 60f*(c.g-c.b)/(c.r-c.b);
            if (hue<5 || hue>58) continue;
            float sat = (c.r-c.b)/(float)c.r;
            float amount = Mathf.Clamp01((sat-.08f)*10f)*Mathf.Clamp01((.43f-sat)*10f)*
                           Mathf.Clamp01((c.r/255f-.20f)/.12f);
            pixels[i] = new Color32((byte)(c.r*(1f-.410f*amount)),(byte)(c.g*(1f-.182f*amount)),
                                    (byte)(c.b*(1f-.2755f*amount)),c.a);
        }
        map.SetPixels32(pixels);
        map.Apply(true,true);
        result.SetTexture("_BaseMap",map);
        if (result.HasProperty("_MainTex")) result.SetTexture("_MainTex",map);
        return result;
    }
}