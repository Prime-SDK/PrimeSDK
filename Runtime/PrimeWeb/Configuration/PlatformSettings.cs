using PrimeGames.SDK.Common;
using System;
using UnityEngine;
using PrimeGames.SDK.Viverse;

namespace PrimeGames.SDK.PrimeWeb
{

    [Serializable]
    public class PlatformSettings
    {

        [SerializeField] public Framework_PropertyGroup framework;
        [SerializeField] public Logger_PropertyGroup logger;
        [SerializeField] public CrazyGames_PropertyGroup crazyGames;
        [SerializeField] public Y8New_PropertyGroup y8New;
        [SerializeField] public YandexGames_PropertyGroup yandexGames;
        [SerializeField] public MSN_PropertyGroup msn;
        [SerializeField] public YouTubePlayables_PropertyGroup youtubePlayables;
        [SerializeField] public Viverse_PropertyGroup viverse;
        [SerializeField] public Xiaomi_PropertyGroup xiaomi;
        [SerializeField] public GameDistribution_PropertyGroup gameDistribution;
        [SerializeField] public LaggedNew_PropertyGroup laggedNew;
        [SerializeField] public VK_PropertyGroup vk;
        [SerializeField] public OK_PropertyGroup ok;
        [SerializeField] public LumixGames_PropertyGroup lumixGames;
        // [SerializeField] public GamePix_PropertyGroup gamePix;
        [SerializeField] public Poki_PropertyGroup poki;
        // [SerializeField] public CoolMath_PropertyGroup coolMath;
        // [SerializeField] public PlayDeck_PropertyGroup playDeck;

        public PlatformSettings()
        {
            framework = new Framework_PropertyGroup();
            logger = new Logger_PropertyGroup();
            crazyGames = new CrazyGames_PropertyGroup();
            y8New = new Y8New_PropertyGroup();
            yandexGames = new YandexGames_PropertyGroup();
            msn = new MSN_PropertyGroup();
            youtubePlayables = new YouTubePlayables_PropertyGroup();
            viverse = new Viverse_PropertyGroup();
            xiaomi = new Xiaomi_PropertyGroup();
            gameDistribution = new GameDistribution_PropertyGroup();
            laggedNew = new LaggedNew_PropertyGroup();
            vk = new VK_PropertyGroup();
            ok = new OK_PropertyGroup();
            lumixGames = new LumixGames_PropertyGroup();
            // gamePix = new GamePix_PropertyGroup();
            poki = new Poki_PropertyGroup();
            // coolMath = new CoolMath_PropertyGroup();
            // playDeck = new PlayDeck_PropertyGroup();
        }

        public PlatformSettings(PreferencesReader preferencesReader)
        {
            string configurationName = preferencesReader.GetBuildConfigurationName() == nameof(PrimeYouTubeConfiguration)
                ? nameof(PrimeYouTubeConfiguration) : nameof(PrimeWebConfiguration);
            framework = preferencesReader.GetPropertyGroup<Framework_PropertyGroup>(configurationName);
            logger = preferencesReader.GetPropertyGroup<Logger_PropertyGroup>(configurationName);
            crazyGames = preferencesReader.GetPropertyGroup<CrazyGames_PropertyGroup>(configurationName);
            y8New = preferencesReader.GetPropertyGroup<Y8New_PropertyGroup>(configurationName);
            yandexGames = preferencesReader.GetPropertyGroup<YandexGames_PropertyGroup>(configurationName);
            msn = preferencesReader.GetPropertyGroup<MSN_PropertyGroup>(configurationName);
            youtubePlayables = preferencesReader.GetPropertyGroup<YouTubePlayables_PropertyGroup>(configurationName);
            viverse = preferencesReader.GetPropertyGroup<Viverse_PropertyGroup>(configurationName);
            xiaomi = preferencesReader.GetPropertyGroup<Xiaomi_PropertyGroup>(configurationName);
            gameDistribution = preferencesReader.GetPropertyGroup<GameDistribution_PropertyGroup>(configurationName);
            laggedNew = preferencesReader.GetPropertyGroup<LaggedNew_PropertyGroup>(configurationName);
            vk = preferencesReader.GetPropertyGroup<VK_PropertyGroup>(configurationName);
            ok = preferencesReader.GetPropertyGroup<OK_PropertyGroup>(configurationName);
            lumixGames = preferencesReader.GetPropertyGroup<LumixGames_PropertyGroup>(configurationName);
            poki = preferencesReader.GetPropertyGroup<Poki_PropertyGroup>(configurationName);
            if (configurationName == nameof(PrimeYouTubeConfiguration)) framework.forcePlatformType = "YouTubePlayables";
        }

    }

}
