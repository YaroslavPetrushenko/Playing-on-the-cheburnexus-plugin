using UnityEngine;
using UnityEngine.SceneManagement;

// Сохранения через PlayerPrefs: открытые уровни (до 53), лучшее время, шестерёнки, скины, громкость.
public static class SaveSystem
{
    public const int LevelCount = 53; // 1,2 — процедурные, 3 — босс, 4..53 — ещё 50 процедурных
    public static int PendingLevel = 1; // какой уровень грузить в сцене LevelProcedural

    private const string KeyMaxUnlocked = "nox_max_unlocked";
    private const string KeyOldUnlocked = "nox_unlocked";
    private const string KeySkin = "nox_skin";
    private const string KeyMusic = "nox_vol_music";
    private const string KeySfx = "nox_vol_sfx";

    private static readonly string[] Themes = { "Тёмные крыши", "Заброшенный склад", "Стеклянный квартал", "Ржавый порт", "Ночной завод" };

    // Сцена для уровня: 3-й — башня с боссом, все остальные — общая процедурная сцена
    public static string SceneName(int level)
    {
        return level == 3 ? "Level3_Boss" : "LevelProcedural";
    }

    public static string LevelTitle(int level)
    {
        if (level <= 1) return "Тёмные крыши";
        if (level == 2) return "Заброшенный склад";
        if (level == 3) return "Башня корпорации";
        return "№" + level + " — " + Themes[(level - 1) % Themes.Length];
    }

    // Самый дальний открытый уровень (1..LevelCount)
    public static int MaxUnlocked
    {
        get
        {
            if (PlayerPrefs.HasKey(KeyMaxUnlocked))
                return Mathf.Clamp(PlayerPrefs.GetInt(KeyMaxUnlocked, 1), 1, LevelCount);
            // миграция со старой битовой маски
            int mask = PlayerPrefs.GetInt(KeyOldUnlocked, 1);
            int mx = 1;
            for (int i = 1; i <= 31 && i <= LevelCount; i++)
                if ((mask & (1 << (i - 1))) != 0) mx = i;
            PlayerPrefs.SetInt(KeyMaxUnlocked, mx);
            PlayerPrefs.Save();
            return mx;
        }
    }

    public static bool IsUnlocked(int level)
    {
        return level >= 1 && level <= MaxUnlocked;
    }

    public static void Unlock(int level)
    {
        level = Mathf.Clamp(level, 1, LevelCount);
        if (level > MaxUnlocked)
        {
            PlayerPrefs.SetInt(KeyMaxUnlocked, level);
            PlayerPrefs.Save();
        }
    }

    // Загрузить уровень (запоминает номер для процедурной сцены)
    public static void LoadLevel(int level)
    {
        PendingLevel = Mathf.Clamp(level, 1, LevelCount);
        if (PendingLevel == 3) PendingLevel = 3;
        SceneManager.LoadScene(SceneName(PendingLevel));
    }

    public static float GetBestTime(int level) { return PlayerPrefs.GetFloat("nox_best_time_" + level, -1f); }

    // Записать время; true — если это новый рекорд
    public static bool SubmitTime(int level, float seconds)
    {
        float best = GetBestTime(level);
        if (best < 0f || seconds < best)
        {
            PlayerPrefs.SetFloat("nox_best_time_" + level, seconds);
            PlayerPrefs.Save();
            return true;
        }
        return false;
    }

    public static int GetBestGears(int level) { return PlayerPrefs.GetInt("nox_best_gears_" + level, 0); }

    public static void SubmitGears(int level, int gears)
    {
        if (gears > GetBestGears(level))
        {
            PlayerPrefs.SetInt("nox_best_gears_" + level, gears);
            PlayerPrefs.Save();
        }
    }

    public static string FormatTime(float seconds)
    {
        if (seconds < 0f) return "--:--";
        int total = Mathf.FloorToInt(seconds);
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    // ===== Скины =====
    public const int SkinCount = 4;

    public static string SkinName(int index)
    {
        switch (index)
        {
            case 1: return "Пепел";
            case 2: return "Закат";
            case 3: return "Хаки";
            default: return "Классика";
        }
    }

    public static int SkinIndex
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(KeySkin, 0), 0, SkinCount - 1); }
        set { PlayerPrefs.SetInt(KeySkin, Mathf.Clamp(value, 0, SkinCount - 1)); PlayerPrefs.Save(); }
    }

    public static float MusicVolume
    {
        get { return PlayerPrefs.GetFloat(KeyMusic, 0.6f); }
        set { PlayerPrefs.SetFloat(KeyMusic, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    public static float SfxVolume
    {
        get { return PlayerPrefs.GetFloat(KeySfx, 0.8f); }
        set { PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }
}
