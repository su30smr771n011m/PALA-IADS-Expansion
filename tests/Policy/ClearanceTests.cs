using System;
using LocalT9K45;

internal static class ClearanceTests
{
    // Distance to a finite capsule's axis, including both rounded ends.
    // The last argument models a collider whose centre lies outside the tube.
    private static void Check(bool expected, float along, float side, float radius=0f)
    {
        float end=ClearancePolicy.PathLength(1000f);
        float overrun=Math.Max(-along,Math.Max(0f,along-end));
        double gap=Math.Sqrt(side*side+overrun*overrun)-radius;
        if((gap<=ClearancePolicy.QueryRadius)!=expected)
            throw new Exception($"Clearance at {along}, {side}, radius {radius}");
    }

    internal static void Run()
    {
        Check(true,0f,4.999f);
        Check(false,400f,5f);
        Check(false,400f,5.001f);
        Check(true,400f,7.999f,3f);
        Check(false,400f,8f,3f);
        Check(true,1499f,4.99f);
        Check(true,1503f,3.99f);
        Check(false,1503f,4f);
        Check(false,1506f,0f);
        Check(false,-3f,4f);
    }
}
