using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImmersiveK3
{
    /// <summary>
    /// APAR grab bridge. This component now reports pickup only.
    /// Spraying is handled separately by K3LeftHandSprayInput on the left controller,
    /// so the right-hand Activate event cannot accidentally start the spray.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public sealed class K3XRInputBridge : MonoBehaviour
    {
        [SerializeField] private K3Extinguisher extinguisher;
        private XRGrabInteractable grabInteractable;

        private void Awake()
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
            if (extinguisher == null)
                extinguisher = GetComponent<K3Extinguisher>();
        }

        private void OnEnable()
        {
            if (grabInteractable == null)
                grabInteractable = GetComponent<XRGrabInteractable>();

            if (grabInteractable != null)
                grabInteractable.selectEntered.AddListener(OnSelected);
        }

        private void OnDisable()
        {
            if (grabInteractable != null)
                grabInteractable.selectEntered.RemoveListener(OnSelected);
        }

        private void OnSelected(SelectEnterEventArgs args)
        {
            if (extinguisher == null)
                return;

            K3GameManager manager = FindFirstObjectByType<K3GameManager>();
            if (manager != null)
                manager.NotifyExtinguisherPicked(extinguisher.displayName);
        }

        public void SetExtinguisher(K3Extinguisher value)
        {
            extinguisher = value;
        }
    }
}
