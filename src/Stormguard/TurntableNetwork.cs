using System;
using System.Collections.Generic;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using UnityEngine;

namespace LocalStormguard;

[NetworkMessage]
internal struct TurntableMessage
{
    internal uint NetId;
    internal ushort Centidegrees;
}

// One instance per live T9K46. The host's simulation owns yaw throughout.
internal sealed class TurntableNetwork
{
    const double Interval=.2;
    static WeakReference<IMessageReceiver> receiver;

    static TurntableNetwork()
    {
        Writer<TurntableMessage>.Write=(w,m)=>{
            w.WriteUInt32(m.NetId);
            w.WriteUInt16(m.Centidegrees);
        };
        Reader<TurntableMessage>.Read=r=>r.BitLength-r.BitPosition==48
            ? new TurntableMessage{NetId=r.ReadUInt32(),Centidegrees=r.ReadUInt16()}
            : default;
        MessagePacker.RegisterMessage<TurntableMessage>();
    }

    internal static void Register(NetworkManagerNuclearOption manager)
    {
        if(!manager || !manager.Client)return;
        IMessageReceiver current=manager.Client.MessageHandler;
        if(current==null || (receiver!=null && receiver.TryGetTarget(out var old) && old==current))return;
        current.RegisterHandler<TurntableMessage>(Receive,false);
        receiver=new WeakReference<IMessageReceiver>(current);
    }

    double nextSample;
    ushort previous;
    HashSet<INetworkPlayer> seen=new(), ready=new();

    void Publish(NetworkIdentity identity,float yaw)
    {
        double now=Time.unscaledTimeAsDouble;
        if(now<nextSample)return;
        nextSample=now+Interval;
        ushort angle=(ushort)(Mathf.RoundToInt(Mathf.Repeat(yaw,360f)*100f)%36000);
        ready.Clear();
        using(AutoPool.TakeList<INetworkPlayer>(out var recipients))
        {
            foreach(var player in identity.observers)
            {
                if(player==null || player==identity.Server.LocalPlayer || !player.IsConnected ||
                   !player.IsAuthenticated || !player.SceneIsReady)continue;
                ready.Add(player);
                if(previous!=angle || !seen.Contains(player))recipients.Add(player);
            }
            // Use the spawn channel so a new observer receives the snapshot
            // after its identity, even when this is the final stationary pose.
            if(recipients.Count>0)NetworkServer.SendToMany(recipients,
                new TurntableMessage{NetId=identity.NetId,Centidegrees=angle},Channel.Reliable);
        }
        previous=angle;
        (seen,ready)=(ready,seen);
    }

    bool received;
    float from,target;
    double started;
    float Heading(double now)=>Mathf.LerpAngle(from,target,(float)((now-started)/Interval));

    static void Receive(INetworkPlayer sender,TurntableMessage message)
    {
        var manager=NetworkManagerNuclearOption.i;
        if(!manager || !manager.Client || manager.Client.IsHost || !manager.Client.IsConnected ||
           sender==null || sender!=manager.Client.Player || !sender.IsConnected || !sender.IsAuthenticated ||
           message.NetId==0 || message.Centidegrees>=36000)return;
        var world=manager.Client.World;
        if(world==null || !world.TryGetIdentity(message.NetId,out var identity) || !identity ||
           identity.IsServer || !identity.TryGetComponent<HeavyRig>(out var rig) || !rig ||
           !rig.isActiveAndEnabled || !rig.Sensor || !rig.Vehicle || rig.Vehicle.disabled ||
           rig.Vehicle.LocalSim || rig.Display==null)return;
        var view=rig.Display;
        double now=Time.unscaledTimeAsDouble;
        float degrees=message.Centidegrees*.01f;
        view.from=view.received?view.Heading(now):degrees;
        view.target=degrees;
        view.started=now;
        view.received=true;
    }

    internal void Update(GroundVehicle vehicle,Transform rotor,float yaw)
    {
        var identity=vehicle.Identity;
        if(!identity)return;
        if(identity.IsServer)Publish(identity,yaw);
        else if(received && identity.IsClient && !vehicle.LocalSim)
            rotor.localRotation=Quaternion.AngleAxis(Heading(Time.unscaledTimeAsDouble),Vector3.up);
    }
}
