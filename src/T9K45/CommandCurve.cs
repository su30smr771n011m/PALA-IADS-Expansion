using System;

namespace LocalT9K45;

// RAM-57 uses the Thunderclap's moving marker, not an onboard seeker.
// These weights are for the PALA command line with the seven-second motor
// and the 0.35.3 game's drag. A near or completed path stays on the line.
internal static class CommandCurve
{
    private static float Smooth(float x)
    {
        x=Math.Max(0f,Math.Min(1f,x));
        return x*x*(3f-2f*x);
    }

    // At speed the old marker could be only a fraction of a second ahead.
    // Move it further up the same command line before bending that line.
    // A steep climb can look like a crossing in a 3-D dot product.
    // Use motion across the map only. Head-on and tail-on flights already
    // work with the ordinary short marker, including after a reversal.
    internal static float Weight(float lateral,float steady) =>
        Smooth((Math.Abs(lateral)-45f)/145f)*steady;

    internal static float Preview(float line,float steady) =>
        .75f+1.65f*Smooth((line-10000f)/12000f)*steady;

    internal static float Confidence(float previous,float change,float elapsed)
    {
        if (!(elapsed>0f && elapsed<.25f)) return 0f;
        float desired=1f-Smooth((change/elapsed-9f)/38f);
        return previous+(desired-previous)*Math.Min(1f,elapsed*(desired<previous?3f:.8f));
    }

    internal static void Shape(float line,float height,float marker,float outward,float steady,
                               out float rise,out float advance)
    {
        rise=advance=0f;
        if(!(line>10000f) || !(marker>0f && marker<1f))return;
        float remaining=line*(1f-marker);
        float far=Smooth((line-10000f)/15000f);
        float open=far*steady;
        float crossing=Smooth((outward+320f)/530f);
        float heightRoom=1f-Smooth((height-1800f)/5400f);
        float arch=4f*marker*(1f-marker);
        rise=.035f*Math.Min(line,30000f)*arch*far*heightRoom*(.55f+.45f*crossing)*steady;
        advance=marker*open*Math.Min(24f,remaining/940f)*.91f;
    }
}
