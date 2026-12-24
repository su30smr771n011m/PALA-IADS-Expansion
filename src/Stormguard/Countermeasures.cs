using UnityEngine;

namespace LocalStormguard;

// RAM-97 and the Thunderclap command panel have different viewpoints.
// Both use the cloud's actual position and the live guiding radar profile,
// as SARHSeeker does after copying RadarParameters at initialization.
public static class Countermeasures
{
    public static void AddChaff(ref StockMeter meter,Vector3 observer,Unit target,RadarChaff cloud,Radar radar)
    {
        if(!cloud || !target || !radar)return;
        var aircraft=target.transform.position;
        var line=FastMath.NormalizedDirection(observer,aircraft);
        var trail=FastMath.NormalizedDirection(cloud.transform.position,aircraft);
        meter.Chaff(FastMath.Distance(observer,aircraft),radar.RadarParameters.maxRange,Vector3.Dot(line,trail));
    }
}
