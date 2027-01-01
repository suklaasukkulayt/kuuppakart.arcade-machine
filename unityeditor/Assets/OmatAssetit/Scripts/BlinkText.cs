using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class BlinkText : MonoBehaviour
{
    [Header("Blinking settings")]
    public TMP_Text text;
    public Button button;
    public GameObject button2;
    public string message = "Press any button to start";
    public string message2 = "Press enter or click here";
    public float interval = 1f;
    private bool showing = false;

    void OnEnable()
    {
        Init();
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

    void Init()
    {
        showing = !showing;
        if (KuuppaKartControls.Instance != null && KuuppaKartControls.Instance.Profile == KuuppaKartControlProfile.Arcade)
        {
            button.gameObject.SetActive(showing ? true : false);
            button2.gameObject.SetActive(showing ? false : true);
        } else
        {
            button.gameObject.SetActive(showing ? false : true);
            button2.gameObject.SetActive(showing ? true : false);
        }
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