using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;

public class PelaajanKierrosTarkastus : MonoBehaviour
{
    public int checkpointCount = 11;
    public TMP_Text lapsText;
    public float missedCheckpointMessageDuration = 2f;
    public float missedCheckpointSuppressionAfterLap = 5f;

    [Header("Checkpoint HUD")]
    public TMP_Text checkpointMessageText;
    public float checkpointHitMessageDuration = 0.9f;
    public float checkpointMissedMessageDuration = 1.8f;
    [Min(1f)] public float missedMessageSizeMultiplier = 1.5f;
    public Color checkpointHitColor = new Color(0.18f, 1f, 0.35f, 1f);
    public Color checkpointMissedColor = new Color(1f, 0.12f, 0.08f, 1f);

    [Header("Missed Checkpoint Glow")]
    public Material missedCheckpointGlowMaterial;
    public Color missedCheckpointGlowColor = new Color(1f, 0.08f, 0.025f, 0.95f);
    [Min(0.001f)] public float missedCheckpointGlowWidth = 0.12f;
    [Min(1f)] public float missedCheckpointGlowScale = 1.18f;
    [Min(0f)] public float missedCheckpointGlowPulseSpeed = 3.5f;

    private bool[] visited;
    private int visitedCount;
    private int lastDisplayedLap = 0;
    private int lastDisplayedMaxLap = 3;

    private Coroutine missedCheckpointRoutine;
    private Coroutine checkpointMessageRoutine;

    private float checkpointMessageBaseFontSize;
    private Vector3 checkpointMessageBaseScale;

    private bool isPlayer;
    private MeshRenderer[][] checkpointGlowRenderers;
    private bool hasLastCheckpointPose;
    private Vector3 lastCheckpointPosition;
    private Quaternion lastCheckpointRotation = Quaternion.identity;
    private Rigidbody poseBody;

    public int TotalCheckpointCount => visited != null ? visited.Length : Mathf.Max(0, checkpointCount);
    private bool IsRaceFinished => GameManager.Instance != null && GameManager.Instance.Phase == RacePhase.Finished;

    public int SequentialCheckpointCount
    {
        get
        {
            if (visited == null)
                return 0;

            int count = 0;
            while (count < visited.Length && visited[count])
                count++;

            return count;
        }
    }

    public bool HasOutOfOrderCheckpoints
    {
        get
        {
            if (visited == null)
                return false;

            int expected = SequentialCheckpointCount;

            for (int i = expected + 1; i < visited.Length; i++)
                if (visited[i])
                    return true;

            return false;
        }
    }

    private void Awake()
    {
        CarIdentify identity = GetComponentInParent<CarIdentify>();

        isPlayer = (identity != null && identity.kind == CarKind.Player) || gameObject.CompareTag("Player");

        ResetLap();
    }

    private void Start()
    {
        if (checkpointMessageText != null)
        {
            checkpointMessageBaseFontSize = checkpointMessageText.fontSize;
            checkpointMessageBaseScale = checkpointMessageText.transform.localScale;
            checkpointMessageText.text = string.Empty;
            checkpointMessageText.gameObject.SetActive(false);
        }

        if (isPlayer)
            CacheCheckpointMarkers();
    }

    private void SetCheckpointGlow(int index, bool enabled)
    {
        if (checkpointGlowRenderers == null || index < 0 || index >= checkpointGlowRenderers.Length || checkpointGlowRenderers[index] == null)
            return;

        for (int i = 0; i < checkpointGlowRenderers[index].Length; i++)
        {
            if (checkpointGlowRenderers[index][i] != null)
                checkpointGlowRenderers[index][i].enabled = enabled;
        }
}

    public void UpdateLapsText(int currentLap, int maxLap)
    {
        lastDisplayedLap = currentLap;
        lastDisplayedMaxLap = maxLap;

        if (missedCheckpointRoutine == null)
            UpdateLapsTextDisplay();
    }

    private void UpdateLapsTextDisplay()
    {
        if (lapsText == null)
            return;

        lapsText.text = $"Lap: {lastDisplayedLap}/{lastDisplayedMaxLap}";
    }

    public void ShowMissedCheckpointsMessage()
    {
        if (isPlayer)
        {
            if (checkpointGlowRenderers == null)
                CacheCheckpointMarkers();

            if (checkpointGlowRenderers != null)
            {
                for (int i = 0; i < visited.Length; i++)
                {
                    if (!visited[i])
                        SetCheckpointGlow(i, true);
                }
            }

            ShowCheckpointMessage("YOU DIDN'T HIT ALL CHECKPOINTS!", checkpointMissedColor, true, missedCheckpointMessageDuration);
        }

        if (lapsText == null)
            return;

        if (missedCheckpointRoutine != null)
            StopCoroutine(missedCheckpointRoutine);

        missedCheckpointRoutine = StartCoroutine(MissedCheckpointsRoutine());
    }

    public void ShowFreecamInputMessage()
    {
        ShowCheckpointMessage("Freecam is keyboard (+ controller) only!", new Color(1f, 0.8f, 0.25f, 1f), false, 2f);
    }

    private IEnumerator MissedCheckpointsRoutine()
    {
        lapsText.text = "<mark=#ff000050>You didn't hit all checkpoints!</mark>";
        yield return new WaitForSeconds(missedCheckpointMessageDuration);
        UpdateLapsTextDisplay();
        missedCheckpointRoutine = null;
    }

    public void ResetLap()
    {
        visited = new bool[Mathf.Max(0, checkpointCount)];
        visitedCount = 0;

        if (checkpointGlowRenderers != null)
        {
            for (int i = 0; i < checkpointGlowRenderers.Length; i++)
                SetCheckpointGlow(i, false);
        }
    }

    public bool TryGetLastCheckpointPose(out Vector3 position, out Quaternion rotation)
    {
        position = lastCheckpointPosition;
        rotation = lastCheckpointRotation;
        return hasLastCheckpointPose;
    }

    private void RecordCheckpointPose()
    {
        if (!isPlayer)
            return;

        if (poseBody == null)
            poseBody = GetComponentInParent<Rigidbody>();

        Transform source = poseBody != null ? poseBody.transform : transform;
        Vector3 flatForward = new Vector3(source.forward.x, 0f, source.forward.z);
        if (flatForward.sqrMagnitude < 0.0001f)
            return;

        lastCheckpointPosition = poseBody != null ? poseBody.position : transform.position;
        lastCheckpointRotation = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
        hasLastCheckpointPose = true;
    }

    public void MarkVisited(int index)
    {
        if (index < 0 || index >= visited.Length)
            return;

        RecordCheckpointPose();

        if (visited[index])
            return;

        int expected = 0;

        while (expected < visited.Length && visited[expected])
            expected++;

        visited[index] = true;
        visitedCount++;

        if (isPlayer && checkpointGlowRenderers != null &&
            index < checkpointGlowRenderers.Length &&
            checkpointGlowRenderers[index] != null)
        {
            SetCheckpointGlow(index, false);
        }

        if (!isPlayer || IsRaceFinished)
            return;

        if (index > expected)
        {
            ShowCheckpointMessage(
                $"MISSED CHECKPOINT {expected + 1}!",
                checkpointMissedColor,
                true,
                checkpointMissedMessageDuration
            );
        }
        else if (index == expected)
        {
            ShowCheckpointMessage(
                $"CHECKPOINT {index + 1} HIT!",
                checkpointHitColor,
                false,
                checkpointHitMessageDuration
            );
        }
    }

    private void ShowCheckpointMessage(string message, Color color, bool large, float duration)
    {
        if (!isPlayer || checkpointMessageText == null)
            return;

        if (checkpointMessageBaseFontSize <= 0f)
        {
            checkpointMessageBaseFontSize = checkpointMessageText.fontSize;
            checkpointMessageBaseScale = checkpointMessageText.transform.localScale;
        }

        if (checkpointMessageRoutine != null)
            StopCoroutine(checkpointMessageRoutine);

        checkpointMessageText.gameObject.SetActive(true);
        checkpointMessageText.text = message;
        checkpointMessageText.color = color;

        checkpointMessageText.fontSize = checkpointMessageBaseFontSize *
            (large ? missedMessageSizeMultiplier : 1f);

        checkpointMessageText.transform.localScale = checkpointMessageBaseScale *
            (large ? 1.12f : 1f);

        checkpointMessageRoutine = StartCoroutine(HideCheckpointMessage(duration));
    }

    private IEnumerator HideCheckpointMessage(float duration)
    {
        yield return new WaitForSeconds(duration);

        if (checkpointMessageText != null)
        {
            checkpointMessageText.text = string.Empty;
            checkpointMessageText.fontSize = checkpointMessageBaseFontSize;
            checkpointMessageText.transform.localScale = checkpointMessageBaseScale;
            checkpointMessageText.gameObject.SetActive(false);
        }

        checkpointMessageRoutine = null;
    }

    private void CacheCheckpointMarkers()
    {
        checkpointGlowRenderers = new MeshRenderer[Mathf.Max(0, checkpointCount)][];

        if (missedCheckpointGlowMaterial == null)
        {
            Debug.LogWarning("Missing Checkpoint Glow Material.", this);
            return;
        }

        CheckpointTarkistus[] checkpoints = FindObjectsByType<CheckpointTarkistus>(FindObjectsSortMode.None);
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        List<Transform> markers = new List<Transform>();

        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];

            if (t != null && (t.name == "Exclamation_Up" || t.name.StartsWith("Exclamation_Up (")))
                markers.Add(t);
        }

        HashSet<Transform> usedMarkers = new HashSet<Transform>();

        for (int i = 0; i < checkpointGlowRenderers.Length; i++)
        {
            CheckpointTarkistus checkpoint = null;

            for (int j = 0; j < checkpoints.Length; j++)
            {
                if (checkpoints[j] != null && checkpoints[j].orderIndex == i)
                {
                    checkpoint = checkpoints[j];
                    break;
                }
            }

            if (checkpoint == null)
                continue;

            Transform closestMarker = null;
            float closestDistance = float.MaxValue;

            for (int j = 0; j < markers.Count; j++)
            {
                Transform marker = markers[j];

                if (marker == null || usedMarkers.Contains(marker))
                    continue;

                float distance = (marker.position - checkpoint.transform.position).sqrMagnitude;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestMarker = marker;
                }
            }

            if (closestMarker == null)
                continue;

            usedMarkers.Add(closestMarker);
            MeshRenderer[] sourceRenderers = closestMarker.GetComponentsInChildren<MeshRenderer>(true);
            List<MeshRenderer> glowList = new List<MeshRenderer>();

            for (int j = 0; j < sourceRenderers.Length; j++)
            {
                MeshRenderer sourceRenderer = sourceRenderers[j];

                if (sourceRenderer == null)
                    continue;

                MeshFilter sourceFilter = sourceRenderer.GetComponent<MeshFilter>();

                if (sourceFilter == null || sourceFilter.sharedMesh == null)
                    continue;

                GameObject glowObject = new GameObject("MissedCheckpointGlow");
                glowObject.transform.SetParent(sourceRenderer.transform, false);
                glowObject.transform.localScale = Vector3.one * missedCheckpointGlowScale;

                MeshFilter glowFilter = glowObject.AddComponent<MeshFilter>();
                glowFilter.sharedMesh = sourceFilter.sharedMesh;

                MeshRenderer glowRenderer = glowObject.AddComponent<MeshRenderer>();
                glowRenderer.sharedMaterial = missedCheckpointGlowMaterial;
                glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                glowRenderer.receiveShadows = false;
                glowRenderer.allowOcclusionWhenDynamic = false;

                MaterialPropertyBlock block = new MaterialPropertyBlock();
                block.SetColor("_GlowColor", missedCheckpointGlowColor);
                block.SetFloat("_OutlineWidth", missedCheckpointGlowWidth);
                block.SetFloat("_PulseSpeed", missedCheckpointGlowPulseSpeed);

                glowRenderer.SetPropertyBlock(block);
                glowRenderer.enabled = false;

                glowList.Add(glowRenderer);
            }

            checkpointGlowRenderers[i] = glowList.ToArray();
        }
    }

    public bool AllVisitedThisLap => visitedCount == visited.Length;
}