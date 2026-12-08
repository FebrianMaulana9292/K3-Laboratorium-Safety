using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the transition from the existing main menu into the five-match campaign.
/// Attach this component to K3_HUD_Desktop. Keeps the old serialized UI field names.
/// </summary>
[DisallowMultipleComponent]
public sealed class K3MenuController : MonoBehaviour
{
    [Header("Panel Menu Awal")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private Button playButton;

    [Header("Tampilan Gameplay")]
    [SerializeField] private GameObject gameplayHud;
    [SerializeField] private GameObject gameplayCenterCanvas;

    [Header("Campaign")]
    [Tooltip("Jika kosong, K3GameManager dicari otomatis di scene.")]
    [SerializeField] private K3GameManager gameManager;

    [Header("Pengaturan")]
    [Tooltip("Tampilkan menu awal saat scene mulai.")]
    [SerializeField] private bool showMainMenuOnStart = true;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<K3GameManager>();
    }

    private void OnEnable()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(EnterGameplay);
            playButton.onClick.AddListener(EnterGameplay);
        }
    }

    private void Start()
    {
        if (showMainMenuOnStart)
            ShowMainMenu();
    }

    private void OnDisable()
    {
        if (playButton != null)
            playButton.onClick.RemoveListener(EnterGameplay);
    }

    /// <summary>Shows the title menu and hides gameplay-only UI.</summary>
    public void ShowMainMenu()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);

        if (gameplayHud != null)
            gameplayHud.SetActive(false);

        if (gameplayCenterCanvas != null)
            gameplayCenterCanvas.SetActive(false);
    }

    /// <summary>
    /// Called by BTN_Play. The very first click now begins Match 1 immediately;
    /// the player no longer needs to press the old center "random scenario" button.
    /// </summary>
    public void EnterGameplay()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        if (gameplayHud != null)
            gameplayHud.SetActive(true);

        if (gameplayCenterCanvas != null)
            gameplayCenterCanvas.SetActive(true);

        if (gameManager == null)
            gameManager = FindFirstObjectByType<K3GameManager>();

        if (gameManager != null)
            gameManager.BeginCampaign();
        else
            Debug.LogError("K3MenuController: K3GameManager tidak ditemukan. Tombol MULAI SIMULASI tidak dapat memulai campaign.", this);
    }
}
