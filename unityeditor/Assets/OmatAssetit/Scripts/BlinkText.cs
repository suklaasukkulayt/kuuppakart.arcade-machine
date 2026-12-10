using UnityEngine;
using TMPro;

public class BlinkText : MonoBehaviour
{
    [Header("Blinking settings")]
    public TMP_Text text;
    public string message = "Press any button to start";
    public string message2 = "Press enter or click here";
    public float interval = 1f;
    private bool showing = false;

    void OnEnable()
    {
        InvokeRepeating(nameof(ToggleText), 0f, interval);
    }

    void OnDisable()
    {
        CancelInvoke(nameof(ToggleText));
    }

    void Awake()
    {
        if (text != null)
            text.raycastTarget = false;
    }

    void ToggleText()
    {
        showing = !showing;
        if (KuuppaKartControls.Instance != null && KuuppaKartControls.Instance.Profile == KuuppaKartControlProfile.Arcade)
        {
            text.text = showing ? message : "";
        } else
        {
            text.text = showing ? message2 : "";
        }
        
    }
}