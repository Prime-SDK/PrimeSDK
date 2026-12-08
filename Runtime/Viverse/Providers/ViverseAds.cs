using System;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;
using UnityEngine;
using ViverseAdSDK;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViverseAds : CommonAds {
        private readonly ViverseContext context;
        private bool ready;
        private float lastMidroll = float.NegativeInfinity;
        private Request active;
        private readonly System.Collections.Generic.HashSet<string> finishedIds = new();
        private sealed class Request {
            public string Id;
            public FullscreenAdFormat Format;
            public Action Open;
            public Action<bool> Close;
            public bool Opened;
            public bool Rewarded;
            public bool Finished;
            public bool Granted;
        }

        [UnityEngine.Scripting.Preserve]
        public ViverseAds(PreferencesReader preferences, IEventAggregator events) : base(events) {
            context = ViverseContext.Get(preferences);
            context.AdClient.OnInitialized += () => ready = true;
            context.AdClient.OnInitializeFailed += _ => ready = false;
            context.Fullscreen.OnBreakStart += OnStart;
            context.Fullscreen.OnBreakEnd += OnEnd;
            context.Fullscreen.OnRewardGranted += OnReward;
            context.Fullscreen.OnError += OnError;
            Initialize();
        }
        private async void Initialize() { ready = await context.AdsReady || context.AdClient.IsInitialized; SetInitialized(); }
        public override bool IsInterstitialAvailable => ready;
        public override bool IsRewardedAvailable => ready;
        public override bool IsInterstitialReady { get => ready && active == null && context.HasPlayed &&
            Time.realtimeSinceStartup - lastMidroll >= Mathf.Max(30, context.Settings.interstitialInterval); protected set { } }
        public override bool IsRewardedReady { get => ready && active == null; protected set { } }
        protected override void InvokeBannerImpl() { }
        protected override void RefreshBannerImpl() { }
        protected override void DisableBannerImpl() { }
        protected override void InvokeInterstitialImpl(InterstitialParameters parameters, Action open, Action<bool> close) {
            if (!IsInterstitialReady) { close(false); return; }
            lastMidroll = Time.realtimeSinceStartup;
            StartRequest(false, open, close);
        }
        protected override void InvokeRewardedImpl(RewardedParameters parameters, Action open, Action<bool> close) {
            if (!IsRewardedReady) { close(false); return; }
            StartRequest(true, open, close);
        }

        private async void StartRequest(bool rewarded, Action open, Action<bool> close) {
            bool video = (rewarded ? context.Settings.rewardedFormat : context.Settings.interstitialFormat) == ViverseAdFormat.Video;
            var request = new Request { Rewarded = rewarded, Open = open, Close = close,
                Format = rewarded ? (video ? FullscreenAdFormat.RewardVideo : FullscreenAdFormat.RewardOverlay)
                    : (video ? FullscreenAdFormat.Video : FullscreenAdFormat.Overlay) };
            active = request;
            try {
                Task<FullscreenAdHandle> task;
                if (rewarded) task = video ? context.Fullscreen.ShowRewardVideoAsync() : context.Fullscreen.ShowRewardOverlayAsync();
                else task = video ? context.Fullscreen.ShowVideoAsync() : context.Fullscreen.ShowOverlayAsync();
                var handle = await task;
                if (!request.Finished && request.Id == null) request.Id = handle.RequestId;
            }
            catch (Exception error) { Logger.CreateWarning("Viverse ad", error.Message); Finish(request, false); }
        }

        private bool Match(FullscreenAdHandle handle) {
            var request = active;
            if (finishedIds.Contains(handle.RequestId ?? "")) return false;
            if (request == null || request.Finished || request.Format != handle.Format) return false;
            if (request.Id == null) request.Id = handle.RequestId;
            return request.Id == handle.RequestId;
        }
        private void OnStart(FullscreenAdHandle handle) {
            if (!Match(handle) || active.Opened) return;
            active.Opened = true;
            eventAggregator?.Publish(this, new PauseSourceEvent("ViverseAds", true));
            if (active.Rewarded) IsRewardedVisible = true; else IsInterstitialVisible = true;
            try { active.Open?.Invoke(); } catch (Exception error) { Logger.CreateError("Viverse ad callback", error.Message); }
        }
        private void OnReward(FullscreenAdHandle handle, float amount, string type) {
            if (Match(handle) && active.Rewarded) active.Granted = true;
        }
        private void OnEnd(FullscreenAdHandle handle, bool skipped) {
            if (Match(handle)) Finish(active, active.Rewarded ? active.Granted : active.Opened && !skipped);
        }
        private void OnError(FullscreenAdHandle handle, string error) {
            if (!Match(handle)) return;
            Logger.CreateWarning("Viverse ad", error);
            Finish(active, active.Rewarded && active.Granted);
        }
        private void Finish(Request request, bool success) {
            if (request.Finished) return;
            request.Finished = true;
            if (request.Id != null) finishedIds.Add(request.Id);
            if (active == request) active = null;
            IsInterstitialVisible = IsRewardedVisible = false;
            try { request.Close?.Invoke(success || request.Rewarded && request.Granted); }
            catch (Exception error) { Logger.CreateError("Viverse ad callback", error.Message); }
            finally {
                eventAggregator?.Publish(this, new PauseSourceEvent(request.Rewarded ? "InvokeRewarded" : "InvokeInterstitial", false));
                eventAggregator?.Publish(this, new PauseSourceEvent("ViverseAds", false));
            }
        }
    }
}
