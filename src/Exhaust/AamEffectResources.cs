// PALA IADS. Adapted from RValeWorks' Ifrit AAM-30 exhaust, 0.1.7.
// Copyright (c) 2026 RValeWorks. MIT. See LICENSE.Resolute.txt.
// Adapted from Resolute 0.8.4. Copyright (c) 2026 RValeWorks, MIT.
// See LICENSE.Resolute.txt. No ship or missile artwork is used here.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Visual
{
    internal static class AamEffectResources
    {
        internal static Material Glow, Backing;
        internal static void Prepare()
        {
            if (!Glow) Glow=Material(true);
            if (!Backing) Backing=Material(false);
        }
        private static Material Material(bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) throw new InvalidOperationException("Native unlit particle shader missing for PALA.");
            var m = new Material(shader) { name = additive ? "PALA non-fading glow" : "PALA opaque cavity", renderQueue = additive ? 3000 : 2000 };
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", additive ? 1f : 0f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", additive ? 0f : 1f); m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_ColorMode", 0f);
            if (additive) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            foreach (string keyword in new[] { "_ALPHAPREMULTIPLY_ON", "_SOFTPARTICLES_ON", "_FADING_ON", "_DISTORTION_ON", "_FLIPBOOKBLENDING_ON", "_COLOROVERLAY_ON", "_COLORCOLOR_ON", "_COLORADDSUBDIFF_ON" }) m.DisableKeyword(keyword);
            m.SetFloat("_SoftParticlesEnabled", 0f); m.SetFloat("_CameraFadingEnabled", 0f);
            m.hideFlags = HideFlags.HideAndDontSave; return m;
        }
        internal static MeshRenderer Render(Transform root, string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name); item.layer = root.gameObject.layer; item.transform.SetParent(root, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }
    }

}
