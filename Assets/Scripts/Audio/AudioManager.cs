using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using WordsBlocks.Platform;

namespace WordsBlocks.Audio
{
    public enum Sfx
    {
        Shot,
        Clear,
        Word,
        Win,
        Lose,
        Click,
        Booster,
        HammerHit,
        ArrowWhoosh,
        CannonBoom,
    }

    /// <summary>Фоновая музыка + звуки. Состояние «без звука» сохраняется между запусками.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const string MutedKey = "WordsBlocks.Muted";
        private const float MusicVolume = 0.45f;

        private AudioSource _music;
        private AudioSource _sfx;
        private AudioClip[] _clips;
        private Task<float[]> _musicTask;
        private bool _musicStarted;

        public static AudioManager Instance { get; private set; }

        public bool Muted { get; private set; }

        public event Action<bool> MutedChanged;

        public static AudioManager Create(Transform parent)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            return go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            Instance = this;
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();

            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = MusicVolume;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;


            _clips = new AudioClip[Enum.GetValues(typeof(Sfx)).Length];
            _clips[(int)Sfx.Shot] = Clip("shot", Synth.Blip(420f, 820f, 0.09f, 0.35f));
            _clips[(int)Sfx.Click] = Clip("click", Synth.Blip(700f, 900f, 0.05f, 0.25f));
            _clips[(int)Sfx.Booster] = Clip("booster", Synth.Blip(520f, 140f, 0.22f, 0.45f));
            _clips[(int)Sfx.HammerHit] = Clip("hammer", Synth.Noise(0.18f, 0.9f, 0.25f, 0.05f, 0.02f, 110f, 3));
            _clips[(int)Sfx.ArrowWhoosh] = Clip("arrow", Synth.Noise(0.45f, 0.5f, 0.05f, 0.45f, 0.6f, 0f, 5));
            _clips[(int)Sfx.CannonBoom] = Clip("cannon", Synth.Noise(0.55f, 1f, 0.35f, 0.02f, 0.01f, 70f, 7));
            _clips[(int)Sfx.Clear] = Clip("clear", Synth.Notes(new[] { 76, 83 }, 0.07f, 0.25f, 0.25f));
            _clips[(int)Sfx.Word] = Clip("word", Synth.Notes(new[] { 72, 76, 79, 84 }, 0.08f, 0.35f, 0.22f));
            _clips[(int)Sfx.Win] = Clip("win", Synth.Notes(new[] { 72, 76, 79, 84, 88, 91 }, 0.1f, 0.5f, 0.22f));
            _clips[(int)Sfx.Lose] = Clip("lose", Synth.Notes(new[] { 67, 63, 60 }, 0.18f, 0.5f, 0.22f));
        }

        /// <summary>
        /// Сгенерировать и запустить музыку. Вызывается, когда игра уже на экране (после загрузки),
        /// чтобы генерация не замедляла запуск. В WebGL потоков нет — генерация мелкими порциями по кадрам.
        /// </summary>
        public void StartMusic()
        {
            if (_musicStarted) return;
            _musicStarted = true;
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                StartCoroutine(GenerateMusicOverFrames());
            else
                _musicTask = Task.Run(() => Synth.Music());
        }

        /// <summary>Загрузить настройки звука (после инициализации площадки — сохранения могут быть в облаке).</summary>
        public void LoadSettings()
        {
            Muted = GamePlatform.Current.GetInt(MutedKey, 0) == 1;
            ApplyMute();
            MutedChanged?.Invoke(Muted);
        }

        private IEnumerator GenerateMusicOverFrames()
        {
            yield return null; // дать отрисоваться первому кадру
            foreach (var step in Synth.MusicSteps())
            {
                if (step != null) StartMusic(step);
                yield return null;
            }
        }

        private void StartMusic(float[] data)
        {
            _music.clip = Clip("music", data);
            _music.Play();
        }

        private void Update()
        {
            if (_musicTask == null || !_musicTask.IsCompleted) return;
            if (_musicTask.Status == TaskStatus.RanToCompletion)
            {
                StartMusic(_musicTask.Result);
            }
            else
            {
                Debug.LogException(_musicTask.Exception);
            }
            _musicTask = null;
        }

        public void Play(Sfx sfx, float volume = 1f) => _sfx.PlayOneShot(_clips[(int)sfx], volume);

        public void ToggleMute()
        {
            Muted = !Muted;
            GamePlatform.Current.SetInt(MutedKey, Muted ? 1 : 0);
            ApplyMute();
            MutedChanged?.Invoke(Muted);
        }

        private void ApplyMute()
        {
            _music.mute = Muted;
            _sfx.mute = Muted;
        }

        private static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Synth.SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
