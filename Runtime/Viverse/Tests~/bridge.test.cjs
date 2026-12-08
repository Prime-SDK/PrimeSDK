const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

function bridge(file, sdk = {}) {
    const library = {}, messages = [], scripts = [], timers = [];
    const scope = { LibraryManager: { library }, mergeInto: Object.assign,
        UTF8ToString: value => value, console: { log() {}, warn() {}, error() {} },
        setTimeout(fn) { timers.push(fn); return timers.length; }, clearTimeout() {},
        SendMessage(go, method, json) { messages.push({ go, method, ...JSON.parse(json) }); },
        window: { ViverseAdSDK: sdk },
        document: { createElement: () => ({}), body: { appendChild(s) { scripts.push(s); } } } };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../Vendor', file), 'utf8'), scope);
    return { library, messages, scripts, scope, timers };
}

test('ad initialization uses production versioned CDN and reports failure', async () => {
    const b = bridge('ads/viverse-ad-sdk.jslib');
    b.scope.window.ViverseAdSDK = undefined;
    b.library.ViverseAdSDK_Initialize('app', 'receiver', 'callback');
    assert.equal(b.scripts[0].src, 'https://www.viverse.com/static-assets/viverse-ad-sdk/0.0.6/viverse-ad-sdk.umd.js');
    b.scripts[0].onerror();
    assert.equal(b.messages[0].eventName, 'onInitializeError');
    b.scripts[0].onerror(); b.timers[0]();
    assert.equal(b.messages.length, 1);
});

test('custom HTTPS SDK URL is loaded and initialized with the actual App ID', async () => {
    const b = bridge('ads/viverse-ad-sdk.jslib');
    b.scope.window.ViverseAdSDK = undefined;
    b.library.ViverseAdSDK_Initialize('my-app', 'receiver', 'callback', 'https://cdn.example/viverse.js');
    assert.equal(b.scripts[0].src, 'https://cdn.example/viverse.js');
    let received;
    b.scope.window.ViverseAdSDK = { init(options) { received = options.appId; return Promise.resolve(); } };
    b.scripts[0].onload();
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(received, 'my-app');
    assert.equal(b.messages[0].eventName, 'onInitializeSuccess');
});

test('HTML or an invalid SDK global produces one terminal failure', () => {
    const b = bridge('ads/viverse-ad-sdk.jslib');
    b.scope.window.ViverseAdSDK = undefined;
    b.library.ViverseAdSDK_Initialize('app', 'receiver', 'callback');
    b.scripts[0].onload(); b.timers[0]();
    assert.equal(b.messages.length, 1);
    assert.match(b.messages[0].data, /not HTML/);
});

test('timeout rejects once and ignores a late script load', async () => {
    const b = bridge('ads/viverse-ad-sdk.jslib');
    b.scope.window.ViverseAdSDK = undefined;
    b.library.ViverseAdSDK_Initialize('app', 'receiver', 'callback');
    b.timers[0]();
    let initialized = false;
    b.scope.window.ViverseAdSDK = { init() { initialized = true; } };
    b.scripts[0].onload();
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(initialized, false);
    assert.equal(b.messages.length, 1);
    assert.match(b.messages[0].data, /timed out/);
});

test('synchronous SDK init exception is reported without escaping the bridge', async () => {
    const b = bridge('ads/viverse-ad-sdk.jslib', { init() { throw Error('bad App ID'); } });
    b.library.ViverseAdSDK_Initialize('app', 'receiver', 'callback');
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(b.messages.length, 1);
    assert.equal(b.messages[0].data, 'bad App ID');
});

for (const [method, native, format] of [
    ['ShowOverlay', 'showOverlay', 'overlay'], ['ShowVideo', 'showVideo', 'video'],
    ['ShowRewardOverlay', 'showRewardOverlay', 'reward_overlay'], ['ShowRewardVideo', 'showRewardVideo', 'reward_video']
]) {
    test(`${method} forwards lifecycle and request identity`, () => {
        let callbacks;
        const b = bridge('ads/viverse-ad-sdk.jslib', { [native](options) { callbacks = options; return {}; } });
        b.library[`ViverseAdSDK_${method}`]('request', 'receiver', 'callback');
        callbacks.onBreakStart();
        if (callbacks.onRewardGranted) callbacks.onRewardGranted({ amount: 1, type: 'coin' });
        callbacks.onBreakEnd(false);
        assert.ok(b.messages.some(message => message.eventName === 'onFullscreenBreakStart'));
        assert.equal(b.messages.at(-1).eventName, 'onFullscreenBreakEnd');
        for (const message of b.messages) {
            const data = JSON.parse(message.data);
            assert.equal(data.requestId, 'request'); assert.equal(data.format, format);
        }
        assert.equal(b.scope.window._viverseAdSDKFullscreen.request, undefined);
    });
}

test('AD FREE can grant and end synchronously without a break start', () => {
    const b = bridge('ads/viverse-ad-sdk.jslib', { showRewardVideo(c) {
        c.onRewardGranted({ amount: 1, type: 'coin' }); c.onBreakEnd(false); return {};
    } });
    b.library.ViverseAdSDK_ShowRewardVideo('free', 'receiver', 'callback');
    assert.deepEqual(b.messages.map(m => m.eventName), ['onFullscreenRewardGranted', 'onFullscreenBreakEnd']);
    assert.equal(b.scope.window._viverseAdSDKFullscreen.free, undefined);
});

test('ad errors before break start retain request identity and release handle', () => {
    const b = bridge('ads/viverse-ad-sdk.jslib', { showVideo(c) { c.onAdError(new Error('no fill')); return {}; } });
    b.library.ViverseAdSDK_ShowVideo('failed', 'receiver', 'callback');
    assert.equal(b.messages[0].eventName, 'onFullscreenError');
    assert.equal(JSON.parse(b.messages[0].data).errorMessage, 'no fill');
    assert.equal(b.scope.window._viverseAdSDKFullscreen.failed, undefined);
});

test('synchronous SDK rejection is delivered as an ad error', () => {
    const b = bridge('ads/viverse-ad-sdk.jslib', { showOverlay() { throw Error('offline'); } });
    b.library.ViverseAdSDK_ShowOverlay('throw', 'receiver', 'callback');
    assert.equal(b.messages.length, 1); assert.equal(b.messages[0].eventName, 'onFullscreenError');
});
