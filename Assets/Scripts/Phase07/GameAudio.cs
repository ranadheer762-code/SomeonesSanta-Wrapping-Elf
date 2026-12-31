using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.Phase07
{
    public enum GameSfx
    {
        UiClick,
        GiftDetected,
        WrapSuccess,
        WrapError,
        CactusPrepare,
        TrumpetHandle,
        CatReaction,
        Victory,
        GameOver
    }

    public enum MusicTrack
    {
        None,
        MainMenu,
        Gameplay
    }

    /// <summary>
    /// Centralised Phase 07 audio service: loads all clips from Resources/Audio,
    /// owns two cross-fading music players and one pooled one-shot SFX player,
    /// and applies persisted music / SFX volume and mute settings.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public const string MusicPrefKey = "phase07.musicVolume";
        public const string SfxPrefKey = "phase07.sfxVolume";
        public const string MutePrefKey = "phase07.muted";

        public static GameAudio Instance { get; private set; }

        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
        [SerializeField] private bool muted;

        private const float MusicFadeSeconds = 0.9f;
        private const float PauseDuckGain = 0.45f;

        private readonly Dictionary<GameSfx, AudioClip> clips = new Dictionary<GameSfx, AudioClip>();
        private readonly Dictionary<GameSfx, string> clipNames = new Dictionary<GameSfx, string>
        {
            { GameSfx.UiClick, "ui_click" },
            { GameSfx.GiftDetected, "gift_detected" },
            { GameSfx.WrapSuccess, "wrap_success" },
            { GameSfx.WrapError, "wrap_error" },
            { GameSfx.CactusPrepare, "cactus_prepare" },
            { GameSfx.TrumpetHandle, "trumpet_handle" },
            { GameSfx.CatReaction, "cat_reaction" },
            { GameSfx.Victory, "victory" },
            { GameSfx.GameOver, "game_over" }
        };

        private readonly Dictionary<GameSfx, float> cooldowns = new Dictionary<GameSfx, float>
        {
            { GameSfx.UiClick, 0.05f },
            { GameSfx.GiftDetected, 0.12f },
            { GameSfx.WrapSuccess, 0.10f },
            { GameSfx.WrapError, 0.15f },
            { GameSfx.CactusPrepare, 0.08f },
            { GameSfx.TrumpetHandle, 0.08f },
            { GameSfx.CatReaction, 0.20f },
            { GameSfx.Victory, 0.50f },
            { GameSfx.GameOver, 0.50f }
        };

        private readonly Dictionary<GameSfx, float> lastPlayed = new Dictionary<GameSfx, float>();
        private readonly Dictionary<GameSfx, int> playCounts = new Dictionary<GameSfx, int>();

        private AudioSource musicA;
        private AudioSource musicB;
        private AudioSource sfxSource;
        private AudioSource activeMusic;
        private AudioSource fadingOutMusic;
        private AudioClip menuMusicClip;
        private AudioClip gameplayMusicClip;
        private MusicTrack currentTrack = MusicTrack.None;
        private bool ducked;

        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;
        public bool Muted => muted;
        public float EffectiveMusicGain => muted ? 0f : musicVolume * musicVolume * (ducked ? PauseDuckGain : 1f);
        public float EffectiveSfxGain => muted ? 0f : sfxVolume * sfxVolume;
        public MusicTrack CurrentTrack => currentTrack;
        public bool IsMusicPlaying => activeMusic != null && activeMusic.isPlaying;
        public bool IsDucked => ducked;

        public event Action SettingsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            LoadSettings();
            LoadClips();
            BuildSources();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LoadSettings()
        {
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefKey, musicVolume));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxPrefKey, sfxVolume));
            muted = PlayerPrefs.GetInt(MutePrefKey, muted ? 1 : 0) == 1;
        }

        private void LoadClips()
        {
            clips.Clear();
            foreach (var kvp in clipNames)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/" + kvp.Value);
                if (clip != null) clips[kvp.Key] = clip;
                else Debug.LogWarning("[GameAudio] Missing audio clip: " + kvp.Value);
            }
            menuMusicClip = Resources.Load<AudioClip>("Audio/music_menu");
            gameplayMusicClip = Resources.Load<AudioClip>("Audio/music_gameplay");
            if (menuMusicClip == null) Debug.LogWarning("[GameAudio] Missing audio clip: music_menu");
            if (gameplayMusicClip == null) Debug.LogWarning("[GameAudio] Missing audio clip: music_gameplay");
        }

        private void BuildSources()
        {
            musicA = CreateSource("MusicA", true);
            musicB = CreateSource("MusicB", true);
            sfxSource = CreateSource("Sfx", false);
            sfxSource.volume = 1f;
            sfxSource.priority = 80;
        }

        private AudioSource CreateSource(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = 64;
            src.reverbZoneMix = 0f;
            return src;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = EffectiveMusicGain;
            float speed = 1f / MusicFadeSeconds;

            if (activeMusic != null)
                activeMusic.volume = Mathf.MoveTowards(activeMusic.volume, target, speed * dt * Mathf.Max(target, 0.25f));

            if (fadingOutMusic != null)
            {
                fadingOutMusic.volume = Mathf.MoveTowards(fadingOutMusic.volume, 0f, speed * dt);
                if (fadingOutMusic.volume <= 0.0001f)
                {
                    fadingOutMusic.Stop();
                    fadingOutMusic = null;
                }
            }
        }

        // ------------------------------------------------------------- music
        public void PlayMusic(MusicTrack track)
        {
            if (track == currentTrack && (track == MusicTrack.None || (activeMusic != null && activeMusic.isPlaying))) return;
            currentTrack = track;

            if (track == MusicTrack.None)
            {
                if (activeMusic != null)
                {
                    if (fadingOutMusic != null) { fadingOutMusic.Stop(); fadingOutMusic = null; }
                    fadingOutMusic = activeMusic;
                    activeMusic = null;
                }
                return;
            }

            AudioClip clip = track == MusicTrack.MainMenu ? menuMusicClip : gameplayMusicClip;
            if (clip == null)
            {
                Debug.LogWarning("[GameAudio] Cannot play music track " + track + ": clip missing");
                return;
            }

            // The other source becomes the outgoing track; it fades out in Update.
            if (fadingOutMusic != null) { fadingOutMusic.Stop(); }
            fadingOutMusic = activeMusic;
            activeMusic = (activeMusic == musicA) ? musicB : musicA;
            activeMusic.clip = clip;
            activeMusic.volume = 0f;
            activeMusic.time = 0f;
            activeMusic.Play();
        }

        public void StopMusic() => PlayMusic(MusicTrack.None);

        public void SetDucked(bool value) => ducked = value;

        // --------------------------------------------------------------- sfx
        public bool PlaySfx(GameSfx cue, float volumeScale = 1f)
        {
            if (!clips.TryGetValue(cue, out AudioClip clip) || clip == null) return false;

            float now = Time.unscaledTime;
            float cooldown = cooldowns.TryGetValue(cue, out float c) ? c : 0.05f;
            if (lastPlayed.TryGetValue(cue, out float last) && now - last < cooldown) return false;
            lastPlayed[cue] = now;
            playCounts[cue] = (playCounts.TryGetValue(cue, out int n) ? n : 0) + 1;

            float gain = EffectiveSfxGain * Mathf.Clamp01(volumeScale);
            if (gain > 0.0001f && sfxSource != null)
                sfxSource.PlayOneShot(clip, gain);
            return true;
        }

        public void PlayUiClick() => PlaySfx(GameSfx.UiClick, 0.9f);

        public int GetPlayCount(GameSfx cue) => playCounts.TryGetValue(cue, out int n) ? n : 0;

        public bool HasClip(GameSfx cue) => clips.ContainsKey(cue) && clips[cue] != null;

        // ---------------------------------------------------------- settings
        public void SetMusicVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(clamped, musicVolume)) return;
            musicVolume = clamped;
            PlayerPrefs.SetFloat(MusicPrefKey, musicVolume);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }

        public void SetSfxVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(clamped, sfxVolume)) return;
            sfxVolume = clamped;
            PlayerPrefs.SetFloat(SfxPrefKey, sfxVolume);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }

        public void SetMuted(bool value)
        {
            if (muted == value) return;
            muted = value;
            PlayerPrefs.SetInt(MutePrefKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }

        public void ReloadSavedSettings()
        {
            LoadSettings();
            SettingsChanged?.Invoke();
        }

        /// <summary>Returns a list of configuration problems; empty when every cue is resolved.</summary>
        public List<string> ValidateConfiguration()
        {
            var issues = new List<string>();
            foreach (var kvp in clipNames)
                if (!clips.ContainsKey(kvp.Key) || clips[kvp.Key] == null)
                    issues.Add("Missing SFX clip: " + kvp.Value);
            if (menuMusicClip == null) issues.Add("Missing music clip: music_menu");
            if (gameplayMusicClip == null) issues.Add("Missing music clip: music_gameplay");
            if (musicA == null || musicB == null) issues.Add("Music AudioSources not built");
            if (sfxSource == null) issues.Add("SFX AudioSource not built");
            if (musicA != null && !musicA.loop) issues.Add("MusicA is not looping");
            if (musicB != null && !musicB.loop) issues.Add("MusicB is not looping");
            if (musicA != null && musicA.playOnAwake) issues.Add("MusicA would play on awake");
            if (sfxSource != null && sfxSource.loop) issues.Add("SFX source loops unexpectedly");
            return issues;
        }

        public string DescribeState()
        {
            string track = activeMusic != null && activeMusic.clip != null ? activeMusic.clip.name : "none";
            string outgoing = fadingOutMusic != null && fadingOutMusic.clip != null ? fadingOutMusic.clip.name : "none";
            return $"track={currentTrack} active={track} outgoing={outgoing} playing={IsMusicPlaying} ducked={ducked} " +
                   $"music={musicVolume:F2} sfx={sfxVolume:F2} muted={muted} effMusic={EffectiveMusicGain:F3} effSfx={EffectiveSfxGain:F3}";
        }
    }
}
