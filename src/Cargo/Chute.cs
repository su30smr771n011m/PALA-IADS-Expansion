using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace C75
{
    internal static class Chute
    {
        // 0.35.1 AirdropFrame_6chute, used by 6x6_1_APC.
        const float DonorMass = 19500f;
        const float StockCanopy = 40f, StockSpring = 2000f, StockRadial = 70000f;
        static readonly AccessTools.FieldRef<Parachute,float> CanopyMass =
            AccessTools.FieldRefAccess<Parachute,float>("canopyMass");
        static readonly AccessTools.FieldRef<Parachute,float> LineSpring =
            AccessTools.FieldRefAccess<Parachute,float>("lineSpring");

        internal static void Register(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(CargoDeploymentSystem), "Initialize"),
                postfix: new HarmonyMethod(typeof(Chute), nameof(ScaleFrame)));
        }

        static void ScaleFrame(CargoDeploymentSystem __instance, Unit attachedUnit,
            List<Parachute> ___listParachutes, ref float ___radialStiffness)
        {
            // RpcAirdrop creates a child instance. Never write to shared prefab parts.
            if (!(attachedUnit is GroundVehicle) || !attachedUnit.definition ||
                attachedUnit.definition.jsonKey != "vks_t9k42_stormguard" ||
                attachedUnit.definition.mass != 46000f ||
                __instance.transform.parent != attachedUnit.transform ||
                ___listParachutes == null || ___listParachutes.Count != 6 ||
                ___radialStiffness != StockRadial) return;

            foreach (var chute in ___listParachutes)
                if (!chute || !chute.transform.IsChildOf(__instance.transform) ||
                    CanopyMass(chute) != StockCanopy || LineSpring(chute) != StockSpring)
                    return;

            // Initialize already scales drag with payload mass. Match the APC's
            // drag/mass and spring/mass ratios before the delayed chute opening.
            // Only pristine frames qualify, so reinitialization cannot compound this.
            float ratio = attachedUnit.definition.mass / DonorMass;
            foreach (var chute in ___listParachutes)
            {
                CanopyMass(chute) = StockCanopy * ratio;
                LineSpring(chute) = StockSpring * ratio;
            }
            ___radialStiffness = StockRadial * ratio;
        }
    }
}
