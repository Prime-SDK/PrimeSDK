mergeInto(LibraryManager.library, {
    primeSDK_youtube_isActive: function () {
        return !!(window.__primeYouTube && (window.__primeYouTube.active || window.__primeYouTube.expected));
    },
    primeSDK_youtube_attach__deps: ['emscripten_pause_main_loop', 'emscripten_resume_main_loop'],
    primeSDK_youtube_attach: function (audioPtr, pausePtr) {
        var state = window.__primeYouTube;
        if (!state) return;
        state.bindEngine({
            audio: function (muted) { Module.invokeMonoPCallback(-1, audioPtr, muted ? 1 : 0); },
            pauseState: function (paused) { Module.invokeMonoPCallback(-1, pausePtr, paused ? 1 : 0); },
            pause: function () { _emscripten_pause_main_loop(); },
            resume: function () { _emscripten_resume_main_loop(); }
        });
    },
    primeSDK_youtube_reloadData: function (sender, completePtr) {
        var wrapper = Module.primeSDK && Module.primeSDK.wrapper;
        if (!wrapper || !wrapper.reloadData) { Module.invokeMonoPCallback(sender, completePtr, 0); return; }
        wrapper.reloadData().then(function () { Module.invokeMonoPCallback(sender, completePtr, wrapper.data.readSucceeded ? 1 : 0); },
            function () { Module.invokeMonoPCallback(sender, completePtr, 0); });
    },
    primeSDK_youtube_openContent: function (idPtr, playable) {
        var wrapper = Module.primeSDK && Module.primeSDK.wrapper;
        if (!wrapper || !wrapper.openVideo) return;
        var promise = playable ? wrapper.openPlayable(UTF8ToString(idPtr)) : wrapper.openVideo(UTF8ToString(idPtr));
        promise.catch(function (error) { wrapper.context.report('open content', error, true); });
    },
    primeSDK_data_isAvailable: function () {
        if (!window.__primeYouTube || !(window.__primeYouTube.active || window.__primeYouTube.expected)) return true;
        return !!(Module.primeSDK && Module.primeSDK.data && Module.primeSDK.data.readSucceeded !== false);
    },
    primeSDK_youtube_health: function (warning) {
        var wrapper = Module.primeSDK && Module.primeSDK.wrapper;
        if (wrapper && wrapper.context && wrapper.context.health) wrapper.context.health(!!warning);
    }
});
