namespace LocalStormguard;

// 0.35.3 RpcDetonate can still run ExplosionForceOnPhysicsFrame before
// arming. Only PALA guidance cancellations use this path. Native impacts,
// armed self-destruction, and the game's fuse behavior are unchanged.
public static class FlightEnd
{
    public static void Cancel(Missile round)
    {
        if (!round || round.disabled || !round.LocalSim) return;
        if (round.IsArmed()) {
            round.Detonate(round.rb.linearVelocity, false, false);
            return;
        }
        // Normal disable releases the track, radar slot and owner's missile
        // list. As in Missile.DelayedDestroy, Unity destroys the object at
        // frame end. Mirage.NetworkIdentity.OnDestroy unspawns it for peers.
        round.SetTarget(null);
        round.DisableUnit();
        if (round.IsServer) UnityEngine.Object.Destroy(round.gameObject);
    }
}
