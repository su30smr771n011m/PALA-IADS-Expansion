using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace LocalStormguard;

internal static class VisualLoader
{
	internal sealed class Manifest
	{
		public int schemaVersion;

		public string meshFile;

		public Node[] nodes;

		public MaterialRecord[] materials;
	}

	internal sealed class Node
	{
		public string name;

		public string parent;

		public string meshId;

		public string materialId;

		public float[] position;

		public float[] rotationEuler;

		public float[] scale;
	}

	internal sealed class MaterialRecord
	{
		public string id;

		public string diffuse;

		public string normal;

		public string specular;
	}

	private static readonly Dictionary<GameObject, List<UnityEngine.Object>> resources = new Dictionary<GameObject, List<UnityEngine.Object>>();

	internal static GameObject LoadFromFolder(string folder, string name, Transform parent, ManualLogSource log, Func<MaterialRecord, List<UnityEngine.Object>, Material> paint, GameObject chassisDonor = null)
	{
		if (parent == null || parent.gameObject.activeInHierarchy)
		{
			throw new InvalidOperationException("An inactive template root is required.");
		}
		Manifest manifest = JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(Path.Combine(folder, "manifest.json")));
		if (manifest.schemaVersion != 1)
		{
			throw new InvalidDataException("Unsupported VKS asset version.");
		}
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
		resources.Add(gameObject, owned);
		try
		{
			Dictionary<string, Mesh> dictionary = new Dictionary<string, Mesh>();
			using (BinaryReader binaryReader = new BinaryReader(File.OpenRead(Path.Combine(folder, manifest.meshFile))))
			{
				if (new string(binaryReader.ReadChars(4)) != "RSLM" || binaryReader.ReadInt32() != 1)
				{
					throw new InvalidDataException("Invalid mesh file.");
				}
				int num = binaryReader.ReadInt32();
				for (int i = 0; i < num; i++)
				{
					string text = Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32()));
					int num2 = binaryReader.ReadInt32();
					int num3 = binaryReader.ReadInt32();
					if (num2 < 0 || num2 > 2000000 || num3 < 0 || num3 > 6000000 || num3 % 3 != 0)
					{
						throw new InvalidDataException("Invalid mesh size.");
					}
					Vector3[] array = new Vector3[num2];
					Vector3[] array2 = new Vector3[num2];
					Vector2[] array3 = new Vector2[num2];
					int[] array4 = new int[num3];
					for (int j = 0; j < num2; j++)
					{
						array[j] = new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle());
						array2[j] = new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle());
						array3[j] = new Vector2(binaryReader.ReadSingle(), binaryReader.ReadSingle());
					}
					for (int k = 0; k < num3; k++)
					{
						array4[k] = binaryReader.ReadInt32();
						if (array4[k] < 0 || array4[k] >= num2)
						{
							throw new InvalidDataException("Invalid mesh index.");
						}
					}
					Mesh mesh = new Mesh
					{
						name = text,
						indexFormat = ((num2 > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16),
						vertices = array,
						normals = array2,
						uv = array3,
						uv2 = array3,
						colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue), num2).ToArray(),
						triangles = array4
					};
					mesh.RecalculateBounds();
					mesh.RecalculateTangents();
					UnityEngine.Object.DontDestroyOnLoad(mesh);
					owned.Add(mesh);
					dictionary.Add(text, mesh);
				}
				if (binaryReader.BaseStream.Position != binaryReader.BaseStream.Length)
				{
					throw new InvalidDataException("Unexpected mesh data.");
				}
			}
			if (chassisDonor && !dictionary.ContainsKey(ChassisRecipe.Hull))
				ChassisRecipe.Build(chassisDonor, dictionary, owned, log);
			Dictionary<string, Material> dictionary2 = manifest.materials.ToDictionary((MaterialRecord m) => m.id, (MaterialRecord m) => paint(m, owned));
			Dictionary<string, Transform> dictionary3 = new Dictionary<string, Transform>();
			Node[] nodes = manifest.nodes;
			foreach (Node node in nodes)
			{
				GameObject gameObject2 = new GameObject(node.name);
				gameObject2.transform.SetParent((node.parent != null) ? dictionary3[node.parent] : gameObject.transform, worldPositionStays: false);
				gameObject2.transform.localPosition = Stormguard.V(node.position);
				gameObject2.transform.localRotation = Quaternion.Euler(Stormguard.V(node.rotationEuler));
				gameObject2.transform.localScale = Stormguard.V(node.scale);
				gameObject2.AddComponent<MeshFilter>().sharedMesh = dictionary[node.meshId];
				gameObject2.AddComponent<MeshRenderer>().sharedMaterial = dictionary2[node.materialId];
				dictionary3.Add(node.name, gameObject2.transform);
			}
			return gameObject;
		}
		catch
		{
			DestroyFailedTemplate(gameObject);
			throw;
		}
	}

	internal static void DestroyFailedTemplate(GameObject root)
	{
		if (root == null)
		{
			return;
		}
		if (resources.TryGetValue(root, out var value))
		{
			foreach (UnityEngine.Object item in value)
			{
				if (item != null)
				{
					UnityEngine.Object.Destroy(item);
				}
			}
			resources.Remove(root);
		}
		UnityEngine.Object.Destroy(root);
	}
}
