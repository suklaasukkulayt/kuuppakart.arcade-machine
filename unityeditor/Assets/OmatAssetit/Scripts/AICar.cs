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

    [Header("Rubber banding")]
    [Min(0.01f)] public float rubberBandChangeRate = 0.2f;
    private float rubberBand = 1f;
    public float RubberBandTarget { get; set; } = 1f;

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

    [Header("Drift style (tight corners)")]
    [Min(5f)] public float driftEnterAngle = 30f;
    [Min(2f)] public float driftExitAngle = 14f;
    [Range(0f, 1.5f)] public float driftCurveWeight = 0.8f;
    [Range(0f, 40f)] public float driftBodyAngle = 22f;
    [Min(0f)] public float driftBodyYawSpeed = 160f;
    [Min(0.05f)] public float driftMinTime = 0.3f;
    [Min(0f)] public float driftSlideSpeed = 0.6f;

    [Header("Anti-circling")]
    public bool enableAntiCircling = true;
    [Min(0.5f)] public float maxDriftDuration = 1.8f;
    [Min(0f)] public float driftLockoutAfterMax = 1.2f;
    [Min(90f)] public float maxYawWithoutProgress = 330f;
    [Min(0.5f)] public float circlingRecoveryDuration = 2.5f;
    [Min(1f)] public float circlingRespawnWindow = 12f;

    [Header("Edge awareness")]
    public bool enableEdgeAwareness = true;
    [Min(0.5f)] public float edgeProbeAhead = 3.5f;
    [Min(0f)] public float edgeProbeAheadPerSpeed = 0.3f;
    [Min(0.2f)] public float edgeProbeSide = 1.4f;
    [Min(0.1f)] public float edgeDropThreshold = 0.7f;
    [Min(0.5f)] public float edgeProbeHeight = 1.2f;
    [Min(0f)] public float edgePushDistance = 4.5f;
    [Range(0.3f, 1f)] public float edgeSpeedMultiplier = 0.75f;
    [Min(0.02f)] public float edgeProbeInterval = 0.04f;
    [Min(0f)] public float respawnFallDistance = 6f;

    [Header("Low steps")]
    [Min(0f)] public float maxStepHeight = 0.4f;

    [Header("Slope alignment")]
    public bool alignToSlope = true;
    [Range(5f, 80f)] public float maxTiltAngle = 70f;
    [Min(1f)] public float tiltResponse = 14f;
    [Range(0.3f, 1f)] public float tiltProbeFraction = 0.85f;

    [Header("Pedestrian")]
    public bool isPedestrian = false;

    [Header("Effects")]
    public LayerMask groundMask = ~0;

    [Header("Crashing")]
    public float stunImpactThreshold = 6f;
    public float stunDuration = 1.5f;
    public float extraSpinTorque = 8f;
    [Range(0f, 1f)] public float knockbackUpFactor = 0.28f;
    [Range(0f, 1f)] public float spinImpactFactor = 0.12f;

    private static readonly List<AICar> activeCars = new List<AICar>();
    private static Transform[] cachedCheckpointTargets;
    private static int cachedCheckpointSceneHandle = -1;
    private PelaajanKierrosTarkastus checkpointValidator;
    private readonly RaycastHit[] probeHits = new RaycastHit[8];
    private Rigidbody rb;
    private Collider bodyCollider;
    private bool converted;
    private bool isStunned;
    private float stunTimer;
    private CarStepAssist stepAssist;
    private float currentSpeed;
    private float personalLaneOffset;
    private float currentLaneOffset;
    private float laneNoiseSeed;
    private float driftLateralVelocity;
    private float driftRunTimer;
    private float driftBoostTimer;
    private float driftBoostCooldownTimer;
    private float driftAngle;
    private bool wasDrifting;
    private Quaternion pathRotation = Quaternion.identity;
    private bool pathRotationValid;
    private float edgeLeft;
    private float edgeRight;
    private float edgeAhead;
    private float edgeBias;
    private bool probeGrounded;
    private Vector3 probeNormal = Vector3.up;
    private float stepRise;
    private float stepRiseUntil;
    private Vector3 targetTiltNormal = Vector3.up;
    private Vector3 tiltNormal = Vector3.up;
    private float nextProbeTime;
    private int lastTouchedWaypoint = -1;
    private float respawnCooldownUntil;
    private float driftLockoutUntil;
    private float lastPathYaw;
    private float yawSinceProgress;
    private float circlingRecoveryUntil;
    private float lastCirclingTime = -100f;
    private int circlingStrikes;

    public Vector3 CurrentVelocity => isStunned ? Vector3.zero : (pathRotation * Vector3.forward) * currentSpeed + (pathRotation * Vector3.right) * driftLateralVelocity;
    public bool LapArmed { get; private set; }
    public bool IsDrifting { get; private set; }
    public bool IsDriftBoosted => driftBoostTimer > 0f;
    public float CurrentSpeed => currentSpeed;
    public bool IsPedestrian => isPedestrian || GetComponentInChildren<CityPeople.CityPeople>(true) != null;

    private float DriftBoostStrength => driftBoostDuration > 0f ? Mathf.Clamp01(driftBoostTimer / driftBoostDuration) : 0f;

    private void OnEnable()
    {
        if (converted)
            return;
        if (!activeCars.Contains(this))
            activeCars.Add(this);
    }

    private void OnDisable()
    {
        activeCars.Remove(this);
    }

    private void Awake()
    {
        if (IsPedestrian)
        {
            ConvertToPedestrian();
            return;
        }

        rb = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<Collider>();
        if (GetComponent<PelaajanKierrosTarkastus>() == null)
            gameObject.AddComponent<PelaajanKierrosTarkastus>();
    }

    private void ConvertToPedestrian()
    {
        converted = true;
        PedestrianWalker walker = GetComponent<PedestrianWalker>();
        if (walker == null)
            walker = gameObject.AddComponent<PedestrianWalker>();
        walker.Setup(waypoints, speed);
        DestroyImmediate(this);
    }

    private void Start()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (bodyCollider == null)
            bodyCollider = GetComponent<Collider>();
        AssignPersonalLane();
        CacheCheckpointTargets();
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
        EnsurePathRotation();
    }

    public void PrepareForSpawn(Transform[] assignedWaypoints, Vector3 position, Quaternion rotation)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (bodyCollider == null)
            bodyCollider = GetComponent<Collider>();
        if (assignedWaypoints != null && assignedWaypoints.Length > 0)
            waypoints = assignedWaypoints;
        currentWaypointIndex = 0;
        LapArmed = false;
        currentSpeed = 0f;
        driftLateralVelocity = 0f;
        driftRunTimer = 0f;
        driftBoostTimer = 0f;
        driftBoostCooldownTimer = 0f;
        driftAngle = 0f;
        edgeBias = 0f;
        stepRise = 0f;
        rubberBand = 1f;
        RubberBandTarget = 1f;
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
        pathRotationValid = false;
        EnsurePathRotation();
        lastTouchedWaypoint = -1;
    }

    public void ConsumeLap()
    {
        LapArmed = false;
    }

    private void EnsurePathRotation()
    {
        if (pathRotationValid || rb == null)
            return;
        Vector3 flatForward = rb.rotation * Vector3.forward;
        flatForward.y = 0f;
        pathRotation = flatForward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flatForward.normalized, Vector3.up) : Quaternion.identity;
        pathRotationValid = true;
        yawSinceProgress = 0f;
        lastPathYaw = pathRotation.eulerAngles.y;
    }

    private void AssignPersonalLane()
    {
        activeCars.RemoveAll(car => car == null);
        activeCars.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        int count = activeCars.Count;
        int index = activeCars.IndexOf(this);
        personalLaneOffset = count <= 1 || index < 0 ? 0f : Mathf.Lerp(-maxLaneOffset, maxLaneOffset, index / (float)(count - 1));
    }

    private void CacheCheckpointTargets()
    {
        checkpointValidator = GetComponent<PelaajanKierrosTarkastus>();
        int sceneHandle = gameObject.scene.handle;

        if (cachedCheckpointSceneHandle == sceneHandle && cachedCheckpointTargets != null)
            return;

        CheckpointTarkistus[] checkpoints = FindObjectsByType<CheckpointTarkistus>(FindObjectsSortMode.None);
        int count = 0;

        for (int i = 0; i < checkpoints.Length; i++)
            if (checkpoints[i] != null && checkpoints[i].gameObject.scene.handle == sceneHandle)
                count = Mathf.Max(count, checkpoints[i].orderIndex + 1);

        cachedCheckpointTargets = new Transform[count];

        for (int i = 0; i < checkpoints.Length; i++)
        {
            CheckpointTarkistus checkpoint = checkpoints[i];

            if (checkpoint == null || checkpoint.gameObject.scene.handle != sceneHandle)
                continue;

            int index = checkpoint.orderIndex;

            if (index >= 0 && index < count && cachedCheckpointTargets[index] == null)
                cachedCheckpointTargets[index] = checkpoint.transform;
        }
        cachedCheckpointSceneHandle = sceneHandle;
    }

    private bool TryGetCheckpointReturnTarget(out Vector3 target)
    {
        target = Vector3.zero;

        if (checkpointValidator == null || !checkpointValidator.HasOutOfOrderCheckpoints)
            return false;

        int index = checkpointValidator.SequentialCheckpointCount;

        if (cachedCheckpointTargets == null ||
            index < 0 ||
            index >= cachedCheckpointTargets.Length ||
            cachedCheckpointTargets[index] == null)
            return false;

        target = cachedCheckpointTargets[index].position;
        return true;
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
        Player player = collision.collider.GetComponentInParent<Player>();
        if (player != null)
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            if (rb != null)
                player.ReceiveAICollision(rb, player.transform.position - transform.position, collision.relativeVelocity.magnitude);
            return;
        }

        if (collision.collider.GetComponentInParent<CarIdentify>() == null)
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
        driftAngle = 0f;
        stepRise = 0f;
        IsDrifting = false;
        wasDrifting = false;
        pathRotationValid = false;
    }

    private bool countdownHeld;
    private RigidbodyConstraints constraintsBeforeCountdown;

    private void HoldForCountdown()
    {
        if (rb == null)
            return;
        if (!countdownHeld)
        {
            countdownHeld = true;
            constraintsBeforeCountdown = rb.constraints;
        }
        rb.constraints = constraintsBeforeCountdown | RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
        rb.angularVelocity = Vector3.zero;
        Vector3 velocity = rb.linearVelocity;
        rb.linearVelocity = new Vector3(0f, velocity.y, 0f);
    }

    private void ReleaseCountdownHold()
    {
        countdownHeld = false;
        if (rb != null)
            rb.constraints = constraintsBeforeCountdown;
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
        pathRotationValid = false;
        tiltNormal = Vector3.up;
        targetTiltNormal = Vector3.up;
    }

    private void RespawnAtLastWaypoint()
    {
        int count = waypoints.Length;
        int index = lastTouchedWaypoint;
        Transform point = waypoints[index];
        Transform next = waypoints[(index + 1) % count];
        Vector3 position = point.position;
        Vector3 toNext = next != null ? next.position - point.position : transform.forward;
        toNext.y = 0f;
        Quaternion rotation = toNext.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toNext.normalized, Vector3.up) : rb.rotation;

        float groundY = position.y;
        int hitCount = Physics.RaycastNonAlloc(position + Vector3.up * 3f, Vector3.down, probeHits, 10f, groundMask, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = probeHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody != null)
                continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                groundY = hit.point.y;
            }
        }
        float bottomOffset = bodyCollider != null ? Mathf.Max(0f, rb.position.y - bodyCollider.bounds.min.y) : 0f;
        position.y = groundY + bottomOffset + 0.15f;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        currentWaypointIndex = (index + 1) % count;
        currentSpeed = 0f;
        driftLateralVelocity = 0f;
        driftRunTimer = 0f;
        driftBoostTimer = 0f;
        driftAngle = 0f;
        edgeBias = 0f;
        stepRise = 0f;
        IsDrifting = false;
        wasDrifting = false;
        isStunned = false;
        pathRotationValid = false;
        respawnCooldownUntil = Time.time + 1.5f;
        EnsurePathRotation();
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Countdown)
        {
            HoldForCountdown();
            return;
        }

        if (countdownHeld)
            ReleaseCountdownHold();

        if (GameManager.Instance == null || (GameManager.Instance.Phase != RacePhase.Racing && GameManager.Instance.Phase != RacePhase.Finished))
            return;
        float dt = Time.fixedDeltaTime;

        if (respawnFallDistance > 0f && lastTouchedWaypoint >= 0 && Time.time >= respawnCooldownUntil && waypoints != null && lastTouchedWaypoint < waypoints.Length && waypoints[lastTouchedWaypoint] != null && rb.position.y < waypoints[lastTouchedWaypoint].position.y - respawnFallDistance)
            RespawnAtLastWaypoint();

        if (isStunned)
        {
            stunTimer -= dt;
            if (stunTimer <= 0f)
                EndStun();
            return;
        }

        if (waypoints == null || waypoints.Length == 0)
            return;

        EnsurePathRotation();

        bool returningToCheckpoint = TryGetCheckpointReturnTarget(out Vector3 checkpointTarget);
        if (!returningToCheckpoint)
        {
            AdvanceWaypointIfNeeded();
            if (!TryGetWaypointPosition(currentWaypointIndex, out _))
                return;
        }
        UpdateEnvironmentProbes(dt);

        float desiredLaneOffset = GetDesiredLaneOffset() * (1f - Mathf.Abs(edgeBias));
        currentLaneOffset = Mathf.MoveTowards(currentLaneOffset, desiredLaneOffset, laneChangeSpeed * dt);
        float lookAhead = Mathf.Clamp(minLookAheadDistance + currentSpeed * lookAheadPerSpeed, minLookAheadDistance, 8f);
        Vector3 target = returningToCheckpoint ? checkpointTarget : GetLookAheadPoint(lookAhead);
        Vector3 farTarget = returningToCheckpoint ? target : GetLookAheadPoint(lookAhead * 2.2f + 2f);

        Vector3 forward = pathRotation * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = transform.forward;
        forward.Normalize();
        Vector3 pathRight = Vector3.Cross(Vector3.up, forward);
        if (!returningToCheckpoint)
            target += pathRight * (edgeBias * edgePushDistance);

        Vector3 direction = target - rb.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        Vector3 desiredDirection = direction.normalized;
        float headingAngle = Vector3.SignedAngle(forward, desiredDirection, Vector3.up);
        float absAngle = Mathf.Abs(headingAngle);
        Vector3 toNear = target - rb.position;
        Vector3 toFar = farTarget - target;
        toNear.y = 0f;
        toFar.y = 0f;
        float curveAngle = toNear.sqrMagnitude > 0.01f && toFar.sqrMagnitude > 0.01f ? Vector3.SignedAngle(toNear, toFar, Vector3.up) : 0f;
        float demand = Mathf.Max(absAngle, Mathf.Abs(curveAngle) * driftCurveWeight);
        float turnSign = absAngle > 6f ? Mathf.Sign(headingAngle) : (curveAngle >= 0f ? 1f : -1f);

        if (driftBoostTimer > 0f)
            driftBoostTimer = Mathf.Max(0f, driftBoostTimer - dt);
        if (driftBoostCooldownTimer > 0f)
            driftBoostCooldownTimer = Mathf.Max(0f, driftBoostCooldownTimer - dt);

        float cornerFactor = Mathf.Max(Mathf.InverseLerp(12f, 70f, absAngle), Mathf.InverseLerp(20f, 90f, Mathf.Abs(curveAngle)) * 0.85f);
        float cornerSpeedScale = Mathf.Lerp(1f, cornerSpeedMultiplier, cornerFactor);
        if (absAngle > 110f)
            cornerSpeedScale = Mathf.Min(cornerSpeedScale, 0.32f);
        float edgeSlow = Mathf.Lerp(1f, edgeSpeedMultiplier, Mathf.Max(Mathf.Abs(edgeBias), edgeAhead * 0.6f));
        cornerSpeedScale *= edgeSlow;
        if (Time.time < circlingRecoveryUntil)
            cornerSpeedScale *= 0.6f;
        rubberBand = Mathf.MoveTowards(rubberBand, RubberBandTarget, rubberBandChangeRate * dt);
        float rubber = rubberBand > 1f ? Mathf.Lerp(rubberBand, 1f, cornerFactor * 0.6f) : rubberBand;
        float targetSpeed = speed * rubber * cornerSpeedScale + driftBoostSpeedBonus * DriftBoostStrength;
        float speedT = targetSpeed > 0.01f ? Mathf.Clamp01(currentSpeed / targetSpeed) : 1f;
        float accel = acceleration * Mathf.Max(1f, rubber) * Mathf.Lerp(1f, topSpeedAccelerationFactor, speedT * speedT);
        if (driftBoostTimer > 0f)
            accel = Mathf.Max(accel, driftBoostAcceleration);
        if (targetSpeed < currentSpeed)
            accel = Mathf.Max(accel * 2.8f, 8f);
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * dt);

        bool canDrift = enableDrifting && currentSpeed >= driftMinSpeed && absAngle <= 100f && edgeAhead < 0.5f && Time.time >= driftLockoutUntil && Time.time >= circlingRecoveryUntil;
        float driftThreshold = IsDrifting ? driftExitAngle : driftEnterAngle;
        bool wantsDrift = canDrift && demand >= driftThreshold;
        if (!wantsDrift && canDrift && IsDrifting && driftRunTimer < driftMinTime)
            wantsDrift = true;
        IsDrifting = wantsDrift;
        if (enableAntiCircling && IsDrifting && driftRunTimer + dt > maxDriftDuration)
        {
            IsDrifting = false;
            driftLockoutUntil = Time.time + driftLockoutAfterMax;
        }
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
                currentSpeed = Mathf.Min(currentSpeed + driftBoostInstantSpeed, speed * rubber + driftBoostSpeedBonus);
            }
            driftRunTimer = 0f;
            wasDrifting = false;
        }

        Quaternion targetRotation = Quaternion.LookRotation(desiredDirection, Vector3.up);
        float turnResponse = Mathf.Max(0.1f, rotationSpeed) * Mathf.Lerp(1f, 2.1f, Mathf.InverseLerp(30f, 120f, absAngle));
        if (IsDrifting)
            turnResponse *= driftYawMultiplier;
        float turnBlend = 1f - Mathf.Exp(-turnResponse * dt);
        pathRotation = Quaternion.Slerp(pathRotation, targetRotation, turnBlend);
        if (returningToCheckpoint)
        {
            yawSinceProgress = 0f;
            lastPathYaw = pathRotation.eulerAngles.y;
        }
        else if (UpdateCirclingGuard())
        {
            return;
        }

        float targetDriftAngle = IsDrifting ? turnSign * Mathf.Min(driftBodyAngle, demand * 0.55f) : 0f;
        driftAngle = Mathf.MoveTowards(driftAngle, targetDriftAngle, driftBodyYawSpeed * dt);
        Quaternion bodyRotation = pathRotation * Quaternion.Euler(0f, driftAngle, 0f);
        tiltNormal = alignToSlope ? Vector3.Slerp(tiltNormal, targetTiltNormal, 1f - Mathf.Exp(-tiltResponse * dt)).normalized : Vector3.up;
        if (tiltNormal.y < 0.999f)
            bodyRotation = Quaternion.FromToRotation(Vector3.up, tiltNormal) * bodyRotation;
        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(bodyRotation);

        float outwardEdge = -turnSign > 0f ? edgeRight : edgeLeft;
        float maxSlide = Mathf.Min(driftLateralSpeed, driftSlideSpeed) * (1f - outwardEdge);
        float targetLateralSpeed = IsDrifting ? -turnSign * maxSlide : 0f;
        float lateralRate = IsDrifting ? Mathf.Clamp(driftLateralAcceleration, 2f, 8f) : Mathf.Max(driftRecoveryGrip, 9f);
        driftLateralVelocity = Mathf.MoveTowards(driftLateralVelocity, targetLateralSpeed, lateralRate * dt);
        driftLateralVelocity = Mathf.Clamp(driftLateralVelocity, -driftSlideSpeed, driftSlideSpeed);

        Vector3 moveForward = pathRotation * Vector3.forward;
        Vector3 moveRight = pathRotation * Vector3.right;
        Vector3 velocity = moveForward * currentSpeed + moveRight * driftLateralVelocity;
        velocity.y = 0f;
        if (probeGrounded && probeNormal.y > 0.5f)
            velocity = Vector3.ProjectOnPlane(velocity, probeNormal);
        if (stepRise > 0.004f && Time.time <= stepRiseUntil)
            velocity.y += Mathf.Clamp(stepRise / 0.15f, 0.2f, 3f);
        if (stepAssist == null)
            stepAssist = GetComponent<CarStepAssist>();
        if (stepAssist != null && stepAssist.IsAssisting)
            velocity.y = Mathf.Max(velocity.y, stepAssist.AssistVerticalSpeed);
        rb.MovePosition(rb.position + velocity * dt);
    }

    private bool UpdateCirclingGuard()
    {
        float yaw = pathRotation.eulerAngles.y;
        yawSinceProgress += Mathf.DeltaAngle(lastPathYaw, yaw);
        lastPathYaw = yaw;
        if (!enableAntiCircling || Mathf.Abs(yawSinceProgress) < maxYawWithoutProgress)
            return false;

        yawSinceProgress = 0f;
        IsDrifting = false;
        wasDrifting = false;
        driftRunTimer = 0f;
        driftAngle = 0f;
        driftLateralVelocity = 0f;
        circlingRecoveryUntil = Time.time + circlingRecoveryDuration;
        driftLockoutUntil = circlingRecoveryUntil;
        if (Time.time - lastCirclingTime > circlingRespawnWindow)
            circlingStrikes = 0;
        lastCirclingTime = Time.time;
        circlingStrikes++;

        if (circlingStrikes >= 2 && lastTouchedWaypoint >= 0 && waypoints != null && lastTouchedWaypoint < waypoints.Length && waypoints[lastTouchedWaypoint] != null)
        {
            circlingStrikes = 0;
            RespawnAtLastWaypoint();
            return true;
        }

        lastTouchedWaypoint = currentWaypointIndex;
        currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
        if (currentWaypointIndex == 0)
            LapArmed = true;
        return false;
    }

    private void UpdateEnvironmentProbes(float dt)
    {
        if (!enableEdgeAwareness)
        {
            edgeLeft = 0f;
            edgeRight = 0f;
            edgeAhead = 0f;
            edgeBias = Mathf.MoveTowards(edgeBias, 0f, 5f * dt);
            return;
        }

        if (Time.time >= nextProbeTime)
        {
            nextProbeTime = Time.time + edgeProbeInterval;
            RunProbes();
        }

        float desiredBias = Mathf.Clamp(edgeLeft - edgeRight, -1f, 1f);
        edgeBias = Mathf.MoveTowards(edgeBias, desiredBias, 5f * dt);
    }

    private void RunProbes()
    {
        Vector3 position = rb.position;
        Vector3 forward = pathRotation * Vector3.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        probeGrounded = SampleGround(position, out RaycastHit centerHit);
        probeNormal = probeGrounded ? centerHit.normal : Vector3.up;
        float centerY = probeGrounded ? centerHit.point.y : position.y;
        UpdateTiltTarget(position, forward, right);
        Vector3 planeNormal = probeNormal.y > 0.5f ? probeNormal : Vector3.up;

        float ahead = edgeProbeAhead + currentSpeed * edgeProbeAheadPerSpeed;
        float leftNear = EdgeSeverity(position, -right * edgeProbeSide + forward * (ahead * 0.5f), centerY, planeNormal);
        float leftFar = EdgeSeverity(position, -right * edgeProbeSide + forward * ahead, centerY, planeNormal);
        float rightNear = EdgeSeverity(position, right * edgeProbeSide + forward * (ahead * 0.5f), centerY, planeNormal);
        float rightFar = EdgeSeverity(position, right * edgeProbeSide + forward * ahead, centerY, planeNormal);
        edgeLeft = Mathf.Max(leftNear, leftFar * 0.7f);
        edgeRight = Mathf.Max(rightNear, rightFar * 0.7f);
        edgeAhead = EdgeSeverity(position, forward * ahead, centerY, planeNormal);

        stepRise = 0f;
        if (bodyCollider != null)
        {
            Bounds bounds = bodyCollider.bounds;
            float frontExtent = Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.z) * bounds.extents.z;
            if (SampleGround(position + forward * (frontExtent + 0.25f), out RaycastHit frontHit) && frontHit.normal.y > 0.5f)
            {
                Vector3 delta = frontHit.point - new Vector3(position.x, centerY, position.z);
                float expectedY = centerY - (planeNormal.x * delta.x + planeNormal.z * delta.z) / planeNormal.y;
                float aboveBottom = frontHit.point.y - bounds.min.y;
                float aboveSlope = frontHit.point.y - expectedY;
                float stepMassMultiplier = rb != null ? Mathf.Lerp(0.9f, 1.35f, Mathf.InverseLerp(100f, 1500f, rb.mass)) : 1f;
                float allowedRise = Mathf.Max(maxStepHeight, 0.65f) * stepMassMultiplier;
                if (aboveSlope > 0.004f && aboveBottom > 0.004f && aboveSlope <= allowedRise)
                {
                    stepRise = Mathf.Max(stepRise, aboveSlope);
                    stepRiseUntil = Time.time + edgeProbeInterval * 2.5f;
                }
            }
        }

    }

    private void UpdateTiltTarget(Vector3 position, Vector3 forward, Vector3 right)
    {
        targetTiltNormal = Vector3.up;
        if (!alignToSlope || !probeGrounded || bodyCollider == null)
            return;

        Bounds bounds = bodyCollider.bounds;
        float halfLength = Mathf.Max(0.5f, Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.z) * bounds.extents.z) * tiltProbeFraction;
        float halfWidth = Mathf.Max(0.3f, Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.z) * bounds.extents.z) * tiltProbeFraction;
        float extraHeight = Mathf.Clamp(halfLength * 1.5f, 0.5f, 2f);

        if (!SampleGround(position + forward * halfLength, out RaycastHit frontHit, extraHeight) || !SampleGround(position - forward * halfLength, out RaycastHit rearHit, extraHeight))
            return;

        Vector3 longAxis = frontHit.point - rearHit.point;
        Vector3 lateralAxis = right;
        if (SampleGround(position + right * halfWidth, out RaycastHit rightHit, extraHeight) && SampleGround(position - right * halfWidth, out RaycastHit leftHit, extraHeight))
            lateralAxis = rightHit.point - leftHit.point;
        if (longAxis.sqrMagnitude < 0.01f || lateralAxis.sqrMagnitude < 0.01f)
            return;

        Vector3 normal = Vector3.Cross(longAxis.normalized, lateralAxis.normalized);
        if (normal.y < 0.05f)
            return;
        normal.Normalize();
        float angle = Vector3.Angle(Vector3.up, normal);
        if (angle > maxTiltAngle)
            normal = Vector3.Slerp(Vector3.up, normal, maxTiltAngle / angle).normalized;
        targetTiltNormal = normal;
    }

    private float EdgeSeverity(Vector3 origin, Vector3 offset, float centerY, Vector3 planeNormal)
    {
        Vector3 point = origin + offset;
        if (!SampleGround(point, out RaycastHit hit))
            return 1f;
        float expectedY = centerY - (planeNormal.x * offset.x + planeNormal.z * offset.z) / planeNormal.y;
        return hit.point.y < expectedY - edgeDropThreshold ? 1f : 0f;
    }

    private bool SampleGround(Vector3 worldPosition, out RaycastHit best, float extraHeight = 0f)
    {
        Vector3 origin = new Vector3(worldPosition.x, rb.position.y + edgeProbeHeight + extraHeight, worldPosition.z);
        float length = edgeProbeHeight + extraHeight + edgeDropThreshold + 4f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, probeHits, length, groundMask, QueryTriggerInteraction.Ignore);
        best = default;
        float bestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = probeHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody != null)
                continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = hit;
                found = true;
            }
        }
        return found;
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
            if (Time.time < circlingRecoveryUntil)
                reachDistance *= 2.5f;
            bool reached = toTarget.sqrMagnitude <= reachDistance * reachDistance;
            bool passed = HasPassedWaypoint(currentWaypointIndex, target);
            if (!reached && !passed)
                break;

            lastTouchedWaypoint = currentWaypointIndex;
            yawSinceProgress = 0f;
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

        Vector3 carForward = pathRotation * Vector3.forward;
        Vector3 carRight = pathRotation * Vector3.right;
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