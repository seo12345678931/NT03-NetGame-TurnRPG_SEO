using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class SceneBgmManager : MonoBehaviour
{
    public static SceneBgmManager Inst { get; private set; }

    [Serializable]
    private class SceneBgmEntry
    {
        public string sceneName = string.Empty;
        public List<AudioClip> bgmClips = new List<AudioClip>();
    }

    [Serializable]
    private class EncounterBgmEntry
    {
        public string sceneName = "GameScene";
        public EncounterBackgroundType encounterBackgroundType = EncounterBackgroundType.Ground1;
        public List<AudioClip> bgmClips = new List<AudioClip>();
    }

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioMixerGroup outputMixerGroup;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [SerializeField] private bool loop = true;

    [Header("Scene BGM")]
    [SerializeField] private List<SceneBgmEntry> sceneBgms = new List<SceneBgmEntry>();
    [SerializeField] private bool playOnStartScene = true;
    [SerializeField] private bool avoidRepeatSameClip = true;
    [SerializeField] private bool stopWhenSceneHasNoBgm = false;

    [Header("Encounter BGM")]
    [SerializeField] private List<EncounterBgmEntry> encounterBgms = new List<EncounterBgmEntry>();

    private AudioClip lastPlayedClip;

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(gameObject);
            return;
        }

        Inst = this;
        DontDestroyOnLoad(gameObject);
        EnsureAudioSource();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        if (playOnStartScene)
        {
            PlayForScene(SceneManager.GetActiveScene().name);
        }
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Inst == this)
        {
            Inst = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayForScene(scene.name);
    }

    public void PlayForScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            return;
        }

        AudioClip nextClip = GetRandomClip(sceneName);
        if (nextClip == null)
        {
            if (stopWhenSceneHasNoBgm && audioSource != null)
            {
                audioSource.Stop();
                audioSource.clip = null;
            }

            return;
        }

        EnsureAudioSource();

        if (audioSource.clip == nextClip && audioSource.isPlaying)
        {
            return;
        }

        // 씬 전환 시 해당 씬 목록에서 고른 BGM으로 교체한다.
        audioSource.clip = nextClip;
        audioSource.loop = loop;
        audioSource.volume = volume;
        audioSource.outputAudioMixerGroup = outputMixerGroup;
        audioSource.Play();

        lastPlayedClip = nextClip;
    }

    public void Stop()
    {
        if (audioSource == null)
        {
            return;
        }

        audioSource.Stop();
        audioSource.clip = null;
    }

    private void EnsureAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.loop = loop;
        audioSource.volume = volume;
        audioSource.outputAudioMixerGroup = outputMixerGroup;
    }

    private AudioClip GetRandomClip(string sceneName)
    {
        List<AudioClip> clips = FindClipsForCurrentEncounter(sceneName);
        if (clips == null || clips.Count == 0)
        {
            clips = FindClipsForScene(sceneName);
        }

        if (clips == null || clips.Count == 0)
        {
            return null;
        }

        List<AudioClip> validClips = new List<AudioClip>();
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] != null)
            {
                validClips.Add(clips[i]);
            }
        }

        if (validClips.Count == 0)
        {
            return null;
        }

        if (avoidRepeatSameClip && validClips.Count > 1)
        {
            validClips.Remove(lastPlayedClip);
        }

        return validClips[UnityEngine.Random.Range(0, validClips.Count)];
    }

    private List<AudioClip> FindClipsForCurrentEncounter(string sceneName)
    {
        if (GameRuntime.Inst == null || !GameRuntime.Inst.hasActiveEncounter)
        {
            return null;
        }

        EncounterBackgroundType currentType = GameRuntime.Inst.encounterBackgroundType;
        for (int i = 0; i < encounterBgms.Count; i++)
        {
            EncounterBgmEntry entry = encounterBgms[i];
            if (entry == null)
            {
                continue;
            }

            bool isSameScene = string.Equals(entry.sceneName, sceneName, StringComparison.Ordinal);
            bool isSameEncounterType = entry.encounterBackgroundType == currentType;
            if (isSameScene && isSameEncounterType)
            {
                // 보스/이벤트/필드 전투처럼 같은 씬 안에서 갈리는 BGM을 우선 적용한다.
                return entry.bgmClips;
            }
        }

        return null;
    }

    private List<AudioClip> FindClipsForScene(string sceneName)
    {
        for (int i = 0; i < sceneBgms.Count; i++)
        {
            SceneBgmEntry entry = sceneBgms[i];
            if (entry != null && string.Equals(entry.sceneName, sceneName, StringComparison.Ordinal))
            {
                return entry.bgmClips;
            }
        }

        return null;
    }
}
