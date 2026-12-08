using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImmersiveK3
{
    [DisallowMultipleComponent]
    public sealed class K3Extinguisher : MonoBehaviour
    {
        [Header("Identitas APAR")]
        public K3ExtinguishingAgent agent = K3ExtinguishingAgent.Water;
        public string displayName = "APAR AIR";

        [Header("Titik semprot")]
        public Transform nozzle;
        public ParticleSystem sprayEffect;
        public GameObject safetyPinVisual;
        [Min(0.5f)] public float effectiveRange = 5f;
        [Min(0.1f)] public float extinguishRate = 1.8f;

        [Header("Penggunaan tombol")]
        [Tooltip("Jika aktif, Trigger pertama mensimulasikan pelepasan pin dan langsung memulai semprotan. Tidak perlu menarik pin fisik.")]
        [SerializeField] private bool simulatePinReleaseOnTrigger = true;
        [SerializeField] private bool disablePhysicalPinGrab = true;

        private K3GameManager gameManager;
        private bool safetyPinRemoved;
        private bool spraying;

        public bool SafetyPinRemoved => safetyPinRemoved;
        public bool IsSpraying => spraying;
        public Transform Nozzle => nozzle != null ? nozzle : transform;

        private void Awake()
        {
            gameManager = FindFirstObjectByType<K3GameManager>();
            ConfigurePinAsVisualOnly();
        }

        private void Start()
        {
            if (sprayEffect != null)
                sprayEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDisable()
        {
            EndSpraying();
        }

        public void SetGameManager(K3GameManager manager)
        {
            gameManager = manager;
        }

        public void ResetForSession()
        {
            EndSpraying();
            safetyPinRemoved = false;
            ConfigurePinAsVisualOnly();
            if (safetyPinVisual != null)
                safetyPinVisual.SetActive(true);
        }

        /// <summary>
        /// Button-only pin release. Retained for compatibility with the old pin bridge,
        /// but the intended interaction is now the APAR Trigger button.
        /// </summary>
        public void PullSafetyPin()
        {
            if (safetyPinRemoved)
                return;
            safetyPinRemoved = true;
            if (safetyPinVisual != null)
                safetyPinVisual.SetActive(false);
            GetManager();
            if (gameManager != null)
                gameManager.ShowMessage("Pin pengaman dilepas secara simulasi. APAR siap digunakan.");
        }

        /// <summary>Called by K3XRInputBridge when the grabbed APAR receives Activate/Trigger.</summary>
        public void BeginSpraying()
        {
            GetManager();
            if (gameManager == null)
            {
                Debug.LogWarning("K3Extinguisher: K3GameManager tidak ditemukan. Semprotan diblokir.", this);
                return;
            }

            // Validate first: an incorrect extinguisher must not remove the pin or emit particles.
            if (!gameManager.CanUseExtinguisher(this, true))
                return;

            if (spraying)
                return;

            if (!safetyPinRemoved && simulatePinReleaseOnTrigger)
            {
                safetyPinRemoved = true;
                if (safetyPinVisual != null)
                    safetyPinVisual.SetActive(false);
                gameManager.ShowMessage("Pin pengaman dilepas (simulasi tombol). Semprotan aktif; arahkan nozzle ke sumber api.");
            }
            else if (!safetyPinRemoved)
            {
                gameManager.ShowMessage("Lepaskan pin pengaman terlebih dahulu.");
                return;
            }
            else
            {
                gameManager.ShowMessage(displayName + " menyemprot. Pertahankan arah nozzle pada sumber api.");
            }

            spraying = true;
            if (sprayEffect != null && !sprayEffect.isPlaying)
                sprayEffect.Play(true);
        }

        public void EndSpraying()
        {
            spraying = false;
            if (sprayEffect != null)
                sprayEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Update()
        {
            if (!spraying)
                return;
            GetManager();
            if (gameManager != null)
                gameManager.ProcessSpray(this, Nozzle.position, Nozzle.forward, Time.deltaTime);
        }

        private void GetManager()
        {
            if (gameManager == null)
                gameManager = FindFirstObjectByType<K3GameManager>();
        }

        private void ConfigurePinAsVisualOnly()
        {
            if (!disablePhysicalPinGrab || safetyPinVisual == null)
                return;

            XRGrabInteractable pinGrab = safetyPinVisual.GetComponent<XRGrabInteractable>();
            if (pinGrab != null)
                pinGrab.enabled = false;

            K3SafetyPinXRBridge pinBridge = safetyPinVisual.GetComponent<K3SafetyPinXRBridge>();
            if (pinBridge != null)
                pinBridge.enabled = false;

            Collider pinCollider = safetyPinVisual.GetComponent<Collider>();
            if (pinCollider != null)
                pinCollider.enabled = false;
        }
    }
}
