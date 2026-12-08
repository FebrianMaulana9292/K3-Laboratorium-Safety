using UnityEngine;

namespace ImmersiveK3
{
    [DisallowMultipleComponent]
    public sealed class K3FireZone : MonoBehaviour
    {
        [Header("Skenario")]
        public K3FireClass fireClass = K3FireClass.A;
        public string zoneLabel = "Zona A";
        [Min(1f)] public float startingFireLevel = 10f;
        [Min(0.1f)] public float extinguishRate = 1.8f;

        [Header("Objek visual")]
        [SerializeField] private GameObject fireVisualRoot;
        [SerializeField] private Collider targetCollider;

        private float currentFireLevel;
        private bool scenarioActive;
        private bool extinguished;

        public float FireLevel => currentFireLevel;
        public bool IsActive => scenarioActive && !extinguished;
        public bool IsExtinguished => extinguished;
        public Collider TargetCollider => targetCollider;

        private void Awake()
        {
            if (targetCollider == null)
                targetCollider = GetComponent<Collider>();

            SetScenarioActive(false);
        }

        public void SetScenarioActive(bool active)
        {
            scenarioActive = active;
            extinguished = false;
            currentFireLevel = startingFireLevel;

            if (fireVisualRoot != null)
                fireVisualRoot.SetActive(active);

            if (targetCollider != null)
                targetCollider.enabled = active;
        }

        public bool IsCompatible(K3ExtinguishingAgent agent)
        {
            return K3SafetyRules.IsCorrectAgent(fireClass, agent);
        }

        public bool ApplyExtinguishing(K3ExtinguishingAgent agent, float amount)
        {
            if (!IsActive || amount <= 0f || !IsCompatible(agent))
                return false;

            currentFireLevel = Mathf.Max(0f, currentFireLevel - amount);
            if (currentFireLevel <= 0f)
            {
                extinguished = true;
                scenarioActive = false;
                if (fireVisualRoot != null)
                    fireVisualRoot.SetActive(false);
                if (targetCollider != null)
                    targetCollider.enabled = false;
                return true;
            }

            return false;
        }

        public void SetFireVisual(GameObject visualRoot)
        {
            fireVisualRoot = visualRoot;
            if (fireVisualRoot != null)
                fireVisualRoot.SetActive(scenarioActive && !extinguished);
        }

        public void SetTargetCollider(Collider zoneCollider)
        {
            targetCollider = zoneCollider;
            if (targetCollider != null)
                targetCollider.enabled = scenarioActive && !extinguished;
        }
    }
}
