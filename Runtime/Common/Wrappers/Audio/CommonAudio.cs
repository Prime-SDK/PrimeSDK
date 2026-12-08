using System;

namespace PrimeGames.SDK.Common {

    [Wrapper]
    public abstract partial class CommonAudio : IAudio, IEventListener<PauseChangeEvent> {

        public static event Action<float, bool> UserAudioStateChanged;
        public static float UserVolume { get; private set; } = 1f;
        public static bool UserPause { get; private set; }
        private static bool platformMuted;
        private static event Action PlatformMuteChanged;
        public static void SetPlatformMuted(bool muted) {
            if (platformMuted == muted) return;
            platformMuted = muted;
            PlatformMuteChanged?.Invoke();
        }
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlatformMute() { platformMuted = false; PlatformMuteChanged = null; }
        private void ApplyPlatformMute() {
            try {
                SetVolumeImpl(isPaused || platformMuted ? PausedVolume : bufferVolume);
                SetPauseImpl(isPaused || platformMuted || bufferPause);
            }
            catch (Exception error) { Logger.CreateError(this, nameof(ApplyPlatformMute), error); }
        }
        private void NotifyUserState() {
            UserVolume = bufferVolume;
            UserPause = bufferPause;
            UserAudioStateChanged?.Invoke(bufferVolume, bufferPause);
        }

        protected readonly IEventAggregator eventAggregator;

        private bool isPaused = false;
        private float bufferVolume;
        private bool bufferPause;

        public CommonAudio(IEventAggregator eventAggregator) {
            this.eventAggregator = eventAggregator;
            eventAggregator.Subscribe<PauseChangeEvent>(this);
            try {
                bufferVolume = GetVolumeImpl();
                bufferPause = GetPauseImpl();
                NotifyUserState();
                PlatformMuteChanged += ApplyPlatformMute;
                if (platformMuted) ApplyPlatformMute();
            }
            catch (Exception exception) {
                Logger.CreateError(this, exception);
            }
        }

        protected virtual bool HandlePauseEvents { get; set; } = true;
        protected virtual float PausedVolume { get; } = 0.0f;

        protected abstract float GetVolumeImpl();
        protected abstract void SetVolumeImpl(float volume);

        protected abstract bool GetPauseImpl();
        protected abstract void SetPauseImpl(bool pause);

        public float Volume {
            get {
                return GetVolumeImpl();
            }
            set {
                bufferVolume = value;
                try {
                    SetVolumeImpl(isPaused || platformMuted ? PausedVolume : bufferVolume);
                    NotifyUserState();
                }
                catch (Exception exception) {
                    Logger.CreateError(this, nameof(Volume), exception);
                }
            }
        }

        public bool Pause {
            get {
                return GetPauseImpl();
            }
            set {
                bufferPause = value;
                try {
                    SetPauseImpl(isPaused || platformMuted || bufferPause);
                    NotifyUserState();
                }
                catch (Exception exception) {
                    Logger.CreateError(this, nameof(Pause), exception);
                }
            }
        }

        public void OnEvent(PauseChangeEvent eventData) {
            if (HandlePauseEvents) {
                isPaused = eventData.IsPaused;
                try {
                    SetVolumeImpl(isPaused || platformMuted ? PausedVolume : bufferVolume);
                    SetPauseImpl(isPaused || platformMuted || bufferPause);
                }
                catch (Exception exception) {
                    Logger.CreateError(this, nameof(OnEvent), exception);
                }
            }
        }

    }

}
