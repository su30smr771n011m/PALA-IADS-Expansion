using System;
using System.Collections.Generic;

namespace LocalStormguard;

// The shipped 0.9.1 order with Thunderclap last. These are all the PALA
// INetworkDefinition objects. UnitCargo and JammingPod1 are existing stock
// mounts. PALA neither creates new WeaponMount entries nor renumbers stock.
internal static class Roster
{
    internal static readonly IReadOnlyList<string> Keys=Array.AsReadOnly(new[]{
        "vks_ward_er", "vks_t9k42_stormguard", "vks_t9k41_boltstrike_green",
        "local_t9k41m_ram45", "local_t9k41m",
        "local_t9k43", "local_t9k44", "local_t9k48", "local_t9k49",
        "local_ram97", "local_t9k46", "local_t9k47", "local_t9k45_ram57", "local_t9k45"
    });
    internal const byte All=15;

    // Stable ordered checksums for compatibility. They are not credentials.
    internal sealed class Summary
    {
        uint content=2166136261, ids=2166136261, count;
        static uint Mix(uint h,uint v) => unchecked((h^v)*16777619u);
        internal void Add(string key,int index,int[] prefabs){
            foreach(char c in key)content=Mix(content,c);
            content=Mix(content,0);
            ids=Mix(ids,(uint)index);
            ids=Mix(ids,(uint)prefabs.Length);
            foreach(int hash in prefabs)ids=Mix(ids,unchecked((uint)hash));
            count++;
        }
        internal PackStamp Finish(uint version,byte pack) =>
            new PackStamp{Version=version,Parts=pack,Count=count,Keys=content,Ids=ids};
    }

    internal static uint VersionNumber(string text){
        var version=new Version(text);
        if(version.Major>255 || version.Minor>255 || version.Build<0 || version.Build>255)
            throw new ArgumentException("PALA needs a three-part version");
        return ((uint)version.Major<<16)|((uint)version.Minor<<8)|(uint)version.Build;
    }
    internal static string Format(uint v) => v==0?"missing or unresponsive":$"{v>>16}.{(v>>8)&255}.{v&255}";
    internal enum Result { Ok, Missing, Version, Roster, Ids, Malformed, Timeout }
    internal static Result Compare(PackStamp host,PackStamp client){
        if(host.Version==0 || client.Version==0)return Result.Missing;
        if(!host.Valid || !client.Valid)return Result.Malformed;
        if(host.Version!=client.Version)return Result.Version;
        if(host.Parts!=All || client.Parts!=All || host.Count!=Keys.Count ||
           client.Count!=Keys.Count || host.Keys!=client.Keys)return Result.Roster;
        return host.Ids!=client.Ids ? Result.Ids : Result.Ok;
    }
    internal static string Reason(Result kind,uint host,uint client){
        string details=kind switch {
            Result.Missing => "Missing PALA. Install the same PALA pack on both ends.",
            Result.Version => "Different PALA versions. Use the same release.",
            Result.Roster => "PALA files or units are missing or different. Check all four plugins.",
            Result.Ids => "Unit IDs differ. Check other mods and their load order.",
            Result.Timeout => "No compatibility reply. Check for missing PALA or an older release.",
            Result.Malformed => "Invalid PALA compatibility message.",
            _ => "Compatible."
        };
        return $"PALA host {Format(host)}, client {Format(client)}. {details}";
    }
}

internal struct PackStamp {
    internal uint Version,Parts,Count,Keys,Ids;
    internal bool Valid => Version>0 && Version<=0xffffff && Parts<=Roster.All && Count<=255;
}

// Every PALA join message is exactly seven unsigned words. No peer-supplied
// string lengths, asset lists or identifiers are deserialized or displayed.
internal struct PackMessage {
    internal const int Bits=224;
    internal const uint Offer=1, Reply=2, Accepted=3;
    internal uint Kind,Ticket;
    internal PackStamp Stamp;
    internal bool Valid => Kind>=Offer && Kind<=Accepted && Ticket!=0 && Stamp.Valid;
}

internal sealed class JoinWindow {
    internal const double Seconds=30;
    internal uint Ticket;
    internal double Deadline;
    internal PackStamp Host;
    internal bool Rejecting,WaitingRoom;
    internal bool Expired(double now) => now>=Deadline;
    internal JoinWindow(double now,uint ticket=0,PackStamp host=default){
        Deadline=now+Seconds;
        Ticket=ticket;
        Host=host;
    }
    internal Roster.Result Validate(PackMessage m,uint kind,double now){
        if(Expired(now))return Roster.Result.Timeout;
        if(!m.Valid || m.Kind!=kind || m.Ticket!=Ticket || Rejecting)return Roster.Result.Malformed;
        return Roster.Compare(Host,m.Stamp);
    }
}
