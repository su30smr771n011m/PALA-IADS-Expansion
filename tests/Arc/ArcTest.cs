using System;
using System.Numerics;
using LocalStormguard;

// Steering regression only. The fixture uses a simple drag approximation,
// a fixed observation and no reserve. Only in-game trials measure the
// shipped missile, current drag curve, link, reserve and damage events.
static class ArcTest
{
    const float Dt = .01f;
    static int failed;

    static void Main()
    {
        Console.WriteLine("case                      miss_m  time_s  peak_g  peak_h  climb  v_end");
        foreach (float km in new[] { 1.2f, 2.5f, 3f, 5f, 10f, 15f, 20f, 30f, 45f })
        {
            Shot(km + " km inbound", new Vector3(km * 1000, 2000, 0), new Vector3(-240, 0, 0));
            Shot(km + " km crossing", new Vector3(km * 1000, 1500, 0), new Vector3(0, 0, 240));
        }
        Shot("6 km behind launcher", new Vector3(-6000, 1500, 0), new Vector3(200, 0, 0));
        Shot("3 km fast inbound", new Vector3(3000, 1200, 0), new Vector3(-800, -200, 0));
        Shot("25 km low", new Vector3(25000, 100, 0), new Vector3(-240, 0, 0));
        Require(WardErArc.Profile(45,2100,350,670,83,3000)==0, "high slant time over a close aircraft");
        Require(WardErArc.Profile(45,22000,350,880,118,3000)<1, "no late climb to timeout");
        Require(WardErArc.Profile(30,23000,330,850,23,3000)>WardErArc.Profile(30,23000,-330,850,23,3000), "course response");
        Require(WardErArc.Profile(30,23000,0,900,23,3000)>WardErArc.Profile(30,23000,0,650,23,3000), "speed response");
        Require(WardErArc.Climb(8) == 0, "close shots do not climb");
        Require(WardErArc.Climb(200) == 38, "climb is capped");
        Require(Math.Abs(WardErArc.Climb(19)-15.5)<.0001, "multiply degrees");
        Require(Math.Abs(WardErArc.Turn(400,.5f,10)-200/1.8)<.001, "turn radians");
        Require(Math.Abs(WardErArc.Turn(400,.5f,40)-62.5)<.001, "upper turn time");
        Require(Math.Abs(WardErArc.Turn(400,.5f,1)-800)<.001, "lower turn time");
        Require(WardErArc.TurnMix(2,3)==0 && WardErArc.TurnMix(7,3)==1, "final homing");
        Require(WardErArc.AccelerationLimit/9.81f<=50.001f,"g limit");
        Environment.Exit(failed == 0 ? 0 : 1);
    }

    static void Require(bool ok, string what)
    {
        if (!ok) { failed++; Console.WriteLine("FAIL " + what); }
    }

    static float Angle(Vector3 a, Vector3 b) =>
        (float)Math.Acos(Math.Max(-1, Math.Min(1, Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)))));
    static Vector3 Plane(Vector3 v, Vector3 n) => v - n * Vector3.Dot(v, n);
    static Vector3 Unit(Vector3 v) => v.Length() < 1e-6f ? Vector3.Zero : Vector3.Normalize(v);

    static void Shot(string name, Vector3 target, Vector3 motion)
    {
        // The rack is elevated 45 degrees and faces +x.
        var p = Vector3.Zero;
        var v = Unit(new Vector3(1, 1, 0)) * 30f;
        var applied = Vector3.Zero;
        var omega = Vector3.Zero;
        float mass = WardErPolicy.Mass, miss = float.MaxValue, peakG = 0, peakH = 0, first = -1, t = 0, end = 0;
        bool lofting = true;
        for (; t < 120f; t += Dt)
        {
            var r = target - p;
            float range = r.Length();
            if (range < miss) { miss = range; end = v.Length(); }
            else if (range > miss + 60f && t > 2f && Vector3.Dot(r, v) < 0f && miss < 400f) break;
            float speed = v.Length();
            var dir = v / speed;
            var relative = motion - v;
            omega = Vector3.Lerp(omega, Vector3.Cross(r, relative) / Math.Max(1f, range * range), 1f - (float)Math.Exp(-Dt / .08f));
            float closing = -Vector3.Dot(relative, r / Math.Max(range, .01f));
            float eta = range / Math.Max(1f, closing);
            var command = t < .3f ? Vector3.Zero : 6f * WardErPolicy.PnGain(eta) * Vector3.Cross(omega, -relative);

            float seconds = WardErArc.Seconds(range, closing, t);
            var lead = Unit(r + motion * Math.Min(seconds, WardErArc.MaxLead));
            float ground=(float)Math.Sqrt(r.X*r.X + r.Z*r.Z);
            float outward=(r.X*motion.X + r.Z*motion.Z)/Math.Max(ground,1f);
            float climb = lofting ? WardErArc.Profile(seconds,ground,outward,speed,t,target.Y+motion.Y*Math.Min(seconds,12f)) : 0f;
            if (climb <= 0f) lofting = false;
            if (first < 0f) first = climb;
            float elevation = (float)(Math.Asin(lead.Y) * 180 / Math.PI);
            climb = WardErArc.SafeClimb(climb,elevation,p.Y);
            var wanted = climb > 0f ? Vector3.Transform(lead, Quaternion.CreateFromAxisAngle(
                Unit(Vector3.Cross(lead, Vector3.UnitY)), climb * (float)Math.PI / 180f)) : lead;
            float error = Angle(dir, wanted);
            var pull = Unit(Plane(wanted, dir)) * WardErArc.Turn(speed, error, seconds);
            var terminal = Unit(r+motion*Math.Min(eta,10f));
            var correction = Unit(Plane(terminal,dir)) * WardErPolicy.CourseCaptureAcceleration(Angle(dir,terminal)*57.29578f);
            var steering = Vector3.Lerp(correction,pull*WardErArc.Capture(error*57.29578f),WardErArc.TurnMix(seconds,t));
            command = Vector3.Lerp(command + steering,
                pull + Vector3.UnitY * 9.81f, WardErArc.Shaping(climb));
            command = Plane(command, dir);
            // Structural limit, and what the fins can give at this speed.
            float limit = Math.Min(490.5f, 490.5f * speed * speed / (450f * 450f) + 60f);
            if (command.Length() > limit) command = Unit(command) * limit;
            applied += (command - applied) * (1f - (float)Math.Exp(-Dt / .2f));
            if (t > .5f) peakG = Math.Max(peakG, applied.Length() / 9.81f);

            float thrust = 0f, burn = 0f;
            if (t < WardErPolicy.BoostSeconds) { thrust = WardErPolicy.BoostThrust; burn = WardErPolicy.BoostFuel / WardErPolicy.BoostSeconds; }
            else if (t < WardErPolicy.BoostSeconds + WardErPolicy.SustainSeconds) { thrust = WardErPolicy.SustainThrust; burn = WardErPolicy.SustainFuel / WardErPolicy.SustainSeconds; }
            mass -= burn * Dt;
            float drag = .014f * (float)Math.Exp(-Math.Max(0f, p.Y) / 9000f) * speed * speed * (1f + applied.Length() / 700f);
            v += (dir * ((thrust - drag) / mass) + applied - Vector3.UnitY * 9.81f) * Dt;
            p += v * Dt;
            target += motion * Dt;
            peakH = Math.Max(peakH, p.Y);
        }
        Console.WriteLine("{0,-24} {1,7:F1} {2,7:F1} {3,7:F1} {4,7:F0} {5,6:F1} {6,6:F0}", name, miss, t, peakG, peakH, first, end);
        Require(miss < 15f, name + " missed by " + miss.ToString("F0") + " m");
    }
}
