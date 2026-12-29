// ============================================================
//  SurroundSpots.cs  -  Assets/Scripts/
//
//  Where each melee enemy walks to when several fight the same
//  target. Without it all of them walk to the target's centre and
//  block each other; with it everyone gets an own spot:
//    front ring   - 8 spots right around the target, in reach
//    waiting ring - further out, for the rest. The closest one
//                   moves up when a front spot gets free
//  An enemy whose spot is on the other side walks AROUND the
//  target through the lane between the two rings.
//
//  Only the destination comes from here. The way there is still
//  the NavMesh (Enemy.TickChase). One circle per target, so the
//  player and every summon have their own. Nothing to place in a
//  scene; Enemy.surround switches it off for one enemy.
// ============================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static class SurroundSpots
{
    private const int FrontSpots = 8;           // as many normal bodies as fit around a normal body
    private const float RefreshTime = 0.25f;    // seconds between two rounds of handing out spots
    private const float Reach = 0.9f;           // stand at this share of attackRange, so it can hit at once
    private const float LaneOffset = 1.2f;      // walking lane, metres outside the front ring
    private const float WaitOffset = 2.3f;      // first waiting ring, metres outside the front ring
    private const float WaitGap = 1.3f;         // between waiting rings
    private const float WaitWidth = 1.3f;       // metres per waiting enemy
    private const int WaitRings = 3;
    private const float StepAngle = 40f;        // walks around in steps of this many degrees
    private const float KeepBonus = 0.9f;       // metres another spot must be nearer before it changes

    private class Member
    {
        public Enemy enemy;
        public int ring = -1;        // 0 = front, 1.. = waiting, -1 = no spot
        public float spotAngle;      // degrees around the target, 0 = +Z
        public float ringRadius;
        // refreshed every round
        public float bearing;        // where it stands now, same degrees
        public float order;          // small = chooses first
    }

    private class Circle
    {
        public Transform centre;
        public ICombatTarget target;
        public float turn;                       // the 8 front spots are turned by this much
        public float nextRefresh;
        public readonly List<Member> members = new List<Member>();
    }

    private static readonly Dictionary<Transform, Circle> circles = new Dictionary<Transform, Circle>();
    private static readonly List<Transform> gone = new List<Transform>();
    private static readonly bool[] frontTaken = new bool[FrontSpots];
    private static readonly bool[] frontUsable = new bool[FrontSpots];
    private static readonly List<bool[]> waitTaken = new List<bool[]>();

    // Static data survives a Play without domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() => circles.Clear();

    // Where this enemy should walk now. False = no spot (walk to the target itself).
    // waits = its spot is in a waiting ring: stop there and look at the target.
    public static bool TryGetGoal(Enemy enemy, ICombatTarget target, out Vector3 goal, out bool waits)
    {
        goal = target.Root.position;
        waits = false;

        Circle circle = CircleOf(target);
        Member me = Find(circle, enemy);
        if (me == null)
        {
            me = new Member { enemy = enemy };
            circle.members.Add(me);
            circle.nextRefresh = 0f;
        }
        if (Time.time >= circle.nextRefresh)
        {
            circle.nextRefresh = Time.time + RefreshTime;
            Refresh(circle);
        }
        if (me.ring < 0) return false;

        waits = me.ring > 0;
        float bearing = Bearing(circle, enemy.transform.position);
        float turn = Mathf.DeltaAngle(bearing, me.spotAngle);
        if (Mathf.Abs(turn) <= StepAngle)
        {
            goal = At(circle, me.spotAngle, me.ringRadius);
            return true;
        }

        // Its spot is further round: the next point of the lane. Where the lane leaves the
        // NavMesh (a wall), the NavMesh path to the spot itself has to do.
        float lane = waits ? me.ringRadius : me.ringRadius + LaneOffset;
        Vector3 step = At(circle, bearing + Mathf.Sign(turn) * StepAngle, lane);
        goal = Reachable(goal, step) ? step : At(circle, me.spotAngle, me.ringRadius);
        return true;
    }

    // -----------------------------------------------------------------------
    // Handing out the spots
    // -----------------------------------------------------------------------

    private static void Refresh(Circle circle)
    {
        Vector3 centre = circle.centre.position;
        bool frontEmpty = true;

        for (int i = circle.members.Count - 1; i >= 0; i--)
        {
            Member m = circle.members[i];
            if (m.enemy == null || m.enemy.IsDead || m.enemy.TargetRoot != circle.centre)
            {
                circle.members.RemoveAt(i);
                continue;
            }
            Vector3 d = m.enemy.transform.position - centre;
            d.y = 0f;
            m.bearing = Bearing(circle, m.enemy.transform.position);
            // Who fights already chooses first, then the closest.
            m.order = d.magnitude - m.enemy.BodyRadius;
            if (m.enemy.InContact) m.order -= 100f;
            else if (m.ring == 0) m.order -= KeepBonus;
            if (m.ring == 0) frontEmpty = false;
        }
        if (circle.members.Count == 0) return;
        circle.members.Sort((a, b) => a.order.CompareTo(b.order));

        // A new fight: the first one goes straight ahead, the other spots follow from that.
        if (frontEmpty) circle.turn = circle.members[0].bearing;

        float front = 0f;   // the waiting rings start outside the biggest front enemy
        float usual = FrontRadius(circle, circle.members[0].enemy);
        for (int s = 0; s < FrontSpots; s++)
        {
            frontTaken[s] = false;
            frontUsable[s] = Reachable(centre, At(circle, FrontAngle(circle, s, 1), usual));
        }
        waitTaken.Clear();

        foreach (Member m in circle.members)
        {
            float radius = FrontRadius(circle, m.enemy);
            if (TakeFront(circle, m, radius)) front = Mathf.Max(front, radius);
            else if (!TakeWaiting(circle, m, Mathf.Max(front, radius))) m.ring = -1;
        }
    }

    private static bool TakeFront(Circle circle, Member m, float radius)
    {
        int width = SpotsNeeded(m.enemy, radius);
        int best = -1;
        float bestCost = float.MaxValue;
        for (int s = 0; s < FrontSpots; s++)
        {
            bool free = true;
            for (int k = 0; k < width; k++)
            {
                int i = (s + k) % FrontSpots;
                if (frontTaken[i] || !frontUsable[i]) free = false;
            }
            if (!free) continue;

            float cost = Cost(m, 0, FrontAngle(circle, s, width), radius);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = s;
            }
        }
        if (best < 0) return false;

        for (int k = 0; k < width; k++) frontTaken[(best + k) % FrontSpots] = true;
        Give(m, 0, FrontAngle(circle, best, width), radius);
        return true;
    }

    private static bool TakeWaiting(Circle circle, Member m, float front)
    {
        for (int ring = 1; ring <= WaitRings; ring++)
        {
            float radius = front + WaitOffset + (ring - 1) * WaitGap;
            if (waitTaken.Count < ring)
                waitTaken.Add(new bool[Mathf.Max(1, Mathf.FloorToInt(2f * Mathf.PI * radius / WaitWidth))]);
            bool[] taken = waitTaken[ring - 1];

            int best = -1;
            float bestCost = float.MaxValue;
            for (int s = 0; s < taken.Length; s++)
            {
                if (taken[s]) continue;
                float cost = Cost(m, ring, circle.turn + s * 360f / taken.Length, radius);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = s;
                }
            }
            if (best < 0) continue;

            float angle = circle.turn + best * 360f / taken.Length;
            taken[best] = true;
            // Behind a wall: it keeps the place in the order, but stays where it can stand.
            if (!Reachable(circle.centre.position, At(circle, angle, radius))) return false;
            Give(m, ring, angle, radius);
            return true;
        }
        return false;
    }

    // Metres to walk along the ring; its own spot counts as nearer, so nobody dithers.
    private static float Cost(Member m, int ring, float angle, float radius)
    {
        float cost = Mathf.Abs(Mathf.DeltaAngle(m.bearing, angle)) * Mathf.Deg2Rad * radius;
        bool own = m.ring == ring && Mathf.Abs(Mathf.DeltaAngle(m.spotAngle, angle)) < 2f;
        return own ? cost - KeepBonus : cost;
    }

    private static void Give(Member m, int ring, float angle, float radius)
    {
        m.ring = ring;
        m.spotAngle = angle;
        m.ringRadius = radius;
    }

    // A big body (boss) takes two spots or more. The 0.25 lets slightly bigger ones still fit in one.
    private static int SpotsNeeded(Enemy enemy, float radius)
    {
        float width = 2f * Mathf.Asin(Mathf.Clamp01(enemy.BodyRadius / radius)) * Mathf.Rad2Deg;
        return Mathf.Clamp(Mathf.CeilToInt(width / (360f / FrontSpots) - 0.25f), 1, FrontSpots);
    }

    private static float FrontAngle(Circle circle, int spot, int width) =>
        circle.turn + (spot + (width - 1) * 0.5f) * 360f / FrontSpots;

    private static float FrontRadius(Circle circle, Enemy enemy) =>
        circle.target.Radius + enemy.BodyRadius + Mathf.Max(0.05f, enemy.attackRange) * Reach;

    // -----------------------------------------------------------------------
    // Geometry
    // -----------------------------------------------------------------------

    private static Vector3 At(Circle circle, float angle, float radius)
    {
        float a = angle * Mathf.Deg2Rad;
        return circle.centre.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
    }

    private static float Bearing(Circle circle, Vector3 position)
    {
        Vector3 d = position - circle.centre.position;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    // On the NavMesh, with no wall or edge between it and the target. A target in the air
    // (leap) or off the NavMesh tells nothing: everything counts as reachable then.
    private static bool Reachable(Vector3 centre, Vector3 spot)
    {
        if (!NavMesh.SamplePosition(centre, out NavMeshHit from, 1f, NavMesh.AllAreas)) return true;
        if (!NavMesh.SamplePosition(spot, out NavMeshHit to, 1f, NavMesh.AllAreas)) return false;
        return !NavMesh.Raycast(from.position, to.position, out _, NavMesh.AllAreas);
    }

    private static Circle CircleOf(ICombatTarget target)
    {
        Transform root = target.Root;
        if (circles.TryGetValue(root, out Circle circle)) return circle;

        // A new target is rare: a good moment to forget the destroyed ones.
        gone.Clear();
        foreach (KeyValuePair<Transform, Circle> kv in circles)
            if (kv.Key == null) gone.Add(kv.Key);
        foreach (Transform t in gone) circles.Remove(t);

        circle = new Circle { centre = root, target = target };
        circles[root] = circle;
        return circle;
    }

    private static Member Find(Circle circle, Enemy enemy)
    {
        foreach (Member m in circle.members)
            if (m.enemy == enemy) return m;
        return null;
    }
}
