using System;

namespace PrimeGames.SDK.Common {

    public interface IToolkitExtension {

        string NavigationItemName { get; }
        string NavigationIconName { get; }
        string ViewTypeName { get; }
        bool HideInspector { get; }
        bool IsNavigationAvailable();
        bool HandlesConfiguration(Type configurationType);
        bool ShouldShowConfiguration(Type configurationType);

    }

    public interface IToolkitBuildSettingsExtension {

        bool IsBuildSettingsAvailable();
        object CreateBuildSettingsView();

    }

}

