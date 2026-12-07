using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PedestrianWalker : MonoBehaviour
{
    [Header("Walking")]
    public Transform[] waypoints;
    [Min(0.1f)] public float walkSpeed = 1.2f;
    [Min(10f)] public float turnSpeed = 140f;
    [Min(0.2f)] public float waypointReachDistance = 0.8f;

    [Header("Ground")]
    public LayerMask groundMask = ~0;
    [Min(0.2f)] public float groundRayHeight = 1.5f;
    [Min(0.5f)] public float groundRayDistance = 4f;
    [Min(0.5f)] public float groundFollowSpeed = 6f;

    [Header("Animation")]
    public bool forceWalkAnimation = true;
    [Min(0.1f)] public float animationReferenceSpeed = 1.4f;

    [Header("Hit reaction")]
    [Min(0f)] public float hitStunSpeed = 3f;
    [Min(0f)] public float hitStunDuration = 1.2f;
    [Min(0f)] public float hitKnockback = 4f;

    private Rigidbody rb;
    private int waypointIndex;
    private float stunTimer;
    private bool setupCalled;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];

    public void Setup(Transform[] route, float speed)
    {
        setupCalled = true;
        if (route != null && route.Length > 0)
            waypoints = route;
        if (speed > 0.01f)
            walkSpeed = speed;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = 0.1f;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
    }

    private void Start()
    {
        waypointIndex = FindNearestWaypoint();
        if (forceWalkAnimation)
            StartCoroutine(SetupWalkAnimation());
    }

    private int FindNearestWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0)
            return 0;
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null)
                continue;
            Vector3 delta = waypoints[i].position - transform.position;
            delta.y = 0f;
            float distance = delta.sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

    private IEnumerator SetupWalkAnimation()
    {
        yield return null;
        yield return null;
        CityPeople.CityPeople people = GetComponentInChildren<CityPeople.CityPeople>();
        if (people != null)
            people.StopAllCoroutines();
        Animator animator = GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
            yield break;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        AnimationClip walk = null;
        for (int i = 0; i < clips.Length && walk == null; i++)
        {
            if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("basicwalk"))
                walk = clips[i];
        }
        for (int i = 0; i < clips.Length && walk == null; i++)
        {
            if (clips[i] != null && clips[i].name.ToLowerInvariant().Contains("walk"))
                walk = clips[i];
        }
        if (walk == null)
            yield break;
        animator.speed = Mathf.Clamp(walkSpeed / Mathf.Max(0.1f, animationReferenceSpeed), 0.5f, 1.6f);
        animator.CrossFadeInFixedTime(walk.name, 0.25f);
    }

    private void FixedUpdate()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;
        float dt = Time.fixedDeltaTime;
        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (stunTimer <= 0f)
                EndStun();
            return;
        }

        Transform target = waypoints[waypointIndex % waypoints.Length];
        if (target == null)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            return;
        }

        Vector3 position = rb.position;
        Vector3 toTarget = target.position - position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude <= waypointReachDistance * waypointReachDistance)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            return;
        }

        Vector3 direction = toTarget.normalized;
        float currentYaw = rb.rotation.eulerAngles.y;
        float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        float newYaw = Mathf.MoveTowardsAngle(currentYaw, targetYaw, turnSpeed * dt);
        float angleLeft = Mathf.Abs(Mathf.DeltaAngle(newYaw, targetYaw));
        float speedFactor = 1f - Mathf.Clamp01(angleLeft / 90f);
        Quaternion rotation = Quaternion.Euler(0f, newYaw, 0f);
        Vector3 next = position + rotation * Vector3.forward * (walkSpeed * speedFactor * dt);
        next.y = Mathf.MoveTowards(position.y, SampleGroundY(next, position.y), groundFollowSpeed * dt);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.MovePosition(next);
        rb.MoveRotation(rotation);
    }

    private float SampleGroundY(Vector3 position, float fallbackY)
    {
        Vector3 origin = position + Vector3.up * groundRayHeight;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, groundRayDistance, groundMask, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        float bestY = fallbackY;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody != null)
                continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                bestY = hit.point.y;
            }
        }
        return bestY;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (stunTimer > 0f || hitStunDuration <= 0f)
            return;
        if (collision.collider.GetComponentInParent<Player>() == null && collision.collider.GetComponentInParent<CarIdentify>() == null)
            return;
        float impact = collision.relativeVelocity.magnitude;
        if (impact < hitStunSpeed)
            return;
        Vector3 away = transform.position - collision.GetContact(0).point;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f)
            away = -transform.forward;
        away.Normalize();
        stunTimer = hitStunDuration;
        rb.useGravity = true;
        rb.linearVelocity = away * Mathf.Min(impact * 0.5f, hitKnockback) + Vector3.up * 1.5f;
    }

    private void EndStun()
    {
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        Vector3 position = rb.position;
        position.y = SampleGroundY(position, position.y);
        rb.position = position;
        waypointIndex = FindNearestWaypoint();
    }
}