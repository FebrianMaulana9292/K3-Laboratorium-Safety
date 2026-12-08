using UnityEngine;
using UnityEngine.UI;

namespace ImmersiveK3
{
    public sealed class K3HUD : MonoBehaviour
    {
        [SerializeField] private Text informationText;
        [SerializeField] private Button startButton;
        [SerializeField] private Button evacuateButton;
        private K3GameManager manager;

        public void SetManager(K3GameManager gameManager)
        {
            manager = gameManager;
            if (startButton != null)
            {
                startButton.onClick.RemoveAllListeners();
                startButton.onClick.AddListener(() => manager.StartSession());
            }
            if (evacuateButton != null)
            {
                evacuateButton.onClick.RemoveAllListeners();
                evacuateButton.onClick.AddListener(() => manager.Evacuate());
            }
        }

        public void SetText(string value, K3SessionState state)
        {
            if (informationText != null)
                informationText.text = value;

            if (startButton != null)
                startButton.gameObject.SetActive(state != K3SessionState.Running);
            if (evacuateButton != null)
                evacuateButton.gameObject.SetActive(state == K3SessionState.Running || state == K3SessionState.TimeExpired);
        }

        public void SetUIReferences(Text text, Button start, Button evacuate)
        {
            informationText = text;
            startButton = start;
            evacuateButton = evacuate;
        }
    }
}
