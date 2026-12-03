using Citadel.Hub.App.Localization;
using FluentAssertions;

namespace Citadel.Hub.App.Tests;

public class LocalizationServiceTests
{
    [Fact]
    public void GetString_ShouldReturnEnglishByDefault_AndSwitchAtRuntimeWithoutRestart()
    {
        var service = new ResxLocalizationService();

        service.SetCulture("en-US");
        service.GetString("AppTitle").Should().Be("Citadel Command Center");

        var raised = false;
        service.CultureChanged += (_, culture) => raised = culture.Name == "es-ES";

        service.SetCulture("es-ES");

        raised.Should().BeTrue();
        service.CurrentCulture.Name.Should().Be("es-ES");
        service.GetString("AppTitle").Should().Be("Centro de Mando Citadel");
    }

    [Fact]
    public void GetString_WhenKeyMissing_ShouldReturnBracketedKeyFallback()
    {
        var service = new ResxLocalizationService();
        service.GetString("NonExistentKey").Should().Be("[NonExistentKey]");
    }
}
