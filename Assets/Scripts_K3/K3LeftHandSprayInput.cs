using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ImmersiveK3;

/// <summary>
/// Reads the Left Hand Activate action and applies it to an APAR currently held
/// by a Right Hand interactor. Attach this component to the Left Controller.
/// </summary>
[DisallowMultipleComponent]
public sealed class K3LeftHandSprayInput : MonoBehaviour
{
    [Header("Input Tangan Kiri")]
    [Tooltip("Isi dengan Input Action Reference: XRI Left Interaction / Activate.")]
    [SerializeField] private InputActionReference leftActivateAction;

    [Header("Pengaturan")]
    [Tooltip("Tampilkan pesan jika Trigger kiri ditekan tanpa APAR di tangan kanan.")]
    [SerializeField] private bool showNoExtinguisherMessage = true;

    private InputAction activateAction;
    private bool actionEnabledByThisComponent;
    private K3Extinguisher activeExtinguisher;

    private void OnEnable()
    {
        if (leftActivateAction == null || leftActivateAction.action == null)
        {
            Debug.LogError("K3LeftHandSprayInput: Input Action Reference belum diisi. Pilih XRI Left Interaction / Activate.", this);
            return;
        }

        activateAction = leftActivateAction.action;
        actionEnabledByThisComponent = false;

        // Near-Far Interactor may already enable this shared action. Only enable it
        // here when it is currently disabled, and only disable it later if we enabled it.
        if (!activateAction.enabled)
        {
            activateAction.Enable();
            actionEnabledByThisComponent = true;
        }

        activateAction.performed += OnLeftTriggerPressed;
        activateAction.canceled += OnLeftTriggerReleased;
    }

    private void OnDisable()
    {
        if (activateAction != null)
        {
            activateAction.performed -= OnLeftTriggerPressed;
            activateAction.canceled -= OnLeftTriggerReleased;

            if (actionEnabledByThisComponent && activateAction.enabled)
                activateAction.Disable();
        }

        StopCurrentSpray();
        activateAction = null;
        actionEnabledByThisComponent = false;
    }

    private void Update()
    {
        // Safety: stop spraying if the player lets go of the APAR while Trigger is held.
        if (activeExtinguisher != null && !IsHeldByRightHand(activeExtinguisher))
            StopCurrentSpray();
    }

    private void OnLeftTriggerPressed(InputAction.CallbackContext context)
    {
        if (activeExtinguisher != null)
            return;

        K3Extinguisher heldExtinguisher = FindExtinguisherHeldByRightHand();
        if (heldExtinguisher == null)
        {
            if (showNoExtinguisherMessage)
            {
                K3GameManager manager = FindFirstObjectByType<K3GameManager>();
                if (manager != null)
                    manager.ShowMessage("Pegang APAR dengan tangan kanan terlebih dahulu, lalu tekan Trigger tangan kiri untuk menyemprot.");
            }
            return;
        }

        // BeginSpraying checks scenario and agent compatibility before releasing the
        // simulated safety pin or playing the spray particle effect.
        heldExtinguisher.BeginSpraying();
        if (heldExtinguisher.IsSpraying)
            activeExtinguisher = heldExtinguisher;
    }

    private void OnLeftTriggerReleased(InputAction.CallbackContext context)
    {
        StopCurrentSpray();
    }

    private K3Extinguisher FindExtinguisherHeldByRightHand()
    {
        K3Extinguisher[] extinguishers = FindObjectsByType<K3Extinguisher>(FindObjectsSortMode.None);
        foreach (K3Extinguisher extinguisher in extinguishers)
        {
            if (extinguisher != null && IsHeldByRightHand(extinguisher))
                return extinguisher;
        }
        return null;
    }

    private bool IsHeldByRightHand(K3Extinguisher extinguisher)
    {
        XRGrabInteractable grab = extinguisher.GetComponent<XRGrabInteractable>();
        if (grab == null || !grab.isSelected)
            return false;

        // Avoid explicit XR interactor interface/class names so this script works
        // across XR Interaction Toolkit 3.0 package namespace variations.
        // The project's controller hierarchy contains a parent named "Right Controller".
        foreach (var interactor in grab.interactorsSelecting)
        {
            Transform current = interactor.transform;
            while (current != null)
            {
                string objectName = current.name.Replace("_", " ").ToLowerInvariant();
                if (objectName.Contains("right controller"))
                    return true;

                current = current.parent;
            }
        }

        return false;
    }

    private void StopCurrentSpray()
    {
        if (activeExtinguisher != null)
            activeExtinguisher.EndSpraying();

        activeExtinguisher = null;
    }
}
