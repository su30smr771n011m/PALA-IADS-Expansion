using System.Collections.Generic;
using UnityEngine;

namespace LocalT9K45;

// An output-only question for the fuze. No positions, collider references or
// distances are sent to the tracking or steering code.
internal sealed class Passage
{
    internal const float Radius = 10f;
    private Unit previous;
    private Vector3 previousLocal;
    private Collider approaching;
    private readonly List<Collider> parts = new List<Collider>();
    private readonly List<Collider> scratch = new List<Collider>();

    internal void Reset()
    {
        previous = null;
        approaching = null;
        parts.Clear();
        scratch.Clear();
    }

    internal bool TryBurst(Missile round, Unit assigned)
    {
        if (!round.IsArmed() || !round.IsTangible() || !assigned || assigned.disabled ||
            !(assigned is Aircraft || assigned is Missile) || !assigned.gameObject.activeInHierarchy)
        {
            Reset();
            return false;
        }

        // Seek precedes the native impact linecast. Only use the COMPLETED
        // step so a direct hit gets its native impact before any proximity
        // event. Store the old point in the target frame to follow movement,
        // rotation and floating-origin shifts without extrapolating a track.
        Transform frame = assigned.transform;
        Vector3 end = round.transform.position;
        Vector3 start = frame.TransformPoint(previousLocal);
        previousLocal = frame.InverseTransformPoint(end);
        if (previous != assigned)
        {
            previous = assigned;
            approaching = null;
            return false;
        }
        if (!Sample(assigned, start, end, out var burst)) return false;
        // Like Missile.ProxyFuse.ConditionsMet, place the event at passage
        // instead of exploding a physics frame beyond the target.
        round.transform.position = burst;
        round.rb.MovePosition(burst);
        return true;
    }

    private bool Sample(Unit assigned, Vector3 start, Vector3 end, out Vector3 burst)
    {
        burst = end;
        float reach = 2f * assigned.maxRadius + Radius + (end - start).magnitude;
        if ((assigned.transform.position - end).sqrMagnitude > reach * reach)
        {
            approaching = null;
            return false;
        }
        var region = new Bounds(start, Vector3.zero);
        region.Encapsulate(end);
        region.Expand(Radius * 2f);
        parts.Clear();
        // A missile is itself the IDamageable, without a UnitPart at its
        // centre. Aircraft register individual damageables. Ignore detached
        // pieces even while their colliders and registration still exist.
        if (assigned is Missile) Collect(assigned, region);
        foreach (var entry in assigned.damageables)
        {
            if (entry.Removed || !(entry.Damageable is Component part) || !part ||
                entry.Damageable.GetUnit() != assigned || !part.gameObject.activeInHierarchy) continue;
            var host = part as UnitPart ?? part.GetComponentInParent<UnitPart>();
            if (host && (host.IsDetached() || host.parentUnit != assigned)) continue;
            Collect(part, region);
        }
        bool result = Crossed(start, end, out burst);
        parts.Clear();
        return result;
    }

    private void Collect(Component owner, Bounds region)
    {
        owner.GetComponents(scratch);
        foreach (var c in scratch)
        {
            if (!c || !c.enabled || (c.isTrigger && !(owner is Missile)) ||
                !region.Intersects(c.bounds)) continue;
            // ClosestPoint is defined by PhysX for convex shapes only.
            if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider ||
                c is MeshCollider mesh && mesh.convex)
                parts.Add(c);
        }
        scratch.Clear();
    }

    private bool Crossed(Vector3 start, Vector3 end, out Vector3 burst)
    {
        burst = end;
        var step = end - start;
        if (step.sqrMagnitude < 1e-8f) return false;
        var direction = step.normalized;
        float first = 2f, nearest = Radius * Radius;
        Collider next = null;
        foreach (var c in parts)
        {
            var tail = end - c.ClosestPoint(end);
            var head = start - c.ClosestPoint(start);
            // The derivative of squared separation from a convex collider
            // has the sign of this dot product. A flat face can give a run
            // of equal distances. Wait for the distance to actually grow.
            if (Vector3.Dot(tail, direction) <= 0f)
            {
                if (tail.sqrMagnitude <= nearest)
                {
                    nearest = tail.sqrMagnitude;
                    next = head.sqrMagnitude > nearest || approaching == c ? c : null;
                }
                continue;
            }
            float fraction = 0f;
            float initial = Vector3.Dot(head, direction);
            if (initial < 0f || (initial == 0f && approaching == c))
            {
                float high = 1f;
                for (int n = 0; n < 16; n++)
                {
                    float mid = (fraction + high) * .5f;
                    var p = start + step * mid;
                    if (Vector3.Dot(p - c.ClosestPoint(p), direction) > 0f) high = mid;
                    else fraction = mid;
                }
            }
            else if (approaching != c) continue; // First seen already receding.
            if (fraction >= first) continue;
            var point = start + step * fraction;
            float d2 = (point - c.ClosestPoint(point)).sqrMagnitude;
            if (d2 > Radius * Radius || d2 >= tail.sqrMagnitude) continue;
            // A leading surface can pass while a nearer surface is still
            // approaching. Its minimum isn't a minimum of the whole target.
            bool visible = true;
            foreach (var other in parts)
            {
                if (other == c) continue;
                var gap = point - other.ClosestPoint(point);
                if (gap.sqrMagnitude < d2 ||
                    (gap.sqrMagnitude == d2 && Vector3.Dot(gap, direction) < 0f))
                {
                    visible = false;
                    break;
                }
            }
            if (!visible) continue;
            first = fraction;
            burst = point;
        }
        approaching = next;
        return first <= 1f;
    }
}
