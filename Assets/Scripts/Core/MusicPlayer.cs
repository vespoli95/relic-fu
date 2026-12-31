using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>Crossfades between title, lobby and battle music as the match changes.</summary>
    public class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer Instance { get; private set; }

        private AudioSource _titleSource;
        private AudioSource _lobbySource;
        private AudioSource _battleSource;
        private AudioClip _titleClip;

        private float _titleBlend = 1f; // 1 = title theme, 0 = the themes below
        private float _battleBlend; // 0 = lobby theme, 1 = battle theme
        private bool _wasInBattle;

        private AudioSource Loop(string name)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = Resources.Load<AudioClip>("Media/" + name);
            return source;
        }

        private void Awake()
        {
            Instance = this;
            _titleSource = Loop("title");
            _lobbySource = Loop("lobby");
            _battleSource = Loop("battle");
            _titleClip = _titleSource.clip;
            _titleSource.Play();
        }

        private void Update()
        {
            bool inBattle = MatchManager.Instance != null &&
                (MatchManager.Instance.State == MatchState.Countdown ||
                 MatchManager.Instance.State == MatchState.Playing ||
                 MatchManager.Instance.State == MatchState.RoundOver);

            if (inBattle && !_wasInBattle && _battleSource.clip != null)
            {
                _battleSource.time = 0f;
                if (!_battleSource.isPlaying) _battleSource.Play();
            }
            else if (!inBattle && _wasInBattle)
            {
                if (!_lobbySource.isPlaying) _lobbySource.Play();
            }
            _wasInBattle = inBattle;

            if (_titleBlend > 0f && MatchManager.Instance != null && MatchManager.Instance.State != MatchState.Title)
            {
                if (!inBattle && !_lobbySource.isPlaying) _lobbySource.Play();
                _titleBlend = Mathf.MoveTowards(_titleBlend, 0f, Time.unscaledDeltaTime / ConfigManager.Current.title.fadeSeconds);
            }

            float targetBlend = inBattle ? 1f : 0f;
            _battleBlend = Mathf.MoveTowards(_battleBlend, targetBlend, Time.unscaledDeltaTime * 1.15f);

            float baseGain = Mathf.Clamp01(PersonalSettings.Current.masterVolume * PersonalSettings.Current.musicVolume);

            // Quieter while paused, but not on the Settings screen, where people set the volume by ear.
            if (Time.timeScale <= 0.001f && !(MatchManager.Instance != null && MatchManager.Instance.IsTuningMenuOpen)) baseGain *= 0.55f;

            float titleGain = Mathf.Sin(_titleBlend * Mathf.PI * 0.5f) * baseGain;
            baseGain *= Mathf.Cos(_titleBlend * Mathf.PI * 0.5f);
            float lobbyGain = Mathf.Cos(_battleBlend * Mathf.PI * 0.5f) * baseGain;
            float battleGain = Mathf.Sin(_battleBlend * Mathf.PI * 0.5f) * baseGain;

            _titleSource.volume = titleGain;
            _lobbySource.volume = lobbyGain;
            _battleSource.volume = battleGain;

            if (_battleBlend <= 0.001f && _battleSource.isPlaying) _battleSource.Pause();
            if (_battleBlend >= 0.999f && _lobbySource.isPlaying) _lobbySource.Pause();
            if (_titleBlend <= 0f && _titleClip != null)
            {
                // The title never returns, so release its theme.
                _titleSource.Stop();
                _titleSource.clip = null;
                Resources.UnloadAsset(_titleClip);
                _titleClip = null;
            }
        }
    }
}
