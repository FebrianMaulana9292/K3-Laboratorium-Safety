using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Put this component on the EXIT interaction object. Add a Collider and an
/// XRSimpleInteractable on the same GameObject. Selecting it with the XR
/// controller tells K3GameManager that the player has reached the exit.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
[DisallowMultipleComponent]
public sealed class K3ExitDoorInteraction : MonoBehaviour
{
    [SerializeField] private K3GameManager gameManager;
    private XRSimpleInteractable simpleInteractable;

    private void Awake()
    {
        simpleInteractable = GetComponent<XRSimpleInteractable>();
        if (gameManager == null)
            gameManager = FindFirstObjectByType<K3GameManager>();
    }

    private void OnEnable()
    {
        if (simpleInteractable == null)
            simpleInteractable = GetComponent<XRSimpleInteractable>();
        if (simpleInteractable != null)
            simpleInteractable.selectEntered.AddListener(OnSelected);
    }

    private void OnDisable()
    {
        if (simpleInteractable != null)
            simpleInteractable.selectEntered.RemoveListener(OnSelected);
    }

    private void OnSelected(SelectEnterEventArgs args)
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<K3GameManager>();

        if (gameManager != null)
            gameManager.PlayerReachedExit();
        else
            Debug.LogError("K3ExitDoorInteraction: K3GameManager tidak ditemukan di scene.", this);
    }
}
