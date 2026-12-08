using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ImmersiveK3;

/// <summary>
/// Global K3 game manager kept in the global namespace for compatibility with
/// the existing scene component. Runs five shuffled, non-repeating fire matches,
/// a 120-second extinguishing phase, exit interaction, and two questions per match.
/// </summary>
public class K3GameManager : MonoBehaviour
{
    [Header("UI References (keep existing Inspector assignments)")]
    [SerializeField] private Text hudInformation;

    // Tampilan informasi tambahan pada papan dinding
    [SerializeField] private Text wallHudInformation;

    [SerializeField] private Button startButton;
    [SerializeField] private Text startButtonLabel;

    [Header("Campaign - 5 Match")]
    [Min(30f)] [SerializeField] private float matchTimeLimitSeconds = 120f;
    [SerializeField] private bool randomizeQuizChoices = true;

    [Header("Reset posisi setiap Match")]
    [Tooltip("XR Origin pemain. Jika kosong, dicari otomatis berdasarkan nama XR Origin (XR Rig).")]
    [SerializeField] private Transform playerRig;
    [Tooltip("Opsional: titik posisi awal pemain. Jika kosong, posisi XR Origin saat scene mulai dipakai.")]
    [SerializeField] private Transform playerStartPoint;

    [Header("Fire visuals")]
    [Tooltip("Optional manual references in order A, B, C, D, K. If empty, searched by zone name.")]
    [SerializeField] private GameObject[] fireVisualRoots = new GameObject[5];
    [SerializeField] private bool controlFireVisuals = true;
    [SerializeField] private bool avoidSameScenarioTwice = false;

    [Header("Fire escalation")]
    [SerializeField] private bool enableFireEscalation = true;
    [Min(0f)] [SerializeField] private float escalationStartSeconds = 10f;
    [Min(1f)] [SerializeField] private float escalationDurationSeconds = 30f;
    [Min(1f)] [SerializeField] private float maxFireEmissionMultiplier = 2.8f;
    [Min(1f)] [SerializeField] private float maxFireSizeMultiplier = 1.7f;
    [Min(1f)] [SerializeField] private float maxFireSpeedMultiplier = 1.25f;
    [Min(1f)] [SerializeField] private float maxSmokeEmissionMultiplier = 3.5f;
    [Min(1f)] [SerializeField] private float maxSmokeSizeMultiplier = 1.8f;
    [Min(1f)] [SerializeField] private float maxSmokeSpeedMultiplier = 1.3f;

    [Header("APAR use / scoring")]
    [Tooltip("APAR yang salah diblokir. Tidak ada pengurangan skor tambahan; waktu yang terus berjalan menjadi konsekuensinya.")]
    [Min(0f)] [SerializeField] private float wrongAgentPenalty = 10f;
    [Tooltip("Disimpan untuk kompatibilitas dengan Inspector lama. Skor praktik sekarang tetap 10 poin per Match.")]
    [Min(0f)] [SerializeField] private float scorePerSecondOnTarget = 1f;
    [SerializeField] private bool requireNozzleRayHit = true;

    [Header("Optional compatibility references")]
    [SerializeField, HideInInspector] private K3FireZone[] configuredFireZones;
    [SerializeField, HideInInspector] private K3Extinguisher[] configuredExtinguishers;
    [SerializeField, HideInInspector] private K3HUD[] configuredHuds;

    private readonly string[] classCodes = { "A", "B", "C", "D", "K" };
    private readonly string[] tableNames = { "Meja A", "Meja B", "Meja C", "Meja D", "Meja K" };
    private readonly string[] classNames =
    {
        "Benda padat (kayu, kertas, kain)",
        "Cairan mudah terbakar",
        "Peralatan listrik",
        "Logam mudah terbakar",
        "Minyak dan lemak masak"
    };

    private readonly string[] agentLabels =
    {
        "APAR - AIR",
        "APAR - FOAM",
        "APAR - CO₂",
        "APAR - POWDER D",
        "APAR - WET CHEMICAL"
    };

    private enum CampaignPhase
    {
        Ready,
        Extinguishing,
        AwaitingExit,
        Quiz,
        MatchComplete,
        GameOver,
        CampaignComplete
    }

    private sealed class ParticleBaseline
    {
        public GameObject owner;
        public ParticleSystem system;
        public float startSizeMultiplier;
        public float startSpeedMultiplier;
        public float rateOverTimeMultiplier;
        public bool isSmoke;
    }

    private sealed class QuizOption
    {
        public string label;
        public string value;
        public bool isCorrect;
    }

    private readonly List<ParticleBaseline> particleBaselines = new List<ParticleBaseline>();
    private readonly List<Button> quizAnswerButtons = new List<Button>();
    private readonly List<Text> quizAnswerTexts = new List<Text>();
    private readonly List<QuizOption> currentQuizOptions = new List<QuizOption>();

    private sealed class TransformSnapshot
    {
        public Transform target;
        public Transform parent;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;
        public Rigidbody body;
        public bool hadRigidbody;
        public bool wasKinematic;
        public XRGrabInteractable grabInteractable;
        public bool grabWasEnabled;
    }

    private readonly List<TransformSnapshot> aparStartSnapshots = new List<TransformSnapshot>();
    private TransformSnapshot playerStartSnapshot;

    private K3FireZone[] fireZones = new K3FireZone[5];
    private K3FireZone activeZone;
    private CampaignPhase phase = CampaignPhase.Ready;
    private int[] matchOrder = new int[5];
    private int matchPosition = -1;
    private int previousCampaignFirstIndex = -1;
    private int selectedIndex = -1;
    private int currentQuizQuestionIndex;
    private int practiceScore;
    private int quizScore;
    private int currentMatchQuizScore;
    private int mistakes;
    private float timeRemaining;
    private float elapsedSeconds; // Total active extinguishing time across the campaign.
    private float matchFireElapsedSeconds; // Escalation clock: reset for each new Match.
    private float wrongMessageCooldown;
    private int lastDisplayedSecond = -1;
    private bool quizQuestionAnswered;
    private string persistentMessage;

    // Runtime quiz UI. It is created under the existing K3_Gameplay_CenterCanvas,
    // so no new Canvas or Inspector reference is required.
    private GameObject quizPanel;
    private Text quizHeaderText;
    private Text quizQuestionText;
    private Text quizFeedbackText;
    private Button quizNextButton;
    private Text quizNextButtonText;

    public int CurrentMatch => Mathf.Clamp(matchPosition + 1, 0, 5);
    public int PracticeScore => practiceScore;
    public int QuizScore => quizScore;
    public int TotalScore => practiceScore + quizScore;
    public bool IsAwaitingExit => phase == CampaignPhase.AwaitingExit;

    private void Awake()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(HandleCenterButtonClick);
            startButton.onClick.AddListener(HandleCenterButtonClick);
        }
    }

    private void Start()
    {
        WireConfiguredComponents();
        ResolvePlayerRig();
        CacheStartPositions();
        ResolveFireVisuals();
        ResolveFireZones();
        CacheParticleBaselines();
        SetAllZonesInactive();
        if (controlFireVisuals)
            SetAllFireVisuals(false);

        BuildQuizPanel();
        ShowReadyState();

        if (fireZones == null || fireZones.Length != 5)
            Debug.LogWarning("K3GameManager: daftar zona kebakaran belum lengkap.", this);
        else
        {
            for (int i = 0; i < fireZones.Length; i++)
            {
                if (fireZones[i] == null)
                    Debug.LogWarning("K3GameManager: K3FireZone kelas " + classCodes[i] + " tidak ditemukan. Periksa K3_ZoneAnchor_" + classCodes[i] + ".", this);
            }
        }
    }

    private void OnDestroy()
    {
        if (startButton != null)
            startButton.onClick.RemoveListener(HandleCenterButtonClick);
        RestoreAllParticleBaselines();
    }

    private void Update()
    {
        if (wrongMessageCooldown > 0f)
            wrongMessageCooldown -= Time.deltaTime;

        // The single 2-minute campaign clock only runs during an active fire.
        // Once the fire is extinguished, pause the clock while the player reaches
        // EXIT, completes both quiz questions, and reads the Match Complete panel.
        // StartMatchAtCurrentPosition changes the phase back to Extinguishing,
        // so LANJUTKAN GAME resumes from the same remaining time without resetting it.
        bool campaignClockRunning = phase == CampaignPhase.Extinguishing;

        if (!campaignClockRunning)
            return;

        elapsedSeconds += Time.deltaTime;
        matchFireElapsedSeconds += Time.deltaTime;
        timeRemaining = Mathf.Max(0f, timeRemaining - Time.deltaTime);

        if (phase == CampaignPhase.Extinguishing && enableFireEscalation && controlFireVisuals && selectedIndex >= 0)
            ApplyEscalationToSelectedVisual();

        if (timeRemaining <= 0f)
        {
            HandleTimeExpired();
            return;
        }

        int currentSecond = Mathf.CeilToInt(timeRemaining);
        if (currentSecond != lastDisplayedSecond)
        {
            lastDisplayedSecond = currentSecond;
            RefreshHud();
        }
    }

    /// <summary>Compatibility API used by the existing Scene Setup Wizard / Repair tool.</summary>
    public void Configure(K3FireZone[] zones, K3Extinguisher[] extinguishers, K3HUD[] huds)
    {
        configuredFireZones = zones ?? Array.Empty<K3FireZone>();
        configuredExtinguishers = extinguishers ?? Array.Empty<K3Extinguisher>();
        configuredHuds = huds ?? Array.Empty<K3HUD>();
        WireConfiguredComponents();
        ResolveFireZones();
    }

    private void WireConfiguredComponents()
    {
        if (configuredExtinguishers != null)
        {
            foreach (K3Extinguisher extinguisher in configuredExtinguishers)
            {
                if (extinguisher != null)
                    extinguisher.SetGameManager(this);
            }
        }

        if (configuredHuds != null)
        {
            foreach (K3HUD hud in configuredHuds)
            {
                if (hud != null)
                    hud.SetManager(this);
            }
        }
    }

    private K3Extinguisher[] GetExtinguishers()
    {
        if (configuredExtinguishers != null && configuredExtinguishers.Length > 0)
            return configuredExtinguishers;
        return FindObjectsByType<K3Extinguisher>(FindObjectsSortMode.None);
    }

    /// <summary>
    /// Called by K3MenuController when the player presses MULAI SIMULASI.
    /// Creates a new shuffled five-match campaign and immediately starts Match 1.
    /// </summary>
    public void BeginCampaign()
    {
        if (phase == CampaignPhase.Extinguishing || phase == CampaignPhase.AwaitingExit || phase == CampaignPhase.Quiz)
        {
            // Prevent duplicate UI listeners from restarting an active campaign.
            return;
        }

        ResolveFireVisuals();
        ResolveFireZones();
        if (particleBaselines.Count == 0)
            CacheParticleBaselines();

        if (!AllFiveZonesAvailable())
        {
            string message = "Tidak semua zona A, B, C, D, dan K ditemukan. Periksa komponen K3FireZone pada setiap anchor.";
            Debug.LogError("K3GameManager: " + message, this);
            persistentMessage = message;
            ShowCenterButton("COBA LAGI");
            RefreshHud(message);
            return;
        }

        ShuffleMatchOrder();
        practiceScore = 0;
        quizScore = 0;
        mistakes = 0;
        timeRemaining = Mathf.Max(30f, matchTimeLimitSeconds);
        elapsedSeconds = 0f;
        matchFireElapsedSeconds = 0f;
        lastDisplayedSecond = Mathf.CeilToInt(timeRemaining);
        matchPosition = 0;
        persistentMessage = null;
        StartMatchAtCurrentPosition();
    }

    /// <summary>Backward-compatible entry point used by older scene buttons.</summary>
    public void StartScenario() => HandleCenterButtonClick();

    /// <summary>Backward-compatible entry point used by the original K3HUD component.</summary>
    public void StartSession() => HandleCenterButtonClick();

    private bool AllFiveZonesAvailable()
    {
        if (fireZones == null || fireZones.Length < 5)
            return false;

        for (int i = 0; i < 5; i++)
        {
            if (fireZones[i] == null)
                return false;

            if (requireNozzleRayHit && fireZones[i].TargetCollider == null)
            {
                Debug.LogWarning("K3GameManager: zona " + classCodes[i] + " belum memiliki Collider target untuk ray nozzle.", fireZones[i]);
                return false;
            }
        }
        return true;
    }

    private void ShuffleMatchOrder()
    {
        for (int i = 0; i < matchOrder.Length; i++)
            matchOrder[i] = i;

        // Fisher-Yates: each of the five desks appears exactly once.
        for (int i = matchOrder.Length - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            int temp = matchOrder[i];
            matchOrder[i] = matchOrder[swapIndex];
            matchOrder[swapIndex] = temp;
        }

        if (avoidSameScenarioTwice && previousCampaignFirstIndex >= 0 && matchOrder[0] == previousCampaignFirstIndex)
        {
            int swapIndex = UnityEngine.Random.Range(1, matchOrder.Length);
            int temp = matchOrder[0];
            matchOrder[0] = matchOrder[swapIndex];
            matchOrder[swapIndex] = temp;
        }

        previousCampaignFirstIndex = matchOrder[0];
        Debug.Log("Immersive K3: urutan Match baru = " + string.Join(" → ", Array.ConvertAll(matchOrder, index => tableNames[index])), this);
    }

    private void StartMatchAtCurrentPosition()
    {
        if (matchPosition < 0 || matchPosition >= matchOrder.Length)
        {
            FinishCampaign();
            return;
        }

        ResolveFireVisuals();
        ResolveFireZones();
        SetAllZonesInactive();
        if (controlFireVisuals)
            SetAllFireVisuals(false);
        RestoreAllParticleBaselines();

        // Restore the player and every APAR to their original scene positions
        // before a new match begins. This also drops any APAR still held.
        RestorePlayerAndAparStartPositions();

        foreach (K3Extinguisher extinguisher in GetExtinguishers())
        {
            if (extinguisher != null)
                extinguisher.ResetForSession();
        }

        selectedIndex = matchOrder[matchPosition];
        activeZone = fireZones[selectedIndex];
        matchFireElapsedSeconds = 0f; // Every new fire starts small; escalation ramps up again for this Match.
        lastDisplayedSecond = Mathf.CeilToInt(timeRemaining);
        wrongMessageCooldown = 0f;
        currentMatchQuizScore = 0;
        currentQuizQuestionIndex = 0;
        quizQuestionAnswered = false;
        persistentMessage = null;
        phase = CampaignPhase.Extinguishing;

        if (activeZone != null)
            activeZone.SetScenarioActive(true);

        if (controlFireVisuals)
        {
            SetFireVisual(selectedIndex, true);
            ApplyEscalationToSelectedVisual();
        }

        HideCenterButton();
        SetQuizPanelVisible(false);
        RefreshHud("KEBAKARAN DIMULAI! Periksa informasi meja dan pilih APAR yang menurutmu sesuai.");
        Debug.Log("Immersive K3: Match " + (matchPosition + 1) + "/5 dimulai pada " + tableNames[selectedIndex] + " (kelas " + classCodes[selectedIndex] + ").", this);
    }

    private void HandleCenterButtonClick()
    {
        switch (phase)
        {
            case CampaignPhase.MatchComplete:
                matchPosition++;
                StartMatchAtCurrentPosition();
                break;
            case CampaignPhase.GameOver:
            case CampaignPhase.CampaignComplete:
            case CampaignPhase.Ready:
                BeginCampaign();
                break;
            default:
                ShowMessage("Selesaikan tantangan yang sedang berlangsung terlebih dahulu.");
                break;
        }
    }

    /// <summary>Legacy stop method retained for existing UnityEvents.</summary>
    public void StopScenario()
    {
        StopAllExtinguisherSprays();
        SetAllZonesInactive();
        if (controlFireVisuals)
            SetAllFireVisuals(false);
        RestoreAllParticleBaselines();
        activeZone = null;
        selectedIndex = -1;
        phase = CampaignPhase.Ready;
        SetQuizPanelVisible(false);
        ShowCenterButton("MULAI SIMULASI");
        RefreshHud("Simulasi dihentikan. Tekan MULAI SIMULASI untuk mengacak lima Match baru.");
    }

    /// <summary>Legacy evacuation entry point. During an active fire this ends the attempt as a loss.</summary>
    public void Evacuate()
    {
        if (phase == CampaignPhase.AwaitingExit)
        {
            PlayerReachedExit();
            return;
        }

        if (phase != CampaignPhase.Extinguishing && phase != CampaignPhase.GameOver)
            return;

        StopAllExtinguisherSprays();
        phase = CampaignPhase.GameOver;
        ShowCenterButton("RESTART SIMULASI");
        RefreshHud("EVAKUASI DIPILIH. Match ini tidak mendapat poin praktik. Restart untuk mengacak ulang lima meja.");
    }

    /// <summary>Validates the extinguisher before its pin is released or spray particles play.</summary>
    public bool CanUseExtinguisher(K3Extinguisher extinguisher, bool showMessage = true)
    {
        if (extinguisher == null || phase != CampaignPhase.Extinguishing || activeZone == null || selectedIndex < 0)
        {
            if (showMessage && wrongMessageCooldown <= 0f)
            {
                wrongMessageCooldown = 1f;
                ShowMessage("APAR belum dapat digunakan. Pastikan Match sedang berlangsung.");
            }
            return false;
        }

        if (activeZone.IsCompatible(extinguisher.agent))
            return true;

        // Important: do not tell the player which agent is correct. The wrong APAR is blocked.
        if (showMessage && wrongMessageCooldown <= 0f)
        {
            mistakes++;
            wrongMessageCooldown = 1.5f;
            ShowMessage("APAR tidak sesuai dengan kondisi kebakaran ini. Semprotan diblokir; periksa kembali informasi meja.");
        }
        return false;
    }

    /// <summary>Called every frame while a compatible extinguisher Trigger is held.</summary>
    public void ProcessSpray(K3Extinguisher extinguisher, Vector3 origin, Vector3 direction, float deltaTime)
    {
        if (phase != CampaignPhase.Extinguishing || activeZone == null || extinguisher == null || deltaTime <= 0f)
            return;
        if (!activeZone.IsCompatible(extinguisher.agent))
            return;

        bool aimedAtActiveFire = !requireNozzleRayHit;
        Collider target = activeZone.TargetCollider;
        if (requireNozzleRayHit && target != null && target.enabled && direction.sqrMagnitude > 0.0001f)
        {
            Ray nozzleRay = new Ray(origin, direction.normalized);
            RaycastHit hit;
            aimedAtActiveFire = target.Raycast(nozzleRay, out hit, extinguisher.effectiveRange);
        }

        if (!aimedAtActiveFire)
            return;

        bool extinguished = activeZone.ApplyExtinguishing(extinguisher.agent, extinguisher.extinguishRate * deltaTime);
        if (extinguished)
            FinishExtinguishing();
        else if (Mathf.FloorToInt(elapsedSeconds * 2f) != Mathf.FloorToInt((elapsedSeconds - deltaTime) * 2f))
            RefreshHud("Semprotan mengenai sumber api. Pertahankan arah nozzle sampai api padam.");
    }

    public void NotifyExtinguisherPicked(string displayName)
    {
        if (phase == CampaignPhase.Extinguishing)
            ShowMessage(displayName + " diambil. Cocokkan dengan informasi kebakaran, lalu arahkan nozzle ke sumber api.");
    }

    public void ShowMessage(string message)
    {
        RefreshHud(message);
    }

    private void FinishExtinguishing()
    {
        if (phase != CampaignPhase.Extinguishing)
            return;

        phase = CampaignPhase.AwaitingExit;
        practiceScore = Mathf.Min(50, practiceScore + 10);
        StopAllExtinguisherSprays();
        RestoreAllParticleBaselines();
        SetQuizPanelVisible(false);
        RefreshHud("API BERHASIL DIPADAMKAN! Segera menuju pintu EXIT dan berinteraksi dengan pintu untuk melanjutkan.");
        Debug.Log("Immersive K3: api " + classCodes[selectedIndex] + " berhasil dipadamkan. Menunggu interaksi EXIT.", this);
    }

    /// <summary>Called by K3ExitDoorInteraction when the player selects the EXIT interaction.</summary>
    public void PlayerReachedExit()
    {
        if (phase != CampaignPhase.AwaitingExit)
        {
            if (phase == CampaignPhase.Extinguishing)
                ShowMessage("Padamkan api terlebih dahulu sebelum menuju EXIT.");
            return;
        }

        phase = CampaignPhase.Quiz;
        currentQuizQuestionIndex = 0;
        currentMatchQuizScore = 0;
        quizQuestionAnswered = false;
        ShowQuizQuestion();
    }

    private void FinishMatchQuiz()
    {
        SetQuizPanelVisible(false);
        if (matchPosition >= 4)
        {
            FinishCampaign();
            return;
        }

        phase = CampaignPhase.MatchComplete;
        ShowCenterButton("LANJUTKAN GAME");
        RefreshHud("MATCH " + (matchPosition + 1) + "/5 SELESAI. Poin Match ini: " + (10 + currentMatchQuizScore) + "/20. Tekan LANJUTKAN GAME untuk skenario berikutnya.");
    }

    private void FinishCampaign()
    {
        phase = CampaignPhase.CampaignComplete;
        SetQuizPanelVisible(false);
        StopAllExtinguisherSprays();
        SetAllZonesInactive();
        if (controlFireVisuals)
            SetAllFireVisuals(false);
        RestoreAllParticleBaselines();
        ShowCenterButton("ULANGI SIMULASI");
        RefreshHud(
            "SELURUH 5 MATCH SELESAI!\n" +
            "PRAKTIK PEMADAMAN: " + practiceScore + "/50\n" +
            "QUIZ: " + quizScore + "/50\n" +
            "TOTAL NILAI: " + TotalScore + "/100\n\n" +
            GetEvaluationText(TotalScore) + "\nTekan ULANGI SIMULASI untuk membuat urutan acak baru.");
        Debug.Log("Immersive K3: campaign selesai. Praktik=" + practiceScore + "/50, Quiz=" + quizScore + "/50, Total=" + TotalScore + "/100.", this);
    }

    private void HandleTimeExpired()
    {
        if (phase == CampaignPhase.Ready || phase == CampaignPhase.GameOver || phase == CampaignPhase.CampaignComplete)
            return;

        timeRemaining = 0f;
        StopAllExtinguisherSprays();
        phase = CampaignPhase.GameOver;
        SetQuizPanelVisible(false);
        ShowCenterButton("RESTART SIMULASI");
        RefreshHud("WAKTU HABIS! Api belum berhasil dipadamkan dalam 2 menit. Match ini gagal. Restart untuk mengacak ulang semua meja.");
        Debug.LogWarning("Immersive K3: waktu habis pada Match " + (matchPosition + 1) + "/5.", this);
    }

    private void ShowReadyState()
    {
        phase = CampaignPhase.Ready;
        activeZone = null;
        selectedIndex = -1;
        matchPosition = -1;
        practiceScore = 0;
        quizScore = 0;
        mistakes = 0;
        timeRemaining = Mathf.Max(30f, matchTimeLimitSeconds);
        elapsedSeconds = 0f;
        matchFireElapsedSeconds = 0f;
        persistentMessage = null;
        SetQuizPanelVisible(false);
        ShowCenterButton("MULAI SIMULASI");
        RefreshHud("STATUS: SIAP. Tekan MULAI SIMULASI untuk langsung memulai lima Match dengan urutan meja acak.");
    }

    private void RefreshHud(string message = null)
    {
        if (!string.IsNullOrWhiteSpace(message))
            persistentMessage = message;

        string status;
        switch (phase)
        {
            case CampaignPhase.Extinguishing: status = "BERJALAN"; break;
            case CampaignPhase.AwaitingExit: status = "API PADAM - MENUJU EXIT"; break;
            case CampaignPhase.Quiz: status = "QUIZ BERLANGSUNG"; break;
            case CampaignPhase.MatchComplete: status = "MATCH SELESAI"; break;
            case CampaignPhase.GameOver: status = "GAME OVER"; break;
            case CampaignPhase.CampaignComplete: status = "CAMPAIGN SELESAI"; break;
            default: status = "SIAP"; break;
        }

        string matchText = matchPosition >= 0 ? "MATCH: " + (matchPosition + 1) + "/5" : "MATCH: -/5";
        string table = selectedIndex >= 0 ? tableNames[selectedIndex] : "-";
        string source = selectedIndex >= 0 ? classNames[selectedIndex] : "-";
        string fireLevel = selectedIndex < 0 ? "-" : (phase == CampaignPhase.AwaitingExit || phase == CampaignPhase.Quiz || phase == CampaignPhase.MatchComplete ? "PADAM" : GetFireLevelLabel());
        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, timeRemaining));
        string timeText = (totalSeconds / 60).ToString("00") + ":" + (totalSeconds % 60).ToString("00");
        string scoreLines = "PRAKTIK: " + practiceScore + "/50    QUIZ: " + quizScore + "/50\nTOTAL SKOR: " + TotalScore + "/100";

        string instruction;
        switch (phase)
        {
            case CampaignPhase.Extinguishing:
                instruction = "Periksa isi meja dan kondisi yang terlihat. Pilih salah satu APAR di stasiun. APAR yang tidak sesuai tidak akan menyemprot.";
                break;
            case CampaignPhase.AwaitingExit:
                instruction = "Api sudah padam. Bergerak menuju pintu EXIT dan tekan tombol interaksi pada pintu.";
                break;
            case CampaignPhase.Quiz:
                instruction = "Jawab dua pertanyaan untuk menyelesaikan Match ini.";
                break;
            case CampaignPhase.MatchComplete:
                instruction = "Pemadaman dan quiz selesai. Lanjutkan ke meja berikutnya.";
                break;
            case CampaignPhase.GameOver:
                instruction = "Batas 2 menit terlewati sebelum api padam. Tekan RESTART SIMULASI untuk mengulang semua Match.";
                break;
            case CampaignPhase.CampaignComplete:
                instruction = "Semua meja telah diselesaikan. Lihat hasil evaluasi akhir.";
                break;
            default:
                instruction = "Tekan MULAI SIMULASI untuk mengacak urutan lima meja.";
                break;
        }

        string hudText =
            "STATUS: " + status + "\n" +
            matchText + "\n" +
            "MEJA KEBAKARAN: " + table + "\n" +
            "ISI MEJA: " + source + "\n" +
            "TINGKAT KEBAKARAN: " + fireLevel + "\n\n" +
            "APAR TERSEDIA DI STASIUN:\nAIR | FOAM | CO₂ | POWDER D | WET CHEMICAL\n\n" +
            "INSTRUKSI:\n" + instruction + "\n\n" +
            "WAKTU: " + timeText + "\n" +
            scoreLines + "\n" +
            (string.IsNullOrWhiteSpace(persistentMessage) ? string.Empty : "\n" + persistentMessage);

        if (hudInformation != null)
            hudInformation.text = hudText;
            
        // Perbarui tampilan informasi pada papan dinding
        if (wallHudInformation != null)
            wallHudInformation.text = hudText;

        K3SessionState hudState = GetHudState();
        if (configuredHuds != null)
        {
            foreach (K3HUD hud in configuredHuds)
            {
                if (hud != null)
                    hud.SetText(hudText, hudState);
            }
        }
    }

    private K3SessionState GetHudState()
    {
        if (phase == CampaignPhase.Extinguishing)
            return K3SessionState.Running;
        if (phase == CampaignPhase.GameOver)
            return K3SessionState.TimeExpired;
        if (phase == CampaignPhase.AwaitingExit || phase == CampaignPhase.Quiz || phase == CampaignPhase.MatchComplete || phase == CampaignPhase.CampaignComplete)
            return K3SessionState.Success;
        return K3SessionState.Ready;
    }

    private string GetFireLevelLabel()
    {
        if (!enableFireEscalation || matchFireElapsedSeconds < escalationStartSeconds)
            return "RENDAH";
        float escalationElapsed = matchFireElapsedSeconds - escalationStartSeconds;
        if (escalationElapsed < escalationDurationSeconds * 0.5f)
            return "MENINGKAT";
        if (escalationElapsed < escalationDurationSeconds)
            return "BESAR";
        return "KRITIS";
    }

    private static K3ExtinguishingAgent RequiredAgentFor(K3FireClass fireClass)
    {
        switch (fireClass)
        {
            case K3FireClass.A: return K3ExtinguishingAgent.Water;
            case K3FireClass.B: return K3ExtinguishingAgent.Foam;
            case K3FireClass.C: return K3ExtinguishingAgent.CarbonDioxide;
            case K3FireClass.D: return K3ExtinguishingAgent.SpecialDryPowder;
            case K3FireClass.K: return K3ExtinguishingAgent.WetChemical;
            default: return K3ExtinguishingAgent.Water;
        }
    }

    private static K3FireClass IndexToFireClass(int index)
    {
        switch (index)
        {
            case 0: return K3FireClass.A;
            case 1: return K3FireClass.B;
            case 2: return K3FireClass.C;
            case 3: return K3FireClass.D;
            default: return K3FireClass.K;
        }
    }

    private void ResolveFireVisuals()
    {
        if (fireVisualRoots == null || fireVisualRoots.Length != classCodes.Length)
            Array.Resize(ref fireVisualRoots, classCodes.Length);

        for (int i = 0; i < classCodes.Length; i++)
        {
            if (fireVisualRoots[i] != null)
                continue;

            Transform anchor = FindDeepChildInScene("K3_ZoneAnchor_" + classCodes[i]);
            if (anchor == null)
            {
                Debug.LogWarning("K3GameManager: anchor K3_ZoneAnchor_" + classCodes[i] + " tidak ditemukan.", this);
                continue;
            }

            Transform fireVfx = FindDeepChild(anchor, "K3_Fire_VFX");
            if (fireVfx != null)
                fireVisualRoots[i] = fireVfx.gameObject;
            else
                Debug.LogWarning("K3GameManager: K3_Fire_VFX tidak ditemukan di zona " + classCodes[i] + ".", anchor);
        }
    }

    private void ResolveFireZones()
    {
        fireZones = new K3FireZone[classCodes.Length];
        K3FireZone[] foundZones = configuredFireZones != null && configuredFireZones.Length > 0
            ? configuredFireZones
            : FindObjectsByType<K3FireZone>(FindObjectsSortMode.None);

        foreach (K3FireZone zone in foundZones)
        {
            if (zone == null)
                continue;

            int index = FireClassToIndex(zone.fireClass);
            if (index < 0 || index >= fireZones.Length)
                continue;

            fireZones[index] = zone;
            if (fireVisualRoots[index] != null)
                zone.SetFireVisual(fireVisualRoots[index]);

            Collider zoneCollider = zone.GetComponent<Collider>();
            if (zoneCollider != null)
                zone.SetTargetCollider(zoneCollider);
        }
    }

    private static int FireClassToIndex(K3FireClass fireClass)
    {
        switch (fireClass)
        {
            case K3FireClass.A: return 0;
            case K3FireClass.B: return 1;
            case K3FireClass.C: return 2;
            case K3FireClass.D: return 3;
            case K3FireClass.K: return 4;
            default: return -1;
        }
    }

    private void CacheParticleBaselines()
    {
        particleBaselines.Clear();
        if (fireVisualRoots == null)
            return;

        foreach (GameObject visualRoot in fireVisualRoots)
        {
            if (visualRoot == null)
                continue;

            ParticleSystem[] systems = visualRoot.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in systems)
            {
                if (ps == null)
                    continue;

                ParticleSystem.MainModule main = ps.main;
                ParticleSystem.EmissionModule emission = ps.emission;
                particleBaselines.Add(new ParticleBaseline
                {
                    owner = visualRoot,
                    system = ps,
                    startSizeMultiplier = main.startSizeMultiplier,
                    startSpeedMultiplier = main.startSpeedMultiplier,
                    rateOverTimeMultiplier = emission.rateOverTimeMultiplier,
                    isSmoke = IsSmokeSystem(ps.transform, visualRoot.transform)
                });
            }
        }
    }

    private static bool IsSmokeSystem(Transform particleTransform, Transform visualRoot)
    {
        Transform current = particleTransform;
        while (current != null && current != visualRoot)
        {
            if (current.name.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            current = current.parent;
        }
        return false;
    }

    private void ApplyEscalationToSelectedVisual()
    {
        GameObject selectedVisual = GetSelectedFireVisual();
        if (selectedVisual == null)
            return;

        float progress = Mathf.Clamp01((matchFireElapsedSeconds - escalationStartSeconds) / Mathf.Max(1f, escalationDurationSeconds));
        if (!enableFireEscalation)
            progress = 0f;

        foreach (ParticleBaseline baseline in particleBaselines)
        {
            if (baseline.owner != selectedVisual || baseline.system == null)
                continue;

            float sizeMultiplier = baseline.isSmoke ? Mathf.Lerp(1f, maxSmokeSizeMultiplier, progress) : Mathf.Lerp(1f, maxFireSizeMultiplier, progress);
            float speedMultiplier = baseline.isSmoke ? Mathf.Lerp(1f, maxSmokeSpeedMultiplier, progress) : Mathf.Lerp(1f, maxFireSpeedMultiplier, progress);
            float emissionMultiplier = baseline.isSmoke ? Mathf.Lerp(1f, maxSmokeEmissionMultiplier, progress) : Mathf.Lerp(1f, maxFireEmissionMultiplier, progress);

            ParticleSystem.MainModule main = baseline.system.main;
            main.startSizeMultiplier = baseline.startSizeMultiplier * sizeMultiplier;
            main.startSpeedMultiplier = baseline.startSpeedMultiplier * speedMultiplier;
            ParticleSystem.EmissionModule emission = baseline.system.emission;
            emission.rateOverTimeMultiplier = baseline.rateOverTimeMultiplier * emissionMultiplier;
        }
    }

    private void RestoreAllParticleBaselines()
    {
        foreach (ParticleBaseline baseline in particleBaselines)
            RestoreParticleBaseline(baseline);
    }

    private void RestoreParticleBaseline(ParticleBaseline baseline)
    {
        if (baseline == null || baseline.system == null)
            return;

        ParticleSystem.MainModule main = baseline.system.main;
        main.startSizeMultiplier = baseline.startSizeMultiplier;
        main.startSpeedMultiplier = baseline.startSpeedMultiplier;
        ParticleSystem.EmissionModule emission = baseline.system.emission;
        emission.rateOverTimeMultiplier = baseline.rateOverTimeMultiplier;
    }

    private void ResetParticleBaselinesFor(GameObject visualRoot)
    {
        foreach (ParticleBaseline baseline in particleBaselines)
        {
            if (baseline.owner == visualRoot)
                RestoreParticleBaseline(baseline);
        }
    }

    private void SetAllZonesInactive()
    {
        if (fireZones == null)
            return;
        foreach (K3FireZone zone in fireZones)
        {
            if (zone != null)
                zone.SetScenarioActive(false);
        }
    }

    private void SetAllFireVisuals(bool active)
    {
        if (fireVisualRoots == null)
            return;
        for (int i = 0; i < fireVisualRoots.Length; i++)
            SetFireVisual(i, active);
    }

    private void SetFireVisual(int index, bool active)
    {
        if (fireVisualRoots == null || index < 0 || index >= fireVisualRoots.Length)
            return;

        GameObject visual = fireVisualRoots[index];
        if (visual == null)
            return;

        if (!active)
        {
            ResetParticleBaselinesFor(visual);
            foreach (ParticleSystem particle in visual.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (particle != null)
                    particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            visual.SetActive(false);
            return;
        }

        visual.SetActive(true);
        foreach (ParticleSystem particle in visual.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particle == null)
                continue;
            particle.Clear(true);
            particle.Play(true);
        }
    }

    private GameObject GetSelectedFireVisual()
    {
        if (fireVisualRoots == null || selectedIndex < 0 || selectedIndex >= fireVisualRoots.Length)
            return null;
        return fireVisualRoots[selectedIndex];
    }

    private Transform FindDeepChildInScene(string targetName)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            Transform found = FindDeepChild(root.transform, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null)
            return null;
        if (parent.name == targetName)
            return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private void ResolvePlayerRig()
    {
        if (playerRig != null)
            return;

        Transform found = FindDeepChildInScene("XR Origin (XR Rig)");
        if (found == null)
            found = FindDeepChildInScene("XR Origin");
        if (found != null)
            playerRig = found;
    }

    private void CacheStartPositions()
    {
        aparStartSnapshots.Clear();
        ResolvePlayerRig();

        if (playerRig != null)
            playerStartSnapshot = CaptureTransform(playerRig);
        else
            Debug.LogWarning("K3GameManager: XR Origin tidak ditemukan. Isi Player Rig di Inspector agar posisi pemain dapat di-reset.", this);

        foreach (K3Extinguisher extinguisher in GetExtinguishers())
        {
            if (extinguisher == null)
                continue;

            TransformSnapshot snapshot = CaptureTransform(extinguisher.transform);
            snapshot.body = extinguisher.GetComponent<Rigidbody>();
            snapshot.hadRigidbody = snapshot.body != null;
            if (snapshot.body != null)
                snapshot.wasKinematic = snapshot.body.isKinematic;

            snapshot.grabInteractable = extinguisher.GetComponent<XRGrabInteractable>();
            snapshot.grabWasEnabled = snapshot.grabInteractable != null && snapshot.grabInteractable.enabled;
            aparStartSnapshots.Add(snapshot);
        }
    }

    private TransformSnapshot CaptureTransform(Transform target)
    {
        return new TransformSnapshot
        {
            target = target,
            parent = target != null ? target.parent : null,
            localPosition = target != null ? target.localPosition : Vector3.zero,
            localRotation = target != null ? target.localRotation : Quaternion.identity,
            localScale = target != null ? target.localScale : Vector3.one
        };
    }

    private void RestorePlayerAndAparStartPositions()
    {
        if (playerStartPoint != null && playerRig != null)
        {
            CharacterController characterController = playerRig.GetComponent<CharacterController>();
            if (characterController != null)
                characterController.enabled = false;

            playerRig.SetPositionAndRotation(playerStartPoint.position, playerStartPoint.rotation);

            if (characterController != null)
                characterController.enabled = true;
        }
        else if (playerStartSnapshot != null && playerStartSnapshot.target != null)
        {
            CharacterController characterController = playerStartSnapshot.target.GetComponent<CharacterController>();
            if (characterController != null)
                characterController.enabled = false;

            RestoreTransformSnapshot(playerStartSnapshot);

            if (characterController != null)
                characterController.enabled = true;
        }

        foreach (TransformSnapshot snapshot in aparStartSnapshots)
        {
            if (snapshot == null || snapshot.target == null)
                continue;

            // Temporarily disable grabbing so XR Toolkit releases any held APAR.
            if (snapshot.grabInteractable != null)
                snapshot.grabInteractable.enabled = false;

            if (snapshot.body != null)
            {
                snapshot.body.linearVelocity = Vector3.zero;
                snapshot.body.angularVelocity = Vector3.zero;
                snapshot.body.isKinematic = true;
            }

            RestoreTransformSnapshot(snapshot);

            if (snapshot.body != null)
            {
                snapshot.body.isKinematic = snapshot.wasKinematic;
                snapshot.body.linearVelocity = Vector3.zero;
                snapshot.body.angularVelocity = Vector3.zero;
            }

            if (snapshot.grabInteractable != null)
                snapshot.grabInteractable.enabled = snapshot.grabWasEnabled;
        }
    }

    private static void RestoreTransformSnapshot(TransformSnapshot snapshot)
    {
        if (snapshot == null || snapshot.target == null)
            return;

        snapshot.target.SetParent(snapshot.parent, false);
        snapshot.target.localPosition = snapshot.localPosition;
        snapshot.target.localRotation = snapshot.localRotation;
        snapshot.target.localScale = snapshot.localScale;
    }

    private void StopAllExtinguisherSprays()
    {
        foreach (K3Extinguisher extinguisher in GetExtinguishers())
        {
            if (extinguisher != null)
                extinguisher.EndSpraying();
        }
    }

    private void ShowCenterButton(string label)
    {
        if (startButtonLabel != null)
            startButtonLabel.text = label;
        if (startButton != null)
            startButton.gameObject.SetActive(true);
    }

    private void HideCenterButton()
    {
        if (startButton != null)
            startButton.gameObject.SetActive(false);
    }

    private string GetEvaluationText(int total)
    {
        if (total >= 90) return "EVALUASI: SANGAT BAIK";
        if (total >= 80) return "EVALUASI: BAIK";
        if (total >= 70) return "EVALUASI: CUKUP";
        if (total >= 60) return "EVALUASI: PERLU LATIHAN LAGI";
        return "EVALUASI: PERLU MENGULANG MATERI DAN LATIHAN";
    }

    // ------------------------- Runtime Quiz UI -------------------------

    private void BuildQuizPanel()
    {
        if (quizPanel != null || startButton == null || startButton.transform.parent == null)
            return;

        Transform canvasRoot = startButton.transform.parent;
        quizPanel = new GameObject("K3_Quiz_RuntimePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        quizPanel.transform.SetParent(canvasRoot, false);
        quizPanel.transform.SetAsLastSibling();
        quizPanel.transform.localScale = Vector3.one * 1.3f;

        RectTransform panelRect = quizPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(850f, 430f);

        Image panelImage = quizPanel.GetComponent<Image>();
        panelImage.color = new Color(0.045f, 0.085f, 0.13f, 0.98f);
        panelImage.raycastTarget = true;
        Outline outline = quizPanel.AddComponent<Outline>();
        outline.effectColor = new Color(0.96f, 0.55f, 0.08f, 0.95f);
        outline.effectDistance = new Vector2(2f, 2f);
        Shadow shadow = quizPanel.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(5f, -5f);

        Font font = startButtonLabel != null ? startButtonLabel.font : Resources.GetBuiltinResource<Font>("Arial.ttf");

        quizHeaderText = CreateQuizText("Header", "KNOWLEDGE CHECK", 26, FontStyle.Bold, ColorHex("#F59E0B"), new Vector2(0f, 180f), new Vector2(780f, 34f), TextAnchor.MiddleCenter, font);
        quizHeaderText.transform.SetParent(quizPanel.transform, false);

        quizQuestionText = CreateQuizText("Question", string.Empty, 21, FontStyle.Bold, Color.white, new Vector2(0f, 125f), new Vector2(790f, 70f), TextAnchor.MiddleCenter, font);
        quizQuestionText.transform.SetParent(quizPanel.transform, false);

        quizFeedbackText = CreateQuizText("Feedback", string.Empty, 17, FontStyle.Bold, Color.white, new Vector2(0f, -145f), new Vector2(790f, 28f), TextAnchor.MiddleCenter, font);
        quizFeedbackText.transform.SetParent(quizPanel.transform, false);

        Vector2[] optionPositions =
        {
            new Vector2(-190f, 45f),
            new Vector2(190f, 45f),
            new Vector2(-190f, -20f),
            new Vector2(190f, -20f),
            new Vector2(0f, -85f)
        };

        for (int i = 0; i < 5; i++)
        {
            Button answerButton = CreateQuizButton("Answer_" + (i + 1), "OPTION", optionPositions[i], new Vector2(360f, 52f), font, false);
            int capturedIndex = i;
            answerButton.onClick.AddListener(() => ChooseQuizAnswer(capturedIndex));
            quizAnswerButtons.Add(answerButton);
            quizAnswerTexts.Add(answerButton.GetComponentInChildren<Text>());
        }

        quizNextButton = CreateQuizButton("NextQuestion", "SOAL BERIKUTNYA", new Vector2(0f, -185f), new Vector2(280f, 42f), font, true);
        quizNextButtonText = quizNextButton.GetComponentInChildren<Text>();
        quizNextButton.onClick.AddListener(AdvanceQuiz);
        quizNextButton.gameObject.SetActive(false);

        quizPanel.SetActive(false);
    }

    private Text CreateQuizText(string objectName, string value, int fontSize, FontStyle style, Color color, Vector2 position, Vector2 size, TextAnchor alignment, Font font)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.GetComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateQuizButton(string objectName, string label, Vector2 position, Vector2 size, Font font, bool primary)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(quizPanel.transform, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.color = primary ? ColorHex("#D97706") : ColorHex("#26394C");
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = primary ? ColorHex("#D97706") : ColorHex("#26394C");
        colors.highlightedColor = ColorHex("#F59E0B");
        colors.pressedColor = ColorHex("#B45309");
        colors.selectedColor = ColorHex("#F59E0B");
        colors.disabledColor = ColorHex("#64748B");
        colors.colorMultiplier = 1f;
        button.colors = colors;

        Text labelText = CreateQuizText("Label", label, primary ? 19 : 17, FontStyle.Bold, Color.white, Vector2.zero, size - new Vector2(18f, 8f), TextAnchor.MiddleCenter, font);
        labelText.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = labelText.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(8f, 3f);
        labelRect.offsetMax = new Vector2(-8f, -3f);
        return button;
    }

    private void ShowQuizQuestion()
    {
        if (quizPanel == null)
            BuildQuizPanel();

        if (quizPanel == null)
        {
            // Fallback if the existing gameplay canvas/button was not assigned.
            RefreshHud("EXIT diterima, tetapi Canvas quiz belum tersedia. Hubungkan BTN_StartGame ke K3_Gameplay_CenterCanvas.");
            return;
        }

        phase = CampaignPhase.Quiz;
        quizQuestionAnswered = false;
        currentQuizOptions.Clear();
        quizFeedbackText.text = string.Empty;

        string questionPrompt;
        if (currentQuizQuestionIndex == 0)
        {
            questionPrompt = "Meja " + classCodes[selectedIndex] + " berisi " + classNames[selectedIndex] + ". APAR mana yang sesuai untuk kondisi tersebut?";
            BuildAgentOptions();
        }
        else
        {
            questionPrompt = "Sumber kebakaran pada " + tableNames[selectedIndex] + " termasuk kelas kebakaran apa?";
            BuildFireClassOptions();
        }

        quizHeaderText.text = "MATCH " + (matchPosition + 1) + "/5  •  PERTANYAAN " + (currentQuizQuestionIndex + 1) + "/2";
        quizQuestionText.text = questionPrompt;

        for (int i = 0; i < quizAnswerButtons.Count; i++)
        {
            Button button = quizAnswerButtons[i];
            Text label = quizAnswerTexts[i];
            bool optionExists = i < currentQuizOptions.Count;
            button.gameObject.SetActive(optionExists);
            button.interactable = optionExists;
            if (optionExists)
            {
                label.text = currentQuizOptions[i].label;
                Image image = button.GetComponent<Image>();
                image.color = ColorHex("#26394C");
                ColorBlock colors = button.colors;
                colors.normalColor = ColorHex("#26394C");
                button.colors = colors;
            }
        }

        quizNextButton.gameObject.SetActive(false);
        quizNextButtonText.text = currentQuizQuestionIndex == 0 ? "SOAL BERIKUTNYA" : "SELESAI QUIZ";
        HideCenterButton();
        SetQuizPanelVisible(true);
        RefreshHud("Quiz Match " + (matchPosition + 1) + "/5 sedang berlangsung. Jawab dua pertanyaan untuk melanjutkan.");
    }

    private void BuildAgentOptions()
    {
        K3ExtinguishingAgent correctAgent = RequiredAgentFor(IndexToFireClass(selectedIndex));
        K3ExtinguishingAgent[] allAgents =
        {
            K3ExtinguishingAgent.Water,
            K3ExtinguishingAgent.Foam,
            K3ExtinguishingAgent.CarbonDioxide,
            K3ExtinguishingAgent.SpecialDryPowder,
            K3ExtinguishingAgent.WetChemical
        };

        foreach (K3ExtinguishingAgent agent in allAgents)
        {
            currentQuizOptions.Add(new QuizOption
            {
                label = "APAR - " + K3SafetyRules.AgentName(agent),
                value = agent.ToString(),
                isCorrect = agent == correctAgent
            });
        }
        ShuffleQuizOptionsIfNeeded();
    }

    private void BuildFireClassOptions()
    {
        for (int i = 0; i < classCodes.Length; i++)
        {
            K3FireClass fireClass = IndexToFireClass(i);
            currentQuizOptions.Add(new QuizOption
            {
                label = "KELAS " + classCodes[i] + " - " + classNames[i],
                value = classCodes[i],
                isCorrect = i == selectedIndex
            });
        }
        ShuffleQuizOptionsIfNeeded();
    }

    private void ShuffleQuizOptionsIfNeeded()
    {
        if (!randomizeQuizChoices)
            return;

        for (int i = currentQuizOptions.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            QuizOption temp = currentQuizOptions[i];
            currentQuizOptions[i] = currentQuizOptions[swapIndex];
            currentQuizOptions[swapIndex] = temp;
        }
    }

    private void ChooseQuizAnswer(int optionIndex)
    {
        if (phase != CampaignPhase.Quiz || quizQuestionAnswered || optionIndex < 0 || optionIndex >= currentQuizOptions.Count)
            return;

        quizQuestionAnswered = true;
        QuizOption selectedOption = currentQuizOptions[optionIndex];
        bool correct = selectedOption.isCorrect;
        if (correct)
        {
            quizScore = Mathf.Min(50, quizScore + 5);
            currentMatchQuizScore += 5;
            quizFeedbackText.text = "BENAR! +5 POIN";
            quizFeedbackText.color = ColorHex("#4ADE80");
        }
        else
        {
            string correctAnswer = string.Empty;
            foreach (QuizOption option in currentQuizOptions)
            {
                if (option.isCorrect)
                {
                    correctAnswer = option.label;
                    break;
                }
            }
            quizFeedbackText.text = "BELUM TEPAT. Jawaban: " + correctAnswer;
            quizFeedbackText.color = ColorHex("#FCA5A5");
        }

        for (int i = 0; i < quizAnswerButtons.Count; i++)
        {
            if (i >= currentQuizOptions.Count)
                continue;

            quizAnswerButtons[i].interactable = false;
            Image image = quizAnswerButtons[i].GetComponent<Image>();
            if (currentQuizOptions[i].isCorrect)
                image.color = ColorHex("#166534");
            else if (i == optionIndex && !correct)
                image.color = ColorHex("#991B1B");
        }

        quizNextButtonText.text = currentQuizQuestionIndex == 0 ? "SOAL BERIKUTNYA" : "SELESAI QUIZ";
        quizNextButton.gameObject.SetActive(true);
        RefreshHud(correct ? "Jawaban quiz benar. +5 poin." : "Jawaban quiz belum tepat. Pelajari pembahasan sebelum melanjutkan.");
    }

    private void AdvanceQuiz()
    {
        if (phase != CampaignPhase.Quiz || !quizQuestionAnswered)
            return;

        if (currentQuizQuestionIndex == 0)
        {
            currentQuizQuestionIndex = 1;
            ShowQuizQuestion();
        }
        else
        {
            FinishMatchQuiz();
        }
    }

    private void SetQuizPanelVisible(bool visible)
    {
        if (quizPanel != null)
            quizPanel.SetActive(visible);
    }

    private static Color ColorHex(string hex)
    {
        Color color;
        if (ColorUtility.TryParseHtmlString(hex, out color))
            return color;
        return Color.white;
    }
}
