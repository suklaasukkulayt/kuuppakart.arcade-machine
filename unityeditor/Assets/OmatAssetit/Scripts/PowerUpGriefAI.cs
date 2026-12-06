using UnityEngine;
using TMPro;
using System.Text;
using System.Collections;

public class TriggerBlueCarRotation : MonoBehaviour
{
    [Header("AI car script:")]
    public AICar blueCarScript;

    [Header("Crash settings:")]
    public string requiredTag = "Player";
    public TMP_Text msgText;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(requiredTag))
        {
            if (blueCarScript != null)
            {
                blueCarScript.enabled = true;
                blueCarScript.rotationSpeed = 0.1f;
                StartCoroutine(ShowSecretMessage());
            }
            else
            {
                Debug.LogWarning("AI car script isn't here :<");
            }
        }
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
    }
}