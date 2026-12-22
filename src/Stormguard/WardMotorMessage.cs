using Mirage;

namespace LocalStormguard;

[NetworkMessage]
internal struct WardMotorMessage
{
	internal uint MissileId;

	internal float HostAge;

	internal float IgnitionAge;
}
