using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;

namespace LocalStormguard;

internal static class WardMotorNetwork
{
	private static bool ready;

	internal static void Initialize()
	{
		if (!ready)
		{
			Writer<WardMotorMessage>.Write = delegate(NetworkWriter w, WardMotorMessage m)
			{
				w.WriteUInt32(m.MissileId);
				w.WriteSingle(m.HostAge);
				w.WriteSingle(m.IgnitionAge);
			};
			Reader<WardMotorMessage>.Read = (NetworkReader r) => new WardMotorMessage
			{
				MissileId = r.ReadUInt32(),
				HostAge = r.ReadSingle(),
				IgnitionAge = r.ReadSingle()
			};
			MessagePacker.RegisterMessage<WardMotorMessage>();
			ready = true;
		}
	}

	internal static void Register(NetworkManagerNuclearOption manager)
	{
		Initialize();
		if (manager != null && manager.Client != null && manager.Client.MessageHandler != null)
		{
			((IMessageReceiver)manager.Client.MessageHandler).RegisterHandler((MessageDelegateWithPlayer<WardMotorMessage>)Receive, false);
		}
	}

	internal static void Send(Missile missile, float ignitionAge)
	{
		NetworkManagerNuclearOption i = NetworkManagerNuclearOption.i;
		if (!missile.LocalSim || !missile.IsServer || missile.Identity == null || i == null || i.Server == null || !i.Server.Active)
		{
			return;
		}
		bool flag = false;
		foreach (INetworkPlayer observer in missile.Identity.observers)
		{
			if (observer != null && observer != i.Server.LocalPlayer && observer.IsConnected && observer.IsAuthenticated && observer.SceneIsReady)
			{
				flag = true;
				break;
			}
		}
		if (flag)
		{
			Initialize();
			i.Server.SendToObservers(missile.Identity, new WardMotorMessage
			{
				MissileId = missile.persistentID.Id,
				HostAge = missile.timeSinceSpawn,
				IgnitionAge = ignitionAge
			}, excludeLocalPlayer: true, excludeOwner: false, Channel.Unreliable);
		}
	}

	private static void Receive(INetworkPlayer sender, WardMotorMessage m)
	{
		NetworkManagerNuclearOption i = NetworkManagerNuclearOption.i;
		if (i == null || i.Server == null || i.Server.Active || i.Client == null || !i.Client.Active || !i.Client.IsConnected || sender == null || sender != i.Client.Player || !sender.IsConnected || !sender.IsAuthenticated || m.MissileId == 0 || !(m.IgnitionAge >= 0f) || !(m.IgnitionAge <= m.HostAge) || !(m.HostAge <= 181f) || !UnitRegistry.TryGetUnit(new PersistentID
		{
			Id = m.MissileId
		}, out var unit))
		{
			return;
		}
		Missile missile = unit as Missile;
		if (!(missile == null) && !missile.LocalSim && !missile.IsServer && !missile.disabled && !(missile.definition == null))
		{
			if (missile.definition.jsonKey == "vks_ward_er" && m.IgnitionAge >= 14.9f && m.HostAge <= 121f)
			{
				missile.GetComponent<WardMotor>()?.ReceiveIgnition(m.HostAge - m.IgnitionAge);
			}

		}
	}
}
