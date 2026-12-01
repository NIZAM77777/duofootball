using UnityEngine;

namespace MFR.Game
{
    /// <summary>Owns all game audio: one-shots, the crowd bed and the menu music. Lives across scenes.</summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        private AudioSource _sfx, _crowd, _music;
        private AudioClip _kick, _pass, _post, _net, _whistle, _whistleLong, _roar, _click, _tackle, _absorb, _duo;
        private AudioClip[] _link;
        private float _crowdTarget = 0.35f;

        public static AudioDirector Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioDirector>();
            Instance.Build();
            return Instance;
        }

        private void Build()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _crowd = gameObject.AddComponent<AudioSource>();
            _crowd.loop = true;
            _crowd.playOnAwake = false;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;

            _kick = SynthAudio.Kick(1f, 0.16f, "kick");
            _pass = SynthAudio.Kick(1.5f, 0.1f, "pass");
            _post = SynthAudio.Post();
            _net = SynthAudio.Net();
            _whistle = SynthAudio.Whistle(1);
            _whistleLong = SynthAudio.Whistle(3, 0.38f);
            _roar = SynthAudio.Roar();
            _click = SynthAudio.Click();
            _tackle = SynthAudio.Tackle();
            _link = new[] { SynthAudio.LinkChime(1), SynthAudio.LinkChime(2), SynthAudio.LinkChime(3) };
            _absorb = SynthAudio.LinkAbsorb();
            _duo = SynthAudio.DuoStrike();
            _crowd.clip = SynthAudio.CrowdLoop();
            _music.clip = SynthAudio.MenuMusic();
            ApplySettings();
        }

        public void ApplySettings()
        {
            float sfx = GameSettings.Sound ? 1f : 0f;
            _sfx.volume = sfx;
            _crowd.mute = !GameSettings.Sound;
            _music.mute = !GameSettings.Music;
        }

        private void Update()
        {
            _crowd.volume = Mathf.MoveTowards(_crowd.volume, _crowdTarget, Time.unscaledDeltaTime * 0.6f);
            _crowdTarget = Mathf.MoveTowards(_crowdTarget, 0.3f, Time.unscaledDeltaTime * 0.08f);
        }

        public void StartMatchAmbience()
        {
            _music.Stop();
            if (!_crowd.isPlaying) _crowd.Play();
            _crowd.pitch = 1f;
            _crowdTarget = 0.35f;
        }

        public void StartMenuAmbience()
        {
            if (!_music.isPlaying) { _music.volume = 0.5f; _music.Play(); }
            if (!_crowd.isPlaying) _crowd.Play();
            _crowdTarget = 0.12f;
        }

        public void Excite(float level) => _crowdTarget = Mathf.Max(_crowdTarget, Mathf.Lerp(0.3f, 0.9f, level));

        private void One(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (c == null || !GameSettings.Sound) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(c, vol);
        }

        public void PlayKick(float power) => One(_kick, Mathf.Lerp(0.5f, 1f, power), Random.Range(0.92f, 1.08f));
        public void PlayPass() => One(_pass, 0.6f, Random.Range(0.95f, 1.1f));
        public void PlayPost() => One(_post, 0.9f);
        public void PlayNet() => One(_net, 0.8f);
        public void PlayWhistle() => One(_whistle, 0.6f);
        public void PlayFullTime() => One(_whistleLong, 0.7f);
        public void PlayRoar() { One(_roar, 1f); Excite(1f); }
        public void PlayClick() => One(_click, 0.5f);
        public void PlayLinkCharge(int level) => One(_link[Mathf.Clamp(level, 1, 3) - 1], 0.8f);
        public void PlayLinkAbsorb() => One(_absorb, 0.9f);
        public void PlayDuoStrike() { One(_duo, 1f); Excite(1f); }
        public void PlayTackle() => One(_tackle, 0.8f, Random.Range(0.9f, 1.1f));

        public void SetPaused(bool paused)
        {
            if (paused) _crowd.Pause(); else _crowd.UnPause();
        }
    }
}
