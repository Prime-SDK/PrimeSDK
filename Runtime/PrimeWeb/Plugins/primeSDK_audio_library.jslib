mergeInto(LibraryManager.library, {
    primeSDK_audio_notifyMuted: function (muted) {
        try {
            if (Module.primeSDK && Module.primeSDK.wrapper && Module.primeSDK.wrapper.notifyAudioMuted) {
                Module.primeSDK.wrapper.notifyAudioMuted(!!muted);
            }
        } catch (error) { console.error('PrimeSDK audio sync failed:', error); }
    }
});
