using FluentAssertions;
using Newtonsoft.Json;
using NUnit.Framework;

using SoundSwitch.Framework.Configuration;

namespace SoundSwitch.Tests;

[TestFixture]
public class ExclusiveFullscreenBannerConfigurationTests
{
    [Test]
    public void LegacyConfiguration_KeepsToastFallbackInExclusiveFullscreen()
    {
        var config = JsonConvert.DeserializeObject<SoundSwitchConfiguration>("{}");

        config.Should().NotBeNull();
        config.ShowBannerInExclusiveFullscreen.Should().BeFalse();
    }

    [Test]
    public void ShowBannerInExclusiveFullscreen_SurvivesConfigurationRoundTrip()
    {
        var config = new SoundSwitchConfiguration { ShowBannerInExclusiveFullscreen = true };

        var restored = JsonConvert.DeserializeObject<SoundSwitchConfiguration>(JsonConvert.SerializeObject(config));

        restored.Should().NotBeNull();
        restored.ShowBannerInExclusiveFullscreen.Should().BeTrue();
    }
}
