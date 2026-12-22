namespace LocalT9K45;

// The native gun and vehicle role scores are multiplied. Keep the two air
// weights unchanged and borrow just the stock SPAAG's surface weight.
internal static class Engagement
{
    internal static RoleIdentity VehicleRole(RoleIdentity hull, RoleIdentity spaag)
    {
        hull.antiSurface=spaag.antiSurface;
        return hull;
    }

    internal static bool Surface(Unit target) =>
        target is GroundVehicle || target.definition.typeIdentity.surface>0f;

    internal static bool InGunRange(float distance,float range,int ammo) =>
        distance<range && ammo>0;

    // One observation window to finish slewing. Only an uncommitted RAM-57
    // on a still eligible incoming contact can earn the small tie-break.
    internal const float SettleSeconds = 4f;

    internal static float Rank(float gun, float missile, bool close, bool settling, out bool useMissile)
    {
        bool canFire = missile > 0 && !float.IsInfinity(missile);
        bool canShoot = gun > 0 && !float.IsInfinity(gun);
        useMissile = canFire && (!canShoot || !close || (settling && gun < missile * .25f));
        if (!canFire || !settling)
            return useMissile ? missile : canShoot ? gun : 0f;
        // A marginal gun solution used to discard the entire missile score
        // on crossing the close-range boundary. Keep the contact's priority
        // through the handoff, even when the gun is now the better station.
        float priority = canShoot && gun > missile ? gun : missile;
        return priority * 1.08f;
    }

    // ChooseTarget presents contacts in arbitrary order. Prefer a valid air
    // engagement in either order, preserving native priority within each group.
    internal static bool Prefer(float score,bool ground,float best,bool bestGround)
    {
        if(!(score>0))return false;
        if(best>0 && ground!=bestGround)return !ground;
        return score>best;
    }
}
