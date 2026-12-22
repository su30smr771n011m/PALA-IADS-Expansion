using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LocalT9K45;

// Keep the native near-field and HQ paths first. A radio launch cue only
// promotes an otherwise unknown round for the aircraft actually under attack.
[HarmonyPatch]
internal static class LaunchWarning
{
    private static bool Emits(Missile m)
    {
        var key = m?.definition?.jsonKey;
        return key == Round.Key || key == "local_t9k41m_ram45";
    }

    // A target may be lost and reacquired within a single warning poll.
    [HarmonyPrefix, HarmonyPatch(typeof(MissileWarning), nameof(MissileWarning.LockedByMissile))]
    private static bool NewLock(MissileWarning __instance, Missile missile, List<Missile> ___unknownMissiles)
        => !Emits(missile) || (!__instance.knownMissiles.Contains(missile) && !___unknownMissiles.Contains(missile));

    [HarmonyPrefix, HarmonyPatch(typeof(MissileWarning), "Update")]
    private static void BeforePoll(float ___lastDetectionCheck, out float __state)
        => __state = ___lastDetectionCheck;

    [HarmonyPostfix, HarmonyPatch(typeof(MissileWarning), "Update")]
    private static void AfterPoll(MissileWarning __instance, float ___lastDetectionCheck, float __state,
        Aircraft ___aircraft, List<Missile> ___unknownMissiles,
        Action<MissileWarning.OnMissileWarning> ___onMissileWarning)
    {
        if (__state == ___lastDetectionCheck || ___aircraft == null || ___aircraft.disabled) return;
        for (int i = ___unknownMissiles.Count - 1; i >= 0; i--)
        {
            var m = ___unknownMissiles[i];
            if (m == null || !Emits(m) || m.disabled || m.targetID != ___aircraft.persistentID ||
                !UnitRegistry.TryGetUnit((PersistentID?)m.persistentID, out Missile registered) || registered != m)
                continue;
            ___unknownMissiles.RemoveAt(i);
            if (__instance.knownMissiles.Contains(m)) continue;
            __instance.knownMissiles.Add(m);
            ___onMissileWarning?.Invoke(new MissileWarning.OnMissileWarning { missile = m });
        }
    }
}

// The cockpit has no ACLOS clip. Use the existing SARH bank only at the
// two sound lookups. The seeker, HUD, map and encyclopedia still read ACLOS.
[HarmonyPatch]
internal static class CommandAlarm
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(ThreatList), "ThreatList_OnMissileWarning");
        yield return AccessTools.Method(typeof(ThreatList), "ThreatList_OffMissileWarning");
    }

    private static string SoundKey(Missile m)
    {
        var seeker = m.GetSeekerType();
        return seeker == "ACLOS" && m.definition?.jsonKey == Round.Key ? "SARH" : seeker;
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(Missile), nameof(Missile.GetSeekerType));
        var key = AccessTools.Method(typeof(CommandAlarm), nameof(SoundKey));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = key;
            }
            yield return instruction;
        }
    }
}
