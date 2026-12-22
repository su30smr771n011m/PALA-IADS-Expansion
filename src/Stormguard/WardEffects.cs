using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace LocalStormguard;

internal static class WardEffects
{
	private sealed class Shape
	{
		public float[][] vertices;

		public float[][] colors;

		public int[] triangles;
	}

	private static Mesh[] meshes;

	private static Material glow;

	private static void Initialize()
	{
		if (meshes != null)
		{
			return;
		}
		meshes = JsonConvert.DeserializeObject<Shape[]>(File.ReadAllText(Path.Combine(Plugin.AssetFolder, "WardER", "warm-plume.json"))).Select(delegate(Shape s, int i)
		{
			Mesh mesh = new Mesh();
			mesh.name = ((i == 0) ? "Ward-ER warm envelope" : "Ward-ER white core");
			mesh.vertices = s.vertices.Select((float[] v) => Stormguard.V(v) - new Vector3(0f, 0f, -4.651f)).ToArray();
			mesh.colors = s.colors.Select((float[] v) => new Color(v[0], v[1], v[2], v[3])).ToArray();
			mesh.triangles = s.triangles;
			mesh.RecalculateBounds();
			UnityEngine.Object.DontDestroyOnLoad(mesh);
			return mesh;
		}).ToArray();
		Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
		if (shader == null)
		{
			throw new InvalidOperationException("Native particle shader is unavailable.");
		}
		glow = new Material(shader)
		{
			name = "Ward-ER additive warm exhaust",
			renderQueue = 3000
		};
		glow.SetTexture("_BaseMap", Texture2D.whiteTexture);
		glow.SetColor("_BaseColor", Color.white);
		glow.SetFloat("_Surface", 1f);
		glow.SetFloat("_Blend", 2f);
		glow.SetFloat("_SrcBlend", 5f);
		glow.SetFloat("_DstBlend", 1f);
		glow.SetFloat("_ZWrite", 0f);
		glow.SetFloat("_Cull", 0f);
		glow.SetFloat("_ColorMode", 0f);
		glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		string[] array = new string[8] { "_ALPHAPREMULTIPLY_ON", "_SOFTPARTICLES_ON", "_FADING_ON", "_DISTORTION_ON", "_FLIPBOOKBLENDING_ON", "_COLORADDSUBDIFF_ON", "_COLORCOLOR_ON", "_COLOROVERLAY_ON" };
		foreach (string keyword in array)
		{
			glow.DisableKeyword(keyword);
		}
		UnityEngine.Object.DontDestroyOnLoad(glow);
	}

	internal static Renderer Render(Transform parent, bool core)
	{
		Initialize();
		GameObject gameObject = new GameObject(core ? "Ward-ER white core" : "Ward-ER warm envelope");
		gameObject.layer = parent.gameObject.layer;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[core ? 1u : 0u];
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = glow;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
		return meshRenderer;
	}

	internal static float MeasureNozzle(GameObject model, Transform root, float tail)
	{
		Vector2[] array = (from v in model.GetComponentsInChildren<MeshFilter>(includeInactive: true).SelectMany((MeshFilter f) => f.sharedMesh.vertices.Select((Vector3 v) => root.InverseTransformPoint(f.transform.TransformPoint(v))))
			where Mathf.Abs(v.z - tail) < 0.00015f && new Vector2(v.x, v.y).magnitude > 0.001f
			select new Vector2(v.x, v.y)).ToArray();
		if (array.Length == 0)
		{
			throw new InvalidDataException("Ward nozzle ring is missing.");
		}
		float radius = array.Min((Vector2 p) => p.magnitude);
		Vector2[] array2 = array.Where((Vector2 p) => Mathf.Abs(p.magnitude - radius) < 0.0002f).ToArray();
		if (array2.Length < 12 || array2.Max((Vector2 p) => p.x) - array2.Min((Vector2 p) => p.x) < radius * 1.9f || array2.Max((Vector2 p) => p.y) - array2.Min((Vector2 p) => p.y) < radius * 1.9f)
		{
			throw new InvalidDataException("Ward nozzle fit needs a complete circular opening.");
		}
		return radius * 2f;
	}
}
