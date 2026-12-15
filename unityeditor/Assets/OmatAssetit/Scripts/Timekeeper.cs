using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using System.Text;

public class Tuomari : MonoBehaviour
{
    [Header("Winner Text")]
    public TMP_Text resultText;
    public GameObject victoryPanel;

    [Header("Lap Times")]
    public int kierrostenMaara = 3;
    public TMP_Text kierros1Text;
    public TMP_Text kierros2Text;
    public TMP_Text kierros3Text;

    [Header("Final Result")]
    public TMP_Text lapsText;
    public TMP_Text racetimeText;
    public TMP_Text parasIkinAikaText;
    public TMP_Text leaderboardText;

    [Header("Race HUD")]
    public TMP_Text raceTimeHudText;
    public TMP_Text playerPositionText;
    [Min(0.05f)] public float raceHudRefreshInterval = 0.2f;

    [Header("Race End")]
    [Min(1f)] public float aiFinishTimeout = 60f;

    [Header("Victory Camera")]
    public Transform victoryCamera;
    [Min(0f)] public float victoryCameraHeight = 4.5f;
    [Min(0f)] public float victoryCameraDistance = 8f;
    [Min(0f)] public float victoryCameraSideOffset = 2.7f;
    [Min(0f)] public float victoryCameraLookHeight = 1.2f;
    [Min(0.1f)] public float victoryCameraFollowSpeed = 5f;

    [Header("Return To Main Menu")]
    public float backToMenuDelay = 10f;
    public string mainMenuSceneName = "StartScreen";

    private bool winnerDeclared;
    private bool raceTimerStarted;
    private float raceStartTime;
    private float previousLapTime;
    private float finalRaceTime;
    private float hudRefreshTimer;
    private float raceTimeHudRefreshTimer;
    private float allAIsFinishedAt = -1f;
    private int lastLeaderboardFinishCount = -1;
    private Coroutine victoryCameraRoutine;
    private CheckpointTarkistus[] orderedCheckpoints = new CheckpointTarkistus[0];
    private CarIdentify[] cachedCars = new CarIdentify[0];
    private readonly Dictionary<CarIdentify, float> finishTimes = new Dictionary<CarIdentify, float>();
    private readonly Dictionary<CarIdentify, string> carDisplayNames = new Dictionary<CarIdentify, string>();
    private readonly Dictionary<string, int> aiNameCounts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
    private readonly List<RaceStanding> standingsBuffer = new List<RaceStanding>(16);

    private struct RaceStanding
    {
        public CarIdentify car;
        public float progress;
        public float finishTime;
        public bool hasFinished;
    }

    private void Start()
    {
        winnerDeclared = false;
        raceTimerStarted = false;
        previousLapTime = 0f;
        finalRaceTime = 0f;
        hudRefreshTimer = 0f;
        raceTimeHudRefreshTimer = 0f;
        allAIsFinishedAt = -1f;
        finishTimes.Clear();
        carDisplayNames.Clear();
        aiNameCounts.Clear();
        CacheCheckpoints();
        CacheCarDisplayNames();

        if (resultText != null)
            resultText.text = string.Empty;
        if (leaderboardText != null)
            leaderboardText.text = string.Empty;
        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        SetLapTextVisible(kierros1Text, true);
        SetLapTextVisible(kierros2Text, true);
        SetLapTextVisible(kierros3Text, true);
        SetBestTimeVisible(false);
        SetRaceHudVisible(false);
        if (lapsText == null)
            lapsText = FindLapsText();

        RefreshResults();
    }

    private void Update()
    {
        if (!raceTimerStarted && GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Racing)
            StartRaceTimer();
        if (!raceTimerStarted)
            return;

        raceTimeHudRefreshTimer -= Time.deltaTime;
        if (raceTimeHudRefreshTimer <= 0f)
        {
            float elapsed = winnerDeclared ? finalRaceTime : Time.time - raceStartTime;
            if (raceTimeHudText != null)
                raceTimeHudText.text = FormatTime(elapsed);
            raceTimeHudRefreshTimer = 0.01f;
        }

        if (!winnerDeclared && GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Racing)
        {
            CheckAIFinishTimeout();
            hudRefreshTimer -= Time.deltaTime;
            if (hudRefreshTimer <= 0f)
            {
                RefreshResults();
                hudRefreshTimer = Mathf.Max(0.05f, raceHudRefreshInterval);
            }
        }
        else if (winnerDeclared && finishTimes.Count != lastLeaderboardFinishCount)
        {
            RefreshResults();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (GameManager.Instance == null || !raceTimerStarted && GameManager.Instance.Phase != RacePhase.Racing)
            return;

        CarIdentify id = other.GetComponentInParent<CarIdentify>();
        if (id == null)
            return;
        if (winnerDeclared && id.kind != CarKind.AI)
            return;
        if (!winnerDeclared && GameManager.Instance.Phase != RacePhase.Racing)
            return;

        LapCounter lap = id.GetComponent<LapCounter>();
        if (lap == null)
            lap = id.gameObject.AddComponent<LapCounter>();

        EnsureRaceTimerStarted();

        if (id.kind == CarKind.AI)
        {
            if (finishTimes.ContainsKey(id))
                return;

            AICar ai = id.GetComponent<AICar>();
            if (ai != null)
            {
                PelaajanKierrosTarkastus aiValidator = id.GetComponent<PelaajanKierrosTarkastus>();
                bool hasCheckpoints = aiValidator != null && aiValidator.TotalCheckpointCount > 0;
                if (hasCheckpoints)
                {
                    if (!aiValidator.AllVisitedThisLap)
                        return;
                }
                else if (!ai.LapArmed)
                {
                    return;
                }
                if (aiValidator != null)
                    aiValidator.ResetLap();
                ai.ConsumeLap();
            }
        }
        else
        {
            PelaajanKierrosTarkastus validator = id.GetComponent<PelaajanKierrosTarkastus>();
            if (validator == null)
            {
                Debug.LogError("PelaajanKierrosTarkastus component is missing.");
                return;
            }
            if (!validator.AllVisitedThisLap)
            {
                validator.ShowMissedCheckpointsMessage();
                return;
            }
            int completedLapNumber = lap.lapsCompleted + 1;
            RecordPlayerLapTime(completedLapNumber);
            validator.UpdateLapsText(completedLapNumber, kierrostenMaara);
            validator.ResetLap();
        }

        lap.lapsCompleted++;
        if (lap.lapsCompleted >= kierrostenMaara)
        {
            RegisterFinish(id);
            if (id.kind == CarKind.Player)
                FinishRace(id);
            else
                RefreshResults();
        }
        else if (id.kind == CarKind.Player)
        {
            RefreshPlayerPosition();
        }
    }

    private void CheckAIFinishTimeout()
    {
        int aiCount = 0;
        int aiFinished = 0;
        for (int i = 0; i < cachedCars.Length; i++)
        {
            CarIdentify car = cachedCars[i];
            if (car == null || !car.gameObject.activeInHierarchy || car.kind != CarKind.AI)
                continue;
            aiCount++;
            if (finishTimes.ContainsKey(car))
                aiFinished++;
        }

        if (aiCount == 0 || aiFinished < aiCount)
        {
            allAIsFinishedAt = -1f;
            return;
        }

        if (allAIsFinishedAt < 0f)
        {
            allAIsFinishedAt = Time.time;
            return;
        }

        if (Time.time - allAIsFinishedAt >= aiFinishTimeout)
            FinishByTimeout();
    }

    private void FinishByTimeout()
    {
        if (winnerDeclared)
            return;
        winnerDeclared = true;
        finalRaceTime = Time.time - raceStartTime;
        if (resultText != null)
            resultText.text = "<mark>TIME'S UP!</mark>";
        if (racetimeText != null)
            racetimeText.text = "Race time: " + FormatTime(finalRaceTime);
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        if (GameManager.Instance != null)
            GameManager.Instance.Phase = RacePhase.Finished;
        RefreshResults();
        ShowVictoryCamera();
        StartCoroutine(BackToMainMenuCountdown());
    }

    private void StartRaceTimer()
    {
        raceTimerStarted = true;
        raceStartTime = Time.time;
        previousLapTime = 0f;
        SetRaceHudVisible(true);
        RefreshPlayerPosition();
    }

    private void EnsureRaceTimerStarted()
    {
        if (!raceTimerStarted)
            StartRaceTimer();
    }

    private void RegisterFinish(CarIdentify car)
    {
        if (car == null || finishTimes.ContainsKey(car))
            return;
        finishTimes.Add(car, Time.time - raceStartTime);
    }

    private void FinishRace(CarIdentify player)
    {
        if (winnerDeclared || player == null)
            return;
        winnerDeclared = true;
        finalRaceTime = finishTimes.TryGetValue(player, out float time) ? time : Time.time - raceStartTime;
        List<RaceStanding> standings = GetStandings();
        string winnerName = standings.Count > 0 ? GetCarDisplayName(standings[0].car) : GetCarDisplayName(player);
        if (resultText != null)
            resultText.text = "<mark>WINNER: " + winnerName + "</mark>";
        if (lapsText == null)
            lapsText = FindLapsText();
        if (racetimeText != null)
            racetimeText.text = "Race time: " + FormatTime(finalRaceTime);
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        UpdateBestTime(finalRaceTime);
        RefreshPlayerPosition(standings);
        RefreshResults(standings);
        if (GameManager.Instance != null)
            GameManager.Instance.Phase = RacePhase.Finished;
        ShowVictoryCamera();
        StartCoroutine(BackToMainMenuCountdown());
    }

    private void CacheCheckpoints()
    {
        List<CheckpointTarkistus> checkpoints = new List<CheckpointTarkistus>(FindObjectsByType<CheckpointTarkistus>(FindObjectsSortMode.None));
        checkpoints.RemoveAll(checkpoint => checkpoint == null);
        checkpoints.Sort((a, b) => a.orderIndex.CompareTo(b.orderIndex));
        orderedCheckpoints = checkpoints.ToArray();
    }

    private List<RaceStanding> GetStandings()
    {
        List<RaceStanding> standings = standingsBuffer;
        standings.Clear();
        if (standings.Capacity < cachedCars.Length)
            standings.Capacity = cachedCars.Length;

        for (int i = 0; i < cachedCars.Length; i++)
        {
            CarIdentify car = cachedCars[i];
            if (car == null || !car.gameObject.activeInHierarchy)
                continue;
            bool hasFinished = finishTimes.TryGetValue(car, out float finishTime);
            standings.Add(new RaceStanding
            {
                car = car,
                progress = GetRaceProgress(car),
                hasFinished = hasFinished,
                finishTime = hasFinished ? finishTime : 0f
            });
        }
        standings.Sort(CompareStandings);
        return standings;
    }

    private int CompareStandings(RaceStanding a, RaceStanding b)
    {
        if (a.hasFinished != b.hasFinished)
            return a.hasFinished ? -1 : 1;
        if (a.hasFinished)
            return a.finishTime.CompareTo(b.finishTime);
        int progressComparison = b.progress.CompareTo(a.progress);
        if (progressComparison != 0)
            return progressComparison;
        return string.Compare(GetCarDisplayName(a.car), GetCarDisplayName(b.car), System.StringComparison.Ordinal);
    }

    private float GetRaceProgress(CarIdentify car)
    {
        LapCounter lap = car.GetComponent<LapCounter>();
        int completedLaps = lap != null ? Mathf.Max(0, lap.lapsCompleted) : 0;
        PelaajanKierrosTarkastus validator = car.GetComponent<PelaajanKierrosTarkastus>();
        if (validator == null || orderedCheckpoints.Length == 0)
            return completedLaps + 1f / (1f + Vector3.Distance(car.transform.position, transform.position));

        int checkpointCount = Mathf.Min(orderedCheckpoints.Length, validator.TotalCheckpointCount);
        if (checkpointCount <= 0)
            return completedLaps;
        int segmentIndex = Mathf.Clamp(validator.SequentialCheckpointCount, 0, checkpointCount);
        Vector3 segmentStart = segmentIndex == 0 ? transform.position : orderedCheckpoints[segmentIndex - 1].transform.position;
        Vector3 segmentEnd = segmentIndex == checkpointCount ? transform.position : orderedCheckpoints[segmentIndex].transform.position;
        Vector3 segment = segmentEnd - segmentStart;
        float lengthSquared = segment.sqrMagnitude;
        float segmentProgress = lengthSquared > 0.001f
            ? Mathf.Clamp01(Vector3.Dot(car.transform.position - segmentStart, segment) / lengthSquared)
            : 0f;
        return completedLaps + (segmentIndex + segmentProgress) / (checkpointCount + 1f);
    }

    private void RefreshPlayerPosition()
    {
        RefreshPlayerPosition(GetStandings());
    }

    private void RefreshPlayerPosition(List<RaceStanding> standings)
    {
        if (playerPositionText == null)
            return;
        for (int i = 0; i < standings.Count; i++)
        {
            if (standings[i].car != null && standings[i].car.kind == CarKind.Player)
            {
                string position = "POS: " + (i + 1) + "/" + standings.Count;
                if (playerPositionText.text != position)
                    playerPositionText.text = position;
                return;
            }
        }
    }

    private void RefreshResults()
    {
        RefreshResults(GetStandings());
    }

    private void RefreshResults(List<RaceStanding> standings)
    {
        if (leaderboardText != null)
        {
            leaderboardText.gameObject.SetActive(true);
            string newText = BuildLeaderboardText(standings);
            if (leaderboardText.text != newText)
            {
                leaderboardText.text = newText;
                leaderboardText.ForceMeshUpdate();
            }
            leaderboardText.fontSize = Mathf.Min(leaderboardText.fontSize, 30f);
            leaderboardText.enableAutoSizing = false;
            leaderboardText.textWrappingMode = TextWrappingModes.NoWrap;
            leaderboardText.overflowMode = TextOverflowModes.Overflow;
            leaderboardText.alignment = TextAlignmentOptions.TopLeft;
        }
        lastLeaderboardFinishCount = finishTimes.Count;
        RefreshPlayerPosition(standings);
    }

    private string BuildLeaderboardText(List<RaceStanding> standings)
    {
        StringBuilder builder = new StringBuilder();
        builder.AppendLine("<size=110%><b>LEADERBOARD</b></size>");
        builder.AppendLine("<size=78%><mspace=0.52em><b>POS CAR                    TIME</b></mspace></size>");
        if (standings.Count == 0)
        {
            builder.AppendLine("<size=78%>No cars detected</size>");
            return builder.ToString();
        }

        for (int i = 0; i < standings.Count; i++)
        {
            RaceStanding standing = standings[i];
            string carName = GetCarDisplayName(standing.car);
            if (carName.Length > 22)
                carName = carName.Substring(0, 22);
            string time = standing.hasFinished ? FormatTime(standing.finishTime) : GetInProgressLabel(standing.car);
            string line = (i + 1).ToString("00").PadRight(3) + carName.PadRight(22) + " " + time.PadLeft(9);
            bool isPlayerRow = standing.car != null && standing.car.kind == CarKind.Player;
            builder.Append("<size=78%><mspace=0.52em>");
            builder.Append(isPlayerRow ? "<b><color=#FF2020>" + line + "</color></b>" : line);
            builder.AppendLine("</mspace></size>");
        }
        return builder.ToString();
    }

    private string GetInProgressLabel(CarIdentify car)
    {
        LapCounter lap = car != null ? car.GetComponent<LapCounter>() : null;
        int currentLap = lap != null ? Mathf.Clamp(lap.lapsCompleted + 1, 1, kierrostenMaara) : 1;
        return "Lap " + currentLap + "/" + kierrostenMaara;
    }

    private void CacheCarDisplayNames()
    {
        CarIdentify[] cars = FindObjectsByType<CarIdentify>(FindObjectsSortMode.None);
        List<CarIdentify> activeCars = new List<CarIdentify>();
        for (int i = 0; i < cars.Length; i++)
        {
            if (cars[i] != null && cars[i].gameObject.activeInHierarchy)
                activeCars.Add(cars[i]);
        }
        activeCars.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        cachedCars = activeCars.ToArray();

        for (int i = 0; i < cachedCars.Length; i++)
        {
            CarIdentify car = cachedCars[i];
            if (car.kind == CarKind.Player)
                carDisplayNames[car] = "Player";
            else
                RegisterAIName(car);
        }
    }

    private void RegisterAIName(CarIdentify car)
    {
        if (car == null || carDisplayNames.ContainsKey(car))
            return;
        CarAIInfo info = car.GetComponent<CarAIInfo>();
        string modelName = info != null && info.carDefinition != null ? info.carDefinition.displayName : GetFallbackAIName(car);
        if (modelName.Equals("Basic car", System.StringComparison.OrdinalIgnoreCase))
            modelName = "Basic AI car";

        string colorName = info != null && info.isBasicCar && !string.IsNullOrWhiteSpace(info.colorName) ? info.colorName : null;
        string groupName = string.IsNullOrEmpty(colorName) ? modelName : modelName + " " + colorName;
        aiNameCounts.TryGetValue(groupName, out int currentCount);
        int number = currentCount + 1;
        aiNameCounts[groupName] = number;
        carDisplayNames[car] = groupName + " " + number;
    }

    private string GetFallbackAIName(CarIdentify car)
    {
        string modelName = car.gameObject.name;
        int cloneSuffixIndex = modelName.IndexOf("(Clone)", System.StringComparison.Ordinal);
        if (cloneSuffixIndex >= 0)
            modelName = modelName.Substring(0, cloneSuffixIndex);
        modelName = modelName.Trim();
        if (string.IsNullOrWhiteSpace(modelName))
            return "AI Car";
        if (modelName.IndexOf("Basic AI car", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return "Basic AI car";
        return modelName;
    }

    private string GetCarDisplayName(CarIdentify car)
    {
        if (car == null)
            return "Unknown";
        if (car.kind == CarKind.Player)
            return "Player";
        if (!carDisplayNames.TryGetValue(car, out string displayName))
        {
            RegisterAIName(car);
            carDisplayNames.TryGetValue(car, out displayName);
        }
        return string.IsNullOrWhiteSpace(displayName) ? "AI Car" : displayName;
    }

    private void RecordPlayerLapTime(int lapNumber)
    {
        EnsureRaceTimerStarted();
        float totalElapsed = Time.time - raceStartTime;
        float lapTime = totalElapsed - previousLapTime;
        previousLapTime = totalElapsed;
        SetLapTextForNumber(lapNumber, lapTime);
    }

    private void SetLapTextForNumber(int lapNumber, float lapTime)
    {
        TMP_Text target = null;
        switch (lapNumber)
        {
            case 1: target = kierros1Text; break;
            case 2: target = kierros2Text; break;
            case 3: target = kierros3Text; break;
        }
        if (target != null)
        {
            target.text = "Lap " + lapNumber + ": " + FormatTime(lapTime);
            SetLapTextVisible(target, true);
        }
    }

    private void SetLapTextVisible(TMP_Text target, bool visible)
    {
        if (target != null)
            target.enabled = visible;
    }

    private void SetRaceHudVisible(bool visible)
    {
        if (raceTimeHudText != null)
            raceTimeHudText.gameObject.SetActive(visible);
        if (playerPositionText != null)
            playerPositionText.gameObject.SetActive(visible);
    }

    private string FormatTime(float seconds)
    {
        seconds = Mathf.Max(0f, seconds);
        int minutes = Mathf.FloorToInt(seconds / 60f);
        float remainingSeconds = seconds - minutes * 60f;
        return minutes.ToString("00") + ":" + remainingSeconds.ToString("00.000");
    }

    private void UpdateBestTime(float totalTime)
    {
        if (totalTime <= 0f)
            return;
        string sceneName = SceneManager.GetActiveScene().name;
        string key = "Ajopeli_BestTime_" + sceneName;
        float currentBest = PlayerPrefs.GetFloat(key, -1f);
        if (currentBest < 0f && sceneName == "KKartOG")
        {
            float oldBest = PlayerPrefs.GetFloat("Ajopeli_BestTime", -1f);
            if (oldBest > 0f)
            {
                currentBest = oldBest;
                PlayerPrefs.SetFloat(key, oldBest);
            }
        }
        if (currentBest < 0f || totalTime < currentBest)
        {
            PlayerPrefs.SetFloat(key, totalTime);
            PlayerPrefs.Save();
            currentBest = totalTime;
        }
        if (parasIkinAikaText != null)
        {
            parasIkinAikaText.text = "<mark>Best time: " + FormatTime(currentBest) + "</mark>";
            SetBestTimeVisible(true);
        }
    }

    private void SetBestTimeVisible(bool visible)
    {
        if (parasIkinAikaText != null && parasIkinAikaText.gameObject != null)
            parasIkinAikaText.gameObject.SetActive(visible);
    }

    private IEnumerator BackToMainMenuCountdown()
    {
        TMP_Text boostText = FindBoostText();
        int secondsLeft = Mathf.CeilToInt(backToMenuDelay);
        while (secondsLeft > 0)
        {
            if (boostText != null)
                boostText.text = "Returning to main menu in " + secondsLeft + "s";
            yield return new WaitForSeconds(1f);
            secondsLeft--;
        }
        SceneTransitionManager.LoadScene(mainMenuSceneName);
    }

    private TMP_Text FindBoostText()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            Player playerScript = player.GetComponent<Player>();
            if (playerScript != null)
                return playerScript.uiText;
        }
        return null;
    }

    private TMP_Text FindLapsText()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            PelaajanKierrosTarkastus validator = player.GetComponent<PelaajanKierrosTarkastus>();
            if (validator != null)
                return validator.lapsText;
        }
        return null;
    }

    private void ShowVictoryCamera()
    {
        Transform cam = victoryCamera != null ? victoryCamera : FindPlayerCameraTransform();
        if (cam == null)
        {
            Debug.LogWarning("Tuomari: Camera not found for the post-race camera.");
            return;
        }

        Camera cameraComponent = cam.GetComponent<Camera>();
        if (cameraComponent == null)
            cameraComponent = cam.GetComponentInChildren<Camera>();
        if (cameraComponent != null)
            cam = cameraComponent.transform;

        LookBackCamera[] controllers = FindObjectsByType<LookBackCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null && controllers[i].carCamera == cam)
                controllers[i].enabled = false;
        }

        cam.SetParent(null, true);
        if (victoryCameraRoutine != null)
            StopCoroutine(victoryCameraRoutine);
        victoryCameraRoutine = StartCoroutine(AnimateVictoryCamera(cam));
    }

    private IEnumerator AnimateVictoryCamera(Transform cam)
    {
        List<Transform> targets = new List<Transform>();
        AICar[] aiCars = FindObjectsByType<AICar>(FindObjectsSortMode.None);
        for (int i = 0; i < aiCars.Length; i++)
        {
            if (aiCars[i] != null && aiCars[i].gameObject.activeInHierarchy)
                targets.Add(aiCars[i].transform);
        }
        if (targets.Count == 0)
        {
            Transform player = GameObject.FindWithTag("Player")?.transform;
            if (player != null)
                targets.Add(player);
        }
        if (targets.Count == 0 || cam == null)
            yield break;

        float totalDuration = Mathf.Max(0.1f, backToMenuDelay);
        float segmentDuration = totalDuration / targets.Count;
        float startTime = Time.unscaledTime;
        while (Time.unscaledTime - startTime < totalDuration && cam != null)
        {
            float elapsed = Time.unscaledTime - startTime;
            int index = Mathf.Min(targets.Count - 1, Mathf.FloorToInt(elapsed / Mathf.Max(0.01f, segmentDuration)));
            Transform target = targets[index];
            if (target != null)
            {
                Vector3 desiredPosition = target.position - target.forward * victoryCameraDistance + target.right * victoryCameraSideOffset + Vector3.up * victoryCameraHeight;
                Vector3 lookAt = target.position + Vector3.up * victoryCameraLookHeight;
                float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, victoryCameraFollowSpeed) * Time.unscaledDeltaTime);
                cam.position = Vector3.Lerp(cam.position, desiredPosition, blend);
                Quaternion desiredRotation = Quaternion.LookRotation(lookAt - cam.position, Vector3.up);
                cam.rotation = Quaternion.Slerp(cam.rotation, desiredRotation, blend);
            }
            yield return null;
        }
        victoryCameraRoutine = null;
    }

    private Transform FindPlayerCameraTransform()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
            return null;
        Camera[] cameras = player.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].enabled && cameras[i].gameObject.activeInHierarchy)
                return cameras[i].transform;
        }
        return cameras.Length > 0 && cameras[0] != null ? cameras[0].transform : null;
    }
}