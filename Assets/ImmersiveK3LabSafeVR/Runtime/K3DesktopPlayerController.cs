using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ImmersiveK3
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class K3DesktopPlayerController : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float moveSpeed = 3.2f;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float interactDistance = 2.5f;
        [SerializeField] private Transform holdPoint;

        private CharacterController characterController;
        private K3Extinguisher heldExtinguisher;
        private float pitch;
        private float verticalVelocity;
        private bool cursorLocked = true;
        private const float Gravity = -18f;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();
            if (holdPoint == null && playerCamera != null)
            {
                GameObject point = new GameObject("APAR Hold Point");
                point.transform.SetParent(playerCamera.transform, false);
                point.transform.localPosition = new Vector3(0.32f, -0.24f, 0.62f);
                holdPoint = point.transform;
            }
        }

        private void OnEnable()
        {
            cursorLocked = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (heldExtinguisher != null)
                DropExtinguisher();
        }

        private void Update()
        {
            if (playerCamera == null)
                return;

            if (KeyPressed("ESCAPE"))
            {
                cursorLocked = !cursorLocked;
                Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !cursorLocked;
            }

            if (cursorLocked)
                HandleLook();
            HandleMovement();

            if (KeyPressed("P"))
            {
                K3GameManager manager = FindFirstObjectByType<K3GameManager>();
                if (manager != null) manager.StartSession();
            }
            if (KeyPressed("X"))
            {
                K3GameManager manager = FindFirstObjectByType<K3GameManager>();
                if (manager != null) manager.Evacuate();
            }
            if (KeyPressed("E"))
                TogglePickup();
            if (KeyPressed("Q") && heldExtinguisher != null)
                heldExtinguisher.PullSafetyPin();

            if (MousePressed())
            {
                if (heldExtinguisher != null)
                    heldExtinguisher.BeginSpraying();
            }
            if (MouseReleased() && heldExtinguisher != null)
                heldExtinguisher.EndSpraying();
        }

        private void HandleLook()
        {
            Vector2 delta = ReadMouseDelta();
            if (delta == Vector2.zero)
                return;

            float yaw = delta.x * lookSensitivity;
            float lookY = delta.y * lookSensitivity;
            transform.Rotate(Vector3.up * yaw, Space.World);
            pitch = Mathf.Clamp(pitch - lookY, -80f, 80f);
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 input = ReadMoveInput();
            Vector3 move = transform.right * input.x + transform.forward * input.y;
            move = Vector3.ClampMagnitude(move, 1f) * moveSpeed;

            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -1f;
            verticalVelocity += Gravity * Time.deltaTime;
            move.y = verticalVelocity;
            characterController.Move(move * Time.deltaTime);
        }

        private void TogglePickup()
        {
            if (heldExtinguisher != null)
            {
                DropExtinguisher();
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, interactDistance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return;

            K3Extinguisher extinguisher = hit.collider.GetComponentInParent<K3Extinguisher>();
            if (extinguisher == null)
                return;

            heldExtinguisher = extinguisher;
            Rigidbody body = heldExtinguisher.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
                body.useGravity = false;
            }
            heldExtinguisher.transform.SetParent(holdPoint, false);
            heldExtinguisher.transform.localPosition = Vector3.zero;
            heldExtinguisher.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);

            K3GameManager manager = FindFirstObjectByType<K3GameManager>();
            if (manager != null)
                manager.NotifyExtinguisherPicked(heldExtinguisher.displayName);
        }

        private void DropExtinguisher()
        {
            if (heldExtinguisher == null)
                return;

            heldExtinguisher.EndSpraying();
            heldExtinguisher.transform.SetParent(null, true);
            Rigidbody body = heldExtinguisher.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
                body.useGravity = false;
            }
            heldExtinguisher = null;
        }

        private static bool KeyPressed(string key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            switch (key)
            {
                case "P": return Keyboard.current.pKey.wasPressedThisFrame;
                case "X": return Keyboard.current.xKey.wasPressedThisFrame;
                case "E": return Keyboard.current.eKey.wasPressedThisFrame;
                case "Q": return Keyboard.current.qKey.wasPressedThisFrame;
                case "ESCAPE": return Keyboard.current.escapeKey.wasPressedThisFrame;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            switch (key)
            {
                case "P": return Input.GetKeyDown(KeyCode.P);
                case "X": return Input.GetKeyDown(KeyCode.X);
                case "E": return Input.GetKeyDown(KeyCode.E);
                case "Q": return Input.GetKeyDown(KeyCode.Q);
                case "ESCAPE": return Input.GetKeyDown(KeyCode.Escape);
            }
#endif
            return false;
        }

        private static bool MousePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.leftButton.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }

        private static bool MouseReleased()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.leftButton.wasReleasedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonUp(0);
#else
            return false;
#endif
        }

        private static Vector2 ReadMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.delta.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
#else
            return Vector2.zero;
#endif
        }

        private static Vector2 ReadMoveInput()
        {
            Vector2 value = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed) value.x -= 1f;
                if (Keyboard.current.dKey.isPressed) value.x += 1f;
                if (Keyboard.current.sKey.isPressed) value.y -= 1f;
                if (Keyboard.current.wKey.isPressed) value.y += 1f;
                if (value.sqrMagnitude > 1f) value.Normalize();
                return value;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            value.x = Input.GetAxisRaw("Horizontal");
            value.y = Input.GetAxisRaw("Vertical");
#endif
            return value;
        }
    }
}
