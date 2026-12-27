using UnityEngine;
using TMPro;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public class Player : MonoBehaviour
{
    [Header("Movement")]
    public float baseSpeed = 10f;
    public float turnSpeed = 130f;

    [Header("Drifting")]
    [Min(0f)] public float driftMinSpeed = 4f;
    [Range(0f, 1f)] public float driftTurnThreshold = 0.12f;
    [Min(1f)] public float driftYawMultiplier = 1.25f;
    [Min(0f)] public float driftLateralAcceleration = 16f;
    [Min(0f)] public float driftLateralSpeed = 4.5f;
    [Min(0f)] public float driftRecoveryGrip = 9f;
    [Range(0f, 35f)] public float driftBodyAngle = 16f;
    [Min(0f)] public float driftBodyYawSpeed = 120f;

    [Header("Drift exit boost")]
    [Min(0f)] public float driftBoostMinDuration = 0.45f;
    [Min(0f)] public float driftBoostInstantSpeed = 2.5f;
    [Min(0f)] public float driftBoostSpeedBonus = 3f;
    [Min(0f)] public float driftBoostAcceleration = 18f;
    [Min(0f)] public float driftBoostDuration = 1.25f;
    [Min(0f)] public float driftBoostCooldown = 0.65f;

    [Header("Wheelie (replaces drifting)")]
    public bool wheelieInsteadOfDrift = false;
    [Min(0f)] public float wheelieMinSpeed = 5f;
    [Range(0f, 75f)] public float wheelieMaxPitch = 40f;
    [Min(1f)] public float wheelieRiseSpeed = 70f;
    [Min(1f)] public float wheelieFallSpeed = 110f;
    [Range(0.05f, 1f)] public float wheelieTurnMultiplier = 0.45f;
    [Min(0f)] public float wheelieBoostMinDuration = 1.5f;

    [Header("Acceleration")]
    public float acceleration = 7f;
    [Range(0.05f, 1f)] public float topSpeedAccelerationFactor = 0.35f;
    public float coastDeceleration = 3.5f;
    public float brakeDeceleration = 18f;
    public float reverseSpeedFactor = 0.4f;
    public float reverseAcceleration = 5f;
    public float overspeedDeceleration = 5f;

    [Header("Difficulty")]
    public float hardModeSpeedMultiplier = 0.9f;

    [Header("Slope limit")]
    public float maxClimbAngle = 40f;
    public float maxUpSpeed = 6f;
    public float steepSlopeBraking = 30f;
    public float wallProbeHeight = 0.35f;
    public float steepContactUpSpeed = 1f;
    public bool OnSteepSlope { get; private set; }
    private Vector3 steepWallNormal;
    private float steepWallUntil;

    [Header("Crashing")]
    public float crashMinSpeed = 7f;
    public float crashFullSpeed = 16f;
    public float minStunTime = 0.4f;
    public float maxStunTime = 1.0f;
    public float crashCooldown = 0.5f;
    public float groundNormalY = 0.7f;
    public float bounceFactor = 0.25f;
    public float upFactor = 0.15f;
    public float minSpin = 1.5f;
    public float maxSpin = 6f;
    [Min(0.01f)] public float crashReferenceMass = 1f;
    private RigidbodyConstraints normalConstraints;

    [Header("Boost settings")]
    public float boostSpeed = 15f;
    public float boostAcceleration = 14f;
    public float boostDuration = 1.5f;
    public float boostCooldown = 4.0f;
    public TextMeshProUGUI uiText;
    public float ForwardSpeed => forwardSpeed;
    public float BaseSpeed => baseSpeed;
    public float BoostSpeed => boostSpeed;
    public bool IsBoosted => isBoosted;
    public bool BoostReady => !isBoosted && cooldownTimer <= 0f;
    public float BoostRemaining01 => isBoosted ? Mathf.Clamp01(boostTimer / boostDuration) : 0f;
    public float BoostCooldownProgress01 => BoostReady ? 1f : (isBoosted ? 0f : 1f - Mathf.Clamp01(cooldownTimer / boostCooldown));
    public float BoostCooldownLeft => Mathf.Max(0f, cooldownTimer);
    public bool IsDriftBoosted => driftBoostTimer > 0f;
    public bool WheelieMode => wheelieInsteadOfDrift;
    public float WheelieAmount01 => wheelieAmount;
    public float WheeliePitchDegrees => wheelieAmount * wheelieMaxPitch;
    public float DriftBoostRemaining01 => EffectiveDriftBoostDuration > 0f ? Mathf.Clamp01(driftBoostTimer / EffectiveDriftBoostDuration) : 0f;

    private float currentMaxSpeed;
    private float boostTimer;
    private float cooldownTimer;
    private bool isBoosted;
    private CarStepAssist stepAssist;
    private Rigidbody rb;
    private Collider groundCollider;
    private bool isStunned;
    private float stunTimer;
    private bool writeBoostText = true;
    private float forwardSpeed;
    private PlayerUprightAndShortcuts_AutoFallReset autoCorrector;
    private KuuppaKartControls controls;
    private Vector3 intendedVelocity;
    private Vector3 commandedXZ;
    private Vector3 driftVelocity;
    private float driftYawOffset;
    private float driftRunTimer;
    private float driftBoostTimer;
    private float driftBoostCooldownTimer;
    private bool wasDrifting;
    private float wheelieAmount;
    private bool countdownHeld;
    [Range(0.2f, 0.95f)] public float blockedRatio = 0.7f;
    private float crashCooldownTimer;

    [Header("Ground following")]
    public LayerMask groundMask = ~0;
    public float groundCheckHeight = 1f;
    public float groundSnapDistance = 0.4f;
    public float lookAhead = 1.4f;
    public float maxStepHeight = 0.5f;
    public float maxSlopeAngle = 55f;
    public float alignSharpness = 12f;
    public float maxDepenetrationVelocity = 2f;
    public float groundProbeSideOffset = 0.3f;
    public float stepClimbSpeed = 1.8f;

    [Header("Collision filtering")]
    public float lightObjectMassRatio = 0.25f;
    public float lowObstacleHeight = 0.35f;
    public float blockedTimeLimit = 0.15f;

    [Header("Slopes")]
    [Range(0f, 1.5f)] public float slopeGravityMultiplier = 1f;
    [FormerlySerializedAs("slopeHoldAcceleration")]
    [Min(0f)] public float slopeRollResistance = 0.2f;
    public float maxRollBackSpeed = 8f;
    [Range(0f, 1f)] public float boostSlopeFactor = 0.1f;
    [Min(0f)] public float slopeRestThreshold = 0.5f;
    [Range(0f, 5f)] public float flatSlopeDeadzone = 1.5f;
    [Range(0f, 1f)] public float downhillOverspeedFactor = 0.25f;
    public float overspeedSlopeHold = 2f;
    public float climbAssistReserve = 1.5f;
    [Range(0.05f, 1f)] public float climbAssistSpeedFraction = 0.35f;

    [Header("Ground contact")]
    public bool frictionlessCollider = true;
    public bool interpolateBody = true;
    public CollisionDetectionMode collisionMode = CollisionDetectionMode.ContinuousSpeculative;

    [Header("Ground stability (anti-vibration)")]
    public bool lockHeadingToSteering = true;
    [Min(0.5f)] public float headingResyncAngle = 4f;
    [Range(0f, 2f)] public float alignDeadzoneAngle = 0.35f;
    [Min(0f)] public float restVerticalSpeed = 0.25f;
    public bool freezePhysicsRotationWhenGrounded = true;

    [Header("Micro steps and terrain jitter")]
    [Min(0.1f)] public float stepHeightcap = 0.5f;
    [Min(0f)] public float microLipIgnoreHeight = 0.08f;
    [Min(0.001f)] public float microStepMinRise = 0.004f;
    [Min(0.002f)] public float stepProbeLowHeight = 0.012f;
    [Min(0f)] public float groundNormalNoiseAngle = 6f;
    [Min(0.5f)] public float groundNormalSlowRate = 5f;
    [Min(0.5f)] public float slopeAccelSmoothing = 8f;
    [Range(0f, 6f)] public float minFlatSlopeDeadzone = 3f;

    [Header("Ground clearance")]
    [Min(0f)] public float groundClearance = 0.025f;
    [Min(0f)] public float groundClearanceGain = 25f;
    [Min(0f)] public float groundClearanceMaxLift = 0.6f;

    [Header("Debug")]
    public bool showGroundDebug = false;

    [Header("Step up (low obstacles)")]
    public float stepLookAheadTime = 0.15f;
    public float stepUpMaxClimbSpeed = 5f;
    [Range(0.3f, 0.95f)] public float stepFaceMaxNormalY = 0.75f;

    [Header("Car and wall hits")]
    [Range(0.5f, 0.98f)] public float frontalCrashDot = 0.8f;
    public float carHitMinSpeed = 4f;
    public float carBounceFactor = 0.6f;
    public float carUpFactor = 0.4f;
    public float carSpinMultiplier = 1.8f;
    [Header("AI car hit limits")]
    [Range(0.5f, 2f)] public float aiHitMaxMassFactor = 1.25f;
    public float aiHitMaxTransferredSpeed = 9f;
    public float aiHitMaxBounceSpeed = 6f;
    public float aiHitMaxUpSpeed = 4f;
    public float aiHitMassUpBonus = 0.1f;
    public float aiHitMaxSpin = 7f;
    public float wallHardHitSpeed = 10f;
    public float wallExtraBounce = 3f;
    public float wallExtraSpin = 4f;

    private Vector3 smoothedGroundNormal = Vector3.up;
    private bool smoothedNormalValid;
    private float smoothedSlopeAccel;
    private float blockedTimer;
    private float ignoreBlockingUntil;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private readonly RaycastHit[] groundSampleHits = new RaycastHit[5];
    private Vector3 wallContactNormal;
    private float wallContactUntil;
    private Vector3 lowEdgeContactNormal;
    private float lowEdgeStepTargetY;
    private float lowEdgeStepUntil;
    private readonly RaycastHit[] stepHits = new RaycastHit[8];
    private float nextStepProbeTime;
    private float cachedStepProbeTime;
    private float cachedStepRise;
    private float cachedStepTimeToReach;
    private float cachedStepMoveSign;
    private bool cachedStepResult;
    private bool stepProbeCached;
    private bool headingValid;
    private float lockedYaw;
    private float lastWrittenYaw;
    private float lastBlockerContactTime = -10f;
    private int debugBlockedCuts;
    private float debugLastRatio;
    private float debugYawDevMax;
    private float debugTiltDevMax;
    private Vector3 lastWrittenUp = Vector3.up;
    private bool lastWrittenUpValid;
    private int debugGroundFlips;
    private bool debugPrevGrounded;
    private float debugWindowStart;
    private string debugText = string.Empty;

    private float VehicleStepMultiplier => rb == null ? 1f : Mathf.Lerp(0.9f, 1.35f, Mathf.InverseLerp(100f, 1500f, rb.mass));
    private float EffectiveMaxStepHeight => Mathf.Max(0.65f, Mathf.Min(maxStepHeight, stepHeightcap)) * VehicleStepMultiplier;
    private float SlopeStepHeightLimit => EffectiveMaxStepHeight * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(0.95f, 0.7f, smoothedNormalValid ? smoothedGroundNormal.y : 1f));
    private float EffectiveLowObstacleHeight => Mathf.Min(lowObstacleHeight, stepHeightcap + 0.05f);
    private float EffectiveMaxSlopeAngle => Mathf.Clamp(Mathf.Max(maxSlopeAngle, 68f), 0f, 89f);
    private float EffectiveDriftBoostMinDuration => Mathf.Min(driftBoostMinDuration, 0.45f);
    private float EffectiveDriftBoostInstantSpeed => Mathf.Max(driftBoostInstantSpeed, 2.5f);
    private float EffectiveDriftBoostBonus => Mathf.Max(driftBoostSpeedBonus, 3f);
    private float EffectiveDriftBoostAcceleration => Mathf.Max(driftBoostAcceleration, 18f);
    private float EffectiveDriftBoostDuration => Mathf.Max(driftBoostDuration, 1.25f);
    private float DriftBoostStrength => EffectiveDriftBoostDuration > 0f ? Mathf.Clamp01(driftBoostTimer / EffectiveDriftBoostDuration) : 0f;
    private float EffectiveMaxSpeed => currentMaxSpeed + EffectiveDriftBoostBonus * DriftBoostStrength;

    public bool IsGrounded { get; private set; }
    public bool IsDrifting { get; private set; }
    public bool IsWheelieing { get; private set; }

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        groundCollider = GetComponent<Collider>();
        normalConstraints = rb.constraints;
        autoCorrector = GetComponent<PlayerUprightAndShortcuts_AutoFallReset>();
        controls = KuuppaKartControls.EnsureInstance();
        stepAssist = GetComponent<CarStepAssist>();
        if (GetComponent<PlayerEngineSound>() == null)
            gameObject.AddComponent<PlayerEngineSound>();

        if (DifficultyManager.Instance != null && DifficultyManager.Instance.SelectedDifficulty == Difficulty.Hard)
            baseSpeed *= hardModeSpeedMultiplier;

        currentMaxSpeed = baseSpeed;
        rb.collisionDetectionMode = collisionMode;
        rb.maxDepenetrationVelocity = Mathf.Clamp(maxDepenetrationVelocity, 1f, 2f);
        rb.sleepThreshold = 0f;
        if (interpolateBody)
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        if (frictionlessCollider && groundCollider != null)
        {
            groundCollider.sharedMaterial = new PhysicsMaterial("PlayerNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        if (FindFirstObjectByType<Speedometer>() != null)
        {
            writeBoostText = false;
            if (uiText != null)
                uiText.text = string.Empty;
        }
    }

    private void Update()
    {
        float wheelieTarget = wheelieInsteadOfDrift && IsWheelieing ? 1f : 0f;
        float wheelieRate = wheelieTarget > wheelieAmount ? wheelieRiseSpeed : wheelieFallSpeed;
        wheelieAmount = Mathf.MoveTowards(wheelieAmount, wheelieTarget, Time.deltaTime * wheelieRate / Mathf.Max(1f, wheelieMaxPitch));

        if (GameManager.Instance == null || GameManager.Instance.Phase != RacePhase.Racing)
            return;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        if (controls.BoostPressed && !isBoosted && cooldownTimer <= 0f)
        {
            isBoosted = true;
            currentMaxSpeed = boostSpeed;
            boostTimer = boostDuration;
        }

        if (isBoosted)
        {
            boostTimer -= Time.deltaTime;
            if (boostTimer <= 0f)
            {
                isBoosted = false;
                currentMaxSpeed = baseSpeed;
                cooldownTimer = boostCooldown;
            }
        }
        else if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (uiText != null && writeBoostText)
        {
            if (isBoosted)
                uiText.text = "<mark>Boosted!</mark>";
            else if (cooldownTimer > 0f)
                uiText.text = $"<mark>{cooldownTimer:F1}s to the next boost!</mark>";
            else
                uiText.text = "<mark>Boost ready!</mark>";
        }
    }

    private void RegisterSteepTerrain(Collider collider, Vector3 normal)
    {
        if (!(collider is TerrainCollider) || Mathf.Abs(normal.y) >= Mathf.Cos(maxClimbAngle * Mathf.Deg2Rad))
            return;

        steepWallNormal = new Vector3(normal.x, 0f, normal.z).normalized;
        steepWallUntil = Time.time + 0.15f;
    }

    private void RegisterSteepContacts(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            Vector3 normal = Vector3.Dot(contact.normal, rb.worldCenterOfMass - contact.point) < 0f ? -contact.normal : contact.normal;
            RegisterSteepTerrain(collision.collider, normal);
        }
    }

    private void BlockSteepTerrain(float dt)
    {
        if (groundCollider == null)
            return;

        Vector3 velocity = rb.linearVelocity;
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        if (flat.sqrMagnitude > 0.01f)
        {
            Bounds bounds = groundCollider.bounds;
            Vector3 direction = flat.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            float reach = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z + flat.magnitude * dt * 2f + 0.2f;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 origin = bounds.center + side * (i * 0.5f);
                origin.y = bounds.min.y + wallProbeHeight;
                if (CastSolid(origin, direction, reach, out RaycastHit hit))
                    RegisterSteepTerrain(hit.collider, hit.normal);
            }
        }

        if (Time.time < steepWallUntil)
        {
            float intoWall = Vector3.Dot(flat, -steepWallNormal);
            if (intoWall > 0f)
                flat += steepWallNormal * intoWall;
            if (Vector3.Dot(transform.forward * forwardSpeed, -steepWallNormal) > 0f)
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, steepSlopeBraking * dt);
            velocity = new Vector3(flat.x, Mathf.Min(velocity.y, steepContactUpSpeed), flat.z);
        }

        velocity.y = Mathf.Min(velocity.y, maxUpSpeed);
        rb.linearVelocity = velocity;
    }

    private float ContactHeightAboveFloor(Vector3 worldPoint)
    {
        if (groundCollider == null)
            return worldPoint.y - rb.position.y;
        Vector3 up = transform.up;
        Vector3 lowestPoint = groundCollider.ClosestPoint(rb.worldCenterOfMass - up * 100f);
        return Vector3.Dot(worldPoint - lowestPoint, up);
    }

    private float GetCrashMassMultiplier()
    {
        return Mathf.Sqrt(Mathf.Max(0.01f, crashReferenceMass) / Mathf.Max(0.01f, rb.mass));
    }

    public void ReceiveAICollision(Rigidbody sourceBody, Vector3 hitDirection, float impactSpeed)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (rb == null || sourceBody == null || sourceBody.isKinematic || isStunned || crashCooldownTimer > 0f)
            return;

        Vector3 aiForward = sourceBody.transform.forward;
        Vector3 fromAIToPlayer = hitDirection;
        aiForward.y = 0f;
        fromAIToPlayer.y = 0f;
        if (aiForward.sqrMagnitude > 0.001f && fromAIToPlayer.sqrMagnitude > 0.001f)
        {
            aiForward.Normalize();
            fromAIToPlayer.Normalize();
            Vector3 relativeVelocity = rb.linearVelocity - sourceBody.linearVelocity;
            if (Vector3.Dot(aiForward, fromAIToPlayer) < -0.25f && Vector3.Dot(relativeVelocity, aiForward) > 0.5f)
                return;
        }

        float totalMass = Mathf.Max(0.01f, sourceBody.mass + rb.mass);
        float massFactor = Mathf.Min(2f * sourceBody.mass / totalMass, aiHitMaxMassFactor);
        float transferredSpeed = Mathf.Min(impactSpeed * massFactor, aiHitMaxTransferredSpeed);
        if (transferredSpeed < carHitMinSpeed)
            return;

        hitDirection.y = 0f;
        if (hitDirection.sqrMagnitude < 0.001f)
            hitDirection = -transform.forward;
        hitDirection.Normalize();

        float severity = Mathf.InverseLerp(carHitMinSpeed, Mathf.Max(carHitMinSpeed + 0.01f, crashFullSpeed), transferredSpeed);
        float massAdvantage = Mathf.InverseLerp(1f, 3f, sourceBody.mass / Mathf.Max(0.01f, rb.mass));
        if (autoCorrector != null)
            autoCorrector.Suspended = true;
        rb.constraints = RigidbodyConstraints.None;
        isStunned = true;
        stunTimer = Mathf.Lerp(minStunTime, maxStunTime, severity);
        crashCooldownTimer = stunTimer + crashCooldown;
        forwardSpeed = 0f;
        commandedXZ = Vector3.zero;
        intendedVelocity = Vector3.zero;
        driftVelocity = Vector3.zero;
        driftYawOffset = 0f;
        IsDrifting = false;
        ResetDriftTracking(true);
        blockedTimer = 0f;
        headingValid = false;
        float bounce = Mathf.Min(transferredSpeed * carBounceFactor, aiHitMaxBounceSpeed);
        float up = Mathf.Min(transferredSpeed * (carUpFactor + aiHitMassUpBonus * massAdvantage), aiHitMaxUpSpeed);
        float spin = Mathf.Min(Mathf.Lerp(minSpin, maxSpin, severity) * carSpinMultiplier, aiHitMaxSpin);
        rb.linearVelocity = hitDirection * bounce + Vector3.up * up;
        rb.angularVelocity = Random.onUnitSphere * spin;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (GameManager.Instance == null || GameManager.Instance.Phase != RacePhase.Racing)
            return;


        RegisterBlockerContact(collision);

        AICar hitAI = collision.collider.GetComponentInParent<AICar>();
        if (hitAI != null)
        {
            Vector3 hitDirection = hitAI.transform.position - transform.position;
            hitAI.ReceivePlayerImpact(rb, hitDirection, collision.relativeVelocity.magnitude);
            return;
        }

        RegisterSteepContacts(collision);
        bool stepEdge = !isStunned && SuppressLowEdgeBounce(collision);
        if (stepEdge)
            return;
        if (isStunned || crashCooldownTimer > 0f)
            return;
        RegisterWallContact(collision);

        CarIdentify otherCar = collision.collider.GetComponentInParent<CarIdentify>();
        bool hitCar = otherCar != null;
        Rigidbody otherBody = collision.rigidbody;
        if (otherBody != null && !otherBody.isKinematic && otherBody.mass < rb.mass * lightObjectMassRatio && !hitCar)
            return;

        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f)
            return;
        flatForward.Normalize();

        Vector3 away = Vector3.zero;
        float bestFrontAlignment = -1f;
        bool foundFrontalContact = false;
        float obstacleHeightLimit = Mathf.Max(0f, EffectiveLowObstacleHeight);
        float minimumContactHeight = Mathf.Max(obstacleHeightLimit + 0.2f, 0.5f);
        float walkableNormalY = Mathf.Min(groundNormalY, Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad)) - 0.05f;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint candidate = collision.GetContact(i);
            Vector3 candidateAway = candidate.normal;
            Vector3 towardPlayer = rb.worldCenterOfMass - candidate.point;
            if (Vector3.Dot(candidateAway, towardPlayer) < 0f)
                candidateAway = -candidateAway;
            if (IsDriveableTerrainNormal(collision.collider, candidateAway) ||
                candidateAway.y >= walkableNormalY ||
                ContactHeightAboveFloor(candidate.point) < minimumContactHeight)
                continue;

            Vector3 candidateAwayFlat = new Vector3(candidateAway.x, 0f, candidateAway.z);
            if (candidateAwayFlat.sqrMagnitude < 0.001f)
                continue;
            candidateAwayFlat.Normalize();
            float frontAlignment = Vector3.Dot(candidateAwayFlat, -flatForward);
            if (frontAlignment < frontalCrashDot)
                continue;
            if (frontAlignment > bestFrontAlignment)
            {
                bestFrontAlignment = frontAlignment;
                away = candidateAwayFlat;
                foundFrontalContact = true;
            }
        }

        if (!foundFrontalContact)
            return;
        if (!hitCar && collision.rigidbody == null && !ConfirmWallAhead(away))
            return;

        Vector3 otherVel = Vector3.zero;
        if (hitCar)
        {
            AICar ai = otherCar.GetComponent<AICar>();
            if (ai != null)
                otherVel = ai.CurrentVelocity;
            else if (otherBody != null)
                otherVel = otherBody.linearVelocity;
        }
        else if (otherBody != null)
            otherVel = otherBody.linearVelocity;

        float intoWall = Mathf.Max(0f, Vector3.Dot(intendedVelocity - otherVel, -away));
        float rawImpactSpeed = Mathf.Max(intoWall, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, away)));
        float impactSpeed = rawImpactSpeed * GetCrashMassMultiplier();
        float minSpeed = hitCar ? carHitMinSpeed : crashMinSpeed;
        if (impactSpeed < minSpeed)
            return;

        float severity = Mathf.InverseLerp(minSpeed, Mathf.Max(minSpeed + 0.01f, crashFullSpeed), impactSpeed);

        if (autoCorrector != null)
            autoCorrector.Suspended = true;

        rb.constraints = RigidbodyConstraints.None;
        isStunned = true;
        stunTimer = Mathf.Lerp(minStunTime, maxStunTime, severity);
        crashCooldownTimer = stunTimer + crashCooldown;
        forwardSpeed = 0f;
        commandedXZ = Vector3.zero;
        driftVelocity = Vector3.zero;
        driftYawOffset = 0f;
        IsDrifting = false;
        ResetDriftTracking(true);
        blockedTimer = 0f;
        headingValid = false;

        float bounce = impactSpeed * (hitCar ? carBounceFactor : bounceFactor);
        float up = impactSpeed * (hitCar ? carUpFactor : upFactor);
        float spin = Mathf.Lerp(minSpin, maxSpin, severity);
        if (hitCar)
            spin *= carSpinMultiplier;
        else if (impactSpeed >= wallHardHitSpeed)
        {
            bounce += wallExtraBounce * severity;
            spin += wallExtraSpin * severity;
        }

        rb.linearVelocity = away * bounce + Vector3.up * up;
        rb.angularVelocity = Random.onUnitSphere * spin;
    }

    private void OnCollisionStay(Collision collision)
    {
        if (GameManager.Instance == null || GameManager.Instance.Phase != RacePhase.Racing)
            return;

        RegisterSteepContacts(collision);
        RegisterBlockerContact(collision);

        if (isStunned)
            return;

        bool stepEdge = SuppressLowEdgeBounce(collision);
        if (!stepEdge)
            RegisterWallContact(collision);
    }

    private void RegisterBlockerContact(Collision collision)
    {
        if (rb == null)
            return;

        float walkableNormalY = Mathf.Min(groundNormalY, Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad)) - 0.05f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (ContactHeightAboveFloor(contact.point) < microLipIgnoreHeight)
                continue;
            Vector3 normal = contact.normal;
            if (Vector3.Dot(normal, rb.worldCenterOfMass - contact.point) < 0f)
                normal = -normal;
            if (normal.y >= walkableNormalY || IsDriveableTerrainNormal(collision.collider, normal))
                continue;

            lastBlockerContactTime = Time.time;
            return;
        }
    }

    private void RegisterWallContact(Collision collision)
    {
        if (rb == null || collision.collider == null)
            return;
        if (collision.collider.GetComponentInParent<CarIdentify>() != null)
            return;

        Rigidbody otherBody = collision.rigidbody;
        if (otherBody != null && !otherBody.isKinematic && otherBody.mass < rb.mass * lightObjectMassRatio)
            return;

        float walkableNormalY = Mathf.Min(groundNormalY, Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad)) - 0.05f;
        float wallContactMinHeight = Mathf.Max(0.15f, EffectiveLowObstacleHeight);
        Vector3 preferredMotion = new Vector3(intendedVelocity.x, 0f, intendedVelocity.z);
        if (preferredMotion.sqrMagnitude < 0.04f)
            preferredMotion = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        float bestScore = -1f;
        Vector3 bestNormal = Vector3.zero;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (ContactHeightAboveFloor(contact.point) < wallContactMinHeight)
                continue;

            Vector3 normal = contact.normal;
            if (Vector3.Dot(normal, rb.worldCenterOfMass - contact.point) < 0f)
                normal = -normal;
            if (IsDriveableTerrainNormal(collision.collider, normal) || normal.y >= walkableNormalY)
                continue;

            Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z);
            if (flatNormal.sqrMagnitude < 0.01f)
                continue;
            flatNormal.Normalize();

            float score = preferredMotion.sqrMagnitude > 0.04f ? Vector3.Dot(preferredMotion.normalized, -flatNormal) : 0f;
            if (score > bestScore)
            {
                bestScore = score;
                bestNormal = flatNormal;
            }
        }

        if (bestNormal.sqrMagnitude < 0.5f)
            return;
        if (TryGetStepSurface(-bestNormal, out _, out _))
            return;

        wallContactNormal = bestNormal;
        wallContactUntil = Time.time + Mathf.Max(0.08f, Time.fixedDeltaTime * 3f);
    }

    private bool IsPushingIntoWall(float input, Vector3 flatForward, out Vector3 wallNormal)
    {
        wallNormal = wallContactNormal;
        if (Time.time > wallContactUntil || wallContactNormal.sqrMagnitude < 0.5f)
            return false;

        Vector3 intoWall = -wallContactNormal;
        bool inputIntoWall = Mathf.Abs(input) > 0.1f &&
            Vector3.Dot(flatForward * Mathf.Sign(input), intoWall) > 0.35f;
        bool speedIntoWall = Mathf.Abs(forwardSpeed) > 0.2f &&
            Vector3.Dot(flatForward * Mathf.Sign(forwardSpeed), intoWall) > 0.35f;

        Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        bool velocityIntoWall = Vector3.Dot(horizontalVelocity, intoWall) > 0.15f;
        return inputIntoWall || speedIntoWall || velocityIntoWall;
    }

    private bool SuppressLowEdgeBounce(Collision collision)
    {
        if (rb == null || groundCollider == null)
            return false;
        if (collision.collider is TerrainCollider || collision.collider.GetComponentInParent<CarIdentify>() != null)
            return false;

        Rigidbody otherBody = collision.rigidbody;
        if (otherBody != null && !otherBody.isKinematic && otherBody.mass < rb.mass * lightObjectMassRatio)
            return false;

        Vector3 downFromCenter = rb.worldCenterOfMass - transform.up * 100f;
        Vector3 lowestPoint = groundCollider.ClosestPoint(downFromCenter);
        float lowestPointHeight = Vector3.Dot(lowestPoint - rb.worldCenterOfMass, transform.up);
        float contactBand = Mathf.Clamp(Mathf.Max(EffectiveLowObstacleHeight + 0.2f, 0.45f), 0.45f, 0.7f);
        Vector3 motion = new Vector3(intendedVelocity.x, 0f, intendedVelocity.z);
        if (motion.sqrMagnitude < 0.04f)
            motion = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (motion.sqrMagnitude < 0.04f)
            motion = new Vector3(transform.forward.x, 0f, transform.forward.z);

        bool foundLowSideContact = false;
        bool foundStepEdge = false;
        Vector3 selectedNormal = Vector3.zero;
        float selectedStepRise = 0f;
        float bestMotionScore = -1f;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            float contactHeight = Vector3.Dot(contact.point - rb.worldCenterOfMass, transform.up);
            if (contactHeight > lowestPointHeight + contactBand)
                continue;

            Vector3 normal = contact.normal;
            if (Vector3.Dot(normal, rb.worldCenterOfMass - contact.point) < 0f)
                normal = -normal;
            Vector3 flatNormal = Vector3.ProjectOnPlane(normal, transform.up);
            if (flatNormal.sqrMagnitude < 0.12f)
                continue;
            flatNormal.Normalize();

            Vector3 directionIntoEdge = -flatNormal;
            float motionScore = Vector3.Dot(motion.normalized, directionIntoEdge);
            if (motionScore < 0.1f)
                continue;

            foundLowSideContact = true;
            if (motionScore <= bestMotionScore)
                continue;

            if (TryGetStepSurface(directionIntoEdge, out _, out float stepRise))
            {
                foundStepEdge = true;
                bestMotionScore = motionScore;
                selectedNormal = flatNormal;
                selectedStepRise = stepRise;
            }
        }

        if (!foundLowSideContact || !foundStepEdge)
            return false;

        lowEdgeContactNormal = selectedNormal;
        lowEdgeStepTargetY = rb.position.y + selectedStepRise;
        lowEdgeStepUntil = Time.time + 0.45f;
        ignoreBlockingUntil = Mathf.Max(ignoreBlockingUntil, lowEdgeStepUntil);
        blockedTimer = 0f;
        Vector3 velocity = rb.linearVelocity;
        velocity.y = Mathf.Max(velocity.y, Mathf.Min(1f, 0.2f + selectedStepRise * 1.1f));
        rb.linearVelocity = velocity;

        Vector3 angular = rb.angularVelocity;
        angular.x = 0f;
        angular.z = 0f;
        rb.angularVelocity = angular;
        return true;
    }

    private static bool IsDriveableTerrainNormal(Collider collider, Vector3 normal)
    {
        return collider is TerrainCollider;
    }

    private bool ConfirmWallAhead(Vector3 away)
    {
        if (groundCollider == null)
            return true;

        Bounds bounds = groundCollider.bounds;
        Vector3 center = rb.worldCenterOfMass;
        Vector3 toward = -away;
        Vector3 side = Vector3.Cross(Vector3.up, away);
        float reach = Mathf.Abs(away.x) * bounds.extents.x + Mathf.Abs(away.z) * bounds.extents.z + 0.6f;
        float walkableNormalY = Mathf.Min(groundNormalY, Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad)) - 0.05f;
        float highY = bounds.min.y + Mathf.Max(EffectiveLowObstacleHeight, 0.2f) + 0.2f;

        for (int h = 0; h < 2; h++)
        {
            float y = h == 0 ? highY : center.y;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 origin = new Vector3(center.x, y, center.z) + side * (i * 0.4f) + away * 0.5f;
                if (!CastSolid(origin, toward, reach + 0.5f, out RaycastHit hit))
                    continue;
                if (IsDriveableTerrainNormal(hit.collider, hit.normal) || hit.normal.y >= walkableNormalY)
                    continue;
                Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (flatNormal.sqrMagnitude < 0.01f)
                    continue;
                if (Vector3.Dot(flatNormal.normalized, away) > 0.3f)
                    return true;
            }
        }
        return false;
    }

    private bool TryGetStepSurface(Vector3 direction, out RaycastHit hit, out float stepRise)
    {
        hit = default;
        stepRise = 0f;
        if (groundCollider == null || direction.sqrMagnitude < 0.001f)
            return false;

        direction.y = 0f;
        direction.Normalize();
        Bounds bounds = groundCollider.bounds;
        float frontExtent = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
        Vector3 targetPoint = rb.position + direction * (frontExtent + 0.12f);
        Vector3 origin = targetPoint + Vector3.up * (groundCheckHeight + Mathf.Max(0.1f, EffectiveMaxStepHeight));
        float rayDistance = groundCheckHeight + Mathf.Max(0.1f, EffectiveMaxStepHeight) + groundSnapDistance + 0.35f;

        if (!ProbeGround(origin, rayDistance, out hit))
            return false;
        if (hit.normal.y < Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad) - 0.02f)
            return false;

        Vector3 slopeNormal = smoothedNormalValid ? smoothedGroundNormal : Vector3.up;
        if (slopeNormal.y < 0.25f)
            slopeNormal = Vector3.up;
        Vector3 bottom = groundCollider.ClosestPoint(rb.position - transform.up * 100f);
        Vector3 delta = targetPoint - rb.position;
        delta.y = 0f;
        float expectedGroundY = bottom.y - (slopeNormal.x * delta.x + slopeNormal.z * delta.z) / slopeNormal.y;
        stepRise = hit.point.y - expectedGroundY;
        return stepRise > microStepMinRise && stepRise <= SlopeStepHeightLimit + 0.05f;
    }

    private void ApplyGroundClearance(RaycastHit groundHit, Vector3 groundNormal)
    {
        if (groundClearance <= 0f || groundCollider == null)
            return;

        Vector3 lowestPoint = groundCollider.ClosestPoint(rb.worldCenterOfMass - groundNormal * 100f);
        float gap = Vector3.Dot(lowestPoint - groundHit.point, groundNormal);
        if (gap >= groundClearance)
            return;

        float lift = Mathf.Min(groundClearanceMaxLift, (groundClearance - gap) * groundClearanceGain);
        Vector3 velocity = rb.linearVelocity;
        if (velocity.y < lift)
        {
            velocity.y = lift;
            rb.linearVelocity = velocity;
        }
    }

    private bool ApplyStepAssist(float input, Vector3 flatForward)
    {
        if (Time.time > lowEdgeStepUntil || lowEdgeContactNormal.sqrMagnitude < 0.5f)
            return false;

        float directionSign = Mathf.Abs(input) > 0.1f ? Mathf.Sign(input) : Mathf.Sign(forwardSpeed);
        if (Mathf.Abs(directionSign) < 0.5f)
            return false;

        Vector3 driveDirection = flatForward * directionSign;
        if (Vector3.Dot(driveDirection, -lowEdgeContactNormal) < 0.1f)
            return false;

        float remainingRise = lowEdgeStepTargetY - rb.position.y;
        if (remainingRise <= microStepMinRise || remainingRise > SlopeStepHeightLimit + 0.05f)
            return false;

        float climbVelocity = Mathf.Clamp(remainingRise / (Time.fixedDeltaTime * 3f), 0.12f, Mathf.Max(0.6f, stepClimbSpeed * VehicleStepMultiplier));
        Vector3 velocity = rb.linearVelocity;
        velocity.y = Mathf.Max(velocity.y, climbVelocity);
        rb.linearVelocity = velocity;
        return true;
    }

    private void FixedUpdate()
    {
        IsGrounded = false;
        if (GameManager.Instance == null || GameManager.Instance.Phase != RacePhase.Racing)
        {
            driftVelocity = Vector3.zero;
            IsDrifting = false;
            IsWheelieing = false;
            ResetDriftTracking(true);
            headingValid = false;
            if (GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Countdown)
                HoldForCountdown();
            return;
        }

        if (countdownHeld)
            ReleaseCountdownHold();

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();
        float dt = Time.fixedDeltaTime;
        driftBoostTimer = Mathf.Max(0f, driftBoostTimer - dt);
        driftBoostCooldownTimer = Mathf.Max(0f, driftBoostCooldownTimer - dt);
        if (crashCooldownTimer > 0f)
            crashCooldownTimer -= dt;

        if (isStunned)
        {
            headingValid = false;
            IsWheelieing = false;
            ResetDriftTracking(true);
            stunTimer -= dt;
            if (stunTimer <= 0f)
            {
                isStunned = false;
                rb.constraints = normalConstraints;
                if (autoCorrector != null)
                    autoCorrector.Suspended = false;
            }
            return;
        }

        if (autoCorrector != null && (autoCorrector.IsAutoCorrecting || autoCorrector.IsFallResetting))
        {
            forwardSpeed = 0f;
            intendedVelocity = Vector3.zero;
            commandedXZ = Vector3.zero;
            driftVelocity = Vector3.zero;
            driftYawOffset = 0f;
            IsDrifting = false;
            IsWheelieing = false;
            ResetDriftTracking(true);
            blockedTimer = 0f;
            headingValid = false;
            return;
        }

        float input = controls != null ? controls.MoveVertical : 0f;
        float steeringInput = controls != null ? controls.MoveHorizontal : 0f;
        float turn = steeringInput * turnSpeed * dt;
        Vector3 rawForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        bool rawForwardOk = rawForward.sqrMagnitude > 0.01f;
        Vector3 flatForward = rawForwardOk ? rawForward.normalized : Vector3.forward;

        bool yawLocked = false;
        if (lockHeadingToSteering && rawForwardOk)
        {
            float physicalYaw = Mathf.Atan2(flatForward.x, flatForward.z) * Mathf.Rad2Deg;
            if (!headingValid)
            {
                lockedYaw = physicalYaw;
                lastWrittenYaw = physicalYaw;
                headingValid = true;
            }
            else
            {
                float deviation = Mathf.DeltaAngle(lastWrittenYaw, physicalYaw);
                debugYawDevMax = Mathf.Max(debugYawDevMax, Mathf.Abs(deviation));
                if (Mathf.Abs(deviation) > Mathf.Max(0.5f, headingResyncAngle))
                    lockedYaw += deviation;
            }
            flatForward = Quaternion.Euler(0f, lockedYaw, 0f) * Vector3.forward;
            yawLocked = true;
        }
        else
            headingValid = false;

        RaycastHit groundHit = default;
        bool grounded = ProbeGroundSurface(flatForward, out groundHit);
        if (!grounded)
        {
            yawLocked = false;
            headingValid = false;
        }

        if (lastWrittenUpValid)
            debugTiltDevMax = Mathf.Max(debugTiltDevMax, Vector3.Angle(transform.up, lastWrittenUp));

        if (freezePhysicsRotationWhenGrounded)
        {
            RigidbodyConstraints wanted = grounded ? normalConstraints | RigidbodyConstraints.FreezeRotation : normalConstraints;
            if (rb.constraints != wanted)
                rb.constraints = wanted;
        }
        Vector3 groundNormal = SmoothGroundNormal(grounded ? groundHit.normal.normalized : Vector3.up, grounded, dt);
        Vector3 driveNormal = ApplySlopeDeadzone(groundNormal);

        IsGrounded = grounded;
         if (stepAssist == null)
            stepAssist = GetComponent<CarStepAssist>();
        Vector3 blockingWallNormal = Vector3.zero;
        bool blockedByWall = (stepAssist == null || !stepAssist.IsAssisting) && IsPushingIntoWall(input, flatForward, out blockingWallNormal);
        if (blockedByWall)
        {
            forwardSpeed = 0f;
            driftVelocity = Vector3.zero;
            IsDrifting = false;
            blockedTimer = 0f;
            Vector3 velocity = rb.linearVelocity;
            Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 intoWall = -blockingWallNormal;
            float intoWallSpeed = Vector3.Dot(horizontalVelocity, intoWall);
            if (intoWallSpeed > 0f)
                horizontalVelocity -= intoWall * intoWallSpeed;
            velocity.x = horizontalVelocity.x;
            velocity.z = horizontalVelocity.z;
            rb.linearVelocity = velocity;
        }
        else
            UpdateBlockedSpeed(dt, grounded);

        Vector3 slopeForward = flatForward;
        float slopeAccel = 0f;
        if (grounded)
        {
            Vector3 projectedSlopeForward = Vector3.ProjectOnPlane(flatForward, driveNormal);
            if (projectedSlopeForward.sqrMagnitude > 0.0001f)
                slopeForward = projectedSlopeForward.normalized;

            slopeAccel = Vector3.Dot(Physics.gravity, slopeForward) * Mathf.Max(0f, slopeGravityMultiplier);

            if (isBoosted)
                slopeAccel *= boostSlopeFactor;
        }

        smoothedSlopeAccel = grounded ? Mathf.Lerp(smoothedSlopeAccel, slopeAccel, 1f - Mathf.Exp(-slopeAccelSmoothing * dt)) : 0f;
        slopeAccel = smoothedSlopeAccel;

        if (blockedByWall)
            forwardSpeed = 0f;
        else
            UpdateForwardSpeed(input, dt, slopeAccel, grounded);

        IsDrifting = !wheelieInsteadOfDrift && !blockedByWall && controls != null && controls.DriftHeld && grounded && forwardSpeed >= driftMinSpeed && Mathf.Abs(steeringInput) >= driftTurnThreshold;
        IsWheelieing = wheelieInsteadOfDrift && !blockedByWall && controls != null && controls.DriftHeld && grounded && input > 0.1f && forwardSpeed >= wheelieMinSpeed;

        float trickBoostMinDuration = wheelieInsteadOfDrift ? wheelieBoostMinDuration : EffectiveDriftBoostMinDuration;
        if (IsDrifting || IsWheelieing)
        {
            driftRunTimer += dt;
            wasDrifting = true;
        }
        else if (wasDrifting)
        {
            if (!blockedByWall && driftRunTimer >= trickBoostMinDuration && driftBoostCooldownTimer <= 0f)
            {
                driftBoostTimer = EffectiveDriftBoostDuration;
                driftBoostCooldownTimer = driftBoostCooldown;
                forwardSpeed = Mathf.Min(
                    forwardSpeed + EffectiveDriftBoostInstantSpeed,
                    currentMaxSpeed + EffectiveDriftBoostBonus
                );
            }

            driftRunTimer = 0f;
            wasDrifting = false;
        }

        if (driftBoostTimer > 0f && !isBoosted && !blockedByWall && input >= -0.1f && forwardSpeed > 0f)
        {
            float driftBoostTarget = currentMaxSpeed + EffectiveDriftBoostBonus * DriftBoostStrength;
            if (forwardSpeed < driftBoostTarget)
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, driftBoostTarget, EffectiveDriftBoostAcceleration * dt);
        }

        Vector3 surfaceRight = Vector3.Cross(Vector3.up, flatForward).normalized;

        if (IsDrifting)
        {
            float speedFactor = Mathf.InverseLerp(
                driftMinSpeed,
                Mathf.Max(driftMinSpeed + 0.01f, EffectiveMaxSpeed),
                forwardSpeed
            );
            Vector3 targetDriftVelocity = -surfaceRight * (Mathf.Sign(steeringInput) * driftLateralSpeed * speedFactor);
            driftVelocity = Vector3.MoveTowards(driftVelocity, targetDriftVelocity, driftLateralAcceleration * dt);
        }
        else
        {
            float recoveryGrip = grounded ? driftRecoveryGrip : driftRecoveryGrip * 0.25f;
            driftVelocity = Vector3.MoveTowards(driftVelocity, Vector3.zero, recoveryGrip * dt);
        }

        Vector3 desired = flatForward * forwardSpeed + driftVelocity;
        OnSteepSlope = grounded && Vector3.Angle(Vector3.up, groundHit.normal) > maxClimbAngle;
        if (OnSteepSlope)
        {
            Vector3 uphill = new Vector3(-groundHit.normal.x, 0f, -groundHit.normal.z).normalized;
            desired -= uphill * Mathf.Max(0f, Vector3.Dot(desired, uphill));
            if (Vector3.Dot(flatForward * forwardSpeed, uphill) > 0f)
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, steepSlopeBraking * dt);
        }

        if (grounded)
        {
            float normalY = Mathf.Max(0.1f, driveNormal.y);
            float intoGround = Mathf.Min(0f, Vector3.Dot(rb.linearVelocity, driveNormal));
            if (intoGround > -restVerticalSpeed)
                intoGround = 0f;
            desired.y = (intoGround - driveNormal.x * desired.x - driveNormal.z * desired.z) / normalY;
            if (desired.y > maxUpSpeed)
                desired *= maxUpSpeed / desired.y;
            rb.linearVelocity = desired;
            ApplyGroundClearance(groundHit, groundNormal);
        }
        else
        {
            Vector3 velocity = rb.linearVelocity;
            velocity.x = desired.x;
            velocity.z = desired.z;
            rb.linearVelocity = velocity;
        }

        if (!OnSteepSlope)
        {
            ApplyStepAssist(input, flatForward);
            ApplyStepUp(input, dt, grounded ? desired.y : 0f);
        }
        BlockSteepTerrain(dt);

        intendedVelocity = desired;
        commandedXZ = new Vector3(desired.x, 0f, desired.z);
        float targetDriftYawOffset = IsDrifting ? steeringInput * driftBodyAngle : 0f;
        float previousDriftYawOffset = driftYawOffset;
        driftYawOffset = Mathf.MoveTowards(driftYawOffset, targetDriftYawOffset, driftBodyYawSpeed * dt);
        float turnMultiplier = IsDrifting ? driftYawMultiplier : (IsWheelieing ? wheelieTurnMultiplier : 1f);
        float driftYawDelta = driftYawOffset - previousDriftYawOffset;
        float yawDelta = turn * turnMultiplier + driftYawDelta;
        if (yawLocked)
            lockedYaw += yawDelta;

        Quaternion rot = rb.rotation * Quaternion.Euler(0f, yawDelta, 0f);
        if (grounded)
        {
            Vector3 currentUp = rot * Vector3.up;
            float tiltError = Vector3.Angle(currentUp, groundNormal);
            Vector3 newUp = tiltError <= alignDeadzoneAngle ? groundNormal : Vector3.Slerp(currentUp, groundNormal, 1f - Mathf.Exp(-alignSharpness * dt)).normalized;

            if (yawLocked)
            {
                Vector3 heading = Quaternion.Euler(0f, lockedYaw, 0f) * Vector3.forward;
                Vector3 onPlane = Vector3.ProjectOnPlane(heading, newUp);
                rot = onPlane.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(onPlane.normalized, newUp) : Quaternion.FromToRotation(currentUp, newUp) * rot;
            }
            else
                rot = Quaternion.FromToRotation(currentUp, newUp) * rot;

            rb.angularVelocity = Vector3.zero;
        }

        lastWrittenUp = rot * Vector3.up;
        lastWrittenUpValid = grounded;

        if (yawLocked)
        {
            Vector3 writtenForward = rot * Vector3.forward;
            writtenForward.y = 0f;
            if (writtenForward.sqrMagnitude > 0.0001f)
                lastWrittenYaw = Mathf.Atan2(writtenForward.x, writtenForward.z) * Mathf.Rad2Deg;
        }
        rb.MoveRotation(rot);
    }

    private void OnGUI()
    {
        if (showGroundDebug)
            GUI.Label(new Rect(12f, 12f, 520f, 150f), debugText);
    }

    private Vector3 SmoothGroundNormal(Vector3 rawNormal, bool grounded, float dt)
    {
        if (!grounded)
        {
            smoothedNormalValid = false;
            return rawNormal;
        }
        if (!smoothedNormalValid)
        {
            smoothedGroundNormal = rawNormal;
            smoothedNormalValid = true;
            return rawNormal;
        }
        float angle = Vector3.Angle(smoothedGroundNormal, rawNormal);
        float rate = angle > groundNormalNoiseAngle ? Mathf.Max(alignSharpness * 2f, groundNormalSlowRate) : groundNormalSlowRate;
        smoothedGroundNormal = Vector3.Slerp(smoothedGroundNormal, rawNormal, 1f - Mathf.Exp(-rate * dt)).normalized;
        return smoothedGroundNormal;
    }

    private Vector3 ApplySlopeDeadzone(Vector3 normal)
    {
        float deadzone = Mathf.Max(flatSlopeDeadzone, minFlatSlopeDeadzone);
        if (deadzone <= 0f)
            return normal;
        float angle = Vector3.Angle(Vector3.up, normal);
        if (angle <= deadzone)
            return Vector3.up;
        float effective = (angle - deadzone) * Mathf.Deg2Rad;
        return Vector3.RotateTowards(Vector3.up, normal, effective, 0f).normalized;
    }

    private void ApplyStepUp(float input, float dt, float baseVerticalVelocity)
    {
        float moveSign = Mathf.Abs(forwardSpeed) > 0.2f ? Mathf.Sign(forwardSpeed) : (Mathf.Abs(input) > 0.1f ? Mathf.Sign(input) : 0f);
        if (moveSign == 0f)
        {
            stepProbeCached = false;
            return;
        }

        if (!GetStepAheadCached(moveSign, Mathf.Abs(forwardSpeed), out float rise, out float timeToReach))
            return;

        float climb = Mathf.Clamp(rise / Mathf.Max(timeToReach, 0.06f), 0.12f, Mathf.Max(0.5f, stepUpMaxClimbSpeed * VehicleStepMultiplier));
        climb = Mathf.Min(climb, rise / dt);

        Vector3 velocity = rb.linearVelocity;
        float target = baseVerticalVelocity + climb;
        if (velocity.y < target)
        {
            velocity.y = target;
            rb.linearVelocity = velocity;
        }
        ignoreBlockingUntil = Mathf.Max(ignoreBlockingUntil, Time.time + 0.1f);
    }

    private bool GetStepAheadCached(float moveSign, float speedAbs, out float rise, out float timeToReach)
    {
        bool directionChanged = !stepProbeCached || Mathf.Sign(moveSign) != Mathf.Sign(cachedStepMoveSign);
        if (directionChanged || Time.time >= nextStepProbeTime)
        {
            cachedStepResult = DetectStepAhead(moveSign, speedAbs, out cachedStepRise, out cachedStepTimeToReach);
            cachedStepMoveSign = moveSign;
            cachedStepProbeTime = Time.time;
            float interval = cachedStepResult ? 0.04f : 0.08f;
            nextStepProbeTime = Time.time + interval;
            stepProbeCached = true;
        }

        rise = cachedStepRise;
        timeToReach = Mathf.Max(0.06f, cachedStepTimeToReach - (Time.time - cachedStepProbeTime));
        return cachedStepResult;
    }

    private bool CastSolid(Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
    {
        best = default;
        if (distance <= 0.001f)
            return false;
        int count = Physics.RaycastNonAlloc(origin, direction, stepHits, distance, groundMask, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = stepHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
                continue;
            if (hit.collider.attachedRigidbody != null)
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

    private bool DetectStepAhead(float moveSign, float speedAbs, out float rise, out float timeToReach)
    {
        rise = 0f;
        timeToReach = 0f;
        if (groundCollider == null)
            return false;

        Transform t = transform;
        Vector3 flatMove = t.forward * moveSign;
        flatMove.y = 0f;
        if (flatMove.sqrMagnitude < 0.0001f)
            return false;
        flatMove.Normalize();
        Vector3 up = t.up;
        Vector3 right = t.right;
        Vector3 dir = flatMove;
        if (IsGrounded)
        {
            Vector3 slopeNormal0 = smoothedNormalValid && smoothedGroundNormal.y > 0.25f ? smoothedGroundNormal : up;
            Vector3 alongSlope = Vector3.ProjectOnPlane(flatMove, slopeNormal0);
            if (alongSlope.sqrMagnitude > 0.0001f)
            {
                dir = alongSlope.normalized;
                up = slopeNormal0;
                right = Vector3.Cross(up, dir).normalized;
            }
        }

        float halfLength;
        float halfWidth;
        float halfHeight;
        Vector3 center;
        if (groundCollider is BoxCollider box)
        {
            Vector3 scale = t.lossyScale;
            halfLength = box.size.z * 0.5f * Mathf.Abs(scale.z);
            halfWidth = box.size.x * 0.5f * Mathf.Abs(scale.x);
            halfHeight = box.size.y * 0.5f * Mathf.Abs(scale.y);
            center = t.TransformPoint(box.center);
        }
        else
        {
            Bounds b = groundCollider.bounds;
            halfLength = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
            halfWidth = Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.z) * b.extents.z;
            halfHeight = b.extents.y;
            center = b.center;
        }

        Vector3 flatDir = flatMove;

        float maxRise = Mathf.Max(0.1f, SlopeStepHeightLimit);
        float lowHeight = Mathf.Max(0.002f, stepProbeLowHeight);
        float highHeight = maxRise + 0.08f;
        float lead = Mathf.Clamp(speedAbs * Mathf.Max(0.02f, stepLookAheadTime), 0.3f, 2.5f);
        float rayLength = halfLength + lead;
        Vector3 bottomCenter = center - up * halfHeight;

        bool found = false;
        float bestRise = 0f;
        float bestGap = 0f;
        for (int i = 0; i < 3; i++)
        {
            float lateral = (i == 0 ? 0f : (i == 1 ? 1f : -1f)) * halfWidth * 0.85f;
            Vector3 basePoint = bottomCenter + right * lateral;

            if (!CastSolid(basePoint + up * lowHeight, dir, rayLength, out RaycastHit low) || low.collider is TerrainCollider)
                continue;

            Vector3 highOrigin = basePoint + up * highHeight;
            if (CastSolid(highOrigin, dir, low.distance + 0.3f, out _))
                continue;

            float topStartY = (highOrigin + dir * low.distance).y + 0.1f;
            Vector3 topOrigin = low.point + flatDir * 0.12f;
            topOrigin.y = topStartY;
            if (!CastSolid(topOrigin, Vector3.down, topStartY - low.point.y + 0.05f, out RaycastHit top))
                continue;
            if (top.normal.y < 0.5f)
                continue;

            Vector3 stepContactPoint = basePoint + dir * low.distance;
            Vector3 slopeNormal = smoothedNormalValid ? smoothedGroundNormal : Vector3.up;
            if (slopeNormal.y < 0.25f)
                slopeNormal = Vector3.up;
            Vector3 slopeDelta = stepContactPoint - bottomCenter;
            slopeDelta.y = 0f;
            float expectedGroundY = bottomCenter.y - (slopeNormal.x * slopeDelta.x + slopeNormal.z * slopeDelta.z) / slopeNormal.y;
            float needed = top.point.y + 0.02f - expectedGroundY;
            if (needed <= microStepMinRise || needed > maxRise + 0.05f)
                continue;

            if (!found || needed > bestRise)
            {
                found = true;
                bestRise = needed;
                bestGap = Mathf.Max(0f, low.distance - halfLength);
            }
        }

        if (!found)
            return false;

        rise = bestRise;
        timeToReach = bestGap / Mathf.Max(speedAbs, 0.5f);
        return true;
    }

    private bool ProbeGroundSurface(Vector3 flatForward, out RaycastHit bestHit)
    {
        bestHit = default;
        int count = 0;
        float forwardOffset = Mathf.Clamp(lookAhead * 0.45f, 0.25f, 0.9f);
        Vector3 flatRight = new Vector3(transform.right.x, 0f, transform.right.z);
        flatRight = flatRight.sqrMagnitude > 0.0001f ? flatRight.normalized : Vector3.right;
        float rayDistance = groundCheckHeight + groundSnapDistance + Mathf.Max(0f, EffectiveMaxStepHeight) + 0.35f;

        CollectGroundSample(Vector3.zero, rayDistance, ref count);
        CollectGroundSample(flatForward * forwardOffset, rayDistance, ref count);
        CollectGroundSample(-flatForward * forwardOffset, rayDistance, ref count);
        CollectGroundSample(flatRight * groundProbeSideOffset, rayDistance, ref count);
        CollectGroundSample(-flatRight * groundProbeSideOffset, rayDistance, ref count);

        if (count == 0)
            return false;

        float nearestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (groundSampleHits[i].distance < nearestDistance)
            {
                nearestDistance = groundSampleHits[i].distance;
                bestHit = groundSampleHits[i];
            }
        }

        Vector3 normalSum = Vector3.zero;
        int normalCount = 0;
        float normalRange = Mathf.Max(0.15f, Mathf.Max(0f, EffectiveMaxStepHeight) * 0.5f);
        for (int i = 0; i < count; i++)
        {
            RaycastHit sample = groundSampleHits[i];
            if (sample.distance > nearestDistance + normalRange)
                continue;
            if (Mathf.Abs(sample.point.y - bestHit.point.y) > Mathf.Max(0.2f, EffectiveMaxStepHeight))
                continue;
            normalSum += sample.normal;
            normalCount++;
        }

        if (normalCount > 0 && normalSum.sqrMagnitude > 0.0001f)
            bestHit.normal = normalSum.normalized;

        return bestHit.normal.y >= Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad) - 0.02f;
    }

    private void CollectGroundSample(Vector3 offset, float distance, ref int count)
    {
        if (count >= groundSampleHits.Length)
            return;

        Vector3 origin = rb.position + offset + Vector3.up * groundCheckHeight;
        if (!ProbeGround(origin, distance, out RaycastHit hit))
            return;
        if (!IsGroundWithinSnapDistance(hit))
            return;
        if (hit.normal.y < Mathf.Cos(EffectiveMaxSlopeAngle * Mathf.Deg2Rad) - 0.02f)
            return;

        groundSampleHits[count++] = hit;
    }

    private bool IsGroundWithinSnapDistance(RaycastHit hit)
    {
        if (groundCollider == null)
            return true;
        Vector3 closestPoint = groundCollider.ClosestPoint(hit.point);
        Vector3 separation = hit.point - closestPoint;
        float snapDistance = Mathf.Max(0f, groundSnapDistance);
        return separation.sqrMagnitude <= snapDistance * snapDistance;
    }

    private void UpdateBlockedSpeed(float dt, bool grounded)
    {
        if (stepAssist != null && stepAssist.IsAssisting)
        {
            blockedTimer = 0f;
            return;
        }

        if (!grounded || Time.time < ignoreBlockingUntil || Time.time - lastBlockerContactTime > 0.15f || commandedXZ.sqrMagnitude < 1f)
        {
            blockedTimer = 0f;
            return;
        }

        Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float commandedMagnitude = commandedXZ.magnitude;
        float actualAlongCommand = Vector3.Dot(horizontalVelocity, commandedXZ / commandedMagnitude);
        float ratio = actualAlongCommand / commandedMagnitude;
        if (ratio < blockedRatio)
        {
            blockedTimer += dt;
            if (blockedTimer >= blockedTimeLimit)
            {
                forwardSpeed *= Mathf.Clamp01(ratio);
                debugBlockedCuts++;
                debugLastRatio = ratio;
                blockedTimer = 0f;
            }
        }
        else
            blockedTimer = 0f;
    }

    private bool ProbeGround(Vector3 origin, float distance, out RaycastHit best)
    {
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, distance, groundMask, QueryTriggerInteraction.Ignore);
        best = default;
        float bestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider == null || hit.collider.attachedRigidbody != null)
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

    private void HoldForCountdown()
    {
        if (rb == null)
            return;
        countdownHeld = true;
        rb.constraints = normalConstraints | RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
        rb.angularVelocity = Vector3.zero;
        Vector3 velocity = rb.linearVelocity;
        rb.linearVelocity = new Vector3(0f, velocity.y, 0f);
    }

    private void ReleaseCountdownHold()
    {
        countdownHeld = false;
        if (rb != null)
            rb.constraints = normalConstraints;
    }

    private void ResetDriftTracking(bool cancelBoost)
    {
        driftRunTimer = 0f;
        wasDrifting = false;
        if (cancelBoost)
            driftBoostTimer = 0f;
    }

    private float ThrottleAcceleration(float speed, float baseAccel, float slopeAccel, bool grounded)
    {
        float maxSpeed = EffectiveMaxSpeed;
        float t = Mathf.Clamp01(speed / Mathf.Max(0.01f, maxSpeed));
        float a = baseAccel * Mathf.Lerp(1f, topSpeedAccelerationFactor, t * t);

        if (grounded && slopeAccel < 0f)
        {
            float lowSpeed = Mathf.Clamp01(1f - speed / Mathf.Max(0.01f, maxSpeed * climbAssistSpeedFraction));
            float needed = -slopeAccel + climbAssistReserve;
            a = Mathf.Lerp(a, Mathf.Max(a, needed), lowSpeed);
        }
        return a;
    }

    private void UpdateForwardSpeed(float input, float dt, float slopeAccel, bool grounded)
    {
        float maxSpeed = EffectiveMaxSpeed;
        float maxReverse = maxSpeed * reverseSpeedFactor;
        float accel = isBoosted ? boostAcceleration : driftBoostTimer > 0f ? EffectiveDriftBoostAcceleration : acceleration;
        float reverseAccel = isBoosted ? boostAcceleration : driftBoostTimer > 0f ? EffectiveDriftBoostAcceleration : reverseAcceleration;
        float brake = Mathf.Max(0.01f, brakeDeceleration);
        float v = forwardSpeed;

        if (input > 0.1f)
        {
            if (v < 0f)
            {
                float brakeStep = brake * dt;
                if (v + brakeStep < 0f)
                    v += brakeStep;
                else
                {
                    float leftover = Mathf.Max(0f, dt - (-v / brake));
                    v = ThrottleAcceleration(0f, accel, slopeAccel, grounded) * leftover;
                }
            }
            else if (v < maxSpeed)
                v = Mathf.Min(v + ThrottleAcceleration(v, accel, slopeAccel, grounded) * dt, maxSpeed);
        }
        else if (input < -0.1f)
        {
            if (v > 0f)
            {
                float brakeStep = brake * dt;
                if (v - brakeStep > 0f)
                    v -= brakeStep;
                else
                {
                    float leftover = Mathf.Max(0f, dt - (v / brake));
                    v = -reverseAccel * leftover;
                }
            }
            else if (v > -maxReverse)
                v = Mathf.Max(v - reverseAccel * dt, -maxReverse);
        }
        else
        {
            float slopeBlend = grounded ? Mathf.Clamp01(Mathf.Abs(slopeAccel) / 1.5f) : 0f;
            float coast = Mathf.Lerp(coastDeceleration, Mathf.Max(0f, slopeRollResistance), slopeBlend);
            v = Mathf.MoveTowards(v, 0f, coast * dt);
        }

        if (grounded)
        {
            bool idle = Mathf.Abs(input) <= 0.1f;
            if (idle && Mathf.Abs(v) < 0.15f && Mathf.Abs(slopeAccel) < slopeRestThreshold)
                v = 0f;
            else
                v += slopeAccel * dt;
        }

        if (v > maxSpeed)
        {
            bool downhillPull = grounded && slopeAccel > overspeedSlopeHold;
            if (!downhillPull)
                v = Mathf.MoveTowards(v, maxSpeed, overspeedDeceleration * dt);
            v = Mathf.Min(v, maxSpeed * (1f + Mathf.Max(0f, downhillOverspeedFactor)));
        }

        v = Mathf.Max(v, -Mathf.Max(maxRollBackSpeed, maxReverse));
        forwardSpeed = v;
    }
}