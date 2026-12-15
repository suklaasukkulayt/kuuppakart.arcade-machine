using System.Collections.Generic;
using UnityEngine;

public static class CarSpawnUtility
{
    private static readonly RaycastHit[] hits = new RaycastHit[32];

    public static float GetBoxLowestWorldY(BoxCollider box)
    {
        Vector3 half = box.size * 0.5f;
        float lowest = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = box.center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            lowest = Mathf.Min(lowest, box.transform.TransformPoint(corner).y);
        }
        return lowest;
    }

    public static float GetBoxHorizontalRadius(BoxCollider box)
    {
        Vector3 scale = box.transform.lossyScale;
        float hx = box.size.x * 0.5f * Mathf.Abs(scale.x);
        float hz = box.size.z * 0.5f * Mathf.Abs(scale.z);
        float cx = box.center.x * Mathf.Abs(scale.x);
        float cz = box.center.z * Mathf.Abs(scale.z);
        return Mathf.Sqrt(hx * hx + hz * hz) + Mathf.Sqrt(cx * cx + cz * cz);
    }

    public static bool SnapBoxAboveGround(BoxCollider box, Rigidbody body, float clearance = 0.03f, float maxAdjust = 3f)
    {
        if (box == null)
            return false;

        Transform root = body != null ? body.transform : box.transform;
        Vector3 half = box.size * 0.5f;
        float topY = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = box.center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            topY = Mathf.Max(topY, box.transform.TransformPoint(corner).y);
        }

        float groundY = float.MinValue;
        bool found = false;
        Vector2[] samples = { Vector2.zero, new Vector2(-0.9f, -0.9f), new Vector2(0.9f, -0.9f), new Vector2(-0.9f, 0.9f), new Vector2(0.9f, 0.9f) };
        for (int s = 0; s < samples.Length; s++)
        {
            Vector3 local = box.center + new Vector3(half.x * samples[s].x, 0f, half.z * samples[s].y);
            Vector3 origin = box.transform.TransformPoint(local);
            origin.y = topY + 0.25f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 30f, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < count; h++)
            {
                Collider c = hits[h].collider;
                if (c == null || c.transform.IsChildOf(root) || c.attachedRigidbody != null)
                    continue;
                if (hits[h].point.y > groundY)
                    groundY = hits[h].point.y;
                found = true;
            }
        }

        if (!found)
            return false;

        float delta = groundY + clearance - GetBoxLowestWorldY(box);
        if (Mathf.Abs(delta) > maxAdjust)
            return false;

        root.position += Vector3.up * delta;
        if (body != null)
            body.position = root.position;
        Physics.SyncTransforms();
        return true;
    }

    public static void SeparateOverlappingBoxes(List<BoxCollider> movable, List<BoxCollider> anchored, int iterations, float padding)
    {
        int total = movable.Count + anchored.Count;
        for (int iter = 0; iter < iterations; iter++)
        {
            bool moved = false;
            for (int i = 0; i < movable.Count; i++)
            {
                BoxCollider a = movable[i];
                if (a == null)
                    continue;
                for (int j = 0; j < total; j++)
                {
                    bool otherMovable = j < movable.Count;
                    BoxCollider b = otherMovable ? movable[j] : anchored[j - movable.Count];
                    if (b == null || b == a)
                        continue;
                    if (!Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out Vector3 direction, out float distance))
                        continue;
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 0.0001f)
                    {
                        direction = a.transform.position - b.transform.position;
                        direction.y = 0f;
                        if (direction.sqrMagnitude < 0.0001f)
                            direction = a.transform.right;
                    }
                    float push = distance + padding;
                    a.transform.position += direction.normalized * (otherMovable ? push * 0.5f : push);
                    moved = true;
                }
            }
            Physics.SyncTransforms();
            if (!moved)
                break;
        }
    }
}