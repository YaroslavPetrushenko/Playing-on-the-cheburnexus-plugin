using System;
using System.Collections.Generic;
using UnityEngine;

// ===== Данные уровня (сохраняются в PlayerPrefs как JSON) =====

[Serializable]
public class BlockData
{
    public float x0, x1, top, h;
    public int kind;            // 0 земля, 1 платформа, 2 бетон-потолок, 3 треснувший блок, 4 рушащаяся, 5 движущаяся
    public float moveX, moveY, moveSpeed; // для kind 5
    public float crumbleDelay;            // для kind 4
}

[Serializable]
public class SpikeData { public float x0, x1, top; }
[Serializable]
public class GearData { public float x, y; }
[Serializable]
public class DroneData { public float ax, ay, bx, by, speed; }
[Serializable]
public class CheckpointData { public float x, top; }

[Serializable]
public class LevelLayout
{
    public int version = 1;
    public int seed;
    public float length;
    public float startX, startY;
    public float finishX, finishY;
    public List<BlockData> blocks = new List<BlockData>();
    public List<SpikeData> spikes = new List<SpikeData>();
    public List<GearData> gears = new List<GearData>();
    public List<DroneData> drones = new List<DroneData>();
    public List<CheckpointData> checkpoints = new List<CheckpointData>();
}

// Процедурная генерация уровня.
// 1) Пытается прочитать сохранённый в PlayerPrefs план (он у игрока один и тот же).
// 2) Если плана нет — генерирует по случайному зерну, проверяет проходимость и сохраняет.
// 3) Строит объекты сцены по плану (платформы, шипы, дроны, шестерёнки, чекпоинты, финиш).
[DefaultExecutionOrder(-100)]
public class LevelGenerator : MonoBehaviour
{
    [Header("Уровень")]
    public string levelId = "Level1";
    public float targetLength = 105f;     // длина трассы в юнитах
    public float checkpointEvery = 30f;   // как часто ставить чекпоинты
    public bool forceRegenerate = false;  // удалить сохранение и сгенерировать заново
    public bool useSeries = false;        // одна сцена LevelProcedural для всех уровней серии (номер из SaveSystem.PendingLevel)
    public string[] rinPhrases;

    [Header("Спрайты")]
    public Sprite groundTile, platformTile, darkTile, crackedTile, crumbleTile, moverTile;
    public Sprite spikesSprite, gearSprite, lampOffSprite, lampOnSprite, rinSprite, doorSprite;
    public Sprite[] droneFrames;

    public LevelLayout CurrentLayout { get; private set; }
    public string DebugInfo { get; private set; }

    private const int LayerGround = 8;
    private const int LayerEnemy = 10;
    private int seriesLevel;
    private int bagVariant;
    private Color blockTint = Color.white;
    private Color bgTint = Color.white;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        if (useSeries)
        {
            int lvl = Mathf.Clamp(SaveSystem.PendingLevel, 1, SaveSystem.LevelCount);
            if (lvl == 3) lvl = 4; // 3-й уровень — отдельная сцена с боссом
            ApplySeries(lvl);
        }
        string key = "nox_layout_" + levelId + "_v2";
        if (forceRegenerate) { PlayerPrefs.DeleteKey(key); forceRegenerate = false; }

        LevelLayout layout = null;
        bool fromSave = false;
        string json = PlayerPrefs.GetString(key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { layout = JsonUtility.FromJson<LevelLayout>(json); } catch { layout = null; }
            if (layout != null && Validate(layout)) fromSave = true;
            else layout = null;
        }

        if (layout == null)
        {
            int baseSeed = unchecked((levelId.GetHashCode() * 7919) ^ Environment.TickCount);
            for (int attempt = 0; attempt < 30 && layout == null; attempt++)
            {
                var cand = Generate(baseSeed + attempt * 104729);
                if (Validate(cand)) layout = cand;
            }
            if (layout == null) layout = Generate(baseSeed);
            PlayerPrefs.SetString(key, JsonUtility.ToJson(layout));
            PlayerPrefs.Save();
        }

        CurrentLayout = layout;
        DebugInfo = "seed=" + layout.seed + " valid=" + Validate(layout) + " fromSave=" + fromSave +
                    " blocks=" + layout.blocks.Count + " gears=" + layout.gears.Count +
                    " drones=" + layout.drones.Count + " spikes=" + layout.spikes.Count +
                    " cps=" + layout.checkpoints.Count + " finishX=" + layout.finishX.ToString("F1");
        Debug.Log("[LevelGenerator] " + levelId + " " + DebugInfo);

        BuildObjects(layout);
    }

    // ================= ГЕНЕРАЦИЯ =================

    private LevelLayout Generate(int seed)
    {
        var rng = new System.Random(seed);
        var L = new LevelLayout();
        L.seed = seed;

        float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        void AddBlock(float x0, float x1, float top, float h, int kind)
        {
            L.blocks.Add(new BlockData { x0 = x0, x1 = x1, top = top, h = h, kind = kind });
        }
        void AddGear(float x, float y) { L.gears.Add(new GearData { x = x, y = y }); }

        // Наборы переходов и особенностей площадок идут по кругу: так в каждом уровне
        // гарантированно встречаются все механики (ямы, подъёмы, движущиеся и рушащиеся
        // платформы, шипы, дроны, треснувшие блоки, низкие тоннели).
        int variant = seriesLevel > 0 ? bagVariant : (levelId == "Level2" ? 1 : 0);
        int[] crossBag;
        int[] featureBag;
        if (variant == 2)
        {
            crossBag = new[] { 0, 4, 1, 5, 3, 1, 4, 0, 5, 2, 3, 4, 1, 0, 5 };
            featureBag = new[] { 0, 1, 2, 0, 3, 1, 0, 2, 1, 3, 0, 2 };
        }
        else if (variant == 1)
        {
            crossBag = new[] { 0, 4, 1, 5, 3, 0, 4, 2, 5, 1, 0, 3, 4, 0 };
            featureBag = new[] { 1, 0, 3, 2, 0, 1, 3, 2, 1, 0, 2, 0 };
        }
        else
        {
            crossBag = new[] { 0, 1, 0, 4, 2, 5, 3, 1, 4, 0, 5, 2 };
            featureBag = new[] { 0, 1, 3, 2, 0, 1, 3, 2, 1 };
        }
        int crossIdx = 0, featureIdx = 0;

        // Стартовая безопасная площадка
        AddBlock(0f, 8f, 0f, 2f, 0);
        L.startX = 1.6f; L.startY = 0f;
        AddGear(4.2f, 1.2f);

        float x = 8f, top = 0f;
        int steps = 0;
        float nextCp = 24f;

        while (x < targetLength)
        {
            steps++;

            // --- тип перехода ---
            int cross = -1;
            for (int t = 0; t < 10 && cross < 0; t++)
            {
                int c = crossBag[crossIdx % crossBag.Length];
                crossIdx++;
                if (steps < 2 && (c == 3 || c == 4 || c == 5)) continue;
                if (c == 2 && top <= -2.5f) continue;   // ниже не опускаемся
                if (c == 1 && top >= 9f) continue;      // выше не поднимаемся
                cross = c;
            }
            if (cross < 0) cross = 0;

            float nx = x, ntop = top, w;
            switch (cross)
            {
                case 0: // обычная яма
                    nx = x + R(1.9f, 3.4f); ntop = top; w = R(4.5f, 6.5f);
                    break;
                case 1: // подъём
                    nx = x + R(1.2f, 2.4f); ntop = top + R(1.3f, 2.0f); w = R(4.5f, 6.5f);
                    break;
                case 2: // спуск
                    nx = x + R(1.6f, 3.0f); ntop = Mathf.Max(-3f, top - R(1.5f, 2.8f)); w = R(4.5f, 6.5f);
                    break;
                case 3: // широкая яма — двойной прыжок
                    nx = x + R(4.6f, 5.5f);
                    ntop = top + (rng.NextDouble() < 0.35 ? R(0.8f, 1.4f) : 0f);
                    w = R(5f, 7f);
                    AddGear((x + nx) * 0.5f, top + 4.7f); // приз за двойной прыжок над ямой
                    break;
                case 4: // движущаяся платформа
                {
                    float gapA = R(1.2f, 2.4f);
                    float mw = R(2.4f, 3.0f);
                    float travel = R(2.2f, 3.0f);
                    float gapB = R(1.2f, 2.4f);
                    float mx = x + gapA;
                    float mTop = top + (rng.NextDouble() < 0.4 ? R(0.6f, 1.2f) : 0f);
                    L.blocks.Add(new BlockData
                    {
                        x0 = mx, x1 = mx + mw, top = mTop, h = 1f, kind = 5,
                        moveX = travel, moveY = 0f, moveSpeed = R(1.4f, 1.9f)
                    });
                    nx = mx + mw + travel + gapB; ntop = mTop; w = R(5f, 6.5f);
                    break;
                }
                default: // рушащаяся платформа
                {
                    float gapA = R(1.4f, 2.4f);
                    float cw = R(2.4f, 3.0f);
                    float gapB = R(1.4f, 2.4f);
                    float cx = x + gapA;
                    float cTop = top + (rng.NextDouble() < 0.3 ? -0.5f : 0f);
                    L.blocks.Add(new BlockData { x0 = cx, x1 = cx + cw, top = cTop, h = 1f, kind = 4, crumbleDelay = 0.85f });
                    nx = cx + cw + gapB; ntop = cTop; w = R(5f, 6.5f);
                    break;
                }
            }

            // --- особенность посадочной площадки ---
            bool checkpointHere = nx > nextCp && steps >= 2;
            int feature = -1; // 0 шипы, 1 дрон, 2 треснувшая стена, 3 низкий тоннель
            if (checkpointHere)
            {
                w = Mathf.Max(w, R(8.2f, 9.4f));
            }
            else
            {
                feature = featureBag[featureIdx % featureBag.Length];
                featureIdx++;
                if (feature == 0) w = Mathf.Max(w, R(9.6f, 10.8f));       // шипы
                else if (feature == 1) w = Mathf.Max(w, R(9.6f, 11f));    // дрон
                else if (feature == 2) w = Mathf.Max(w, R(11.6f, 12.6f)); // треснувшая стена
                else if (feature == 3) w = Mathf.Max(w, R(8.8f, 9.8f));   // тоннель
            }

            // площадка
            AddBlock(nx, nx + w, ntop, 2f, 0);

            if (checkpointHere)
            {
                L.checkpoints.Add(new CheckpointData { x = nx + 1.5f, top = ntop });
                AddGear(nx + w * 0.55f, ntop + 1.2f);
                nextCp = nx + w + checkpointEvery * R(0.9f, 1.15f);
            }
            else if (feature == 0) // шипы
            {
                float sx0 = nx + 3.2f;
                float sx1 = Mathf.Min(nx + w - 3.0f, sx0 + R(1.0f, 2.0f));
                L.spikes.Add(new SpikeData { x0 = sx0, x1 = sx1, top = ntop });
                AddGear((sx0 + sx1) * 0.5f, ntop + 2.6f);
                AddGear(nx + 1.4f, ntop + 1.2f);
            }
            else if (feature == 1) // дрон патрулирует площадку
            {
                L.drones.Add(new DroneData
                {
                    ax = nx + 2.4f, ay = ntop + 1.7f,
                    bx = nx + w - 2.4f, by = ntop + 1.7f,
                    speed = R(1.8f, 2.6f)
                });
                AddGear(nx + 1.2f, ntop + 1.2f);
                AddGear(nx + w - 1.2f, ntop + 1.2f);
            }
            else if (feature == 2) // треснувшая стена: пробивается рывком
            {
                float wx = nx + 4.6f;
                AddBlock(wx, wx + 1f, ntop + 6f, 6f, 3);
                AddGear(nx + 2.0f, ntop + 1.2f);
                AddGear(wx + 4.0f, ntop + 1.2f);
            }
            else if (feature == 3) // низкий тоннель: надо присесть
            {
                float sx0 = nx + 2.0f, sx1 = nx + w - 2.0f;
                AddBlock(sx0, sx1, ntop + 6.15f, 5f, 2); // потолок, низ на высоте 1.15
                AddGear((sx0 + sx1) * 0.5f, ntop + 0.55f);
            }
            else // обычная площадка
            {
                AddGear(nx + w * 0.5f, ntop + 1.2f);
            }

            x = nx + w;
            top = ntop;
        }

        // Финишная площадка с дверью
        float fx = x + R(1.8f, 2.8f);
        AddBlock(fx, fx + 10f, top, 2f, 0);
        L.finishX = fx + 7.2f;
        L.finishY = top;
        AddGear(fx + 3.0f, top + 1.2f);
        L.length = fx + 10f;
        return L;
    }
    // ================= ПРОВЕРКА ПРОХОДИМОСТИ =================
    // Проверяем, что до финиша и всех чекпоинтов можно добраться прыжками (с двойным прыжком),
    // исходя из консервативных пределов дальности.

    private struct Node { public float x0, x1, top, travel; }

    private bool Validate(LevelLayout L)
    {
        if (L == null || L.blocks == null || L.gears == null || L.spikes == null || L.drones == null || L.checkpoints == null) return false;
        if (L.blocks.Count == 0) return false;

        var nodes = new List<Node>();
        foreach (var b in L.blocks)
        {
            if (b.kind == 0 || b.kind == 4 || b.kind == 5)
                nodes.Add(new Node { x0 = b.x0, x1 = b.x1, top = b.top, travel = b.kind == 5 ? b.moveX : 0f });
        }
        int n = nodes.Count;
        int startNode = -1;
        for (int i = 0; i < n; i++)
            if (L.startX >= nodes[i].x0 && L.startX <= nodes[i].x1 && Mathf.Abs(nodes[i].top - L.startY) < 0.05f) { startNode = i; break; }
        if (startNode < 0) return false;

        var reach = new bool[n];
        reach[startNode] = true;
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 0; i < n; i++)
            {
                if (!reach[i]) continue;
                float rightMax = nodes[i].x1 + nodes[i].travel;
                for (int j = 0; j < n; j++)
                {
                    if (reach[j] || j == i) continue;
                    float gap = Mathf.Max(0f, nodes[j].x0 - rightMax);
                    float rise = nodes[j].top - nodes[i].top;
                    bool ok;
                    if (rise <= -0.2f) ok = gap <= 4.6f;                 // спрыгнуть вниз
                    else if (rise <= 0.05f) ok = gap <= 6.8f;            // ровно: один или двойной прыжок
                    else if (rise <= 1.45f) ok = gap <= 6.0f;            // чуть вверх: двойной прыжок
                    else if (rise <= 2.05f) ok = gap <= 3.4f;            // выше: одиночный прыжок
                    else if (rise <= 4.4f) ok = gap <= 2.8f;             // высокий уступ: двойной прыжок
                    else ok = false;
                    if (ok) { reach[j] = true; changed = true; }
                }
            }
        }

        bool NodeAt(float x, float top)
        {
            for (int i = 0; i < n; i++)
                if (reach[i] && x >= nodes[i].x0 - 0.01f && x <= nodes[i].x1 + nodes[i].travel + 0.01f && Mathf.Abs(nodes[i].top - top) < 0.05f)
                    return true;
            return false;
        }

        if (!NodeAt(L.finishX, L.finishY)) return false;
        foreach (var cp in L.checkpoints) if (!NodeAt(cp.x, cp.top)) return false;
        return true;
    }

    // Параметры уровня серии: длина, частота чекпоинтов, вариант набора препятствий, цветовая тема
    private void ApplySeries(int lvl)
    {
        seriesLevel = lvl;
        levelId = "L" + lvl;
        targetLength = 80f + lvl * 1.5f;
        checkpointEvery = 27f + (lvl % 4) * 2f;
        bagVariant = lvl % 3;
        int theme = (lvl - 1) % 5;
        if (theme == 0) { blockTint = Color.white; bgTint = Color.white; }
        else if (theme == 1) { blockTint = new Color(1f, 0.93f, 0.86f); bgTint = new Color(1f, 0.95f, 0.9f); }
        else if (theme == 2) { blockTint = new Color(0.88f, 0.94f, 1f); bgTint = new Color(0.92f, 0.96f, 1f); }
        else if (theme == 3) { blockTint = new Color(1f, 0.86f, 0.74f); bgTint = new Color(1f, 0.92f, 0.84f); }
        else { blockTint = new Color(0.86f, 1f, 0.9f); bgTint = new Color(0.9f, 1f, 0.93f); }
    }

    // Проверка генерации уровня серии без постройки объектов (для отладки/тестов)
    public string SelfTest(int lvl, int attempts)
    {
        int oldSeries = seriesLevel, oldVariant = bagVariant;
        string oldId = levelId;
        float oldLen = targetLength, oldCpe = checkpointEvery;
        Color oldBT = blockTint, oldBG = bgTint;
        ApplySeries(lvl);
        int ok = 0;
        string bad = "";
        for (int s = 0; s < attempts; s++)
        {
            var cand = Generate(unchecked(lvl * 7919 + s * 104729));
            if (Validate(cand)) ok++; else bad += s + ",";
        }
        seriesLevel = oldSeries; bagVariant = oldVariant; levelId = oldId;
        targetLength = oldLen; checkpointEvery = oldCpe; blockTint = oldBT; bgTint = oldBG;
        return "L" + lvl + " len=" + (80f + lvl * 1.5f).ToString("F0") + " valid=" + ok + "/" + attempts + (bad.Length > 0 ? " FAILED" : "");
    }
    // ================= ПОСТРОЕНИЕ ОБЪЕКТОВ =================

    private SpriteRenderer MakeTiled(GameObject go, Sprite sprite, float w, float h, int order)
    {
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(w, h);
        sr.sortingOrder = order;
        sr.color = blockTint;
        return sr;
    }

    private void BuildObjects(LevelLayout L)
    {
        var root = new GameObject("GeneratedLevel");

        foreach (var b in L.blocks)
        {
            float w = b.x1 - b.x0;
            var go = new GameObject("Block_k" + b.kind);
            go.transform.SetParent(root.transform);

            if (b.kind == 5) // движущаяся платформа
            {
                go.name = "MovingPlatform";
                go.layer = LayerGround; go.tag = "Ground";
                MakeTiled(go, moverTile, w, b.h, 1);
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(w, b.h);
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                Vector2 a = new Vector2((b.x0 + b.x1) * 0.5f, b.top - b.h * 0.5f);
                go.transform.position = a;
                var mp = go.AddComponent<MovingPlatform>();
                mp.pointA = a;
                mp.pointB = a + new Vector2(b.moveX, b.moveY);
                mp.speed = Mathf.Max(0.5f, b.moveSpeed);
            }
            else if (b.kind == 4) // рушащаяся
            {
                go.name = "CrumblingPlatform";
                go.layer = LayerGround; go.tag = "Ground";
                MakeTiled(go, crumbleTile, w, b.h, 1);
                go.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, b.top - b.h * 0.5f, 0f);
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(w, b.h);
                var sensor = go.AddComponent<BoxCollider2D>();
                sensor.isTrigger = true;
                sensor.size = new Vector2(w - 0.2f, 0.5f);
                sensor.offset = new Vector2(0f, b.h * 0.5f + 0.25f);
                var cp = go.AddComponent<CrumblingPlatform>();
                cp.delay = b.crumbleDelay > 0.01f ? b.crumbleDelay : 0.85f;
            }
            else if (b.kind == 2) // бетонный потолок тоннеля
            {
                go.name = "TunnelCeiling";
                go.layer = LayerGround; go.tag = "Ground";
                MakeTiled(go, darkTile, w, b.h, 1);
                go.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, b.top - b.h * 0.5f, 0f);
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(w, b.h);
            }
            else if (b.kind == 3) // треснувшие блоки
            {
                go.name = "CrackedBlock";
                go.layer = LayerGround; go.tag = "Ground";
                MakeTiled(go, crackedTile, w, b.h, 2);
                go.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, b.top - b.h * 0.5f, 0f);
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(w, b.h);
                var trig = go.AddComponent<BoxCollider2D>();
                trig.isTrigger = true;
                trig.size = new Vector2(w + 0.4f, b.h + 0.2f);
                go.AddComponent<CrackedBlock>();
            }
            else // земля/платформа
            {
                go.layer = LayerGround; go.tag = "Ground";
                MakeTiled(go, b.kind == 1 ? platformTile : groundTile, w, b.h, 0);
                go.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, b.top - b.h * 0.5f, 0f);
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(w, b.h);
            }
        }

        // Шипы
        foreach (var s in L.spikes)
        {
            var go = new GameObject("Spikes");
            go.transform.SetParent(root.transform);
            go.tag = "Spike";
            go.transform.position = new Vector3((s.x0 + s.x1) * 0.5f, s.top + 0.5f, 0f);
            MakeTiled(go, spikesSprite, s.x1 - s.x0, 1f, 3);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(s.x1 - s.x0 - 0.06f, 0.4f);
            bc.offset = new Vector2(0f, -0.3f);
        }

        // Шестерёнки
        foreach (var g in L.gears)
        {
            var go = new GameObject("Gear");
            go.transform.SetParent(root.transform);
            go.transform.position = new Vector3(g.x, g.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = gearSprite; sr.sortingOrder = 6;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.45f;
            go.AddComponent<Collectible>();
        }

        // Дроны
        foreach (var d in L.drones)
        {
            var go = new GameObject("Drone");
            go.transform.SetParent(root.transform);
            go.tag = "Enemy"; go.layer = LayerEnemy;
            go.transform.position = new Vector3(d.ax, d.ay, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            if (droneFrames != null && droneFrames.Length > 0) sr.sprite = droneFrames[0];
            sr.sortingOrder = 8;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.5f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var dr = go.AddComponent<Drone>();
            dr.spriteRenderer = sr; dr.frames = droneFrames;
            dr.pointA = new Vector2(d.ax, d.ay);
            dr.pointB = new Vector2(d.bx, d.by);
            dr.speed = Mathf.Max(0.1f, d.speed);
            dr.hoverAmplitude = 0.12f;
        }

        // Чекпоинты + Рин
        int order = 0;
        foreach (var c in L.checkpoints)
        {
            order++;
            var cp = new GameObject("Checkpoint");
            cp.transform.SetParent(root.transform);
            cp.tag = "Checkpoint";
            cp.transform.position = new Vector3(c.x, c.top, 0f);
            var bc = cp.AddComponent<BoxCollider2D>();
            bc.isTrigger = true; bc.size = new Vector2(0.9f, 6.5f); bc.offset = new Vector2(0f, 3.25f);
            var cpc = cp.AddComponent<Checkpoint>();
            cpc.order = order;
            cpc.offSprite = lampOffSprite; cpc.onSprite = lampOnSprite;

            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(cp.transform, false);
            lampGo.transform.localPosition = new Vector3(0.55f, 1.0f, 0f);
            var lsr = lampGo.AddComponent<SpriteRenderer>();
            lsr.sprite = lampOffSprite; lsr.sortingOrder = 4;
            cpc.lamp = lsr;

            // Рин рядом с фонарём
            var rin = new GameObject("Rin");
            rin.transform.SetParent(cp.transform, false);
            rin.transform.localPosition = new Vector3(-0.55f, 0.8125f, 0f);
            var rsr = rin.AddComponent<SpriteRenderer>();
            rsr.sprite = rinSprite; rsr.sortingOrder = 5;
            var rbc = rin.AddComponent<BoxCollider2D>();
            rbc.isTrigger = true; rbc.size = new Vector2(1.6f, 2.0f); rbc.offset = new Vector2(0f, -0.1f);
            var dt = rin.AddComponent<DialogueTrigger>();
            string phrase = "Рин: Держись рядом, Нокс. Дальше будет жарче.";
            if (rinPhrases != null && rinPhrases.Length > 0) phrase = rinPhrases[(order - 1) % rinPhrases.Length];
            dt.phrases = new[] { phrase };
            dt.showTime = 4f;
        }

        // Финишная дверь
        var finish = new GameObject("Finish");
        finish.transform.SetParent(root.transform);
        finish.tag = "Finish";
        finish.transform.position = new Vector3(L.finishX, L.finishY, 0f);
        var fbc = finish.AddComponent<BoxCollider2D>();
        fbc.isTrigger = true; fbc.size = new Vector2(1.5f, 2.2f); fbc.offset = new Vector2(0f, 1.1f);
        finish.AddComponent<FinishTrigger>();
        var door = new GameObject("Door");
        door.transform.SetParent(finish.transform, false);
        door.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        var dsr = door.AddComponent<SpriteRenderer>();
        dsr.sprite = doorSprite; dsr.sortingOrder = 4;

        // Тематическая подсветка фона для уровней серии
        if (useSeries)
        {
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
            {
                var psr = pl.GetComponent<SpriteRenderer>();
                if (psr != null) psr.color = bgTint;
            }
        }

        // Игрок на старт
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            player.transform.position = new Vector3(L.startX, L.startY + 0.05f, 0f);
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            var health = player.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.SetRespawnPoint(new Vector3(L.startX, L.startY, 0f));
                health.SetStartPoint(new Vector3(L.startX, L.startY, 0f) + new Vector3(0f, 0.05f, 0f));
            }
        }
    }
}
