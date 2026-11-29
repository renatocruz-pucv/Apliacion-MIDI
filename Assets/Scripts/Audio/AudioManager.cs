using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Singleton de audio: pool de voces para polifonía, ruteo por canal (0-7),
/// volumen maestro con mute explícito, y bass boost continuo (0-1 → dB).
/// </summary>
[DefaultExecutionOrder(-100)]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Mixer")]
    [SerializeField] private AudioMixer masterMixer;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioMixerGroup[] channelGroups = new AudioMixerGroup[8]; // Channel1..Channel8, en orden

    [Header("Pool de voces")]
    [SerializeField] private int voicePoolSize = 16;
    private List<AudioSource> voicePool;

    [Header("Volumen maestro")]
    [SerializeField] private string masterVolumeParam = "MasterVolume";
    [SerializeField] [Range(0f, 1f)] private float initialVolume01 = 0.8f;

    [Tooltip("Si el volumen master guardado es menor a esto, se ignora y se usa Initial Volume 01. " +
             "Evita que la app abra muda por un ajuste viejo/restaurado. Poner 0 para desactivar.")]
    [SerializeField] [Range(0f, 0.5f)] private float minRestoredMasterVolume01 = 0.1f;
    [SerializeField] private float mutedDb = -80f;
    private const float muteThreshold01 = 0.01f;

    public float CurrentVolume01 { get; private set; }
    public bool IsMuted => CurrentVolume01 <= muteThreshold01;
    public event System.Action<float> OnMasterVolumeChanged;

    [Header("Bass boost")]
    [SerializeField] private string bassGainParam = "BassGain";

    public enum BassParamKind
    {
        [Tooltip("Parámetro 'Freq Gain' de un ParamEQ: multiplicador lineal 0.05 - 3.0 (1 = sin cambio).")]
        ParamEqLinearGain,
        [Tooltip("Parámetro en dB (p. ej. el Attenuation de un grupo).")]
        DecibelValue
    }

    [Tooltip("Qué tipo de valor es el parámetro expuesto BassGain. Si es el 'Freq Gain' de un ParamEQ " +
             "(lo normal), dejar en ParamEqLinearGain: el código convierte los dB a multiplicador.")]
    [SerializeField] private BassParamKind bassParamKind = BassParamKind.ParamEqLinearGain;

    [Tooltip("Realce de graves con el slider al máximo, en dB. ParamEQ admite como máximo ~9.5 dB (x3). " +
             "Valores moderados (6-9 dB) suenan a 'más bajo'; más que eso suena a 'más volumen'.")]
    [SerializeField] [Range(0f, 12f)] private float bassMaxBoostDb = 8f;

    [Tooltip("Curva del slider: 1 = lineal, >1 = el realce crece más hacia el final " +
             "(los primeros tramos cambian poco, el final se nota más).")]
    [SerializeField] [Range(1f, 3f)] private float bassCurve = 1.4f;

    [Header("Bass boost - compensación de volumen")]
    [Tooltip("Parámetro expuesto (en dB) del Attenuation de un grupo (p. ej. SFX, DESPUÉS de la " +
             "mezcla de canales) que baja el volumen general a medida que sube el bass, para que el " +
             "slider cambie el timbre y no el volumen. Dejar vacío para desactivar.")]
    [SerializeField] private string bassCompensationParam = "BassCompensation";

    [Tooltip("Cuántos dB se baja el volumen general con el bass al máximo.")]
    [SerializeField] [Range(0f, 8f)] private float bassCompensationMaxDb = 3f;

    [Tooltip("Cantidad de bass (0-1) con la que arranca la app. Se aplica al AudioMixer " +
             "en Awake, pisando el valor que haya quedado guardado en el parámetro " +
             "expuesto (el Editor conserva el último valor puesto por script), y el " +
             "slider de Bass se posiciona con este mismo valor — así audio y slider " +
             "siempre parten sincronizados.")]
    [SerializeField] [Range(0f, 1f)] private float initialBassAmount01 = 0f;

    public float CurrentBassAmount01 { get; private set; }
    private bool restoringSettings;

    /// <summary>Se dispara cada vez que cambia el bass, para que los sliders se mantengan sincronizados.</summary>
    public event System.Action<float> OnBassAmountChanged;

    [Header("Bancos (para precarga)")]
    [SerializeField] private List<SoundBankSO> allBanks;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildVoicePool();
        PreloadAllClips();

        // Valores guardados de la sesión anterior; si no hay, los del Inspector.
        // Mientras se restauran no se vuelve a escribir el archivo (los valores por defecto
        // del Inspector no deben quedar "congelados" como si la persona los hubiera elegido).
        restoringSettings = true;
        bool hasSavedMaster = AppSettings.TryGetMasterVolume(out float savedMaster) && savedMaster >= minRestoredMasterVolume01;
        float startMaster = hasSavedMaster ? savedMaster : initialVolume01;
        bool hasSavedBass = AppSettings.TryGetBassAmount(out float savedBass);
        float startBass = hasSavedBass ? savedBass : initialBassAmount01;
        Debug.Log($"[AudioManager] Master inicial={startMaster:0.00} ({(hasSavedMaster ? "guardado" : "Inspector")}), " +
                  $"Bass inicial={startBass:0.00} ({(hasSavedBass ? "guardado" : "Inspector")})");
        SetMasterVolume(startMaster);
        SetBassBoostAmount(startBass);
        restoringSettings = false;

        // Unity puede ignorar AudioMixer.SetFloat hecho en Awake en algunos dispositivos
        // (el snapshot del mixer se aplica después). Se vuelve a aplicar unos frames más tarde.
        StartCoroutine(ReapplyMixerValues());
    }

    private System.Collections.IEnumerator ReapplyMixerValues()
    {
        for (int i = 0; i < 3; i++)
        {
            yield return null;
            bool prev = restoringSettings;
            restoringSettings = true;   // reaplicar no debe contar como cambio del usuario
            SetMasterVolume(CurrentVolume01);
            SetBassBoostAmount(CurrentBassAmount01);
            restoringSettings = prev;
        }
    }

    private void BuildVoicePool()
    {
        voicePool = new List<AudioSource>(voicePoolSize);
        for (int i = 0; i < voicePoolSize; i++)
        {
            GameObject voiceGO = new GameObject($"Voice_{i}");
            voiceGO.transform.SetParent(transform);
            AudioSource src = voiceGO.AddComponent<AudioSource>();
            src.playOnAwake = false;
            voicePool.Add(src);
        }
    }

    private void PreloadAllClips()
    {
        if (allBanks == null) return;
        foreach (var bank in allBanks)
        {
            if (bank == null) continue;
            for (int i = 0; i < bank.PadCount; i++)
            {
                PadSoundData pad = bank.GetPad(i);
                if (pad != null && pad.clip != null)
                {
                    pad.clip.LoadAudioData();
                }
            }
        }
    }

    private AudioSource GetFreeVoice()
    {
        foreach (var voice in voicePool)
        {
            if (!voice.isPlaying) return voice;
        }
        // Si todas están ocupadas, reusa la más antigua (voicePool[0]) en vez de fallar.
        return voicePool[0];
    }

    /// <summary>Reproduce un sonido fuera del ruteo por pad (ej. SFX de UI). Rutea a SFX.</summary>
    public AudioSource PlaySound(AudioClip clip)
    {
        if (clip == null) return null;
        AudioSource voice = GetFreeVoice();
        voice.clip = clip;
        voice.outputAudioMixerGroup = sfxMixerGroup;
        voice.Play();
        return voice;
    }

    /// <summary>Reproduce el sonido de un pad, ruteado al canal del Mixer según su slot (0-7).</summary>
    public AudioSource PlaySound(AudioClip clip, int slotIndex)
    {
        if (clip == null) return null;
        AudioSource voice = GetFreeVoice();
        voice.clip = clip;
        voice.outputAudioMixerGroup = GetChannelGroup(slotIndex);
        voice.Play();
        return voice;
    }

    private AudioMixerGroup GetChannelGroup(int slotIndex)
    {
        if (slotIndex >= 0 && slotIndex < channelGroups.Length && channelGroups[slotIndex] != null)
        {
            return channelGroups[slotIndex];
        }
        Debug.LogWarning($"AudioManager: no hay AudioMixerGroup asignado para el canal {slotIndex}, usando SFX como respaldo.");
        return sfxMixerGroup;
    }

    public void SetMasterVolume(float value01)
    {
        CurrentVolume01 = Mathf.Clamp01(value01);
        if (!restoringSettings) AppSettings.SetMasterVolume(CurrentVolume01);
        float db = IsMuted ? mutedDb : LinearToDecibel(CurrentVolume01);
        masterMixer.SetFloat(masterVolumeParam, db);
        OnMasterVolumeChanged?.Invoke(CurrentVolume01);
    }

    public void SetBassBoostAmount(float value01)
    {
        CurrentBassAmount01 = Mathf.Clamp01(value01);
        if (!restoringSettings) AppSettings.SetBassAmount(CurrentBassAmount01);

        // Curva: tramo inicial suave, final más marcado. Con 0 no hay realce (0 dB / x1).
        float shaped = Mathf.Pow(CurrentBassAmount01, bassCurve);
        float boostDb = shaped * bassMaxBoostDb;

        float paramValue = bassParamKind == BassParamKind.ParamEqLinearGain
            ? Mathf.Clamp(Mathf.Pow(10f, boostDb / 20f), 0.05f, 3f)   // dB -> multiplicador del ParamEQ
            : boostDb;
        masterMixer.SetFloat(bassGainParam, paramValue);

        // Compensación: al subir graves sube la energía total; se baja un poco el volumen general.
        if (!string.IsNullOrEmpty(bassCompensationParam))
        {
            float compDb = -shaped * bassCompensationMaxDb;
            masterMixer.SetFloat(bassCompensationParam, compDb);
        }

        OnBassAmountChanged?.Invoke(CurrentBassAmount01);
    }

    public void SetBassBoost(bool enabled) => SetBassBoostAmount(enabled ? 1f : 0f);
    public void ToggleBassBoost() => SetBassBoost(CurrentBassAmount01 < 0.5f);

    private static float LinearToDecibel(float linear01)
    {
        float clamped = Mathf.Clamp(linear01, 0.0001f, 1f);
        return Mathf.Log10(clamped) * 20f;
    }
}
