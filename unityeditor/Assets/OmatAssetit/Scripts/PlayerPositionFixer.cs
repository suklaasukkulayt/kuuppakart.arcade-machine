using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerUprightAndShortcuts_AutoFallReset : MonoBehaviour
{
    [Header("Auto-fall reset")]
    public float fallYThreshold = -5f;
    public float respawnHeightOffset = 0.15f;
    public float respawnGroundProbeUp = 1.5f;
    public float respawnGroundProbeDistance = 12f;

    [Header("Tilt detection")]
    public float angleThreshold = 45f;
    public float angularVelocityMin = 0.5f;
    public float stuckTimeThreshold = 1.5f;
    public float correctionRetriggerCooldown = 1.0f;
    public float maxCorrectionDuration = 2.0f;

    [Header("Smooth auto-correction")]
    public float autoCorrectionDegreesPerSecond = 360f;
    public float finishAngleEpsilon = 0.5f;
    public bool correctOnlyYaw = true;

    [Header("Camera settings")]
    public bool useCameraYaw = true;

    private Rigidbody rb;
    private Camera mainCamera;
    private Player player;
    private bool isAutoCorrecting;
    private Quaternion autoTargetRotation = Quaternion.identity;
    private float tiltTimer;
    private float correctionCooldownTimer;
    private float correctionElapsedTime;
    private bool suspended;
    private bool fallResetActive;
    private bool startPoseCaptured;
    private Vector3 startPosition;
    private Quaternion startRotation = Quaternion.identity;
    private PelaajanKierrosTarkastus lapCheck;
    private readonly RaycastHit[] probeHits = new RaycastHit[16];

    public bool IsAutoCorrecting => isAutoCorrecting;
    public bool IsFallResetting => fallResetActive;
    public bool Suspended
    {
        get => suspended;
        set
        {
            suspended = value;
            if (value)
            {
                isAutoCorrecting = false;
                tiltTimer = 0f;
            }
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        player = GetComponent<Player>();
        mainCamera = GetComponentInChildren<Camera>();
        if (mainCamera == null)
            mainCamera = Camera.main;
        if (mainCamera == null)
            Debug.LogWarning("PlayerUprightAndShortcuts_AutoFallReset: No camera was found. Camera-based yaw correction is unavailable.");
    }

    private void OnDisable()
    {
        fallResetActive = false;
    }

    private void Update()
    {
        if (!fallResetActive && transform.position.y < fallYThreshold)
            BeginFallReset();
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Countdown)
        {
            tiltTimer = 0f;
            return;
        }

        if (!startPoseCaptured)
        {
            startPoseCaptured = true;
            startPosition = rb.position;
            startRotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        }

        if (suspended || fallResetActive)
        {
            tiltTimer = 0f;
            return;
        }

        if (correctionCooldownTimer > 0f)
            correctionCooldownTimer -= Time.fixedDeltaTime;

        if (!isAutoCorrecting && correctionCooldownTimer <= 0f && IsTiltedBeyondThreshold())
            StartAutoCorrection();

        if (isAutoCorrecting)
            PerformAutoCorrectionStep();
    }

    private void BeginFallReset()
    {
        fallResetActive = true;
        isAutoCorrecting = false;
        tiltTimer = 0f;

        if (!SceneTransitionManager.PlayRespawnTransition(CompleteFallReset))
            CompleteFallReset();
    }

    private void CompleteFallReset()
    {
        if (rb == null)
            return;

        GetRespawnPose(out Vector3 position, out Quaternion rotation);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        ApplyPose(position, rotation);
        Physics.SyncTransforms();

        if (TryFindGroundY(position, out float groundY))
            position.y = groundY + GetBottomOffset() + respawnHeightOffset;
        else
            position.y += respawnHeightOffset;

        ApplyPose(position, rotation);
        Physics.SyncTransforms();

        TrailRenderer[] trails = GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < trails.Length; i++)
            trails[i].Clear();

        isAutoCorrecting = false;
        tiltTimer = 0f;
        correctionCooldownTimer = correctionRetriggerCooldown;
        fallResetActive = false;
    }

    private void ApplyPose(Vector3 position, Quaternion rotation)
    {
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
    }

    private void GetRespawnPose(out Vector3 position, out Quaternion rotation)
    {
        if (lapCheck == null)
            lapCheck = GetComponentInChildren<PelaajanKierrosTarkastus>(true);

        if (lapCheck == null)
            lapCheck = GetComponentInParent<PelaajanKierrosTarkastus>();

        if (lapCheck != null && lapCheck.TryGetLastCheckpointPose(out position, out rotation))
            return;

        if (startPoseCaptured)
        {
            position = startPosition;
            rotation = startRotation;
            return;
        }

        position = new Vector3(rb.position.x, 0f, rb.position.z);
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        rotation = flatForward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flatForward.normalized, Vector3.up) : Quaternion.identity;
    }

    private bool TryFindGroundY(Vector3 position, out float groundY)
    {
        groundY = position.y;
        LayerMask mask = player != null ? player.groundMask : (LayerMask)~0;
        Vector3 origin = position + Vector3.up * respawnGroundProbeUp;
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, probeHits, respawnGroundProbeDistance, mask, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = probeHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody != null)
                continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                groundY = hit.point.y;
                found = true;
            }
        }

        return found;
    }

    private float GetBottomOffset()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        float minY = float.MaxValue;

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null || colliders[i].isTrigger || !colliders[i].enabled)
                continue;

            minY = Mathf.Min(minY, colliders[i].bounds.min.y);
        }

        return minY == float.MaxValue ? 0.5f : Mathf.Max(0f, rb.position.y - minY);
    }

    private bool IsTiltedBeyondThreshold()
    {
        float angleFromUp = Vector3.Angle(transform.up, Vector3.up);
        if (player != null && player.IsGrounded && angleFromUp < 85f)
        {
            tiltTimer = 0f;
            return false;
        }

        if (angleFromUp <= angleThreshold)
        {
            tiltTimer = 0f;
            return false;
        }

        if (angularVelocityMin <= 0f || rb.angularVelocity.magnitude >= angularVelocityMin)
        {
            tiltTimer = 0f;
            return true;
        }

        tiltTimer += Time.fixedDeltaTime;
        return tiltTimer >= stuckTimeThreshold;
    }

    private void StartAutoCorrection(Quaternion? optionalTarget = null)
    {
        Quaternion target = optionalTarget ?? GetLookDirectionRotation();
        if (correctOnlyYaw)
            target = Quaternion.Euler(0f, target.eulerAngles.y, 0f);

        autoTargetRotation = target;
        isAutoCorrecting = true;
        tiltTimer = 0f;
        correctionElapsedTime = 0f;
        rb.angularVelocity = Vector3.zero;
    }

    private void PerformAutoCorrectionStep()
    {
        correctionElapsedTime += Time.fixedDeltaTime;
        if (correctionElapsedTime >= maxCorrectionDuration)
        {
            rb.angularVelocity = Vector3.zero;
            isAutoCorrecting = false;
            correctionCooldownTimer = correctionRetriggerCooldown;
            return;
        }

        float angleToTarget = Quaternion.Angle(rb.rotation, autoTargetRotation);
        if (angleToTarget <= finishAngleEpsilon)
        {
            rb.MoveRotation(autoTargetRotation);
            rb.angularVelocity = Vector3.zero;
            isAutoCorrecting = false;
            correctionCooldownTimer = correctionRetriggerCooldown;
            return;
        }

        float maxDelta = autoCorrectionDegreesPerSecond * Time.fixedDeltaTime;
        rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, autoTargetRotation, maxDelta));
        rb.angularVelocity = Vector3.zero;
    }

    private Quaternion GetLookDirectionRotation()
    {
        if (useCameraYaw && mainCamera != null)
            return Quaternion.Euler(0f, mainCamera.transform.eulerAngles.y, 0f);

        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (flatForward.sqrMagnitude < 0.0001f)
            return rb.rotation;
        return Quaternion.LookRotation(flatForward.normalized, Vector3.up);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
            return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 2f);
        if (isAutoCorrecting)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, transform.position + autoTargetRotation * Vector3.forward * 2f);
        }
        Gizmos.color = Color.yellow;
        Vector3 from = new Vector3(transform.position.x - 2f, fallYThreshold, transform.position.z - 2f);
        Vector3 to = new Vector3(transform.position.x + 2f, fallYThreshold, transform.position.z + 2f);
        Gizmos.DrawLine(from, to);
    }
}