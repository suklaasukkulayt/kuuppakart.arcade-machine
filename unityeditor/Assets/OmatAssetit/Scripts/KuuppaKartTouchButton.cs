using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class KuuppaKartTouchButton : MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler
{
    public KuuppaKartAction action;
    private KuuppaKartControls controls;
    private bool held;

    private void Awake()
    {
        controls = KuuppaKartControls.EnsureInstance();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (held)
            return;

        held = true;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        controls.SetOnScreenButton(action, true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Release();
    }

    private void Update()
    {
        if (held && !IsAnyPointerDown())
            Release();
    }

    private void OnDisable()
    {
        Release();
    }

    private static bool IsAnyPointerDown()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
            return true;

        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null)
            return false;

        for (int i = 0; i < touchscreen.touches.Count; i++)
            if (touchscreen.touches[i].isInProgress)
                return true;

        return false;
    }

    private void Release()
    {
        if (!held)
            return;

        held = false;

        if (controls != null)
            controls.SetOnScreenButton(action, false);
    }
}