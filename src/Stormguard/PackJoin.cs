using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using NuclearOption.Networking.Authentication;
using UnityEngine;
using Manager=NuclearOption.Networking.NetworkManagerNuclearOption;
using Result=LocalStormguard.Roster.Result;

namespace LocalStormguard;

// Supplemental game-content check after Mirage's own authentication. Authentication,
// Steam tickets and host permissions are untouched. Only remote map admission waits.
internal static class PackJoin
{
    static readonly Dictionary<INetworkPlayer,JoinWindow> pending=new();
    static readonly List<INetworkPlayer> expired=new();
    static readonly HashSet<INetworkPlayer> approved=new();
    static INetworkPlayer remote;
    static JoinWindow waiting;
    static uint ticket;
    static WeakReference<IMessageReceiver> clientHandler,serverHandler;
    static double Now => Time.realtimeSinceStartupAsDouble;

    static PackJoin(){
        Writer<PackMessage>.Write=(w,m)=>{
            w.WriteUInt32(m.Kind);
            w.WriteUInt32(m.Ticket);
            w.WriteUInt32(m.Stamp.Version);
            w.WriteUInt32(m.Stamp.Parts);
            w.WriteUInt32(m.Stamp.Count);
            w.WriteUInt32(m.Stamp.Keys);
            w.WriteUInt32(m.Stamp.Ids);
        };
        Reader<PackMessage>.Read=r=>r.BitLength-r.BitPosition!=PackMessage.Bits ? default : new PackMessage{
            Kind=r.ReadUInt32(), Ticket=r.ReadUInt32(), Stamp=new PackStamp{
                Version=r.ReadUInt32(), Parts=r.ReadUInt32(), Count=r.ReadUInt32(),
                Keys=r.ReadUInt32(), Ids=r.ReadUInt32()
            }
        };
        MessagePacker.RegisterMessage<PackMessage>();
    }

    static void Attach(IMessageReceiver handler,ref WeakReference<IMessageReceiver> previous,MessageDelegateWithPlayer<PackMessage> receive){
        if(handler==null || (previous!=null && previous.TryGetTarget(out var old) && ReferenceEquals(old,handler)))return;
        handler.RegisterHandler<PackMessage>(receive,false);
        previous=new WeakReference<IMessageReceiver>(handler);
    }
    internal static void ClientStarted(Manager manager){
        waiting=null;
        remote=null;
        if(manager && manager.Client)Attach(manager.Client.MessageHandler,ref clientHandler,OnClient);
    }

    internal static void StartServer(Manager manager){
        CloseServer();
        if(manager && manager.Server)Attach(manager.Server.MessageHandler,ref serverHandler,OnServer);
    }

    internal static void Offer(Manager manager,INetworkPlayer player){
        if(player==null || player.IsHost || player==manager.Server.LocalPlayer ||
           !player.IsConnected || !player.IsAuthenticated || pending.ContainsKey(player) || approved.Contains(player))return;
        Attach(manager.Server.MessageHandler,ref serverHandler,OnServer);
        if(unchecked(++ticket)==0)ticket=1;
        var state=pending[player]=new JoinWindow(Now,ticket,PalaCatalog.Stamp());
        player.SceneIsReady=false;
        player.Send(new PackMessage{Kind=PackMessage.Offer,Ticket=ticket,Stamp=state.Host},Channel.Reliable);
    }

    internal static void Wait(Manager manager,INetworkPlayer player){
        if(player==null || player.IsHost || !manager.Client || manager.Client.IsHost)return;
        remote=player;
        waiting=new JoinWindow(Now);
    }

    static void Reject(INetworkPlayer player,JoinWindow state,Result code,uint client){
        if(state.Rejecting)return;
        state.Rejecting=true;
        state.Deadline=Now+.6;
        var reason=Roster.Reason(code,state.Host.Version,client);
        Plugin.Log.LogWarning("Join refused. "+reason);
        // The stock failure dialog is also understood by a player with no PALA.
        if(player.IsConnected)player.Send(new NetworkAuthenticatorNuclearOption.AuthFailReason{Reason=reason},Channel.Reliable);
    }

    static void Leave(Result code,uint host){
        if(waiting==null || waiting.Rejecting)return;
        waiting.Rejecting=true;
        waiting.Deadline=Now+.75;
        var reason=Roster.Reason(code,host,Roster.VersionNumber(Plugin.Version));
        Plugin.Log.LogWarning("Join refused. "+reason);
        GameManager.SetDisconnectReason(new DisconnectInfo(reason));
    }

    static void OnServer(INetworkPlayer sender,PackMessage message){
        var manager=Manager.i;
        if(!manager || !manager.Server || !manager.Server.Active || sender==null || !sender.IsConnected ||
           !sender.IsAuthenticated || sender.IsHost || !pending.TryGetValue(sender,out var state) || state.Rejecting)return;
        var result=state.Validate(message,PackMessage.Reply,Now);
        // A late add-on may have rebuilt the index while we waited.
        if(result==Result.Ok)result=Roster.Compare(state.Host,PalaCatalog.Stamp());
        if(result!=Result.Ok){
            Reject(sender,state,result,message.Valid?message.Stamp.Version:0);
            return;
        }
        pending.Remove(sender);
        approved.Add(sender);
        sender.Send(new PackMessage{Kind=PackMessage.Accepted,Ticket=state.Ticket,Stamp=state.Host},Channel.Reliable);
        Plugin.Log.LogInfo("PALA client roster and IDs match "+Plugin.Version+".");
        if(state.WaitingRoom)sender.Send(default(LoadWaitingSceneMessage),Channel.Reliable);
        else if(manager.MapKey.HasValue)manager.SendLoadMapMessageOne(sender);
    }

    static void OnClient(INetworkPlayer sender,PackMessage message){
        var manager=Manager.i;
        if(!manager || !manager.Client || manager.Client.IsHost || !manager.Client.IsConnected ||
           sender==null || sender!=remote || sender!=manager.Client.Player || !sender.IsAuthenticated ||
           !sender.IsConnected || waiting==null || waiting.Rejecting)return;
        if(!message.Valid){Leave(Result.Malformed,0);return;}
        if(waiting.Ticket==0 && message.Kind==PackMessage.Offer){
            waiting.Ticket=message.Ticket;
            waiting.Host=message.Stamp;
            var local=PalaCatalog.Stamp();
            var result=waiting.Expired(Now) ? Result.Timeout : Roster.Compare(message.Stamp,local);
            sender.Send(new PackMessage{Kind=PackMessage.Reply,Ticket=message.Ticket,Stamp=local},Channel.Reliable);
            if(result!=Result.Ok)Leave(result,message.Stamp.Version);
            return;
        }
        var verdict=waiting.Ticket==0 ? Result.Malformed : waiting.Validate(message,PackMessage.Accepted,Now);
        if(verdict==Result.Ok)verdict=Roster.Compare(message.Stamp,PalaCatalog.Stamp());
        if(verdict!=Result.Ok){Leave(verdict,message.Stamp.Version);return;}
        Plugin.Log.LogInfo("PALA server roster and IDs match "+Plugin.Version+".");
        waiting=null;
    }

    internal static void Tick(){
        if(pending.Count==0 && waiting==null)return;
        double now=Now;
        if(waiting!=null && waiting.Expired(now)){
            if(!waiting.Rejecting)Leave(Result.Timeout,waiting.Host.Version);
            else{
                var peer=remote;
                CloseClient();
                if(peer!=null && peer.IsConnected)peer.Disconnect();
            }
        }
        if(pending.Count==0)return;
        expired.Clear();
        foreach(var pair in pending)
            if(!pair.Key.IsConnected || pair.Value.Expired(now))expired.Add(pair.Key);
        foreach(var peer in expired){
            if(!pending.TryGetValue(peer,out var state))continue;
            if(!peer.IsConnected)pending.Remove(peer);
            else if(state.Rejecting){
                peer.Disconnect();
                pending.Remove(peer);
            }else Reject(peer,state,Result.Timeout,0);
        }
        expired.Clear();
    }
    internal static bool Admit(INetworkPlayer player) => player!=null &&
        (player.IsHost || (player.IsConnected && player.IsAuthenticated && approved.Contains(player)));

    // 0.35.3 broadcasts changes directly to all authenticated players. During
    // a check, deliver the change to existing guests immediately and remember
    // only the last destination for the guest who has yet to finish joining.
    internal static bool Broadcast(Manager manager,bool lobby){
        if(pending.Count==0)return true;
        foreach(var check in pending.Values)check.WaitingRoom=lobby;
        foreach(var player in manager.Server.AuthenticatedPlayers){
            if(player.IsHost)continue;
            player.SceneIsReady=false;
            if(!Admit(player))continue;
            if(lobby)player.Send(default(LoadWaitingSceneMessage),Channel.Reliable);
            else if(manager.MapKey.HasValue)manager.SendLoadMapMessageOne(player);
        }
        return false;
    }
    internal static bool AdmitScene(INetworkPlayer player){
        if(player==null || player.IsHost)return true;
        if(player!=remote || waiting==null)return player==remote && player.IsAuthenticated;
        if(waiting.Ticket==0)Leave(Result.Missing,0);
        return false;
    }
    internal static void CloseClient(){waiting=null;remote=null;}
    internal static void CloseServer(){pending.Clear();approved.Clear();}
    internal static void Forget(INetworkPlayer player){
        if(player==null)return;
        pending.Remove(player);
        approved.Remove(player);
    }
}

[HarmonyPatch(typeof(Manager))]
internal static class PackCallbacks {
    [HarmonyPrefix,HarmonyPatch("RegisterPrefabs")]
    static void BeforePrefabs(){if(Plugin.Instance)Plugin.Instance.RegisterPack();}
    [HarmonyPostfix,HarmonyPatch("OnServerStarted")]
    static void Start(Manager __instance)=>PackJoin.StartServer(__instance);
    [HarmonyPrefix,HarmonyPatch("OnServerAuthenticated")]
    static void Offer(Manager __instance,INetworkPlayer player)=>PackJoin.Offer(__instance,player);
    [HarmonyPrefix,HarmonyPatch("OnClientAuthenticated")]
    static void Wait(Manager __instance,INetworkPlayer player)=>PackJoin.Wait(__instance,player);
    [HarmonyPrefix,HarmonyPatch("SendLoadMapMessageAll")]
    static bool LoadAll(Manager __instance)=>PackJoin.Broadcast(__instance,false);
    [HarmonyPrefix,HarmonyPatch("SendLoadWaitingMessage")]
    static bool Lobby(Manager __instance)=>PackJoin.Broadcast(__instance,true);
    [HarmonyPrefix,HarmonyPatch("SendLoadMapMessageOne")]
    static bool Load(INetworkPlayer player)=>PackJoin.Admit(player);
    [HarmonyPrefix,HarmonyPatch("HandleSceneReadyMessage")]
    static bool Ready(INetworkPlayer player)=>PackJoin.Admit(player);
    [HarmonyPrefix,HarmonyPatch("SpawnCharacter")]
    static bool Spawn(INetworkPlayer networkPlayer)=>PackJoin.Admit(networkPlayer);
    [HarmonyPrefix,HarmonyPatch("HandleSceneMessage")]
    static bool Scene(INetworkPlayer player)=>PackJoin.AdmitScene(player);
    [HarmonyPrefix,HarmonyPatch("HandleLoadWaitingMessage")]
    static bool WaitingRoom(INetworkPlayer player)=>PackJoin.AdmitScene(player);
    [HarmonyPrefix,HarmonyPatch("ClientDisconnected")]
    static void Disconnected()=>PackJoin.CloseClient();
    [HarmonyPrefix,HarmonyPatch("OnServerDisconnect")]
    static void Forget(INetworkPlayer networkPlayer)=>PackJoin.Forget(networkPlayer);
    [HarmonyPrefix,HarmonyPatch("ServerStopped")]
    static void Stopped()=>PackJoin.CloseServer();
}
