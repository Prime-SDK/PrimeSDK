using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.PrimeWeb {
    [Configuration]
    public sealed class PrimeYouTubeConfiguration : PrimeWebConfiguration {
        public override string Name => "PrimeYouTube";
        public override string IconName => "YouTube";
        public override string Description => "YouTube Playables with the shared PrimeWeb providers and SDK embedded in the entry HTML";
    }
}
