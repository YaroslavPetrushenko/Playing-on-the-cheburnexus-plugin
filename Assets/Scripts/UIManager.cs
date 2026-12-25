using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// HUD уровня: сердца, счётчик шестерёнок, таймер, полоски рывка и стамины, диалог,
// здоровье босса, пауза на Esc и экран конца уровня.
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Ссылки (можно не заполнять — найдёт сам)")]
    public PlayerHealth health;
    public Dash dash;
    public Stamina stamina;
    public GameManager gameManager;

    [Header("Сердца")]
    public Image[] hearts;
    public Sprite heartFull;
    public Sprite heartEmpty;

    [Header("Рывок и стамина")]
    public Image dashFill;              // полоска: 1 — рывок готов
    public Image staminaFill;           // полоска стамины

    [Header("Тексты")]
    public Text gearText;
    public Text timeText;

    [Header("Диалог")]
    public GameObject dialoguePanel;
    public Text dialogueText;

    [Header("Босс")]
    public GameObject bossPanel;
    public Image bossFill;
    public Text bossText;           // подпись «БОЛЬШОЙ ДРОН 5/5»

    [Header("Пауза")]
    public GameObject pausePanel;
    public Button pauseResumeBtn;
    public Button pauseRestartBtn;
    public Button pauseMenuBtn;

    [Header("Конец уровня")]
    public GameObject completePanel;
    public Text completeTitle;
    public Text completeStats;
    public Button completeNextBtn;
    public Button completeRetryBtn;
    public Button completeMenuBtn;

    public float LevelTime { get; private set; }
    public bool TimerRunning { get; set; } = true;

    private float messageTimer;
    private BossDrone boss;
    private bool paused;
    private bool completed;

    private void Awake()
    {
        Instance = this;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (completePanel != null) completePanel.SetActive(false);

        // Кнопки меню паузы и конца уровня
        if (pauseResumeBtn != null) pauseResumeBtn.onClick.AddListener(ResumeGame);
        if (pauseRestartBtn != null) pauseRestartBtn.onClick.AddListener(RestartLevel);
        if (pauseMenuBtn != null) pauseMenuBtn.onClick.AddListener(GoToMenu);
        if (completeNextBtn != null) completeNextBtn.onClick.AddListener(NextLevel);
        if (completeRetryBtn != null) completeRetryBtn.onClick.AddListener(RestartLevel);
        if (completeMenuBtn != null) completeMenuBtn.onClick.AddListener(GoToMenu);
    }

    private void Start()
    {
        if (health == null) health = FindFirstObjectByType<PlayerHealth>();
        if (dash == null) dash = FindFirstObjectByType<Dash>();
        if (stamina == null) stamina = FindFirstObjectByType<Stamina>();
        if (gameManager == null) gameManager = GameManager.Instance;
        boss = FindFirstObjectByType<BossDrone>();
        if (bossPanel != null) bossPanel.SetActive(false);
        RefreshHearts();
        Time.timeScale = 1f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (paused || completed) Time.timeScale = 1f;
    }

    private void Update()
    {
        // Пауза на Esc (или кнопку Start на геймпаде)
        if (!completed && Input.GetKeyDown(KeyCode.Escape))
            TogglePause();

        // Таймер уровня (на паузе и после финиша стоит)
        if (TimerRunning && !paused && !completed) LevelTime += Time.deltaTime;
        if (timeText != null)
        {
            int total = Mathf.FloorToInt(LevelTime);
            timeText.text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        // Индикатор рывка
        if (dashFill != null && dash != null) dashFill.fillAmount = dash.Cooldown01;

        // Стамина
        if (staminaFill != null && stamina != null) staminaFill.fillAmount = stamina.Normalized;

        // Шестерёнки
        if (gearText != null && gameManager != null)
            gearText.text = gameManager.gears + "/" + gameManager.totalGears;

        RefreshHearts();

        // Полоска здоровья босса
        if (bossPanel != null)
        {
            bool show = boss != null && !boss.IsDead && boss.FightStarted;
            if (bossPanel.activeSelf != show) bossPanel.SetActive(show);
            if (show)
            {
                if (bossFill != null) bossFill.fillAmount = boss.Hp01;
                if (bossText != null) bossText.text = "БОЛЬШОЙ ДРОН  " + Mathf.Max(0, boss.Hp) + "/" + boss.maxHp;
            }
        }

        // Таймер сообщения
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            if (messageTimer <= 0f && dialoguePanel != null) dialoguePanel.SetActive(false);
        }
    }

    private void RefreshHearts()
    {
        if (hearts == null || health == null) return;
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] == null) continue;
            hearts[i].sprite = i < health.Hearts ? heartFull : heartEmpty;
        }
    }

    // Показать фразу внизу экрана
    public void ShowMessage(string message, float seconds = 3.5f)
    {
        if (dialoguePanel == null || dialogueText == null) return;
        dialogueText.text = message;
        dialoguePanel.SetActive(true);
        messageTimer = seconds;
    }

    // ===== Пауза =====

    private void SetPaused(bool value)
    {
        if (completed) return;
        paused = value;
        if (pausePanel != null) pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    // Переключить паузу (Esc / кнопка Start на геймпаде)
    public void TogglePause()
    {
        SetPaused(!paused);
    }

    public void ResumeGame()
    {
        SetPaused(false);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void NextLevel()
    {
        Time.timeScale = 1f;
        int lvl = gameManager != null ? gameManager.levelNumber : 1;
        if (lvl >= SaveSystem.LevelCount) return;
        SaveSystem.LoadLevel(lvl + 1);
    }

    // ===== Экран конца уровня =====

    public void ShowLevelComplete(int level, float time, int deaths, int gears, int totalGears, bool record, bool finale)
    {
        if (completed) return;
        completed = true;
        TimerRunning = false;
        paused = false;
        if (pausePanel != null) pausePanel.SetActive(false);
        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        if (completeTitle != null)
            completeTitle.text = finale ? "ПОСЫЛКА ДОСТАВЛЕНА!" : "УРОВЕНЬ " + level + " ПРОЙДЕН";
        if (completeStats != null)
        {
            string bestStr = record ? "новый рекорд!" : "лучшее: " + SaveSystem.FormatTime(SaveSystem.GetBestTime(level));
            completeStats.text = "Время: " + SaveSystem.FormatTime(time) + "   (" + bestStr + ")\n" +
                                 "Смертей: " + deaths + "\n" +
                                 "Шестерёнки: " + gears + "/" + totalGears;
        }
        if (completeNextBtn != null) completeNextBtn.gameObject.SetActive(level < SaveSystem.LevelCount);
        if (completePanel != null) completePanel.SetActive(true);
        Time.timeScale = 0f;
    }
}
