using UnityEngine;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class CarStepAssist : MonoBehaviour
{
    [Header("Step detection")]
    [Min(0.05f)] public float maxStepHeight = 0.65f;
    [Min(0.01f)] public float frontProbeOffset = 0.12f;
    [Min(0.01f)] public float climbDuration = 0.12f;
    [Min(0.1f)] public float maxClimbSpeed = 6f;
    [Range(0.1f, 0.9f)] public float minimumSideNormalY = 0.45f;
    [Min(0.01f)] public float contactMemory = 0.18f;
    [Range(0.1f, 1f)] public float sideProbeFraction = 0.7f;

    private Rigidbody body;
    private Collider bodyCollider;
    private Player player;
    private AICar ai;
    private readonly RaycastHit[] surfaceHits = new RaycastHit[12];
    private Vector3 contactDirection;
    private float contactUntil;
    private float nextAssistTime;
    private float assistingUntil;
    private float assistVerticalSpeed;
    public bool IsAssisting => Time.time <= assistingUntil;
    public float AssistVerticalSpeed => IsAssisting ? assistVerticalSpeed : 0f;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<Collider>();
        player = GetComponent<Player>();
        ai = GetComponent<AICar>();
    }

    private void FixedUpdate()
    {
        if (player != null && player.OnSteepSlope)
            return;
        if (body == null || bodyCollider == null || Time.time > contactUntil || Time.time < nextAssistTime)
            return;

        if (GameManager.Instance != null && GameManager.Instance.Phase != RacePhase.Racing)
            return;

        Vector3 direction = GetDrivingDirection();
        if (direction.sqrMagnitude < 0.001f || Vector3.Dot(direction, contactDirection) < 0.18f)
            return;

        if (!TryGetSurface(body.position, out float baseHeight, out Vector3 baseNormal))
            return;
        if (baseNormal.y < 0.35f)
            baseNormal = Vector3.up;
        float allowedRise = maxStepHeight * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(0.95f, 0.7f, baseNormal.y));

        Bounds bounds = bodyCollider.bounds;
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
        float forwardExtent = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
        float sideExtent = Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.z) * bounds.extents.z;
        float bestRise = float.MaxValue;

        for (int i = -1; i <= 1; i++)
        {
            float sideOffset = i * sideExtent * sideProbeFraction;
            Vector3 probePosition = body.position + direction * (forwardExtent + frontProbeOffset) + right * sideOffset;
            if (!TryGetSurface(probePosition, out float topHeight, out _))
                continue;

            Vector3 offset = probePosition - body.position;
            float expectedHeight = baseHeight - (baseNormal.x * offset.x + baseNormal.z * offset.z) / baseNormal.y;
            float rise = topHeight - expectedHeight;
            if (rise > 0.015f && rise <= allowedRise && rise < bestRise)
                bestRise = rise;
        }

        if (bestRise == float.MaxValue)
            return;

        Vector3 velocity = body.linearVelocity;
        float climbSpeed = Mathf.Clamp(bestRise / Mathf.Max(0.02f, climbDuration), 0.45f, maxClimbSpeed);
        assistVerticalSpeed = climbSpeed;
        if (velocity.y < climbSpeed)
            velocity.y = climbSpeed;
        body.linearVelocity = velocity;

        assistingUntil = Time.time + 0.14f;
        nextAssistTime = Time.time + Mathf.Min(0.06f, Time.fixedDeltaTime * 2f);
    }

    private void OnCollisionEnter(Collision collision)
    {
        RegisterContact(collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        RegisterContact(collision);
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collisionDirectionMatches(collision))
            contactUntil = 0f;
    }

    private void RegisterContact(Collision collision)
    {
        if (body == null || bodyCollider == null || collision.collider == null || collision.collider is TerrainCollider)
            return;
        if (collision.collider.transform.IsChildOf(transform) || collision.collider.attachedRigidbody != null)
            return;

        Vector3 movement = GetDrivingDirection();
        if (movement.sqrMagnitude < 0.001f)
            return;

        GetLowestPoint(out Vector3 lowestPoint, out Vector3 upAxis);
        float maxContactHeight = maxStepHeight * 1.6f + 0.2f;
        float bestScore = 0.18f;
        Vector3 bestDirection = Vector3.zero;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            Vector3 away = contact.normal;
            if (Vector3.Dot(away, body.worldCenterOfMass - contact.point) < 0f)
                away = -away;

            float contactHeight = Vector3.Dot(contact.point - lowestPoint, upAxis);
            if (away.y > minimumSideNormalY || contactHeight < -0.08f || contactHeight > maxContactHeight)
                continue;

            Vector3 intoSurface = new Vector3(-away.x, 0f, -away.z);
            if (intoSurface.sqrMagnitude < 0.001f)
                continue;
            intoSurface.Normalize();

            float score = Vector3.Dot(movement, intoSurface);
            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = intoSurface;
            }
        }

        if (bestDirection.sqrMagnitude < 0.5f)
            return;

        contactDirection = bestDirection;
        contactUntil = Time.time + contactMemory;
        nextAssistTime = Mathf.Min(nextAssistTime, Time.time);
    }

    private bool collisionDirectionMatches(Collision collision)
    {
        if (collision == null || collision.collider == null)
            return false;
        return Vector3.Dot(GetDrivingDirection(), contactDirection) > 0.15f;
    }

    private Vector3 GetDrivingDirection()
    {
        Vector3 direction = Vector3.zero;

        if (ai != null)
            direction = ai.CurrentVelocity;
        else if (player != null && Mathf.Abs(player.ForwardSpeed) > 0.25f)
            direction = transform.forward * Mathf.Sign(player.ForwardSpeed);
        else if (body != null)
            direction = body.linearVelocity;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f)
        {
            direction = transform.forward;
            direction.y = 0f;
        }
        return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.zero;
    }

    private void GetLowestPoint(out Vector3 lowestPoint, out Vector3 upAxis)
    {
        Bounds bounds = bodyCollider.bounds;
        bool nonConvexMesh = bodyCollider is MeshCollider mesh && !mesh.convex;
        if (nonConvexMesh)
        {
            lowestPoint = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            upAxis = Vector3.up;
            return;
        }

        upAxis = transform.up;
        lowestPoint = bodyCollider.ClosestPoint(body.worldCenterOfMass - upAxis * 100f);
    }

    private bool TryGetSurface(Vector3 position, out float height, out Vector3 normal)
    {
        height = 0f;
        normal = Vector3.up;
        Bounds bounds = bodyCollider.bounds;
        float startY = bounds.max.y + maxStepHeight + 0.75f;
        Vector3 origin = new Vector3(position.x, startY, position.z);
        float distance = bounds.size.y + maxStepHeight + 2f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, surfaceHits, distance, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = surfaceHits[i];
            if (hit.collider == null || hit.collider == bodyCollider || hit.collider.transform.IsChildOf(transform))
                continue;
            if (hit.collider.attachedRigidbody != null || hit.normal.y < 0.4f || hit.distance >= nearest)
                continue;

            nearest = hit.distance;
            height = hit.point.y;
            normal = hit.normal;
            found = true;
        }

        return found;
    }
}