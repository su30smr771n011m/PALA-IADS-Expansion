using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace C75
{
    [BepInPlugin("local.c75.stormguard.cargo","PALA IADS C-75 cargo","1.0.0")]
    [BepInDependency("local.stormguard.transport.provider", "0.9.0")]
    public sealed class Cargo : BaseUnityPlugin
    {
        const string Key="vks_t9k42_stormguard";
        static VehicleDefinition storm;
        static GameObject frame;
        static readonly AccessTools.FieldRef<GroundVehicle,GameObject> chute =
            AccessTools.FieldRefAccess<GroundVehicle,GameObject>("parachuteSystem");
        static readonly Vector3 dims=new Vector3(7f,4.5f,20.5f);
        static readonly FieldInfo height=AccessTools.Field(typeof(UnitDefinition),"height");
        const float limit=160000f;
        float next;
        HardpointSet configured;

        void Awake()
        {
            var h=new Harmony("local.c75.stormguard.cargo");
            HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(Cargo),name);
            h.Patch(AccessTools.Method(typeof(CargoManagerUI),"CanFit"),transpiler:Patch(nameof(HeightCheck)));
            h.Patch(AccessTools.Method(typeof(UnitCargo),"TryAddUnit"),transpiler:Patch(nameof(HeightCheck)));
            h.Patch(AccessTools.Method(typeof(CarriedUnit),"Initialize"),postfix:Patch(nameof(Stow)));
            Chute.Register(h);
            Supply.Register(h);
        }

        void Update()
        {
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+.5f;
            var db=Encyclopedia.Lookup;
            if(db==null || !db.TryGetValue("CargoJet1",out var jet) || !jet.unitPrefab)return;
            var bays=jet.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
            var bay=bays[0];
            if(bay.dimensions!=dims || !bay.weaponOptions.Any(x=>x && x.Cargo && x.jsonKey=="UnitCargo"))return;
            if(configured!=bay || bay.massLimit!=limit)
            {
                if(bay.massLimit!=130000f && bay.massLimit!=limit)return;
                bay.massLimit=limit;
                configured=bay;
                Logger.LogInfo("CargoJet1 / UnitCargo mass limit 160000 kg");
            }
            if(!db.TryGetValue(Key,out var def) || !def || !def.unitPrefab)return;
            if(storm && def==storm && storm.mass==46000f && frame && storm.IsAirdroppable)return;
            if(!db.TryGetValue("6x6_1_APC",out var donor) || !donor.unitPrefab)return;
            var src=donor.unitPrefab.GetComponent<GroundVehicle>();
            var dst=def.unitPrefab.GetComponent<GroundVehicle>();
            if(!src || !dst || !chute(src) || !chute(src).GetComponent<CargoDeploymentSystem>())return;
            frame=chute(src);
            chute(dst)=frame;
            // An encyclopedia rebuild can recache mass from an inactive template.
            def.mass=46000f;
            storm=(VehicleDefinition)def;
            Logger.LogInfo($"Stormguard ready for cargo. {storm.mass} kg, {frame.name}, airdroppable={storm.IsAirdroppable}");
        }

        // Read a stowed height only for the C-75's original-sized cargo bay.
        // UnitDefinition remains full size for spawning, encyclopedia and chute.
        static float Stowed(UnitDefinition def,CargoLimits bay) =>
            ReferenceEquals(def,storm) && bay.dimensions==dims && bay.massLimit==limit ? 3.70f : def.height;
        static float OnAircraft(UnitDefinition def,UnitCargo cargo) => Stowed(def,cargo.CargoLimits);

        static IEnumerable<CodeInstruction> HeightCheck(IEnumerable<CodeInstruction> code,MethodBase __originalMethod)
        {
            int count=0;
            bool menu=__originalMethod.DeclaringType==typeof(CargoManagerUI);
            var replacement=AccessTools.Method(typeof(Cargo),menu ? nameof(Stowed) : nameof(OnAircraft));
            foreach(var op in code)
            {
                if(op.opcode==OpCodes.Ldfld && Equals(op.operand,height))
                {
                    count++;
                    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(op);
                    yield return new CodeInstruction(OpCodes.Call,replacement);
                }
                else yield return op;
            }
            if(count!=1)throw new InvalidOperationException("Unexpected cargo height checks in "+__originalMethod);
        }

        // Rebuild any missing display pieces from the inactive VKS template.
        // These are renderer copies only. The real vehicle is spawned by CarriedUnit.Deploy.
        static void Stow(CarriedUnit __instance, UnitDefinition __0, UnitCargo __2)
        {
            if(!storm || __0!=storm || __2.CargoLimits.dimensions!=dims)return;
            Transform root=storm.unitPrefab.transform;
            var mount=__instance.transform;
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n=mf.name;
                if(!n.Contains("__") || !mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var mr)
                    || !mr.enabled || mr.forceRenderingOff)continue;
                var piece=mount.Find(n);
                if(!piece)
                {
                    var go=new GameObject(n);
                    go.layer=mount.gameObject.layer;
                    piece=go.transform;
                    piece.SetParent(mount,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials=mr.sharedMaterials;
                }
                var local=root.InverseTransformPoint(mf.transform.position);
                local.z+=.1684f;
                if(n.StartsWith("EOIR__"))local+=new Vector3(0,-2.735f,2.335f);
                else if(n.StartsWith("Hull__"))local.y-=.24f;
                else if(!n.StartsWith("Tracks__") && !n.StartsWith("Wheel_"))local.y-=1.08f;
                piece.SetLocalPositionAndRotation(local,Quaternion.Inverse(root.rotation)*mf.transform.rotation);
                piece.localScale=mf.transform.lossyScale;
            }
        }
    }
}
