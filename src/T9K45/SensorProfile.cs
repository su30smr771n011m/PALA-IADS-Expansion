using UnityEngine;

namespace LocalT9K45;

// Game balance for the Thunderclap clone. Keep the stock MSV's clutter,
// saturation and Doppler settings. Never change any aircraft's shared RCS.
internal static class SensorProfile
{
    internal const float Reference = 2f;
    internal const float Clean = .0015f;
    internal const float Search = 100000f;
    internal const float CleanSearch = 24000f;
    internal const float CleanPanel = 19000f;
    // Native signal uses the fourth root. Adjust only the per-return copy
    // below the reference, keeping the same value on both sides at 2.
    private static readonly float adjustment =
        Mathf.Log(CleanSearch/Search) / Mathf.Log(Clean/Reference) - .25f;

    internal static RadarParams Configure(RadarParams donor)
    {
        donor.maxRange = Search;
        donor.minSignal = Mathf.Pow(Reference,.25f);
        return donor;
    }

    internal static RadarParams ForReturn(RadarParams scan, float size, bool cued)
    {
        if (size > 0f && size < Reference)
            scan.maxRange *= Mathf.Pow(size/Reference, adjustment);
        if (cued) scan.maxRange *= CleanPanel/CleanSearch;
        return scan;
    }
}
