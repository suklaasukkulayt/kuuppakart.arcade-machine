using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class AIOpponentSpawner : MonoBehaviour
{
    [Header("AI template and database")]
    [SerializeField] private AICar aiTemplate;
    [SerializeField] private CarDatabase carDatabase;
    [SerializeField] private Transform spawnedCarsRoot;

    [Header("Track setup")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private Collider allowedSpawnArea;
    [SerializeField, Min(0.5f)] private float minimumSpawnDistance = 2.6f;
    [SerializeField, Min(0f)] private float minimumPlayerSpawnDistance = 3f;
    [SerializeField, Min(1)] private int maxSpawnCount = 12;

    [Header("Fallback")]
    [SerializeField, Min(1)] private int startValue = 5;

    private readonly List<AICar> spawnedCars = new List<AICar>();

    private void Start()
    {
        SpawnOpponents();
    }

    public void SpawnOpponents()
    {
        if (aiTemplate == null || carDatabase == null || carDatabase.Count == 0)
        {
            Debug.LogError("AIOpponentSpawner: Assign an AI template and a non-empty CarDatabase.", this);
            return;
        }

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("AIOpponentSpawner: Assign spawn points along the starting grid.", this);
            return;
        }

        Transform[] route = waypoints != null && waypoints.Length > 0 ? waypoints : aiTemplate.waypoints;
        if (route == null || route.Length == 0)
        {
            Debug.LogError("AIOpponentSpawner: Assign waypoints or keep the template AI's waypoint array.", this);
            return;
        }

        int requested = DifficultyManager.Instance != null && DifficultyManager.Instance.SelectedAICount > 0 ? DifficultyManager.Instance.SelectedAICount : startValue;
        int minimum = DifficultyManager.Instance != null && DifficultyManager.Instance.SelectedDifficulty == Difficulty.Hard ? 2 : 1;
        requested = Mathf.Clamp(requested, minimum, maxSpawnCount);

        List<Transform> validPoints = ValidateSpawnPoints(requested);
        if (validPoints.Count == 0)
        {
            Debug.LogError("AIOpponentSpawner: No valid spawn points. Check the positions and minimum spacing.", this);
            return;
        }

        Player[] players = FindObjectsByType<Player>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].GetComponent<CarStepAssist>() == null)
                players[i].gameObject.AddComponent<CarStepAssist>();
        }

        AICar[] sceneCars = FindObjectsByType<AICar>(FindObjectsSortMode.None);
        for (int i = 0; i < sceneCars.Length; i++)
        {
            if (sceneCars[i] != null && sceneCars[i] != aiTemplate && !sceneCars[i].IsPedestrian)
                sceneCars[i].gameObject.SetActive(false);
        }

        int count = Mathf.Min(requested, validPoints.Count);
        if (count < requested)
            Debug.LogWarning("AIOpponentSpawner: Requested " + requested + " opponents, but only " + count + " safe spawn points were available.", this);

        List<AICar> carInstances = new List<AICar>(count);
        carInstances.Add(aiTemplate);
        for (int i = 1; i < count; i++)
        {
            Transform point = validPoints[i];
            GameObject clone = Instantiate(aiTemplate.gameObject, point.position, point.rotation, spawnedCarsRoot != null ? spawnedCarsRoot : aiTemplate.transform.parent);
            clone.name = "AI Opponent " + (i + 1);
            AICar cloneAI = clone.GetComponent<AICar>();
            if (cloneAI != null)
                carInstances.Add(cloneAI);
        }

        for (int i = 0; i < carInstances.Count; i++)
        {
            AICar car = carInstances[i];
            if (car == null)
                continue;
            Transform point = validPoints[i];
            car.gameObject.SetActive(true);
            car.PrepareForSpawn(route, point.position, point.rotation);
            if (car.GetComponent<CarStepAssist>() == null)
                car.gameObject.AddComponent<CarStepAssist>();
            LapCounter lap = car.GetComponent<LapCounter>();
            if (lap == null)
                lap = car.gameObject.AddComponent<LapCounter>();
            lap.lapsCompleted = 0;
            PelaajanKierrosTarkastus validator = car.GetComponent<PelaajanKierrosTarkastus>();
            if (validator == null)
                validator = car.gameObject.AddComponent<PelaajanKierrosTarkastus>();
            validator.ResetLap();

            CarIdentify identity = car.GetComponent<CarIdentify>();
            if (identity == null)
                identity = car.gameObject.AddComponent<CarIdentify>();
            identity.kind = CarKind.AI;
            identity.displayName = "AI";

            CarDefinition selectedCar = GetRandomCar();
            if (selectedCar == null)
                continue;
            bool basic = selectedCar.StableId == "basic";
            int colorIndex = basic ? CarColorUtility.RandomIndex() : 0;
            Color color = basic ? CarColorUtility.Colors[colorIndex] : CarColorUtility.GetBodyColor(selectedCar.visualPrefab, Color.white);
            string colorName = basic ? CarColorUtility.Names[colorIndex] : CarColorUtility.GetClosestName(color);

            AICarVisualApplier visualApplier = car.GetComponent<AICarVisualApplier>();
            if (visualApplier == null)
                visualApplier = car.gameObject.AddComponent<AICarVisualApplier>();
            visualApplier.Initialize(carDatabase, selectedCar, color, colorName);
            spawnedCars.Add(car);
        }
    }

    private List<Transform> ValidateSpawnPoints(int requested)
    {
        List<Transform> valid = new List<Transform>();
        Player[] players = FindObjectsByType<Player>(FindObjectsSortMode.None);
        for (int i = 0; i < spawnPoints.Length && valid.Count < requested; i++)
        {
            Transform point = spawnPoints[i];
            if (point == null)
                continue;
            if (allowedSpawnArea != null && !allowedSpawnArea.bounds.Contains(point.position))
                continue;

            bool clearOfPlayer = true;
            for (int p = 0; p < players.Length; p++)
            {
                if (players[p] == null)
                    continue;
                Vector3 playerDelta = point.position - players[p].transform.position;
                playerDelta.y = 0f;
                if (playerDelta.magnitude < minimumPlayerSpawnDistance)
                {
                    clearOfPlayer = false;
                    break;
                }
            }
            if (!clearOfPlayer)
                continue;
            bool separated = true;
            for (int j = 0; j < valid.Count; j++)
            {
                Vector3 delta = point.position - valid[j].position;
                delta.y = 0f;
                if (delta.magnitude < minimumSpawnDistance)
                {
                    separated = false;
                    break;
                }
            }
            if (separated)
                valid.Add(point);
        }
        return valid;
    }

    private CarDefinition GetRandomCar()
    {
        List<CarDefinition> available = new List<CarDefinition>();
        for (int i = 0; i < carDatabase.Count; i++)
        {
            CarDefinition car = carDatabase.GetCar(i);
            if (car == null || car.visualPrefab == null)
                continue;

            string id = car.StableId ?? string.Empty;
            string displayName = car.displayName ?? string.Empty;
            bool isBicycle = string.Equals(id, "bicycle", StringComparison.OrdinalIgnoreCase);
            bool isAirplane = id.IndexOf("airplane", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("air plane", StringComparison.OrdinalIgnoreCase) >= 0 || displayName.IndexOf("airplane", StringComparison.OrdinalIgnoreCase) >= 0 || displayName.IndexOf("air plane", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isAirplane && !isBicycle)
                available.Add(car);
        }

        if (available.Count == 0)
        {
            Debug.LogError("AIOpponentSpawner: No cars for AI found? idk how this is even possible :D ", this);
            return null;
        }

        return available[UnityEngine.Random.Range(0, available.Count)];
    }
}