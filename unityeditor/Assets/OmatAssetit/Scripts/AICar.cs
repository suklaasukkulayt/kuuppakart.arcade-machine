using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class AICar : MonoBehaviour
{
    public Transform[] waypoints;
    private int currentWaypointIndex;
    public float speed = 10f;
    public float rotationSpeed = 5f;

    [Header("Acceleration")]
    public float acceleration = 6f;
    [Range(0.05f, 1f)] public float topSpeedAccelerationFactor = 0.35f;

    [Header("Path following")]
    [Min(1f)] public float waypointReachDistance = 2.5f;
    [Min(1f)] public float minLookAheadDistance = 3.5f;
    [Min(0f)] public float lookAheadPerSpeed = 0.25f;
    [Range(0.4f, 1f)] public float cornerSpeedMultiplier = 0.72f;

    [Header("Driving variation")]
    [Min(0f)] public float maxLaneOffset = 1.1f;
    [Min(0f)] public float laneWanderAmount = 0.3f;
    [Min(0f)] public float laneWanderSpeed = 0.18f;
    [Min(0f)] public float laneChangeSpeed = 2.2f;
    [Range(0f, 0.2f)] public float speedVariation = 0.05f;

    [Header("Overtaking")]
    public bool enableOvertaking = true;
    [Min(1f)] public float overtakeDetectionDistance = 11f;
    [Min(0f)] public float overtakeCorridorWidth = 4f;
    [Min(0f)] public float overtakeOffset = 1.7f;

    [Header("Difficulty")]
    public float easyModeSpeedMultiplier = 0.85f;
    public float hardModeSpeedMultiplier = 1.15f;

    [Header("Drifting")]
    public bool enableDrifting = true;
    [Min(0f)] public float driftMinSpeed = 4f;
    [Range(0f, 1f)] public float driftSteerThreshold = 0.12f;
    [Min(0f)] public float driftLateralAcceleration = 10f;
    [Min(0f)] public float driftLateralSpeed = 2.4f;
    [Min(0f)] public float driftRecoveryGrip = 8f;
    [Min(1f)] public float driftYawMultiplier = 1.18f;
    [Min(0f)] public float driftBoostMinDuration = 0.45f;
    [Min(0f)] public float driftBoostInstantSpeed = 2.5f;
    [Min(0f)] public float driftBoostSpeedBonus = 3f;
    [Min(0f)] public float driftBoostAcceleration = 18f;
    [Min(0f)] public float driftBoostDuration = 1.25f;
    [Min(0f)] public float driftBoostCooldown = 0.65f;

    [Header("Effects")]
    public LayerMask groundMask = ~0;

    [Header("Crashing")]
    public float stunImpactThreshold = 6f;
    public float stunDuration = 1.5f;
    public float extraSpinTorque = 8f;
    [Range(0f, 1f)] public float knockbackUpFactor = 0.28f;
    [Range(0f, 1f)] public float spinImpactFactor = 0.12f;

    private static readonly List<AICar> activeCars = new List<AICar>();
    private Rigidbody rb;
    private bool isStunned;
    private float stunTimer;
    private float currentSpeed;
    private float personalLaneOffset;
    private float currentLaneOffset;
    private float laneNoiseSeed;
    private float driftLateralVelocity;
    private float driftRunTimer;
    private float driftBoostTimer;
    private float driftBoostCooldownTimer;
    private bool wasDrifting;

    public Vector3 CurrentVelocity => isStunned ? Vector3.zero : transform.forward * currentSpeed + transform.right * driftLateralVelocity;
    public bool LapArmed { get; private set; }
    public bool IsDrifting { get; private set; }
    public bool IsDriftBoosted => driftBoostTimer > 0f;
    public float CurrentSpeed => currentSpeed;

    private float DriftBoostStrength => driftBoostDuration > 0f ? Mathf.Clamp01(driftBoostTimer / driftBoostDuration) : 0f;

    private void OnEnable()
    {
        if (!activeCars.Contains(this))
            activeCars.Add(this);
    }

    private void OnDisable()
    {
        activeCars.Remove(this);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (GetComponent<PelaajanKierrosTarkastus>() == null)
            gameObject.AddComponent<PelaajanKierrosTarkastus>();
    }

    private void Start()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        AssignPersonalLane();
        laneNoiseSeed = Random.Range(0f, 1000f);
        currentLaneOffset = personalLaneOffset;

        if (DifficultyManager.Instance != null)
        {
            if (DifficultyManager.Instance.SelectedDifficulty == Difficulty.Easy)
                speed *= easyModeSpeedMultiplier;
            else if (DifficultyManager.Instance.SelectedDifficulty == Difficulty.Hard)
                speed *= hardModeSpeedMultiplier;
        }

        speed *= Random.Range(1f - speedVariation, 1f + speedVariation);
    }

    public void PrepareForSpawn(Transform[] assignedWaypoints, Vector3 position, Quaternion rotation)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (assignedWaypoints != null && assignedWaypoints.Length > 0)
            waypoints = assignedWaypoints;
        currentWaypointIndex = 0;
        LapArmed = false;
        currentSpeed = 0f;
        driftLateralVelocity = 0f;
        driftRunTimer = 0f;
        driftBoostTimer = 0f;
        driftBoostCooldownTimer = 0f;
        wasDrifting = false;
        IsDrifting = false;
        isStunned = false;
        stunTimer = 0f;
        rb.isKinematic = false;
        rb.position = position;
        rb.rotation = rotation;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(position, rotation);
    }

    public void ConsumeLap()
    {
        LapArmed = false;
    }

    private void AssignPersonalLane()
    {
        activeCars.RemoveAll(car => car == null);
        activeCars.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        int count = activeCars.Count;
        int index = activeCars.IndexOf(this);
        personalLaneOffset = count <= 1 || index < 0 ? 0f : Mathf.Lerp(-maxLaneOffset, maxLaneOffset, index / (float)(count - 1));
    }

    public bool ReceivePlayerImpact(Rigidbody sourceBody, Vector3 direction, float impactSpeed)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic || sourceBody == null || sourceBody.isKinematic)
            return false;

        float totalMass = Mathf.Max(0.01f, sourceBody.mass + rb.mass);
        float transferredSpeed = impactSpeed * (2f * sourceBody.mass / totalMass);
        if (transferredSpeed < stunImpactThreshold)
            return false;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f)
            direction = -transform.forward;
        direction.Normalize();
        BeginStun();
        Vector3 velocity = direction * transferredSpeed;
        velocity.y = Mathf.Max(rb.linearVelocity.y, transferredSpeed * knockbackUpFactor);
        rb.linearVelocity = velocity;
        float torque = Mathf.Clamp(extraSpinTorque * transferredSpeed * spinImpactFactor, 0f, 18f);
        rb.AddTorque(Vector3.up * torque, ForceMode.Impulse);
        return true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.collider.GetComponentInParent<Player>() != null || collision.collider.GetComponentInParent<CarIdentify>() == null)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < stunImpactThreshold || isStunned)
            return;

        BeginStun();
        float torque = Mathf.Clamp(extraSpinTorque * impactSpeed * spinImpactFactor, 0f, 18f);
        rb.AddTorque(Vector3.up * torque, ForceMode.Impulse);
    }

    private void BeginStun()
    {
        isStunned = true;
        stunTimer = stunDuration;
        currentSpeed = 0f;
        driftLateralVelocity = 0f;
        driftRunTimer = 0f;
        driftBoostTimer = 0f;
        IsDrifting = false;
        wasDrifting = false;
    }

    private void EndStun()
    {
        isStunned = false;
        currentSpeed = 0f;
        driftLateralVelocity = 0f;
        driftRunTimer = 0f;
        IsDrifting = false;
        wasDrifting = false;
        rb.angularVelocity = Vector3.zero;
        Vector3 velocity = rb.linearVelocity;
        velocity.x = 0f;
        velocity.z = 0f;
        rb.linearVelocity = velocity;
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance == null || (GameManager.Instance.Phase != RacePhase.Racing && GameManager.Instance.Phase != RacePhase.Finished))
            return;
        float dt = Time.fixedDeltaTime;

        if (isStunned)
        {
            stunTimer -= dt;
            if (stunTimer <= 0f)
                EndStun();
            return;
        }

        if (waypoints == null || waypoints.Length == 0)
            return;

        AdvanceWaypointIfNeeded();
        if (!TryGetWaypointPosition(currentWaypointIndex, out _))
            return;

        float desiredLaneOffset = GetDesiredLaneOffset();
        currentLaneOffset = Mathf.MoveTowards(currentLaneOffset, desiredLaneOffset, laneChangeSpeed * dt);
        float lookAhead = Mathf.Clamp(minLookAheadDistance + currentSpeed * lookAheadPerSpeed, minLookAheadDistance, 8f);
        Vector3 target = GetLookAheadPoint(lookAhead);
        Vector3 direction = target - rb.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        Vector3 forward = rb.rotation * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = transform.forward;
        forward.Normalize();
        Vector3 desiredDirection = direction.normalized;
        float headingAngle = Vector3.SignedAngle(forward, desiredDirection, Vector3.up);
        float steer = Mathf.Clamp(headingAngle / 60f, -1f, 1f);
        float absAngle = Mathf.Abs(headingAngle);

        Quaternion targetRotation = Quaternion.LookRotation(desiredDirection, Vector3.up);
        float turnResponse = Mathf.Max(0.1f, rotationSpeed) * Mathf.Lerp(1f, 2.1f, Mathf.InverseLerp(30f, 120f, absAngle));
        float turnBlend = 1f - Mathf.Exp(-turnResponse * dt);
        Quaternion newRotation = Quaternion.Slerp(rb.rotation, targetRotation, turnBlend);
        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(newRotation);

        if (driftBoostTimer > 0f)
            driftBoostTimer = Mathf.Max(0f, driftBoostTimer - dt);
        if (driftBoostCooldownTimer > 0f)
            driftBoostCooldownTimer = Mathf.Max(0f, driftBoostCooldownTimer - dt);

        float cornerFactor = Mathf.InverseLerp(12f, 70f, absAngle);
        float cornerSpeedScale = Mathf.Lerp(1f, cornerSpeedMultiplier, cornerFactor);
        if (absAngle > 110f)
            cornerSpeedScale = Mathf.Min(cornerSpeedScale, 0.32f);
        float targetSpeed = speed * cornerSpeedScale + driftBoostSpeedBonus * DriftBoostStrength;
        float speedT = targetSpeed > 0.01f ? Mathf.Clamp01(currentSpeed / targetSpeed) : 1f;
        float accel = acceleration * Mathf.Lerp(1f, topSpeedAccelerationFactor, speedT * speedT);
        if (driftBoostTimer > 0f)
            accel = Mathf.Max(accel, driftBoostAcceleration);
        if (targetSpeed < currentSpeed)
            accel = Mathf.Max(accel * 2.8f, 8f);
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * dt);

        float safeDriftThreshold = Mathf.Clamp(Mathf.Max(driftSteerThreshold, 0.48f), 0.48f, 0.85f);
        bool wantsDrift = enableDrifting
            && currentSpeed >= driftMinSpeed
            && Mathf.Abs(steer) >= safeDriftThreshold
            && absAngle <= 68f;
        IsDrifting = wantsDrift;
        if (IsDrifting)
        {
            driftRunTimer += dt;
            wasDrifting = true;
        }
        else if (wasDrifting)
        {
            if (driftRunTimer >= Mathf.Max(driftBoostMinDuration, 0.65f) && driftBoostCooldownTimer <= 0f)
            {
                driftBoostTimer = driftBoostDuration;
                driftBoostCooldownTimer = driftBoostCooldown;
                currentSpeed = Mathf.Min(currentSpeed + driftBoostInstantSpeed, speed + driftBoostSpeedBonus);
            }
            driftRunTimer = 0f;
            wasDrifting = false;
        }

        float maxLateralSpeed = Mathf.Min(driftLateralSpeed, 0.85f);
        float targetLateralSpeed = IsDrifting ? -Mathf.Sign(steer) * maxLateralSpeed : 0f;
        float lateralRate = IsDrifting ? Mathf.Clamp(driftLateralAcceleration, 2f, 8f) : Mathf.Max(driftRecoveryGrip, 9f);
        driftLateralVelocity = Mathf.MoveTowards(driftLateralVelocity, targetLateralSpeed, lateralRate * dt);
        driftLateralVelocity = Mathf.Clamp(driftLateralVelocity, -maxLateralSpeed, maxLateralSpeed);

        Vector3 moveForward = newRotation * Vector3.forward;
        Vector3 moveRight = newRotation * Vector3.right;
        Vector3 velocity = moveForward * currentSpeed + moveRight * driftLateralVelocity;
        velocity.y = 0f;
        rb.MovePosition(rb.position + velocity * dt);
    }

    private void AdvanceWaypointIfNeeded()
    {
        int guard = 0;
        while (guard < waypoints.Length)
        {
            if (!TryGetWaypointPosition(currentWaypointIndex, out Vector3 target))
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
                guard++;
                continue;
            }

            Vector3 toTarget = target - rb.position;
            toTarget.y = 0f;
            float reachDistance = Mathf.Max(waypointReachDistance, Mathf.Min(4f, currentSpeed * 0.2f));
            bool reached = toTarget.sqrMagnitude <= reachDistance * reachDistance;
            bool passed = HasPassedWaypoint(currentWaypointIndex, target);
            if (!reached && !passed)
                break;

            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
            if (currentWaypointIndex == 0)
                LapArmed = true;
            guard++;
        }
    }

    private bool HasPassedWaypoint(int index, Vector3 target)
    {
        if (waypoints.Length < 2)
            return false;
        int previousIndex = (index - 1 + waypoints.Length) % waypoints.Length;
        if (!TryGetWaypointPosition(previousIndex, out Vector3 previous))
            return false;
        Vector3 segment = target - previous;
        segment.y = 0f;
        if (segment.sqrMagnitude < 0.0001f)
            return false;
        Vector3 fromTarget = rb.position - target;
        fromTarget.y = 0f;
        return Vector3.Dot(fromTarget, segment.normalized) > 0.15f;
    }

    private Vector3 GetLookAheadPoint(float distance)
    {
        Vector3 cursor = rb.position;
        int previousIndex = (currentWaypointIndex - 1 + waypoints.Length) % waypoints.Length;
        if (TryGetWaypointPosition(previousIndex, out Vector3 previous) && TryGetWaypointPosition(currentWaypointIndex, out Vector3 current))
        {
            Vector3 routeSegment = current - previous;
            routeSegment.y = 0f;
            if (routeSegment.sqrMagnitude > 0.0001f)
            {
                float progress = Mathf.Clamp01(Vector3.Dot(rb.position - previous, routeSegment) / routeSegment.sqrMagnitude);
                cursor = previous + routeSegment * progress;
            }
        }

        int index = currentWaypointIndex;
        float remaining = distance;
        int guard = 0;
        while (guard < waypoints.Length)
        {
            if (!TryGetWaypointPosition(index, out Vector3 point))
            {
                index = (index + 1) % waypoints.Length;
                guard++;
                continue;
            }

            Vector3 segment = point - cursor;
            segment.y = 0f;
            float segmentLength = segment.magnitude;
            if (segmentLength >= remaining && segmentLength > 0.001f)
                return cursor + segment.normalized * remaining;

            remaining -= segmentLength;
            cursor = point;
            index = (index + 1) % waypoints.Length;
            guard++;
            if (remaining <= 0.01f)
                return cursor;
        }
        return cursor;
    }

    private bool TryGetWaypointPosition(int index, out Vector3 position)
    {
        position = Vector3.zero;
        if (waypoints == null || waypoints.Length == 0)
            return false;
        index = (index % waypoints.Length + waypoints.Length) % waypoints.Length;
        Transform point = waypoints[index];
        if (point == null)
            return false;
        position = point.position + GetWaypointRight(index) * currentLaneOffset;
        return true;
    }

    private float GetDesiredLaneOffset()
    {
        float laneLimit = Mathf.Clamp(maxLaneOffset, 0f, 0.85f);
        float noiseAmount = Mathf.Min(laneWanderAmount, 0.12f);
        float noise = (Mathf.PerlinNoise(laneNoiseSeed, Time.time * laneWanderSpeed) * 2f - 1f) * noiseAmount;
        float normalOffset = Mathf.Clamp(personalLaneOffset + noise, -laneLimit, laneLimit);
        if (!enableOvertaking || activeCars.Count < 2 || laneLimit <= 0.01f)
            return normalOffset;

        Vector3 carForward = rb.rotation * Vector3.forward;
        Vector3 carRight = rb.rotation * Vector3.right;
        carForward.y = 0f;
        carRight.y = 0f;
        carForward.Normalize();
        carRight.Normalize();
        Vector3 nearestDelta = Vector3.zero;
        float nearestForwardDistance = overtakeDetectionDistance;
        bool found = false;
        for (int i = 0; i < activeCars.Count; i++)
        {
            AICar other = activeCars[i];
            if (other == null || other == this || !other.isActiveAndEnabled || other.rb == null)
                continue;
            Vector3 delta = other.rb.position - rb.position;
            delta.y = 0f;
            float forwardDistance = Vector3.Dot(delta, carForward);
            if (forwardDistance <= 0.5f || forwardDistance >= nearestForwardDistance)
                continue;
            float lateralDistance = Mathf.Abs(Vector3.Dot(delta, carRight));
            if (lateralDistance > overtakeCorridorWidth)
                continue;
            nearestDelta = delta;
            nearestForwardDistance = forwardDistance;
            found = true;
        }
        if (!found)
            return normalOffset;

        float otherSide = Vector3.Dot(nearestDelta, carRight);
        float passSide = otherSide > 0.15f ? -1f : otherSide < -0.15f ? 1f : personalLaneOffset >= 0f ? -1f : 1f;
        float passTarget = passSide * Mathf.Min(overtakeOffset, laneLimit);
        float passStrength = Mathf.InverseLerp(overtakeDetectionDistance, 1.5f, nearestForwardDistance);
        return Mathf.Clamp(Mathf.Lerp(normalOffset, passTarget, passStrength), -laneLimit, laneLimit);
    }

    private Vector3 GetWaypointRight(int waypointIndex)
    {
        if (waypoints == null || waypoints.Length < 2)
            return transform.right;
        int previousIndex = (waypointIndex - 1 + waypoints.Length) % waypoints.Length;
        int nextIndex = (waypointIndex + 1) % waypoints.Length;
        Transform previous = waypoints[previousIndex];
        Transform next = waypoints[nextIndex];
        Vector3 tangent = previous != null && next != null ? next.position - previous.position : transform.forward;
        tangent.y = 0f;
        if (tangent.sqrMagnitude < 0.0001f)
        {
            Transform waypoint = waypoints[waypointIndex];
            tangent = waypoint != null ? waypoint.forward : transform.forward;
            tangent.y = 0f;
        }
        if (tangent.sqrMagnitude < 0.0001f)
            return transform.right;
        return Vector3.Cross(Vector3.up, tangent.normalized).normalized;
    }
}