using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalT9K45;

// Same four-map convention as the Stormguard. Only the chassis uses stock UVs.
internal sealed class Art
{
    private readonly Transform root;
    private readonly Material lit;
    internal Art(VehicleDefinition hull, Transform parent)
    {
        root = parent;
        lit = hull.unitPrefab.GetComponentsInChildren<MeshRenderer>(true)
            .Select(r => r.sharedMaterial).First(m => m && m.shader.name == "Universal Render Pipeline/Lit");
    }

    internal static Vector3 V(float[] v) => new Vector3(v[0], v[1], v[2]);

    internal GameObject Load(string set)
    {
        string dir = Path.Combine(Plugin.Assets, set);
        return VisualLoader.LoadFromFolder(dir, Path.GetFileName(set), root, Plugin.Log,
            (row, owned) => Paint(dir, row, owned));
    }

    internal void Hull(MeshRenderer renderer)
    {
        // Use the pack's registered material in both manual and NOMM installations.
        var stock = Encyclopedia.Lookup["vks_t9k41_boltstrike_green"].unitPrefab;
        var paint = stock.GetComponent<MeshRenderer>().sharedMaterial;
        if (!paint || !paint.name.StartsWith("T9K41 Green ", StringComparison.Ordinal))
            throw new InvalidDataException("Missing Boltstrike chassis paint");
        renderer.sharedMaterial = paint;
    }

    private Material Paint(string folder, VisualLoader.MaterialRecord row, List<Object> owned)
    {
        Texture2D Map(string path, bool linear)
        {
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) {
                name = "T9K45_" + Path.GetFileNameWithoutExtension(path),
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            owned.Add(map);
            if (!map.LoadImage(File.ReadAllBytes(Path.Combine(folder, path)), false)) throw new InvalidDataException(path);
            map.Compress(false);
            map.Apply(true, true);
            Object.DontDestroyOnLoad(map);
            return map;
        }
        var mat = new Material(lit) { name = "T9K45_" + row.id };
        owned.Add(mat);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_BaseMap", Map(row.diffuse, false));
        mat.SetTexture("_MainTex", mat.GetTexture("_BaseMap"));
        mat.SetTexture("_BumpMap", Map(row.normal, true));
        // The vehicle baker encodes color channels in sRGB. Gloss is linear alpha.
        // The round uses directly authored linear data maps.
        bool linearData = row.id == "RAM57";
        mat.SetTexture("_MetallicGlossMap", Map(row.specular, linearData));
        mat.SetTexture("_OcclusionMap", Map("textures/" + row.id + "_AO.png", linearData));
        mat.SetFloat("_BumpScale", 1f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_OcclusionStrength", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        Object.DontDestroyOnLoad(mat);
        return mat;
    }
}
