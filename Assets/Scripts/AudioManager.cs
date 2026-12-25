using System;
using UnityEngine;

// Звук игры: все звуки и тихая фоновая музыка генерируются кодом (без файлов).
// Звук не обязателен: если AudioListener выключен или громкость 0 — просто тишина.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const int SampleRate = 22050;
    private AudioSource sfxSource;
    private AudioSource musicSource;
    private AudioClip clipJump, clipDash, clipGear, clipHurt, clipCheckpoint, clipExplosion, clipShoot, clipBossHit, clipFinish;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildClips();
        BuildSources();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Фоновая музыка стартует в любой сцене (в том числе если запустить уровень напрямую из редактора)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
    }

    private static AudioManager Ensure()
    {
        if (Instance == null)
        {
            var go = new GameObject("AudioManager");
            Instance = go.AddComponent<AudioManager>();
        }
        return Instance;
    }

    private void BuildSources()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.clip = BuildMusic();
        ApplyVolumes();
        musicSource.Play();
    }

    // Громкости из настроек
    public static void ApplyVolumes()
    {
        if (Instance == null) return;
        Instance.DoApplyVolumes();
    }

    private void DoApplyVolumes()
    {
        if (sfxSource != null) sfxSource.volume = SaveSystem.SfxVolume;
        if (musicSource != null) musicSource.volume = SaveSystem.MusicVolume * 0.35f; // музыка тихая
    }

    // ===== Генерация звуков =====

    private delegate float Wave(float t);

    private static AudioClip Make(string name, float seconds, Wave wave)
    {
        int n = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            data[i] = Mathf.Clamp(wave(t), -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Sine(float freq, float t) { return Mathf.Sin(2f * Mathf.PI * freq * t); }
    private static float Square(float freq, float t) { return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)); }

    private void BuildClips()
    {
        // Прыжок: короткий подъём тона
        clipJump = Make("jump", 0.16f, t => { float f = Mathf.Lerp(360f, 720f, t / 0.16f); return Sine(f, t) * (1f - t / 0.16f) * 0.5f; });
        // Рывок: шум-свист с падением тона
        var rnd = new System.Random(7);
        clipDash = Make("dash", 0.22f, t => { float f = Mathf.Lerp(300f, 70f, t / 0.22f); float n = (float)(rnd.NextDouble() * 2.0 - 1.0); return (n * 0.35f + Sine(f, t) * 0.4f) * (1f - t / 0.22f) * 0.6f; });
        // Шестерёнка: две ноты вверх
        clipGear = Make("gear", 0.22f, t => { float f = t < 0.09f ? 880f : 1320f; return (Sine(f, t) * 0.5f + Sine(f * 2f, t) * 0.15f) * (1f - t / 0.22f) * 0.6f; });
        // Урон: низкий гудящий сигнал
        clipHurt = Make("hurt", 0.25f, t => { float f = Mathf.Lerp(210f, 110f, t / 0.25f); return Square(f, t) * 0.25f * (1f - t / 0.25f); });
        // Чекпоинт: восходящее трезвучие
        clipCheckpoint = Make("checkpoint", 0.5f, t => { float f = t < 0.12f ? 523f : (t < 0.24f ? 659f : 784f); float env = t < 0.44f ? 1f : 1f - (t - 0.44f) / 0.06f; return (Sine(f, t) * 0.4f + Sine(f * 2f, t) * 0.12f) * env * 0.6f; });
        // Взрыв дрона: шум с затуханием
        var rnd2 = new System.Random(11);
        clipExplosion = Make("explosion", 0.4f, t => { float n = (float)(rnd2.NextDouble() * 2.0 - 1.0); float low = Sine(Mathf.Lerp(90f, 40f, t / 0.4f), t) * 0.6f; return (n * 0.55f * (1f - t / 0.4f) + low) * Mathf.Pow(1f - t / 0.4f, 0.5f) * 0.7f; });
        // Выстрел босса: короткий злой писк
        clipShoot = Make("shoot", 0.2f, t => { float f = Mathf.Lerp(520f, 140f, t / 0.2f); return Square(f, t) * 0.22f * (1f - t / 0.2f); });
        // Попадание по боссу: металлический удар
        clipBossHit = Make("bosshit", 0.28f, t => { float n = (float)(rnd2.NextDouble() * 2.0 - 1.0); return (n * 0.3f + Square(Mathf.Lerp(420f, 180f, t / 0.28f), t) * 0.3f) * (1f - t / 0.28f) * 0.7f; });
        // Финиш: короткая фанфара
        clipFinish = Make("finish", 1.2f, t =>
        {
            float[] notes = { 523f, 659f, 784f, 1047f };
            int idx = Mathf.Min(3, Mathf.FloorToInt(t / 0.22f));
            float local = t - idx * 0.22f;
            float env = Mathf.Clamp01(1f - local / 0.5f);
            return (Sine(notes[idx], t) * 0.4f + Sine(notes[idx] * 2f, t) * 0.1f) * env * 0.7f;
        });
    }

    // Тихая зацикленная фоновая музыка (тёмный эмбиент)
    private AudioClip BuildMusic()
    {
        const float len = 8f;
        int n = Mathf.CeilToInt(len * SampleRate);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float lfo = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / len); // плавное «дыхание» по кругу
            float s = Sine(110f, t) * 0.30f + Sine(164.81f, t) * 0.22f + Sine(220f, t) * 0.16f + Sine(261.63f, t) * 0.10f;
            s += Sine(329.63f, t + 1.3f) * 0.06f * lfo;
            // лёгкий пульс
            s *= 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
            data[i] = Mathf.Clamp(s * lfo * 0.5f, -1f, 1f);
        }
        var clip = AudioClip.Create("music", n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static void PlayOne(AudioClip clip, float pitchJitter = 0f)
    {
        var am = Ensure();
        if (am.sfxSource == null || clip == null) return;
        am.sfxSource.pitch = 1f + (pitchJitter > 0f ? UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 0f);
        am.sfxSource.PlayOneShot(clip);
    }

    // ===== Вызовы из игры =====
    public static void PlayJump() { Ensure(); PlayOne(Instance.clipJump, 0.06f); }
    public static void PlayDash() { Ensure(); PlayOne(Instance.clipDash, 0.05f); }
    public static void PlayGear() { Ensure(); PlayOne(Instance.clipGear, 0.04f); }
    public static void PlayHurt() { Ensure(); PlayOne(Instance.clipHurt, 0.05f); }
    public static void PlayCheckpoint() { Ensure(); PlayOne(Instance.clipCheckpoint); }
    public static void PlayExplosion() { Ensure(); PlayOne(Instance.clipExplosion, 0.08f); }
    public static void PlayShoot() { Ensure(); PlayOne(Instance.clipShoot, 0.08f); }
    public static void PlayBossHit() { Ensure(); PlayOne(Instance.clipBossHit, 0.06f); }
    public static void PlayFinish() { Ensure(); PlayOne(Instance.clipFinish); }
}
