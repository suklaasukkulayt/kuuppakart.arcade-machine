
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class GameplayFreecam : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 12f;
    [SerializeField, Min(1f)] private float fastMoveMultiplier = 4f;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;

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
    private bool originalFollowEnabled;
    private bool originalPlayerEnabled;
    private RigidbodyConstraints originalConstraints;
    private CursorLockMode originalCursorLockState;
    private bool originalCursorVisible;

    private float yaw;
    private float pitch;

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
            playerBody = player.GetComponent<Rigidbody>();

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
    }

    private void StopFreecam()
    {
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

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (mouse != null)
        {
            Vector2 look = mouse.delta.ReadValue();
            yaw += look.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, -89f, 89f);
            cameraTransform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        if (keyboard == null)
            return;

        Vector3 direction = Vector3.zero;

        if (keyboard.wKey.isPressed) direction += cameraTransform.forward;
        if (keyboard.sKey.isPressed) direction -= cameraTransform.forward;
        if (keyboard.aKey.isPressed) direction -= cameraTransform.right;
        if (keyboard.dKey.isPressed) direction += cameraTransform.right;
        if (keyboard.spaceKey.isPressed) direction += Vector3.up;
        if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) direction -= Vector3.up;

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        float speed = moveSpeed;

        if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
            speed *= fastMoveMultiplier;

        cameraTransform.position += direction * speed * Time.unscaledDeltaTime;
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