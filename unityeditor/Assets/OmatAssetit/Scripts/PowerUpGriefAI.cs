using UnityEngine;
using TMPro;
using System.Collections;

public class TriggerBlueCarRotation : MonoBehaviour
{
    [Header("AI cars (optional fallback)")]
    public AICar blueCarScript;

    [Header("Trigger settings")]
    public string requiredTag = "Player";
    public TMP_Text msgText;
    private bool activated;
    private Coroutine messageRoutine;

    private void OnTriggerEnter(Collider other)
    {
        if (activated || !IsPlayer(other))
            return;

        activated = true;
        AICar[] cars = FindObjectsByType<AICar>(FindObjectsSortMode.None);
        int changed = 0;

        for (int i = 0; i < cars.Length; i++)
        {
            AICar car = cars[i];
            if (car == null || car.IsPedestrian || !car.gameObject.activeInHierarchy)
                continue;

            car.enabled = true;
            car.rotationSpeed = 0f;
            changed++;
        }

        if (changed == 0 && blueCarScript != null)
        {
            blueCarScript.enabled = true;
            blueCarScript.rotationSpeed = 0f;
            changed = 1;
        }

        if (changed == 0)
            Debug.LogWarning("AIPowerUpGrief: No active AI cars were found.", this);

        if (messageRoutine != null)
            StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(ShowSecretMessage());
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        if (other.CompareTag(requiredTag))
            return true;

        Player player = other.GetComponentInParent<Player>();
        return player != null && (player.CompareTag(requiredTag) || player.transform.root.CompareTag(requiredTag));
    }

    private IEnumerator ShowSecretMessage()
    {
        if (msgText != null)
        {
            msgText.gameObject.SetActive(true);
            msgText.text = "Secret button pressed!";
            yield return new WaitForSeconds(2f);
            msgText.text = string.Empty;
            msgText.gameObject.SetActive(false);
        }
        messageRoutine = null;
    }
}