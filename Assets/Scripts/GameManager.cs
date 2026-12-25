using UnityEngine;
using UnityEngine.SceneManagement;

// Главный менеджер уровня: счётчики, завершение уровня (сохранение рекорда и открытие следующего).
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public int deaths;    // смертей на текущем уровне
    public int gears;     // собранные шестерёнки
    public int totalGears; // всего шестерёнок на уровне
    public int levelNumber; // 1, 2, 3 (0 — не уровень, например меню)
    public bool LevelCompleted { get; private set; }

    private void Awake()
    {
        Instance = this;
        deaths = 0;
        gears = 0;
        LevelCompleted = false;
        string scName = SceneManager.GetActiveScene().name;
        // общая процедурная сцена: номер уровня берём из сохранённого выбора
        levelNumber = scName == "LevelProcedural" ? Mathf.Clamp(SaveSystem.PendingLevel, 1, SaveSystem.LevelCount) : LevelNumberFromScene(scName);
        Checkpoint.ResetCurrent();
    }

    private void Start()
    {
        // Считаем все шестерёнки, которые лежат на сцене
        totalGears = FindObjectsByType<Collectible>(FindObjectsSortMode.None).Length;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Checkpoint.ResetCurrent();
    }

    public static int LevelNumberFromScene(string sceneName)
    {
        if (sceneName.Contains("Level1")) return 1;
        if (sceneName.Contains("Level2")) return 2;
        if (sceneName.Contains("Level3")) return 3;
        return 0;
    }

    public void RegisterDeath()
    {
        deaths++;
    }

    public void AddGear(int amount = 1)
    {
        gears += amount;
    }

    // Уровень пройден (дверь-финиш или финальная доставка): сохраняем рекорды, открываем следующий
    public void OnLevelComplete(bool finale)
    {
        if (LevelCompleted) return;
        LevelCompleted = true;

        int lvl = levelNumber;
        float time = UIManager.Instance != null ? UIManager.Instance.LevelTime : 0f;
        bool record = false;
        if (lvl >= 1)
        {
            record = SaveSystem.SubmitTime(lvl, time);
            SaveSystem.SubmitGears(lvl, gears);
            if (lvl < SaveSystem.LevelCount) SaveSystem.Unlock(lvl + 1);
        }
        Debug.Log("LEVEL COMPLETE level=" + lvl + " time=" + time.ToString("F1") + " deaths=" + deaths + " gears=" + gears + "/" + totalGears + " record=" + record + " finale=" + finale);

        if (UIManager.Instance != null)
            UIManager.Instance.ShowLevelComplete(lvl, time, deaths, gears, totalGears, record, finale);
    }
}
