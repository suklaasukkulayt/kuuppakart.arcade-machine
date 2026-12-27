using System.Collections.Generic;
using UnityEngine;

public class RubberBanding : MonoBehaviour
{
    [Header("Rubber banding")]
    [Min(0f)] public float deadZone = 4f;
    [Min(1f)] public float fullEffectDistance = 50f;
    [Range(1f, 2f)] public float maxSpeedMultiplier = 1.35f;
    [Range(0.3f, 1f)] public float minSpeedMultiplier = 0.7f;
    [Min(0.05f)] public float updateInterval = 0.2f;

    private const float FullSearchDistanceSqr = 225f;

    private class Racer
    {
        public AICar car;
        public Transform body;
        public int segment;
        public float distance;
        public float total;
    }

    private readonly List<Racer> opponents = new List<Racer>();
    private Racer player;
    private Vector3[] points;
    private float[] startDistances;
    private float trackLength;
    private float nextUpdateTime;

    public void Setup(Transform[] route, Transform playerTransform, List<AICar> cars)
    {
        opponents.Clear();
        player = null;
        List<Vector3> valid = new List<Vector3>(route.Length);
        for (int i = 0; i < route.Length; i++)
            if (route[i] != null)
                valid.Add(route[i].position);

        points = valid.ToArray();
        startDistances = new float[points.Length];
        trackLength = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            startDistances[i] = trackLength;
            trackLength += FlatDistance(points[i], points[(i + 1) % points.Length]);
        }

        if (points.Length < 2 || trackLength <= 0f || playerTransform == null)
            return;

        player = CreateRacer(null, playerTransform);
        for (int i = 0; i < cars.Count; i++)
            if (cars[i] != null)
                opponents.Add(CreateRacer(cars[i], cars[i].transform));
    }

    private void Update()
    {
        if (player == null || player.body == null || Time.time < nextUpdateTime)
            return;
        nextUpdateTime = Time.time + updateInterval;

        bool racing = GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Racing;
        UpdateProgress(player);

        for (int i = 0; i < opponents.Count; i++)
        {
            Racer racer = opponents[i];
            if (racer.car == null)
                continue;
            UpdateProgress(racer);
            racer.car.RubberBandTarget = racing ? GetMultiplier(player.total - racer.total) : 1f;
        }
    }

    private float GetMultiplier(float playerLead)
    {
        float strength = Mathf.InverseLerp(deadZone, fullEffectDistance, Mathf.Abs(playerLead));
        return Mathf.Lerp(1f, playerLead > 0f ? maxSpeedMultiplier : minSpeedMultiplier, strength);
    }

    private Racer CreateRacer(AICar car, Transform body)
    {
        Racer racer = new Racer { car = car, body = body };
        FindClosest(racer, body.position, 0, points.Length);
        racer.total = racer.distance > trackLength * 0.5f ? racer.distance - trackLength : racer.distance;
        return racer;
    }

    private void UpdateProgress(Racer racer)
    {
        Vector3 position = racer.body.position;
        float previous = racer.distance;

        if (FindClosest(racer, position, racer.segment - 2, 6) > FullSearchDistanceSqr)
            FindClosest(racer, position, 0, points.Length);

        float delta = racer.distance - previous;
        if (delta > trackLength * 0.5f)
            delta -= trackLength;
        else if (delta < -trackLength * 0.5f)
            delta += trackLength;
        racer.total += delta;
    }

    private float FindClosest(Racer racer, Vector3 position, int first, int count)
    {
        float best = float.MaxValue;
        int length = points.Length;
        count = Mathf.Min(count, length);

        for (int n = 0; n < count; n++)
        {
            int i = ((first + n) % length + length) % length;
            Vector3 a = points[i];
            Vector3 b = points[(i + 1) % length];
            float x = b.x - a.x;
            float z = b.z - a.z;
            float lengthSqr = x * x + z * z;
            float t = lengthSqr > 0.0001f ? Mathf.Clamp01(((position.x - a.x) * x + (position.z - a.z) * z) / lengthSqr) : 0f;
            float dx = position.x - (a.x + x * t);
            float dz = position.z - (a.z + z * t);
            float distanceSqr = dx * dx + dz * dz;

            if (distanceSqr >= best)
                continue;
            best = distanceSqr;
            racer.segment = i;
            racer.distance = startDistances[i] + Mathf.Sqrt(lengthSqr) * t;
        }
        return best;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float x = b.x - a.x;
        float z = b.z - a.z;
        return Mathf.Sqrt(x * x + z * z);
    }
}