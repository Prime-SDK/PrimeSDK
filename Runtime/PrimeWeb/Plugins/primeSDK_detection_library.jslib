mergeInto(LibraryManager.library, {
    primeSDK_isViverse: function (settingsJson) {
        return Module.isViversePlatform(UTF8ToString(settingsJson));
    }
});
