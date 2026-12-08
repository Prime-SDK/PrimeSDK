mergeInto(LibraryManager.library, {
    ViverseAdSDK_Initialize: function (appId, gameObjectName, callbackMethodName, sdkUrl) {
        var appIdStr = UTF8ToString(appId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var url = sdkUrl ? UTF8ToString(sdkUrl).trim() : '';
        if (!url) url = 'https://www.viverse.com/static-assets/viverse-ad-sdk/0.0.6/viverse-ad-sdk.umd.js';
        var settled = false;
        var script = null;
        var timer;
        function finish(eventName, data) {
            if (settled) return;
            settled = true;
            clearTimeout(timer);
            if (eventName === 'onInitializeError' && script && script.parentNode) script.parentNode.removeChild(script);
            if (typeof SendMessage === 'function') SendMessage(goName, cbMethod, JSON.stringify({ eventName: eventName, data: data || null }));
        }
        function initialize() {
            if (settled) return;
            if (!window.ViverseAdSDK || typeof window.ViverseAdSDK.init !== 'function') {
                finish('onInitializeError', 'Loaded URL did not expose ViverseAdSDK.init; verify that it serves JavaScript, not HTML: ' + url);
                return;
            }
            Promise.resolve().then(function () { return window.ViverseAdSDK.init({ appId: appIdStr }); })
                .then(function () { finish('onInitializeSuccess', null); })
                .catch(function (error) { finish('onInitializeError', error && error.message ? error.message : String(error)); });
        }
        timer = setTimeout(function () { finish('onInitializeError', 'VIVERSE Ad SDK initialization timed out: ' + url); }, 12000);
        if (window.ViverseAdSDK) { initialize(); return; }
        if (url.indexOf('https://') !== 0) { finish('onInitializeError', 'VIVERSE Ads SDK URL must use HTTPS'); return; }
        script = document.createElement('script');
        script.src = url;
        script.async = true;
        script.onload = initialize;
        script.onerror = function () {
            finish('onInitializeError', 'Failed to load VIVERSE Ad SDK: ' + url + '. Check the Network response and Content Security Policy; the SDK script must be publicly accessible.');
        };
        try { document.body.appendChild(script); }
        catch (error) { finish('onInitializeError', error && error.message ? error.message : String(error)); }
    },
    ViverseAdSDK_ShowBanner: function (bannerId, width, height, anchor, marginPx, zIndex, gameObjectName, callbackMethodName) {
        var _bannerInstances = window._viverseAdSDKBanners || (window._viverseAdSDKBanners = {});
        var bannerIdStr = UTF8ToString(bannerId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var w = width;
        var h = height;
        var anchorVal = anchor;
        var margin = marginPx;
        var zIndexVal = zIndex;
        function sendBannerCallback(eventName, dataObj) {
            var data = dataObj ? JSON.stringify(dataObj) : null;
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for banner callback:', payload);
            }
        }
        function anchorToCss(av, m) {
            var mp = m + 'px';
            switch (av) {
                case 0:
                    return { top: mp, left: mp };
                case 1:
                    return { top: mp, left: '50%', transform: 'translateX(-50%)' };
                case 2:
                    return { top: mp, right: mp };
                case 3:
                    return { top: '50%', left: mp, transform: 'translateY(-50%)' };
                case 4:
                    return { top: '50%', left: '50%', transform: 'translate(-50%,-50%)' };
                case 5:
                    return { top: '50%', right: mp, transform: 'translateY(-50%)' };
                case 6:
                    return { bottom: mp, left: mp };
                case 7:
                    return { bottom: mp, left: '50%', transform: 'translateX(-50%)' };
                case 8:
                    return { bottom: mp, right: mp };
                default:
                    return { bottom: mp, left: '50%', transform: 'translateX(-50%)' };
            }
        }
        if (!window.ViverseAdSDK) {
            sendBannerCallback('onBannerError', {
                bannerId: bannerIdStr,
                errorMessage: 'window.ViverseAdSDK is not available. Ensure InitAsync completed before ShowBannerAsync.',
            });
            return;
        }
        var containerId = 'viverse-ad-banner-' + bannerIdStr;
        var container = document.createElement('div');
        container.id = containerId;
        container.style.position = 'fixed';
        container.style.width = w + 'px';
        container.style.height = h + 'px';
        container.style.zIndex = String(zIndexVal);
        container.style.pointerEvents = 'auto';
        container.style.overflow = 'hidden';
        var cssRules = anchorToCss(anchorVal, margin);
        for (var prop in cssRules) {
            if (Object.prototype.hasOwnProperty.call(cssRules, prop)) {
                container.style[prop] = cssRules[prop];
            }
        }
        document.body.appendChild(container);
        var bannerAd;
        try {
            bannerAd = window.ViverseAdSDK.showBanner(containerId, {
                size: [w, h],
                onAdReady: function () {
                    console.log('[ViverseAdSDK] Banner ready:', bannerIdStr);
                    sendBannerCallback('onBannerReady', { bannerId: bannerIdStr });
                },
                onAdError: function (err) {
                    var msg = err && err.message ? err.message : String(err);
                    console.error('[ViverseAdSDK] Banner error:', bannerIdStr, msg);
                    var el = document.getElementById(containerId);
                    if (el && el.parentNode) {
                        el.parentNode.removeChild(el);
                    }
                    delete _bannerInstances[bannerIdStr];
                    sendBannerCallback('onBannerError', {
                        bannerId: bannerIdStr,
                        errorMessage: msg,
                    });
                },
            });
        }
        catch (e) {
            var errMsg = e && e.message ? e.message : String(e);
            console.error('[ViverseAdSDK] showBanner threw:', errMsg);
            if (container && container.parentNode) {
                container.parentNode.removeChild(container);
            }
            sendBannerCallback('onBannerError', {
                bannerId: bannerIdStr,
                errorMessage: errMsg,
            });
            return;
        }
        _bannerInstances[bannerIdStr] = {
            instance: bannerAd,
            container: container,
        };
    },
    ViverseAdSDK_HideBanner: function (bannerId, gameObjectName, callbackMethodName) {
        var _bannerInstances = window._viverseAdSDKBanners || (window._viverseAdSDKBanners = {});
        var bannerIdStr = UTF8ToString(bannerId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        function sendBannerCallback(eventName, dataObj) {
            var data = dataObj ? JSON.stringify(dataObj) : null;
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for banner callback:', payload);
            }
        }
        var entry = _bannerInstances[bannerIdStr];
        if (!entry) {
            var warnMsg = 'HideBanner called with unknown bannerId: ' + bannerIdStr;
            console.warn('[ViverseAdSDK]', warnMsg);
            sendBannerCallback('onBannerError', {
                bannerId: bannerIdStr,
                errorMessage: warnMsg,
            });
            return;
        }
        if (entry.instance && typeof entry.instance.destroy === 'function') {
            entry.instance.destroy();
        }
        delete _bannerInstances[bannerIdStr];
        var containerRef = entry.container;
        requestAnimationFrame(function () {
            if (containerRef && containerRef.parentNode) {
                containerRef.parentNode.removeChild(containerRef);
            }
        });
        sendBannerCallback('onBannerClosed', { bannerId: bannerIdStr });
    },
    ViverseAdSDK_ShowOverlay: function (requestId, gameObjectName, callbackMethodName) {
        var _fullscreenInstances = window._viverseAdSDKFullscreen || (window._viverseAdSDKFullscreen = {});
        var requestIdStr = UTF8ToString(requestId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var format = 'overlay';
        function sendFullscreenCallback(eventName, dataObj) {
            var data = JSON.stringify(Object.assign({ requestId: requestIdStr, format: format }, dataObj || {}));
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for fullscreen callback:', payload);
            }
        }
        if (!window.ViverseAdSDK ||
            typeof window.ViverseAdSDK.showOverlay !== 'function') {
            sendFullscreenCallback('onFullscreenError', {
                errorMessage: 'window.ViverseAdSDK.showOverlay is not available. Ensure InitAsync completed before fullscreen calls.',
            });
            return;
        }
        var adInstance;
        var terminalReached = false;
        try {
            adInstance = window.ViverseAdSDK.showOverlay({
                onAdReady: function () {
                    sendFullscreenCallback('onFullscreenReady', {});
                },
                onBreakStart: function () {
                    sendFullscreenCallback('onFullscreenBreakStart', {});
                },
                onBreakEnd: function (skipped) {
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenBreakEnd', {
                        skipped: !!skipped,
                    });
                },
                onAdError: function (err) {
                    var msg = err && err.message ? err.message : String(err);
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenError', { errorMessage: msg });
                },
            });
        }
        catch (e) {
            var errMsg = e && e.message ? e.message : String(e);
            sendFullscreenCallback('onFullscreenError', { errorMessage: errMsg });
            return;
        }
        if (terminalReached) {
            return;
        }
        _fullscreenInstances[requestIdStr] = {
            instance: adInstance,
            format: format,
        };
    },
    ViverseAdSDK_ShowVideo: function (requestId, gameObjectName, callbackMethodName) {
        var _fullscreenInstances = window._viverseAdSDKFullscreen || (window._viverseAdSDKFullscreen = {});
        var requestIdStr = UTF8ToString(requestId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var format = 'video';
        function sendFullscreenCallback(eventName, dataObj) {
            var data = JSON.stringify(Object.assign({ requestId: requestIdStr, format: format }, dataObj || {}));
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for fullscreen callback:', payload);
            }
        }
        if (!window.ViverseAdSDK ||
            typeof window.ViverseAdSDK.showVideo !== 'function') {
            sendFullscreenCallback('onFullscreenError', {
                errorMessage: 'window.ViverseAdSDK.showVideo is not available. Ensure InitAsync completed before fullscreen calls.',
            });
            return;
        }
        var adInstance;
        var terminalReached = false;
        try {
            adInstance = window.ViverseAdSDK.showVideo({
                onBreakStart: function () {
                    sendFullscreenCallback('onFullscreenBreakStart', {});
                },
                onBreakEnd: function (skipped) {
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenBreakEnd', {
                        skipped: !!skipped,
                    });
                },
                onAdError: function (err) {
                    var msg = err && err.message ? err.message : String(err);
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenError', { errorMessage: msg });
                },
            });
            if (!terminalReached) {
                sendFullscreenCallback('onFullscreenReady', {});
            }
        }
        catch (e) {
            var errMsg = e && e.message ? e.message : String(e);
            sendFullscreenCallback('onFullscreenError', { errorMessage: errMsg });
            return;
        }
        if (terminalReached) {
            return;
        }
        _fullscreenInstances[requestIdStr] = {
            instance: adInstance,
            format: format,
        };
    },
    ViverseAdSDK_ShowRewardOverlay: function (requestId, gameObjectName, callbackMethodName) {
        var _fullscreenInstances = window._viverseAdSDKFullscreen || (window._viverseAdSDKFullscreen = {});
        var requestIdStr = UTF8ToString(requestId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var format = 'reward_overlay';
        function sendFullscreenCallback(eventName, dataObj) {
            var data = JSON.stringify(Object.assign({ requestId: requestIdStr, format: format }, dataObj || {}));
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for fullscreen callback:', payload);
            }
        }
        if (!window.ViverseAdSDK ||
            typeof window.ViverseAdSDK.showRewardOverlay !== 'function') {
            sendFullscreenCallback('onFullscreenError', {
                errorMessage: 'window.ViverseAdSDK.showRewardOverlay is not available. Ensure InitAsync completed before fullscreen calls.',
            });
            return;
        }
        var adInstance;
        var terminalReached = false;
        try {
            adInstance = window.ViverseAdSDK.showRewardOverlay({
                onAdReady: function () {
                    sendFullscreenCallback('onFullscreenReady', {});
                },
                onBreakStart: function () {
                    sendFullscreenCallback('onFullscreenBreakStart', {});
                },
                onBreakEnd: function () {
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenBreakEnd', { skipped: false });
                },
                onRewardGranted: function () {
                    var rewardAmount = 0;
                    var rewardType = null;
                    if (adInstance && typeof adInstance.getRewardPayload === 'function') {
                        var payload = adInstance.getRewardPayload();
                        if (payload) {
                            rewardAmount = payload.amount || 0;
                            rewardType = payload.type || null;
                        }
                    }
                    sendFullscreenCallback('onFullscreenRewardGranted', {
                        rewardAmount: rewardAmount,
                        rewardType: rewardType,
                    });
                },
                onAdError: function (err) {
                    var msg = err && err.message ? err.message : String(err);
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenError', { errorMessage: msg });
                },
            });
        }
        catch (e) {
            var errMsg = e && e.message ? e.message : String(e);
            sendFullscreenCallback('onFullscreenError', { errorMessage: errMsg });
            return;
        }
        if (terminalReached) {
            return;
        }
        _fullscreenInstances[requestIdStr] = {
            instance: adInstance,
            format: format,
        };
    },
    ViverseAdSDK_ShowRewardVideo: function (requestId, gameObjectName, callbackMethodName) {
        var _fullscreenInstances = window._viverseAdSDKFullscreen || (window._viverseAdSDKFullscreen = {});
        var requestIdStr = UTF8ToString(requestId);
        var goName = UTF8ToString(gameObjectName);
        var cbMethod = UTF8ToString(callbackMethodName);
        var format = 'reward_video';
        function sendFullscreenCallback(eventName, dataObj) {
            var data = JSON.stringify(Object.assign({ requestId: requestIdStr, format: format }, dataObj || {}));
            var payload = JSON.stringify({ eventName: eventName, data: data });
            if (typeof SendMessage === 'function') {
                SendMessage(goName, cbMethod, payload);
            }
            else {
                console.warn('[ViverseAdSDK] SendMessage not available for fullscreen callback:', payload);
            }
        }
        if (!window.ViverseAdSDK ||
            typeof window.ViverseAdSDK.showRewardVideo !== 'function') {
            sendFullscreenCallback('onFullscreenError', {
                errorMessage: 'window.ViverseAdSDK.showRewardVideo is not available. Ensure InitAsync completed before fullscreen calls.',
            });
            return;
        }
        var adInstance;
        var terminalReached = false;
        try {
            adInstance = window.ViverseAdSDK.showRewardVideo({
                onBreakStart: function () {
                    sendFullscreenCallback('onFullscreenBreakStart', {});
                },
                onBreakEnd: function (skipped) {
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenBreakEnd', {
                        skipped: !!skipped,
                    });
                },
                onRewardGranted: function () {
                    sendFullscreenCallback('onFullscreenRewardGranted', {
                        rewardAmount: 0,
                        rewardType: 'reward_video',
                    });
                },
                onAdError: function (err) {
                    var msg = err && err.message ? err.message : String(err);
                    terminalReached = true;
                    delete _fullscreenInstances[requestIdStr];
                    sendFullscreenCallback('onFullscreenError', { errorMessage: msg });
                },
            });
            if (!terminalReached) {
                sendFullscreenCallback('onFullscreenReady', {});
            }
        }
        catch (e) {
            var errMsg = e && e.message ? e.message : String(e);
            sendFullscreenCallback('onFullscreenError', { errorMessage: errMsg });
            return;
        }
        if (terminalReached) {
            return;
        }
        _fullscreenInstances[requestIdStr] = {
            instance: adInstance,
            format: format,
        };
    },
});
