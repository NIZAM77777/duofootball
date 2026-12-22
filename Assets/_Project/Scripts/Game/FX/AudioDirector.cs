using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Owns all game audio: one-shots, the crowd (bed, chants, roars), jingles and the music playlist. Lives across
    /// scenes. Sounds come from the content pack once it has loaded; until then (the first seconds of a first
    /// visit) the small synthesised stand-ins play, so the game is never silent.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        private enum Mode { None, Menu, Match }

        private static readonly string[] Playlist = { "music_menu", "music_stadium", "music_street" };
        private static readonly string[] Chants = { "chant_1", "chant_2", "chant_3", "chant_claps" };
        private const float MusicVolume = 0.42f;

        private AudioSource _sfx, _crowd, _music, _chant, _stinger;
        private AudioClip _kick, _pass, _post, _net, _whistle, _whistleLong, _roar, _click, _tackle, _slide, _skill, _save;
        private float _crowdTarget = 0.35f;
        private Mode _mode;
        private int _track = -1;
        private bool _packMusic, _packCrowd;
        private float _nextChant, _musicFade = 1f, _musicCheck;
        private int _lastChant = -1;

        public static AudioDirector Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioDirector>();
            Instance.Build();
            return Instance;
        }

        private AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        private void Build()
        {
            _sfx = Source(false);
            _crowd = Source(true);
            _music = Source(false);
            _chant = Source(false);
            _stinger = Source(false);

            _kick = SynthAudio.Kick(1f, 0.16f, "kick");
            _pass = SynthAudio.Kick(1.5f, 0.1f, "pass");
            _post = SynthAudio.Post();
            _net = SynthAudio.Net();
            _whistle = SynthAudio.Whistle(1);
            _whistleLong = SynthAudio.Whistle(3, 0.38f);
            _roar = SynthAudio.Roar();
            _click = SynthAudio.Click();
            _tackle = SynthAudio.Tackle();
            _slide = SynthAudio.Slide();
            _skill = SynthAudio.Skill();
            _save = SynthAudio.Save();
            _crowd.clip = SynthAudio.CrowdLoop();
            ApplySettings();
            if (ContentPack.Ready) OnPack();
            else ContentPack.Loaded += OnPack;
        }

        private void OnDestroy() => ContentPack.Loaded -= OnPack;

        /// <summary>The real recordings have arrived: swap them in without a jolt.</summary>
        private void OnPack()
        {
            var bed = ContentPack.Clip("crowd_bed");
            if (bed != null)
            {
                bool playing = _crowd.isPlaying;
                _crowd.clip = bed;
                _packCrowd = true;
                if (playing) _crowd.Play();
            }
            _packMusic = ContentPack.Clip(Playlist[0]) != null;
            if (_packMusic && _mode == Mode.Menu) NextTrack();
        }

        public void ApplySettings()
        {
            float sfx = GameSettings.Sound ? 1f : 0f;
            _sfx.volume = sfx;
            _crowd.mute = !GameSettings.Sound;
            _chant.mute = !GameSettings.Sound;
            _stinger.mute = !GameSettings.Sound;
            _music.mute = !GameSettings.Music;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float bedGain = _packCrowd ? 1.35f : 1f; // the recording is mixed quieter than the synth loop
            _crowd.volume = Mathf.MoveTowards(_crowd.volume, Mathf.Clamp01(_crowdTarget * bedGain), dt * 0.6f);
            _crowdTarget = Mathf.MoveTowards(_crowdTarget, _mode == Mode.Menu ? 0.1f : 0.3f, dt * 0.08f);

            if (_mode == Mode.Menu)
            {
                _musicFade = Mathf.MoveTowards(_musicFade, 1f, dt * 0.8f);
                _music.volume = MusicVolume * _musicFade;
                // Next song when one ends (not while the page is hidden or the game paused).
                if (_packMusic && !_music.isPlaying && !AudioListener.pause && Application.isFocused)
                {
                    _musicCheck += dt;
                    if (_musicCheck > 0.6f) NextTrack();
                }
                else _musicCheck = 0f;
            }
            else if (_music.isPlaying)
            {
                _musicFade = Mathf.MoveTowards(_musicFade, 0f, dt * 1.2f);
                _music.volume = MusicVolume * _musicFade;
                if (_musicFade <= 0f) _music.Stop();
            }

            if (_mode == Mode.Match && ContentPack.Ready && !AudioListener.pause && Time.timeScale > 0f)
            {
                _nextChant -= dt;
                if (_nextChant <= 0f && !_chant.isPlaying)
                {
                    int pick = Random.Range(0, Chants.Length);
                    if (pick == _lastChant) pick = (pick + 1) % Chants.Length;
                    _lastChant = pick;
                    var clip = ContentPack.Clip(Chants[pick]);
                    if (clip != null)
                    {
                        _chant.clip = clip;
                        _chant.volume = Random.Range(0.3f, 0.5f);
                        _chant.Play();
                    }
                    _nextChant = Random.Range(22f, 40f);
                }
            }
        }

        private void NextTrack()
        {
            _track = (_track + 1) % Playlist.Length;
            var clip = ContentPack.Clip(Playlist[_track]);
            if (clip == null) return;
            _music.Stop();
            _music.clip = clip;
            _music.loop = false;
            _musicFade = 0f;
            _music.volume = 0f;
            _music.Play();
            _musicCheck = 0f;
        }

        public void StartMatchAmbience()
        {
            _mode = Mode.Match;
            if (!_crowd.isPlaying) _crowd.Play();
            _crowd.pitch = 1f;
            _crowdTarget = 0.35f;
            _nextChant = Random.Range(7f, 14f);
            _stinger.Stop();
        }

        public void StartMenuAmbience()
        {
            bool was = _mode == Mode.Menu;
            _mode = Mode.Menu;
            _chant.Stop();
            if (!_crowd.isPlaying) _crowd.Play();
            _crowdTarget = 0.1f;
            if (was && _music.isPlaying) return;
            if (_packMusic) { if (!_music.isPlaying) NextTrack(); }
            else
            {
                if (_music.clip == null) _music.clip = SynthAudio.MenuMusic(); // made on first use: not needed to start a match
                _music.loop = true;
                if (!_music.isPlaying) { _musicFade = 1f; _music.volume = MusicVolume; _music.Play(); }
            }
        }

        public void Excite(float level) => _crowdTarget = Mathf.Max(_crowdTarget, Mathf.Lerp(0.3f, 0.9f, level));

        private void One(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (c == null || !GameSettings.Sound) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(c, vol);
        }

        /// <summary>A pack sound if it is here, otherwise the stand-in.</summary>
        private static AudioClip Pick(string packName, AudioClip standIn) => ContentPack.Clip(packName) ?? standIn;

        /// <summary>Crowd reactions and jingles: unpitched, on their own channel so they never cut each other off.</summary>
        private void Big(string packName, float vol, AudioClip standIn = null)
        {
            var c = Pick(packName, standIn);
            if (c == null || !GameSettings.Sound) return;
            _stinger.PlayOneShot(c, vol);
        }

        public void PlayKick(float power) => One(Pick(power > 0.55f ? "kick_hard" : "kick_soft", _kick), Mathf.Lerp(0.5f, 1f, power), Random.Range(0.92f, 1.08f));
        public void PlayPass() => One(Pick("kick_soft", _pass), 0.55f, Random.Range(1.05f, 1.2f));
        public void PlayPost() { One(Pick("post", _post), 0.9f); Big("ooh", 0.7f); }
        public void PlayNet() => One(Pick("net", _net), 0.8f);
        public void PlayWhistle() => One(Pick("whistle", _whistle), 0.6f);
        public void PlayFullTime() { One(Pick("whistle_full_time", _whistleLong), 0.7f); Big("applause", 0.7f); }
        public void PlayRoar() { Big(Random.value < 0.35f ? "roar_big" : "roar", 1f, _roar); Excite(1f); }
        /// <summary>Your side scored: a fanfare over the roar.</summary>
        public void PlayGoalJingle() => Big("jingle_goal", 0.55f);
        /// <summary>The result screen's sting: 1 won, 0 drew, -1 lost.</summary>
        public void PlayResult(int outcome) => Big(outcome > 0 ? "jingle_win" : outcome < 0 ? "jingle_lose" : "jingle_draw", 0.7f);
        public void PlayReward() => Big("jingle_reward", 0.6f);
        public void PlayKickoff() => Big("jingle_kickoff", 0.45f);
        public void PlayClick() => One(_click, 0.5f);
        public void PlaySlide() => One(_slide, 0.8f, Random.Range(0.92f, 1.08f));
        public void PlaySkill() => One(_skill, 0.7f, Random.Range(0.95f, 1.1f));
        public void PlaySave() { One(_save, 0.9f); Big("ooh", 0.8f); Excite(0.8f); }
        public void PlayTackle() => One(_tackle, 0.8f, Random.Range(0.9f, 1.1f));

        public void SetPaused(bool paused)
        {
            if (paused) { _crowd.Pause(); _chant.Pause(); }
            else { _crowd.UnPause(); _chant.UnPause(); }
        }
    }
}
