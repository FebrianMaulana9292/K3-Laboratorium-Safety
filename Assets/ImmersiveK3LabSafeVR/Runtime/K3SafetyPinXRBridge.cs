using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImmersiveK3
{
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public sealed class K3SafetyPinXRBridge : MonoBehaviour
    {
        [SerializeField] private K3Extinguisher targetExtinguisher;
        private XRGrabInteractable grabInteractable;
        private bool alreadyPulled;

        private void Awake()
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
        }

        private void OnEnable()
        {
            if (grabInteractable == null)
                grabInteractable = GetComponent<XRGrabInteractable>();
            grabInteractable.selectEntered.AddListener(OnPinSelected);
        }

        private void OnDisable()
        {
            if (grabInteractable != null)
                grabInteractable.selectEntered.RemoveListener(OnPinSelected);
        }

        private void OnPinSelected(SelectEnterEventArgs args)
        {
            if (alreadyPulled || targetExtinguisher == null)
                return;

            alreadyPulled = true;
            targetExtinguisher.PullSafetyPin();
        }

        public void ResetPin(K3Extinguisher target)
        {
            targetExtinguisher = target;
            alreadyPulled = false;
        }

        public void SetTarget(K3Extinguisher target)
        {
            targetExtinguisher = target;
        }
    }
}
