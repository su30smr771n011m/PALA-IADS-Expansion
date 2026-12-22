using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.Buttons;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using NuclearOption.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pala.Sites;

[BepInPlugin("com.rvaleworks.pala.sites","PALA IADS · Sites","0.9.1")]
public sealed class SitesPlugin : BaseUnityPlugin {
    Harmony hooks;
    readonly Surfaces surfaces=new();
    internal static BepInEx.Logging.ManualLogSource Log;
    static string warning;
    static float until;
    internal static void Unseated(string why) {
        warning=why==null?null:"Terrain fit skipped. "+why;
        until=Time.unscaledTime+3;
    }
    void OnGUI(){
        if(warning==null||Time.unscaledTime>until||!MissionEditor.i)return;
        var width=Mathf.Min(Screen.width-12,Mathf.Max(400,GUI.skin.box.CalcSize(new GUIContent(warning)).x+38));
        GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height-83,width,36),warning);
    }
    void Awake() {
        Log=Logger;
        hooks=new Harmony("com.rvaleworks.pala.sites");
        hooks.PatchAll(typeof(SitesPlugin).Assembly);
    }
    void LateUpdate() { surfaces.Update(); if(!MissionEditor.i)TreeSurvey.Release(); }
    void OnDestroy(){surfaces.Clear();hooks?.UnpatchSelf();}
}
[HarmonyPatch(typeof(NewUnitPanel),"Awake")]
static class Setup {
    static void Postfix(NewUnitPanel __instance,TMP_Dropdown ___typeDropdown,TMP_Dropdown ___factionDropdown,SliderToggle ___placeMoreToggle,ValueWrapperGlobalPosition ___positionWrapper){
        if(__instance.GetComponent<SiteMenu>())return;
        try{
            __instance.gameObject.AddComponent<SiteMenu>().Init(__instance,___typeDropdown,___factionDropdown,___placeMoreToggle,___positionWrapper);
        } catch(Exception e){SitesPlugin.Log.LogError(e);}
    }
}
// The game's StartPlaceUnit replaces the prior owner without notifying it.
[HarmonyPatch(typeof(UnitSelection),"StartPlaceUnit")]
static class SwitchTool {
    static void Prefix(IPlacingMenu ___placingMenu,IPlacingMenu __0) {
        if(___placingMenu is SiteMenu active && !ReferenceEquals(active,__0))active.Release(false);
    }
}

internal sealed class SiteMenu:MonoBehaviour,IPlacingMenu {
    static readonly AccessTools.FieldRef<UnitSelection,IPlacingMenu> Active=AccessTools.FieldRefAccess<UnitSelection,IPlacingMenu>("placingMenu");
    NewUnitPanel panel;
    TMP_Dropdown chooser;
    ValueWrapperGlobalPosition position;
    SliderToggle more;
    Fit fit;
    Preview preview;
    float retryTime;
    string retryHint;
    bool Owns=>UnitSelection.i && ReferenceEquals(Active(UnitSelection.i),this);

    internal void Init(NewUnitPanel p,TMP_Dropdown type,TMP_Dropdown side,SliderToggle again,ValueWrapperGlobalPosition field) {
        panel=p;more=again;position=field;
        var row=Instantiate(type.transform.parent.gameObject,type.transform.parent.parent,false);
        row.name="PALA Sites";
        row.transform.SetSiblingIndex(side.transform.parent.GetSiblingIndex()+1);
        row.transform.Find("Label").GetComponent<TMP_Text>().text="PALA Sites";
        chooser=row.GetComponentInChildren<TMP_Dropdown>(true);
        chooser.onValueChanged=new TMP_Dropdown.DropdownEvent();
        chooser.ClearOptions();
        var options=new List<string>{"Choose a site or module"};
        foreach(var plan in Catalog.All)options.Add((plan.Complete?"Site   /  ":plan.Infrastructure?"Base  /  ":"Part  /  ")+plan.Title);
        chooser.AddOptions(options);chooser.SetValueWithoutNotify(0);
        chooser.interactable=true;chooser.RefreshShownValue();
        chooser.onValueChanged.AddListener(Choose);
        row.SetActive(true);
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)p.transform);
    }
    void Choose(int number){
        if(number<=0||!panel||!UnitSelection.i){CancelPlace();return;}
        if(Owns)Release(false);
        var owner=Active(UnitSelection.i);
        if(owner!=null&&!ReferenceEquals(owner,this))owner.CancelPlace();
        if(!panel||!chooser)return;
        chooser.SetValueWithoutNotify(number);
        try {
            fit=new Fit(Catalog.All[number-1]);
            preview=new Preview(fit.Plan);
            UnitSelection.i.StartPlaceUnit(this);
        } catch(Exception ex){SitesPlugin.Log.LogError(ex);CancelPlace();}
    }
    void OnDisable(){Release(true);}
    void OnDestroy(){Release(true);}
    internal void Release(bool stop){
        if(stop&&Owns)UnitSelection.i.StopPlacingUnit(this);
        fit=null;preview?.Dispose();preview=null;retryHint=null;
        if(chooser)chooser.SetValueWithoutNotify(0);
    }
    public void CancelPlace(){Release(true);}
    public void MoveCursor(Transform cursor){
        if(fit==null || !cursor)return;
        try{
            fit.Update(cursor,false);
            position?.SetValue(cursor.position.ToGlobalPosition(),panel,true);
            string hint=Time.unscaledTime<retryTime && retryHint!=null?retryHint:fit.Hint;
            if(fit.Bad<0 && !HasSide())hint="Select a faction to place vehicles";
            preview.Draw(fit.Origin,fit.Rotation,fit.Defs,fit.Points,fit.Rotations,fit.Roads,fit.Bad,hint);
        }catch(Exception ex){SitesPlugin.Log.LogError(ex);CancelPlace();}
    }
    bool HasSide()=>!fit.Plan.NeedsSide || (!string.IsNullOrWhiteSpace(MissionEditor.i.stickyFaction)&&FactionRegistry.HqFromName(MissionEditor.i.stickyFaction));
    (bool,IEditorSelectable) Retry(string why){
        retryTime=Time.unscaledTime+2;
        retryHint=why;
        MoveCursor(UnitSelection.i.placementTransform);
        return (true,null);
    }
    public (bool,IEditorSelectable) Place(bool shift){
        if(!Owns||fit==null||!MissionEditor.i)return (false,null);
        var cursor=UnitSelection.i.placementTransform;
        fit.Update(cursor,true);
        if(fit.Bad>=0||!HasSide())return Retry(null);
        if(!PlaceBatch.TryCommit(fit,out List<Unit> batch))return Retry("Could not place this site. Check the game log.");
        if(shift || (more&&more.isOn))return (true,null);
        Release(true);
        UnitSelection.i.ReplaceSelection<Unit>(batch);
        return (false,null);
    }
}

// Request the next native load during a pause after a quarter-rack has
// actually left. The game's counter includes deliveries already on the way.
// Leave the normal request path alone if no local supplier is available.
[HarmonyPatch(typeof(MissileLauncher),nameof(MissileLauncher.Fire))]
internal static class SiteStores {
    static bool warned;
    static void Prefix(MissileLauncher __instance,out int __state) =>
        __state=__instance?__instance.ammo:0;
    static void Postfix(MissileLauncher __instance,Unit owner,int __state){
        if(!__instance || __instance.ammo>=__state || !(owner is GroundVehicle) || !owner ||
           !owner.definition || !owner.IsServer || !owner.LocalSim || owner.disabled ||
           !owner.NetworkHQ || owner.HasRequestedRearm || !__instance.Rearmable)return;
        try{
            var key=owner.definition.jsonKey;
            if(key!="local_t9k45" && key!="local_t9k41m" && key!="vks_t9k42_stormguard" && key!="local_t9k47")return;
            int full=__instance.GetFullAmmo(), total=__instance.GetAmmoTotal();
            if(full<=0 || total<=0 || 4*total>3*full || (float)total/full<__instance.RequestRearmLevel)return;
            if(!Surfaces.Read(owner.UniqueName,key,out _,out _,out _))return;
            var service=owner.NetworkHQ.RearmMissionController;
            if(service==null || !service.TryGetRearmer(owner,out var source) || !source ||
                !source.attachedUnit || source.attachedUnit.disabled || source.attachedUnit.NetworkHQ!=owner.NetworkHQ ||
                !__instance.info || source.Capacity<__instance.info.massPerRound)return;
            owner.RequestRearm();
        }catch(Exception ex){
            if(warned)return;
            warned=true;
            SitesPlugin.Log?.LogWarning("Early supply request unavailable. Native requests remain active. "+ex.Message);
        }
    }
}

// Rearmer.Awake copies the initial reserve into maxCapacity before the unit
// receives its name. The one-shot initialization event runs after naming and
// before HQ registration, for both editor and playable mission instances.
[HarmonyPatch(typeof(Rearmer),"Rearmer_OnInitialize")]
internal static class SectionStore {
    static void Prefix(Rearmer __instance,ref float ___maxCapacity){
        var unit=__instance.attachedUnit;
        if(!unit || !unit.definition || unit.definition.unitPrefab==unit.gameObject ||
           __instance.Naval || __instance.Capacity!=___maxCapacity)return;
        var key=unit.definition.jsonKey;
        float limit;
        if(unit is Container && __instance.Range==100f && ___maxCapacity==6000f &&
           Catalog.IsSectionReserve(unit.UniqueName,key))
            limit=Catalog.SectionKg;
        else if(key=="ammunitionBunker" && __instance.Range==300f && ___maxCapacity==100000f &&
                Catalog.Read(unit.UniqueName,key,out var plan,out _,out _) &&
                plan.District && plan.Revision==Catalog.StoreRevision)
            // Twelve tonnes in each new permanent magazine. The site can
            // still receive ordinary cargo. Never change the stock definition.
            limit=12000f;
        else return;
        ___maxCapacity=limit;
        __instance.SetCapacity(limit);
    }
}

internal static class PlaceBatch {
    internal static bool TryCommit(Fit fit,out List<Unit> created) {
        created=new();
        var before=new List<SavedUnit>();
        MissionManager.GetAllSavedUnitsNonAlloc(before,true);
        var names=new HashSet<string>(before.Select(s=>s.UniqueName),StringComparer.OrdinalIgnoreCase);
        var hq=fit.Plan.NeedsSide?FactionRegistry.HqFromName(MissionEditor.i.stickyFaction):null;
        int serial=1;
        string group;
        do{group="PALA "+(serial++).ToString("00")+" ";}while(names.Any(s=>s!=null&&s.StartsWith(group,StringComparison.OrdinalIgnoreCase)));
        group+=fit.Plan.Id+" "+fit.Plan.Revision;
        try{
            for(int i=0;i<fit.Defs.Length;i++){
                var part=fit.Plan.Pieces[i];
                string id=group+part.Name;
                SaveHelper.MakeUnique(ref id,names,false);
                names.Add(id);
                var unit=Spawner.i.SpawnFromUnitDefinitionInEditor(fit.Defs[i],fit.Points[i].ToGlobalPosition(),fit.Rotations[i],hq,id);
                if(!unit)throw new InvalidOperationException("Spawn failed for "+id);
                created.Add(unit);
                Physics.SyncTransforms();
                var saved=MissionEditor.i.RegisterNewUnit(unit,id);
                if(saved==null || saved.Unit!=unit || !ReferenceEquals(unit.SavedUnit,saved) || saved.type!=part.Key || saved.UniqueName!=id)
                    throw new InvalidOperationException("Editor registration mismatch for "+id);
                if(part.Vehicle){
                    if(!(saved is SavedVehicle v)||v.faction!=MissionEditor.i.stickyFaction)throw new InvalidOperationException("Vehicle side mismatch for "+id);
                    v.holdPosition=true;
                }
                if(part.Building && (!(saved is SavedBuilding)||saved.faction!=MissionEditor.i.stickyFaction))
                    throw new InvalidOperationException("Building side mismatch for "+id);
                if(part.Magazine && (unit.NetworkHQ!=hq || !unit.TryGetComponent<Rearmer>(out var store) ||
                    store.attachedUnit!=unit || store.Naval || store.Capacity<=0))
                    throw new InvalidOperationException("Stock supply registration mismatch for "+id);
                if(part.Supply && (!(saved is SavedContainer)||!(unit is Container)||unit.NetworkHQ!=hq||
                    saved.faction!=MissionEditor.i.stickyFaction || !unit.TryGetComponent<Rearmer>(out var rearmer) ||
                    rearmer.attachedUnit!=unit))
                    throw new InvalidOperationException("Munitions registration mismatch for "+id);
                if(part.House)Architecture.Apply(unit,part);
            }
            SitesPlugin.Log.LogInfo($"Placed {group.Trim()} with {created.Count} native objects.");
            return true;
        }catch(Exception ex){
            SitesPlugin.Log.LogError(ex);
            for(int i=created.Count-1;i>=0;i--){
                var unit=created[i]; if(!unit)continue;
                try{ MissionEditor.i.RemoveUnit(unit); }catch(Exception cleanup){SitesPlugin.Log.LogError(cleanup);}
                if(unit&&unit.gameObject.activeSelf){unit.gameObject.SetActive(false);UnityEngine.Object.Destroy(unit.gameObject);}
            }
            // RegisterNewUnit may have appended a record immediately before an exception.
            var mission=MissionManager.CurrentMission;
            mission.vehicles.RemoveAll(s=>!before.Contains(s)&&s.UniqueName!=null&&s.UniqueName.StartsWith(group,StringComparison.Ordinal));
            mission.buildings.RemoveAll(s=>!before.Contains(s)&&s.UniqueName!=null&&s.UniqueName.StartsWith(group,StringComparison.Ordinal));
            mission.scenery.RemoveAll(s=>!before.Contains(s)&&s.UniqueName!=null&&s.UniqueName.StartsWith(group,StringComparison.Ordinal));
            mission.containers?.RemoveAll(s=>!before.Contains(s)&&s.UniqueName!=null&&s.UniqueName.StartsWith(group,StringComparison.Ordinal));
            created.Clear();return false;
        }
    }
}
