using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LocalStormguard;

// Build the extended chassis once on the inactive template. No game files or
// persistent asset cache are required. All ranges below are in triangles.
internal static class ChassisRecipe
{
    internal const string Hull = "Hull__Boltstrike_Green";
    private const string Tracks = "Tracks__Stock_Tracks";
    private static string Wheel(int i) => "Wheel_" + i.ToString("D2") + "__Boltstrike_Green";
    private static Mesh fallbackBody, fallbackTracks;

    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex
    {
        internal Vector3 p, n;
        internal Vector4 tangent;
        internal Vector2 uv, uv2;
    }

    private sealed class Stock
    {
        internal readonly Vertex[] vertices;
        internal readonly ushort[] indices;
        internal Stock(Mesh source, int count, int faces, uint signature)
        {
            if (source.vertexCount != count || source.GetIndexCount(0) != 3 * faces ||
                source.indexFormat != IndexFormat.UInt16 || source.vertexBufferCount != 1 ||
                source.GetVertexBufferStride(0) != 56 ||
                source.GetVertexAttributeOffset(VertexAttribute.Normal) != 12 ||
                source.GetVertexAttributeOffset(VertexAttribute.TexCoord0) != 40)
                throw new InvalidDataException("Different chassis stream layout");
            // The prefab is not CPU-readable. Never toggle flags on the shared prefab.
            using (var vb = source.GetVertexBuffer(0))
            using (var ib = source.GetIndexBuffer())
            {
                vertices = new Vertex[count];
                indices = new ushort[3 * faces];
                vb.GetData(vertices);
                ib.GetData(indices, 0, 0, indices.Length);
            }
            uint check = 2166136261u;
            foreach (var i in indices) check = unchecked((check ^ i) * 16777619u);
            if (check != signature || vertices[0].n.sqrMagnitude < .9f)
                throw new InvalidDataException("Different chassis topology or missing GPU data");
        }
    }

    // Rigid islands on the side skirt and lifting points move with their
    // centres. The continuous tread and main body stretch through the middle.
    private static float Stretch(float z, bool body)
    {
        if (body)
        {
            switch (Mathf.RoundToInt(z * 1000))
            {
                case -1263: return -.7f;
                case -1233: case -235: return -.39510227f;
                case -416: case -408: case -378: case -372:
                case -198: case -192: case -162: case -154: return -.15354502f;
                case -255: case -191: return -.12018215f;
                case -204: case 794: return .15876167f;
                case 825: return .7f;
            }
        }
        return Mathf.Clamp(z * (.7f / 1.3f), -.7f, .7f);
    }

    private static Mesh Part(Stock source, string key, List<Object> owned, Vector3 offset, params int[] ranges)
    {
        int len = 0;
        for (int j = 1; j < ranges.Length; j += 2) len += 3 * ranges[j];
        var points = new Vector3[len];
        var normals = new Vector3[len];
        var uv = new Vector2[len];
        int k = 0;
        for (int r = 0; r < ranges.Length; r += 2)
        {
            int start = ranges[r] * 3, end = start + 3 * ranges[r+1];
            for (int j = start; j < end; j++, k++)
            {
                Vertex v = source.vertices[source.indices[j]];
                var p = v.p + offset;
                if (key == Hull || key == Tracks)
                    p.z += Stretch(p.z, key == Hull);
                points[k] = p;
                normals[k] = v.n;
                uv[k] = v.uv;
            }
        }
        if (key == Hull)
        {
            // Reorient the short mirrored bevels that span the stretched middle.
            foreach (int face in new[] {94, 95, 1049, 1050})
            {
                int a = face * 3;
                var n = Vector3.Cross(points[a+1]-points[a], points[a+2]-points[a]).normalized;
                normals[a] = normals[a+1] = normals[a+2] = n;
            }
        }
        var m = new Mesh { name = key };
        owned.Add(m);
        m.vertices = points;
        m.normals = normals;
        m.uv = m.uv2 = uv;
        m.colors32 = Enumerable.Repeat(new Color32(255,255,255,255), len).ToArray();
        m.triangles = Enumerable.Range(0, len).ToArray();
        m.RecalculateBounds();
        m.RecalculateTangents();
        Object.DontDestroyOnLoad(m);
        return m;
    }

    internal static void Build(GameObject prefab, Dictionary<string, Mesh> target, List<Object> owned, ManualLogSource log)
    {
        var chassis = prefab.GetComponent<MeshFilter>().sharedMesh;
        var tracks = ((Renderer)NativeAccess.Get(prefab.GetComponent<GroundVehicle>(), "tracks"))
            .GetComponent<MeshFilter>().sharedMesh;
        var local = new Dictionary<string, Mesh>();
        try
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new NotSupportedException("No graphics device");
            var body = new Stock(chassis, 4790, 3466, 3549093647u);
            var belt = new Stock(tracks, 578, 920, 2544482209u);
            local[Hull] = Part(body, Hull, owned, Vector3.up * 1.52933f,
                0,655, 723,198, 1346,757, 2171,198, 2794,264, 3202,24, 3250,24, 3418,24);
            local[Tracks] = Part(belt, Tracks, owned, Vector3.up * 1.32533f, 0,920);
            for (int side = 0; side < 2; side++)
            {
                int first = side * 9;
                float x = side == 0 ? 1.5250013f : -1.5250013f;
                var rear = Part(body, Wheel(first), owned, new Vector3(x, 1.0977233f, 2.6795421f),
                    side == 0 ? 1278 : 2726, 68, side == 0 ? 3274 : 3058, 24);
                var front = Part(body, Wheel(first + 4), owned, new Vector3(x, 1.108119f, -2.1025086f),
                    side == 0 ? 655 : 2103, 68, side == 0 ? 3442 : 3226, 24);
                for (int j = 0; j < 9; j++) local[Wheel(first + j)] = j < 4 ? rear : front;
            }
            log.LogInfo("Stormguard extended chassis built from native Boltstrike with 18 road wheels.");
        }
        catch (Exception e)
        {
            // The stock chassis already contains its wheels. Leave the rig
            // transforms in place, with no duplicate wheels or missing keys.
            log.LogWarning("Stormguard using scaled native chassis. " + e.Message);
            local[Hull] = fallbackBody = chassis;
            local[Tracks] = fallbackTracks = tracks;
            for (int j = 0; j < 18; j++) local[Wheel(j)] = null;
        }
        foreach (var item in local) target.Add(item.Key, item.Value);
    }

    internal static void PlaceFallback(Transform part)
    {
        if (!fallbackBody || (part.name != Hull && part.name != Tracks)) return;
        var mesh = part.GetComponent<MeshFilter>().sharedMesh;
        if (mesh != fallbackBody && mesh != fallbackTracks) return;
        var isBody = mesh == fallbackBody;
        float scale = isBody ? 1.161648f : 1.182614f;
        part.localScale = new Vector3(1, 1, scale);
        part.localPosition = new Vector3(0, isBody ? 1.52933f : 1.32533f, (1f-scale)*mesh.bounds.center.z);
    }
}
