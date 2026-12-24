using System;
using System.Linq;
using Mirage;

namespace LocalStormguard;

// All factories finish in one synchronous pass. Staging by name lets factories
// refer to earlier templates, then one ordered append allocates network IDs.
public static class PalaCatalog
{
    public static event Action<Encyclopedia> CollectThunderclap;
    internal static void Collect(Encyclopedia enc) => CollectThunderclap?.Invoke(enc);

    public static void Stage(UnitDefinition def){
        if(!def || !Roster.Keys.Contains(def.jsonKey))
            throw new InvalidOperationException("Unknown PALA definition");
        if(Encyclopedia.Lookup.TryGetValue(def.jsonKey,out var existing) && existing!=def)
            throw new InvalidOperationException("PALA key already occupied: "+def.jsonKey);
        Encyclopedia.Lookup[def.jsonKey]=def;
    }

    internal static void Register(Encyclopedia enc){
        foreach(string key in Roster.Keys){
            if(!Encyclopedia.Lookup.TryGetValue(key,out var d) || !d)continue;
            var item=(INetworkDefinition)d;
            var known=item.LookupIndex;
            if(known.HasValue && (uint)known.Value<(uint)enc.IndexLookup.Count &&
               ReferenceEquals(enc.IndexLookup[known.Value],item))continue;
            int index=enc.IndexLookup.IndexOf(item);
            if(index<0){
                index=enc.IndexLookup.Count;
                enc.IndexLookup.Add(item);
            }
            item.LookupIndex=index;
        }
    }

    internal static PackStamp Stamp(){
        var summary=new Roster.Summary();
        var e=Encyclopedia.i;
        int last=-1;
        if(e && e.IndexLookup!=null && Encyclopedia.Lookup!=null)
        foreach(string key in Roster.Keys){
            if(!Encyclopedia.Lookup.TryGetValue(key,out var d) || !d || !d.unitPrefab || d.jsonKey!=key)continue;
            var item=(INetworkDefinition)d;
            int i=item.LookupIndex??-1;
            if(i<=last || i>=e.IndexLookup.Count || !ReferenceEquals(e.IndexLookup[i],item))continue;
            if(d is VehicleDefinition v && !e.vehicles.Contains(v))continue;
            if(d is MissileDefinition m && !e.missiles.Contains(m))continue;
            var ids=d.unitPrefab.GetComponentsInChildren<NetworkIdentity>(true);
            if(ids.Length==0 || !d.unitPrefab.GetComponent<NetworkIdentity>() || ids.Any(n=>n.PrefabHash==0))continue;
            summary.Add(key,i,Array.ConvertAll(ids,n=>n.PrefabHash));
            last=i;
        }
        return summary.Finish(Roster.VersionNumber(Plugin.Version),GroundVersion.Parts);
    }
}
