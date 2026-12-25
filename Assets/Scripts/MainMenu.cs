using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// Главное меню: Играть, Уровни (сетка из 53 уровней), Скины, Настройки, Выход.
public class MainMenu : MonoBehaviour
{
    [Header("Главная панель")]
    public GameObject mainPanel;
    public Button playButton;
    public Button levelsButton;
    public Button skinsButton;
    public Button settingsButton;
    public Button quitButton;
    public Image menuNoxImage;

    [Header("Уровни")]
    public GameObject levelsPanel;
    public RectTransform levelsGrid;
    public Text levelsInfo;
    public Button levelsBackButton;

    [Header("Скины")]
    public GameObject skinsPanel;
    public Image skinPreview;
    public Text skinName;
    public Button skinPrevButton;
    public Button skinNextButton;
    public Button skinsBackButton;
    public Sprite[] skinPreviewSprites = new Sprite[SaveSystem.SkinCount];

    [Header("Настройки")]
    public GameObject settingsPanel;
    public Slider musicSlider;
    public Slider sfxSlider;
    public Text musicValue;
    public Text sfxValue;
    public Button settingsBackButton;

    private Button[] levelButtons;
    private Text[] levelTexts;
    private int skinIndex;

    private void Awake()
    {
        if (playButton != null) playButton.onClick.AddListener(Play);
        if (levelsButton != null) levelsButton.onClick.AddListener(OpenLevels);
        if (skinsButton != null) skinsButton.onClick.AddListener(OpenSkins);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (quitButton != null) quitButton.onClick.AddListener(Quit);
        if (levelsBackButton != null) levelsBackButton.onClick.AddListener(CloseSubPanels);
        if (skinsBackButton != null) skinsBackButton.onClick.AddListener(CloseSubPanels);
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSubPanels);
        if (skinPrevButton != null) skinPrevButton.onClick.AddListener(() => ChangeSkin(-1));
        if (skinNextButton != null) skinNextButton.onClick.AddListener(() => ChangeSkin(1));
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        BuildLevelGrid();
        CloseSubPanels();
        RefreshSettings();
        skinIndex = SaveSystem.SkinIndex;
        RefreshSkin();
        AudioManager.ApplyVolumes();
    }

    // ===== Сетка уровней создаётся кодом: 6 колонок, до 9 рядов (53 уровня) =====
    private void BuildLevelGrid()
    {
        if (levelsGrid == null) return;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        levelButtons = new Button[SaveSystem.LevelCount];
        levelTexts = new Text[SaveSystem.LevelCount];

        const int cols = 6;
        const float cellW = 144f, cellH = 42f, gapX = 8f, gapY = 6f;

        for (int i = 0; i < SaveSystem.LevelCount; i++)
        {
            int lvl = i + 1;
            var go = new GameObject("Lvl" + lvl, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(levelsGrid, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(cellW, cellH);
            rt.anchoredPosition = new Vector2((i % cols) * (cellW + gapX), -(i / cols) * (cellH + gapY));

            var img = go.AddComponent<Image>();
            img.color = new Color32(35, 42, 60, 245);
            img.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.82f, 0.6f, 1f);
            cb.pressedColor = new Color(1f, 0.6f, 0.35f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.5f, 0.5f, 0.55f, 0.45f);
            cb.fadeDuration = 0.05f;
            btn.colors = cb;
            btn.onClick.AddListener(() => LoadLevel(lvl));

            var trt = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var txt = trt.gameObject.AddComponent<Text>();
            txt.font = font; txt.fontSize = 22; txt.alignment = TextAnchor.MiddleCenter;
            txt.text = lvl.ToString(); txt.raycastTarget = false; txt.supportRichText = false;
            txt.color = new Color32(235, 238, 245, 255);

            levelButtons[i] = btn;
            levelTexts[i] = txt;
        }
    }

    private void RefreshLevels()
    {
        if (levelButtons == null) return;
        int maxUnlocked = SaveSystem.MaxUnlocked;
        int done = 0;
        for (int i = 0; i < SaveSystem.LevelCount; i++)
        {
            int lvl = i + 1;
            bool unlocked = lvl <= maxUnlocked;
            bool completed = SaveSystem.GetBestTime(lvl) >= 0f;
            if (completed) done++;
            if (levelButtons[i] != null)
            {
                levelButtons[i].interactable = unlocked;
                levelTexts[i].color = !unlocked ? new Color32(110, 118, 136, 255) : (completed ? new Color32(255, 200, 90, 255) : new Color32(235, 238, 245, 255));
                levelTexts[i].text = unlocked ? (completed ? lvl + "  ★" : lvl.ToString()) : lvl.ToString();
            }
        }
        if (levelsInfo != null)
            levelsInfo.text = "Открыто уровней: " + maxUnlocked + " из " + SaveSystem.LevelCount + "   ·   Пройдено: " + done;
    }

    private void Play()
    {
        LoadLevel(SaveSystem.MaxUnlocked); // продолжаем с самого дальнего открытого
    }

    private void LoadLevel(int level)
    {
        if (!SaveSystem.IsUnlocked(level)) return;
        SaveSystem.LoadLevel(level);
    }

    // ===== Панели =====
    private void ShowOnly(GameObject panel)
    {
        if (mainPanel != null) mainPanel.SetActive(panel == mainPanel);
        if (levelsPanel != null) levelsPanel.SetActive(panel == levelsPanel);
        if (skinsPanel != null) skinsPanel.SetActive(panel == skinsPanel);
        if (settingsPanel != null) settingsPanel.SetActive(panel == settingsPanel);
    }

    private void OpenLevels()
    {
        ShowOnly(levelsPanel);
        RefreshLevels();
    }

    private void OpenSkins()
    {
        ShowOnly(skinsPanel);
        skinIndex = SaveSystem.SkinIndex;
        RefreshSkin();
    }

    private void OpenSettings()
    {
        ShowOnly(settingsPanel);
        RefreshSettings();
    }

    private void CloseSubPanels()
    {
        ShowOnly(mainPanel);
    }

    // ===== Скины =====
    private void ChangeSkin(int delta)
    {
        skinIndex = (skinIndex + delta + SaveSystem.SkinCount) % SaveSystem.SkinCount;
        SaveSystem.SkinIndex = skinIndex;
        RefreshSkin();
        AudioManager.PlayGear();
    }

    private void RefreshSkin()
    {
        if (skinPreview != null && skinPreviewSprites != null && skinIndex < skinPreviewSprites.Length)
            skinPreview.sprite = skinPreviewSprites[skinIndex];
        if (menuNoxImage != null && skinPreviewSprites != null && skinIndex < skinPreviewSprites.Length)
            menuNoxImage.sprite = skinPreviewSprites[skinIndex];
        if (skinName != null) skinName.text = SaveSystem.SkinName(skinIndex);
    }

    // ===== Настройки =====
    private void RefreshSettings()
    {
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(SaveSystem.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(SaveSystem.SfxVolume);
        UpdateVolumeLabels();
    }

    private void OnMusicChanged(float v)
    {
        SaveSystem.MusicVolume = v;
        UpdateVolumeLabels();
        AudioManager.ApplyVolumes();
    }

    private void OnSfxChanged(float v)
    {
        SaveSystem.SfxVolume = v;
        UpdateVolumeLabels();
        AudioManager.ApplyVolumes();
    }

    private void UpdateVolumeLabels()
    {
        if (musicValue != null) musicValue.text = Mathf.RoundToInt(SaveSystem.MusicVolume * 100f) + "%";
        if (sfxValue != null) sfxValue.text = Mathf.RoundToInt(SaveSystem.SfxVolume * 100f) + "%";
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
