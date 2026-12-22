using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalStormguard;

internal static partial class Stormguard
{
    // Keep the donor key for saved lists. The normal T9K41 stays tan.
    internal const string GreenKey = "vks_t9k41_boltstrike_green";
    private static VehicleDefinition green;

    private static void EnsureGreen(Encyclopedia enc, Transform templates, ManualLogSource log)
    {
        if (!green)
        {
            if (Encyclopedia.Lookup.ContainsKey(GreenKey))
                throw new InvalidOperationException("Duplicate green Boltstrike provider");
            var stock = enc.vehicles.First(x => x && x.jsonKey == "RadarSAM1");
            var paint = visual.GetComponentsInChildren<MeshRenderer>(true)
                .Select(r => r.sharedMaterial).First(m => m && m.name == "Stormguard_Boltstrike_Green")
                .GetTexture("_BaseMap");
            if (!paint) throw new InvalidDataException("Green Boltstrike paint missing");
            var def = Object.Instantiate(stock);
            def.name = def.jsonKey = GreenKey;
            def.unitName = "T9K41 Boltstrike (Green)";
            def.dontAutomaticallyAddToEncyclopedia = false;
            def.ShowInEncyclopedia = true;
            NativeAccess.Set(def, "disabled", false, typeof(UnitDefinition));
            NativeAccess.Set(def, "isEventContent", false, typeof(UnitDefinition));
            var clone = def.unitPrefab = Object.Instantiate(stock.unitPrefab, templates, false);
            try
            {
                clone.name = GreenKey;
                clone.GetComponent<GroundVehicle>().definition = def;
                var colored = new Dictionary<Material, Material>();
                foreach (var r in clone.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var materials = r.sharedMaterials;
                    bool changed = false;
                    for(int i = 0; i < materials.Length; i++)
                    {
                        var donor = materials[i];
                        if (!donor || !donor.name.StartsWith("RadarSam1", StringComparison.OrdinalIgnoreCase) ||
                            !donor.HasProperty("_BaseMap") || !donor.GetTexture("_BaseMap")) continue;
                        if (!colored.TryGetValue(donor, out var m))
                        {
                            m = new Material(donor) { name = "T9K41 Green " + donor.name };
                            m.SetTexture("_BaseMap",paint);
                            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex",paint);
                            colored.Add(donor,m);
                        }
                        materials[i] = m;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = materials;
                }
                if (colored.Count == 0) throw new InvalidDataException("No Boltstrike material matched");
                Plugin.ConfigureIdentities(clone, GreenKey);
                clone.SetActive(true);
                Object.DontDestroyOnLoad(def);
                green = def;
                log.LogInfo("Green T9K41 ready, native RAM-45 and " + colored.Count + " green materials.");
            }
            catch
            {
                Object.Destroy(clone);
                Object.Destroy(def);
                throw;
            }
        }
        Register(enc, green);
        if (!enc.vehicles.Contains(green))
        {
            enc.vehicles.Add(green);
            NativeAccess.Set(enc,"aircraftAndVehiclesCache",null);
        }
    }

    private static GameObject BuildWreck(VehicleDefinition donor, Transform parent, float suspension, int layer)
    {
        string folder = Path.Combine(Plugin.AssetFolder, "Stormguard", "Wreck");
        var paint = new GroundPaint(folder,donor);
        var wreck = VisualLoader.LoadFromFolder(folder,"T9K42 collapsed",parent,Plugin.Log,paint.Create);
        var meshes = wreck.GetComponentsInChildren<MeshFilter>(true);
        if(meshes.Length != 1 || !meshes[0].sharedMesh || meshes[0].sharedMesh.triangles.Length != 1714*3)
            throw new InvalidDataException("Expected the authored T9K42 collapsed mesh");
        // The ground unit positions the root at its sprung origin. Apply this only to the child.
        meshes[0].transform.localPosition += Vector3.down * suspension;
        AddBox(wreck, new Vector3(0f,1.23f - suspension,0f),new Vector3(3.65f,1.8f,9.65f));
        foreach (var t in wreck.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        wreck.SetActive(true);
        return wreck;
    }
}
