using UnityEngine;
using UnityEngine.AI;

namespace EuroCity
{
    internal sealed class Pedestrian
    {
        readonly CityCrowd crowd;
        readonly NavMeshAgent agent;
        readonly PedestrianAnimation motion;
        readonly NavMeshPath path = new NavMeshPath();
        readonly ActivityArea work;
        readonly float drift;
        readonly float turnRate;
        ActivityArea stop;
        Quaternion facing;
        float wait, stalled, idleTurn;
        bool walking, north, crossing, bending, turning;
        int crossDirection;

        public Vector3 Position => agent.transform.position;
        public Vector3 ReservedPoint { get; private set; }

        public Pedestrian(CityCrowd crowd, NavMeshAgent agent, Animator animator,
            float forwardSpeed, ActivityArea area)
        {
            this.crowd = crowd;
            this.agent = agent;
            if (area && area.kind == ActivityArea.Kind.Work) work = area;
            stop = area;
            if (stop) stop.reserved++;
            ReservedPoint = Position;

            north = crowd.Chance(crowd.northboundFraction);
            drift = crowd.Range(0.45f, 1.65f);
            turnRate = crowd.Range(155, 270);
            motion = new PedestrianAnimation(animator, crowd, forwardSpeed, work != null);
            agent.speed = motion.Speed;
            agent.acceleration = crowd.Range(2.3f, 4.2f);
            agent.radius = forwardSpeed > 0 ? 0.38f : crowd.Range(0.29f, 0.35f);
            agent.height = 1.8f;
            agent.updateRotation = false;
            agent.stoppingDistance = 0.1f;
            agent.avoidancePriority = (int)crowd.Range(30, 70);
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        }

        public void Begin()
        {
            if (stop) Rest();
            else Depart();
            agent.transform.rotation = facing;
            turning = false;
            agent.isStopped = !walking;
            motion.Begin(walking);
        }

        public void Tick(float dt)
        {
            Vector3 velocity = agent.velocity;
            velocity.y = 0;
            float speed = velocity.magnitude;
            if (turning)
            {
                // Turn toward the path before taking a step away from a window or table.
                if (Quaternion.Angle(agent.transform.rotation, facing) < 28f)
                {
                    turning = false;
                    agent.isStopped = false;
                }
            }
            else if (walking)
            {
                stalled = speed < agent.speed * 0.08f ? stalled + dt : 0;
                if (speed > agent.speed * 0.12f) facing = Quaternion.LookRotation(velocity);
                float arrival = stop && !bending ? 0.22f : Mathf.Max(0.8f, agent.speed * 0.9f);
                if (bending && agent.remainingDistance < 2.2f)
                {
                    bending = false;
                    if (!Follow(ReservedPoint, stop != null)) Depart();
                }
                else if (agent.remainingDistance <= arrival)
                {
                    if (stop) Rest();
                    else Depart();
                }
                else if (stalled > 2.5f || agent.isPathStale)
                {
                    // A blocked pedestrian gives up the destination without teleporting.
                    if (work) Rest();
                    else Depart();
                }
                if (crowd.showRoutes) Debug.DrawLine(Position, agent.steeringTarget, Color.green);
            }
            else
            {
                wait -= dt;
                idleTurn -= dt;
                if (wait <= 0) Depart();
                else if (idleTurn <= 0)
                {
                    facing *= Quaternion.Euler(0, crowd.Range(-37, 37), 0);
                    idleTurn = crowd.Range(3, 7);
                }
            }
            float degrees = walking ? turnRate : 42f;
            agent.transform.rotation = Quaternion.RotateTowards(agent.transform.rotation, facing, degrees * dt);
            motion.Tick(walking ? speed : 0);
        }

        void Rest()
        {
            agent.ResetPath();
            agent.isStopped = true;
            walking = false;
            ReservedPoint = Position;
            wait = crowd.Range(stop.staySeconds.x, stop.staySeconds.y);
            idleTurn = crowd.Range(2, 5);
            facing = Quaternion.Euler(0, stop.transform.eulerAngles.y + crowd.Range(-55, 55), 0);
            motion.ChooseIdle();
        }

        void Depart()
        {
            if (work)
            {
                // Stay within the convex work area, even around terrace furniture.
                for (int i = 0; i < 5; i++)
                {
                    if (!crowd.TryAreaPoint(work, out Vector3 point)) break;
                    if (!agent.Raycast(point, out _) && StartPath(point, work)) return;
                }
                Rest();
                return;
            }

            ActivityArea last = stop;
            if (last) last.reserved--;
            stop = null;
            if (!last && !crossing && crowd.Chance(0.24f) &&
                crowd.TryStop(out ActivityArea next, out Vector3 destination) &&
                StartPath(destination, next))
            {
                next.reserved++;
                return;
            }

            // Long, offset legs. Replace the path before its end to round the turn.
            Vector3 pos = Position;
            if (crossing)
            {
                crossing = false;
                north = pos.z < 40;
            }
            else if (pos.z < -3 || pos.z > 83)
            {
                crossing = true;
                crossDirection = pos.x > 0 ? -1 : 1;
            }

            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate;
                if (crossing)
                {
                    float z = pos.z < 40 ? -6 : 86;
                    candidate = new Vector3(crossDirection * crowd.Range(9, 15), 0, z + crowd.Range(-2, 2));
                }
                else
                {
                    float z = pos.z + (north ? 1 : -1) * crowd.Range(9, 17);
                    float x = Mathf.Clamp(pos.x, -4.5f, 4.5f) + crowd.Range(-drift, drift);
                    if (crowd.Chance(0.23f)) x = crowd.Range(-4.7f, 4.7f);
                    if (z < -3 || z > 83) x = crowd.Range(-3, 3);
                    candidate = new Vector3(Mathf.Clamp(x, -5, 5), 0, Mathf.Clamp(z, -6, 86));
                }
                if (CityCrowd.Sample(candidate, out Vector3 target) && StartPath(target, null)) return;
                if (attempt == 7)
                {
                    // A foreground exclusion can close an entire approach.
                    crossing = false;
                    north = !north;
                }
            }

            Debug.LogWarning($"EuroCity: no complete route from {pos}. Check the exclusion areas.", agent);
            agent.ResetPath();
            walking = false;
            facing = agent.transform.rotation;
            wait = crowd.Range(3, 6);
        }

        bool StartPath(Vector3 point, ActivityArea area)
        {
            // On open stretches aim slightly to one side, then steer back before
            // reaching that point. Keep both segments clear of walls and furniture.
            bending = false;
            Vector3 delta = point - Position;
            if (!work && delta.sqrMagnitude > 64 && !agent.Raycast(point, out _))
            {
                Vector3 side = Vector3.Cross(Vector3.up, delta.normalized);
                Vector3 mid = Position + delta * crowd.Range(0.42f, 0.58f)
                    + side * drift * crowd.Range(-0.55f, 0.55f);
                if (CityCrowd.Sample(mid, out Vector3 bend) && !agent.Raycast(bend, out _) &&
                    !NavMesh.Raycast(bend, point, out _, 1))
                    bending = Follow(bend, false);
            }
            if (!bending && !Follow(point, area != null)) return false;
            stop = area;
            ReservedPoint = point;
            return true;
        }

        bool Follow(Vector3 point, bool brake)
        {
            if (!agent.CalculatePath(point, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;
            if (!agent.SetPath(path)) return false;
            agent.autoBraking = brake;
            walking = true;
            stalled = 0;
            Vector3 direction = agent.steeringTarget - Position;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.001f) facing = Quaternion.LookRotation(direction);
            turning = Quaternion.Angle(agent.transform.rotation, facing) > 78f;
            agent.isStopped = turning;
            return true;
        }
    }
}
