using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-800)]
public sealed class KuuppaKartHUDVisibility : MonoBehaviour
{
    private const string HiddenKey = "KuuppaKart_Gameplay_HideHUD";

    [Header("HUD")]
    [SerializeField] private GameObject[] hudRoots;

    [Header("Touch controls")]
    [SerializeField] private Transform touchButtonsRoot;
    [SerializeField] private KuuppaKartTouchButton pauseButton;

    private readonly Dictionary<GameObject, bool> originalStates = new Dictionary<GameObject, bool>();
    private bool pauseButtonShown;
    public bool IsHudHidden { get; private set; }
    private void Awake()
    {
        if (touchButtonsRoot == null)
            FindTouchButtonsRoot();

        if (hudRoots != null)
            foreach (GameObject root in hudRoots)
                Cache(root);

        if (touchButtonsRoot != null)
        {
            KuuppaKartTouchButton[] buttons = touchButtonsRoot.GetComponentsInChildren<KuuppaKartTouchButton>(true);

            foreach (KuuppaKartTouchButton button in buttons)
            {
                if (button == null) continue;

                if (button.action == KuuppaKartAction.Pause)
                    pauseButton = button;
                else
                    Cache(button.gameObject);
            }

            KuuppaKartTouchJoystick[] joysticks = touchButtonsRoot.GetComponentsInChildren<KuuppaKartTouchJoystick>(true);

            foreach (KuuppaKartTouchJoystick joystick in joysticks)
                if (joystick != null)
                    Cache(joystick.gameObject);
        }

        if (pauseButton != null)
            Cache(pauseButton.gameObject);

        IsHudHidden = PlayerPrefs.GetInt(HiddenKey, 0) != 0;
        Apply();
    }

    private void Update()
    {
        if (!IsHudHidden || pauseButtonShown)
            return;

        Mouse mouse = Mouse.current;
        Touchscreen touchscreen = Touchscreen.current;
        bool clicked = (mouse != null && mouse.leftButton.wasPressedThisFrame) || (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame);

        if (!clicked)
            return;

        pauseButtonShown = true;
        if (pauseButton != null && originalStates.TryGetValue(pauseButton.gameObject, out bool original))
            pauseButton.gameObject.SetActive(original);
    }

    public void ToggleHud()
    {
        SetHidden(!IsHudHidden);
    }

    public void ShowHud()
    {
        SetHidden(false);
    }

    private void SetHidden(bool hidden)
    {
        IsHudHidden = hidden;
        pauseButtonShown = false;
        PlayerPrefs.SetInt(HiddenKey, hidden ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }

    private void Apply()
    {
        foreach (KeyValuePair<GameObject, bool> pair in originalStates)
        {
            if (pair.Key == null)
                continue;

            bool isPauseButton = pauseButton != null && pair.Key == pauseButton.gameObject;
            bool active = !IsHudHidden && pair.Value;

            if (IsHudHidden && isPauseButton)
                active = pauseButtonShown && pair.Value;

            pair.Key.SetActive(active);
        }
    }

    private void Cache(GameObject target)
    {
        if (target != null && !originalStates.ContainsKey(target))
            originalStates.Add(target, target.activeSelf);
    }

    private void FindTouchButtonsRoot()
    {
        GameObject[] objects = Resources.FindObjectsOfTypeAll<GameObject>();

        foreach (GameObject candidate in objects)
        {
            if (candidate == null || candidate.name != "Buttons")
                continue;

            if (!candidate.scene.IsValid() || candidate.scene.handle != gameObject.scene.handle)
                continue;

            if (candidate.GetComponent<RectTransform>() == null)
                continue;

            touchButtonsRoot = candidate.transform;
            return;
        }
    }
}