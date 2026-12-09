using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class GameplayFreecam : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 12f;
    [SerializeField, Min(1f)] private float fastMoveMultiplier = 4f;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Min(1f)] private float controllerLookSpeed = 150f;

    private Transform cameraTransform;
    private Transform originalParent;
    private Vector3 originalLocalPosition;
    private Vector3 originalLocalScale;
    private Vector3 originalWorldPosition;
    private Quaternion originalLocalRotation;
    private Quaternion originalWorldRotation;
    private LookBackCamera followCamera;
    private Player player;
    private Rigidbody playerBody;
    private KuuppaKartControls controls;
    private PelaajanKierrosTarkastus checkpointHud;
    private bool originalFollowEnabled;
    private bool originalPlayerEnabled;
    private RigidbodyConstraints originalConstraints;
    private CursorLockMode originalCursorLockState;
    private bool originalCursorVisible;

    private float yaw;
    private float pitch;
    private readonly List<RaycastResult> pointerResults = new List<RaycastResult>();

    public bool IsActive { get; private set; }

    public void Toggle()
    {
        if (IsActive)
            StopFreecam();
        else
            StartFreecam();
    }

    private void StartFreecam()
    {
        controls = KuuppaKartControls.EnsureInstance();
        GameObject playerObject = GameObject.FindWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.GetComponent<Player>();
            followCamera = playerObject.GetComponentInChildren<LookBackCamera>(true);
        }

        if (player == null)
            player = FindFirstObjectByType<Player>();

        if (followCamera == null)
            followCamera = FindFirstObjectByType<LookBackCamera>();

        if (player != null)
        {
            playerBody = player.GetComponent<Rigidbody>();
            checkpointHud = player.GetComponentInChildren<PelaajanKierrosTarkastus>(true);
        }

        if (checkpointHud == null)
            checkpointHud = FindFirstObjectByType<PelaajanKierrosTarkastus>();

        Camera targetCamera = followCamera != null && followCamera.carCamera != null ? followCamera.carCamera.GetComponent<Camera>() : null;

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
        {
            Debug.LogWarning("GameplayFreecam: Player camera not found.");
            return;
        }

        cameraTransform = targetCamera.transform;
        originalParent = cameraTransform.parent;
        originalLocalPosition = cameraTransform.localPosition;
        originalLocalRotation = cameraTransform.localRotation;
        originalLocalScale = cameraTransform.localScale;
        originalWorldPosition = cameraTransform.position;
        originalWorldRotation = cameraTransform.rotation;
        originalCursorLockState = Cursor.lockState;
        originalCursorVisible = Cursor.visible;
        originalFollowEnabled = followCamera != null && followCamera.enabled;
        originalPlayerEnabled = player != null && player.enabled;

        Vector3 angles = cameraTransform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        pitch = Mathf.Clamp(pitch, -89f, 89f);

        if (followCamera != null)
            followCamera.enabled = false;

        if (player != null)
            player.enabled = false;

        if (playerBody != null)
        {
            originalConstraints = playerBody.constraints;
            playerBody.constraints = RigidbodyConstraints.FreezeAll;
            playerBody.linearVelocity = Vector3.zero;
            playerBody.angularVelocity = Vector3.zero;
        }

        cameraTransform.SetParent(null, true);
        IsActive = true;

        if (controls != null)
            controls.SetFreecamMode(true);
    }

    private void StopFreecam()
    {
        if (!IsActive)
            return;

        IsActive = false;

        if (cameraTransform != null)
        {
            if (originalParent != null)
            {
                cameraTransform.SetParent(originalParent, false);
                cameraTransform.localPosition = originalLocalPosition;
                cameraTransform.localRotation = originalLocalRotation;
                cameraTransform.localScale = originalLocalScale;
            }
            else
            {
                cameraTransform.SetPositionAndRotation(originalWorldPosition, originalWorldRotation);
            }
        }

        if (playerBody != null)
        {
            playerBody.constraints = originalConstraints;
            playerBody.linearVelocity = Vector3.zero;
            playerBody.angularVelocity = Vector3.zero;
        }

        if (player != null)
            player.enabled = originalPlayerEnabled;

        if (followCamera != null)
            followCamera.enabled = originalFollowEnabled;

        if (controls != null)
            controls.SetFreecamMode(false);

        Cursor.lockState = originalCursorLockState;
        Cursor.visible = originalCursorVisible;

        cameraTransform = null;
    }

    private void Update()
    {
        if (!IsActive || cameraTransform == null)
            return;

        if (Time.timeScale <= 0f)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad gamepad = Gamepad.current;
        Touchscreen touchscreen = Touchscreen.current;

        CheckUnsupportedPointerInput(mouse, touchscreen);

        if (mouse != null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Vector2 look = mouse.delta.ReadValue();
            yaw += look.x * mouseSensitivity;
            pitch -= look.y * mouseSensitivity;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        float dt = Time.unscaledDeltaTime;

        if (gamepad != null)
        {
            Vector2 look = gamepad.rightStick.ReadValue();
            yaw += look.x * controllerLookSpeed * dt;
            pitch -= look.y * controllerLookSpeed * dt;
        }

        pitch = Mathf.Clamp(pitch, -89f, 89f);
        cameraTransform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        Vector2 planarMovement = Vector2.zero;
        float verticalMovement = 0f;
        bool fastMovement = false;

        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed) planarMovement.y += 1f;
            if (keyboard.sKey.isPressed) planarMovement.y -= 1f;
            if (keyboard.aKey.isPressed) planarMovement.x -= 1f;
            if (keyboard.dKey.isPressed) planarMovement.x += 1f;

            if (keyboard.spaceKey.isPressed) verticalMovement += 1f;
            if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) verticalMovement -= 1f;

            fastMovement = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        }

        if (gamepad != null)
        {
            planarMovement += gamepad.leftStick.ReadValue();
            verticalMovement += gamepad.rightTrigger.ReadValue() - gamepad.leftTrigger.ReadValue();
            fastMovement |= gamepad.rightShoulder.isPressed;
        }

        Vector3 direction =
            cameraTransform.forward * planarMovement.y +
            cameraTransform.right * planarMovement.x +
            Vector3.up * verticalMovement;

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        float speed = moveSpeed;

        if (fastMovement)
            speed *= fastMoveMultiplier;

        cameraTransform.position += direction * speed * dt;
    }

    private void CheckUnsupportedPointerInput(Mouse mouse, Touchscreen touchscreen)
    {
        if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
        {
            ShowPointerWarning(touchscreen.primaryTouch.position.ReadValue());
            return;
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            ShowPointerWarning(mouse.position.ReadValue());
    }

    private void ShowPointerWarning(Vector2 position)
    {
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem != null)
        {
            pointerResults.Clear();

            PointerEventData pointer = new PointerEventData(eventSystem)
            {
                position = position
            };

            eventSystem.RaycastAll(pointer, pointerResults);

            for (int i = 0; i < pointerResults.Count; i++)
            {
                KuuppaKartTouchButton button =
                    pointerResults[i].gameObject.GetComponentInParent<KuuppaKartTouchButton>();

                if (button != null && button.action == KuuppaKartAction.Pause)
                    return;
            }
        }

        if (checkpointHud != null)
            checkpointHud.ShowFreecamInputMessage();
    }

    private void OnDisable()
    {
        if (IsActive)
            StopFreecam();
    }

    private void OnDestroy()
    {
        if (IsActive)
            StopFreecam();
    }
}