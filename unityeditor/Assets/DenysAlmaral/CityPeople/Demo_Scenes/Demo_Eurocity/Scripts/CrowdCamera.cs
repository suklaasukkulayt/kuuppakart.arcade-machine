using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM && HAS_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EuroCity
{
    [RequireComponent(typeof(Camera))]
    public sealed class CrowdCamera : MonoBehaviour
    {
        public CityCrowd crowd;
        public Material grayMaterial;
        [Min(0.1f)] public float flySpeed = 5f;
        [Min(0.1f)] public float walkSpeed = 1.6f;
        [Min(0.1f)] public float eyeHeight = 1.65f;
        [Min(0.01f)] public float sensitivity = 0.14f;
        public bool mouseSmoothing;
        [Range(0.02f, 0.4f)] public float smoothingSeconds = 0.1f;
        [Min(0.1f)] public float cursorDelay = 1.5f;

#if (ENABLE_INPUT_SYSTEM && HAS_INPUT_SYSTEM) || ENABLE_LEGACY_INPUT_MANAGER
        readonly List<NavMeshAgent> actors = new List<NavMeshAgent>();
        readonly List<(Renderer mesh, Material[] materials)> streetMaterials = new List<(Renderer, Material[])>();
        readonly List<Renderer> hiddenActors = new List<Renderer>();
        bool isolated;
        Camera lens;
        Transform subject;
        Vector3 home, velocity;
        Vector2 pendingLook;
        Quaternion homeRotation;
        float homeFov, targetFov, yaw, pitch;
        float distance, aimHeight, lastActivity;
        bool walking, looking;
        bool showHelp = true;
        bool originalVisibility;
        CursorLockMode originalLock;

        void OnEnable()
        {
            originalVisibility = Cursor.visible;
            originalLock = Cursor.lockState;
            if (!crowd)
            {
                Debug.LogError("EuroCity: assign City Crowd to the camera.", this);
                enabled = false;
                return;
            }

            lens = GetComponent<Camera>();
            home = transform.position;
            homeRotation = transform.rotation;
            homeFov = lens.fieldOfView;
            ResetView();
            ReleaseMouse();
        }

        void ResetView()
        {
            transform.SetPositionAndRotation(home, homeRotation);
            SetFreeView(false);
            targetFov = lens.fieldOfView = homeFov;
        }

        void SetFreeView(bool walk)
        {
            ShowCrowd();
            pendingLook = Vector2.zero;
            subject = null;
            walking = walk;
            velocity = Vector3.zero;
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
        }

        void LateUpdate()
        {
            if (!Application.isFocused) return;
#if ENABLE_INPUT_SYSTEM && HAS_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (mouse == null || keys == null)
            {
                Debug.LogError("EuroCity camera needs a mouse and keyboard.", this);
                enabled = false;
                return;
            }

            bool help = keys.hKey.wasPressedThisFrame;
            bool smooth = keys.mKey.wasPressedThisFrame;
            bool gray = keys.gKey.wasPressedThisFrame;
            bool isolate = keys.iKey.wasPressedThisFrame;
            bool reset = keys.rKey.wasPressedThisFrame;
            bool escape = keys.escapeKey.wasPressedThisFrame;
            bool changeMode = keys.fKey.wasPressedThisFrame;
            bool fast = keys.shiftKey.isPressed;
            bool slow = keys.ctrlKey.isPressed;
            float x = keys.dKey.ReadValue() - keys.aKey.ReadValue();
            float y = keys.eKey.ReadValue() - keys.qKey.ReadValue();
            float z = keys.wKey.ReadValue() - keys.sKey.ReadValue();
            bool click = mouse.leftButton.wasPressedThisFrame;
            bool startLook = mouse.rightButton.wasPressedThisFrame;
            bool holdLook = mouse.rightButton.isPressed;
            Vector2 pixel = mouse.position.ReadValue();
            Vector2 delta = mouse.delta.ReadValue();
            float scroll = mouse.scroll.ReadValue().y;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool help = Input.GetKeyDown(KeyCode.H);
            bool smooth = Input.GetKeyDown(KeyCode.M);
            bool gray = Input.GetKeyDown(KeyCode.G);
            bool isolate = Input.GetKeyDown(KeyCode.I);
            bool reset = Input.GetKeyDown(KeyCode.R);
            bool escape = Input.GetKeyDown(KeyCode.Escape);
            bool changeMode = Input.GetKeyDown(KeyCode.F);
            bool fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool slow = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            float x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            float y = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
            float z = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            bool click = Input.GetMouseButtonDown(0);
            bool startLook = Input.GetMouseButtonDown(1);
            bool holdLook = Input.GetMouseButton(1);
            Vector2 pixel = Input.mousePosition;
            // Undo the default 0.1 sensitivity of the legacy mouse axes.
            Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
            float scroll = Input.mouseScrollDelta.y;
#endif
            if (help) showHelp = !showHelp;
            if (smooth) mouseSmoothing = !mouseSmoothing;
            if (gray) ToggleGray();
            if (isolate && subject) ToggleIsolation();
            if (reset)
            {
                ResetView();
                return;
            }
            if (escape)
            {
                pendingLook = Vector2.zero;
                ReleaseMouse();
                if (subject) SetFreeView(false);
                showHelp = false;
                return;
            }
            if (changeMode) SetFreeView(!walking);

            if (delta != Vector2.zero || scroll != 0 || click)
                lastActivity = Time.unscaledTime;

            if (startLook)
            {
                looking = true;
                Cursor.lockState = CursorLockMode.Locked;
            }
            if (looking && (!holdLook || Cursor.lockState != CursorLockMode.Locked))
                ReleaseMouse();
            Cursor.visible = !looking && Time.unscaledTime - lastActivity < cursorDelay;

            float dt = Time.unscaledDeltaTime;
            UpdateLook(looking ? delta : Vector2.zero, dt);
            if (!looking && !isolated && click && lens.pixelRect.Contains(pixel))
                Pick(lens.ScreenPointToRay(pixel));

            float blend = 1f - Mathf.Exp(-12f * dt);
            if (scroll != 0) targetFov = Mathf.Clamp(targetFov - Mathf.Sign(scroll) * 3f, 15f, 100f);
            lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, targetFov, blend);

            float speed = fast ? 3f : slow ? 0.25f : 1f;
            if (subject)
                Follow(x, y, z, dt * speed, blend);
            else
                Move(x, y, z, speed, dt, blend);
        }

        void ToggleGray()
        {
            if (streetMaterials.Count > 0)
            {
                RestoreStreet();
                return;
            }
            if (!grayMaterial || !crowd.street)
            {
                Debug.LogError("EuroCity: assign Gray Material on Crowd Camera and Street on City Crowd.", this);
                return;
            }

            var slots = new List<Material>();
            foreach (var mesh in crowd.street.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] originals = mesh.sharedMaterials;
                streetMaterials.Add((mesh, originals));
                slots.Clear();
                for (int i = 0; i < originals.Length; i++) slots.Add(grayMaterial);
                mesh.SetSharedMaterials(slots);
            }
        }

        void RestoreStreet()
        {
            foreach (var entry in streetMaterials)
                if (entry.mesh) entry.mesh.sharedMaterials = entry.materials;
            streetMaterials.Clear();
        }

        void ToggleIsolation()
        {
            if (isolated)
            {
                ShowCrowd();
                return;
            }

            // Keep navigation and animation running while the other actors are hidden.
            foreach (var mesh in crowd.GetComponentsInChildren<Renderer>(true))
            {
                if (mesh.transform.IsChildOf(subject) || mesh.forceRenderingOff) continue;
                mesh.forceRenderingOff = true;
                hiddenActors.Add(mesh);
            }
            isolated = true;
        }

        void ShowCrowd()
        {
            foreach (var mesh in hiddenActors)
                if (mesh) mesh.forceRenderingOff = false;
            hiddenActors.Clear();
            isolated = false;
        }

        void UpdateLook(Vector2 delta, float dt)
        {
            Vector2 turn = delta * sensitivity;
            if (mouseSmoothing)
            {
                // Ease out the remaining rotation even after the drag ends.
                pendingLook += turn;
                turn = pendingLook * (1f - Mathf.Exp(-dt / smoothingSeconds));
                pendingLook -= turn;
            }
            else
                pendingLook = Vector2.zero;

            yaw += turn.x;
            pitch = Mathf.Clamp(pitch - turn.y, -89f, 89f);
        }

        void Move(float x, float y, float z, float speed, float dt, float blend)
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 direction = transform.right * x;
            if (walking)
                direction += Quaternion.Euler(0, yaw, 0) * Vector3.forward * z;
            else
                direction += transform.forward * z + Vector3.up * y;

            float rate = walking ? walkSpeed : flySpeed;
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(direction, 1f) * rate * speed, blend);
            Vector3 position = transform.position + velocity * dt;
            // EuroCity's pavement is flat at Y = 0, including the reserved foreground.
            if (walking) position.y = Mathf.Lerp(position.y, eyeHeight, blend);
            transform.position = position;
        }

        void Pick(Ray ray)
        {
            // Spawned actors have no click colliders. Test their agent bounds only on a click.
            float nearest = lens.farClipPlane;
            if (Physics.Raycast(ray, out RaycastHit hit, nearest, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                nearest = hit.distance;

            NavMeshAgent picked = null;
            crowd.GetComponentsInChildren(actors);
            foreach (NavMeshAgent actor in actors)
            {
                float width = actor.radius * 2f;
                Vector3 center = actor.transform.position + Vector3.up * (actor.height * 0.5f);
                Bounds body = new Bounds(center, new Vector3(width, actor.height, width));
                if (!body.IntersectRay(ray, out float depth) || depth >= nearest) continue;
                nearest = depth;
                picked = actor;
            }
            if (!picked) return;

            subject = picked.transform;
            pendingLook = Vector2.zero;
            walking = false;
            velocity = Vector3.zero;
            distance = 3.5f;
            aimHeight = 1.1f;
            Vector3 offset = subject.position - transform.position;
            yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            pitch = 10f;
        }

        void Follow(float x, float y, float z, float step, float blend)
        {
            yaw += x * 60f * step;
            distance = Mathf.Clamp(distance - z * 2f * step, 0.8f, 20f);
            aimHeight = Mathf.Clamp(aimHeight + y * step, 0.2f, 2.5f);
            float lowAngle = Mathf.Asin(Mathf.Max(-1f, (0.15f - aimHeight) / distance)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, lowAngle, 85f);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 focus = subject.position + Vector3.up * aimHeight;
            Vector3 offset = rotation * Vector3.back * distance;
            offset = Vector3.Lerp(transform.position - focus, offset, blend);
            // Pull in at walls without changing the operator's chosen orbit distance.
            if (Physics.SphereCast(focus, 0.12f, offset.normalized, out RaycastHit hit,
                offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * hit.distance;
            transform.position = focus + offset;
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
        }

        void ReleaseMouse()
        {
            looking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            lastActivity = Time.unscaledTime;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!isActiveAndEnabled) return;
            ReleaseMouse();
            pendingLook = Vector2.zero;
            velocity = Vector3.zero;
        }

        void OnDisable()
        {
            RestoreStreet();
            ShowCrowd();
            Cursor.lockState = originalLock;
            Cursor.visible = originalVisibility;
        }

        void OnGUI()
        {
            if (!showHelp) return;
            string mode = subject ? "Follow" : walking ? "Walk" : "Fly";
            GUI.Box(new Rect(12, 12, 420, 145),
                $"{mode}   |   FOV {lens.fieldOfView:0}°   |   H hide   |   R reset\n" +
                $"M mouse smoothing: {(mouseSmoothing ? "On" : "Off")}\n" +
                $"G gray street: {(streetMaterials.Count > 0 ? "On" : "Off")}   |   I isolate: {(isolated ? "On" : "Off")} (Follow)\n" +
                "F fly/walk   |   Right drag look   |   Wheel FOV\n" +
                "WASD move   |   Q/E down/up   |   Shift fast   |   Ctrl slow\n" +
                "Click follow   |   Esc release   |   Right drag orbit\n" +
                "Follow: A/D orbit   |   W/S distance   |   Q/E aim height");
        }
#else
        void OnEnable()
        {
            Debug.LogError("EuroCity camera needs the legacy Input Manager or the Input System package with its backend enabled.", this);
            enabled = false;
        }
#endif
    }
}
