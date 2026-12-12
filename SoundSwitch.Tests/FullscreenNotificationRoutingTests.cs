using FluentAssertions;
using Newtonsoft.Json;
using NUnit.Framework;

using SoundSwitch.Framework.Banner;
using SoundSwitch.Framework.Configuration;
using SoundSwitch.Framework.Toast;

namespace SoundSwitch.Tests;

[TestFixture]
public class FullscreenNotificationRoutingTests
{
    [Test]
    public void LegacyConfiguration_KeepsWindowsNotificationOnAnyFullscreenMonitor()
    {
        var config = JsonConvert.DeserializeObject<SoundSwitchConfiguration>("{}");

        config.Should().NotBeNull();
        config.UseWindowsNotificationWhenAnyMonitorFullscreen.Should().BeTrue();
    }

    [Test]
    public void AnyMonitorSetting_SurvivesConfigurationRoundTrip()
    {
        var config = new SoundSwitchConfiguration { UseWindowsNotificationWhenAnyMonitorFullscreen = false };

        var restored = JsonConvert.DeserializeObject<SoundSwitchConfiguration>(JsonConvert.SerializeObject(config));

        restored.Should().NotBeNull();
        restored.UseWindowsNotificationWhenAnyMonitorFullscreen.Should().BeFalse();
    }

    [TestCase(false, true, @"\\.\DISPLAY1", @"\\.\DISPLAY1", false, TestName = "No fullscreen game: banner")]
    [TestCase(true, true, @"\\.\DISPLAY1", @"\\.\DISPLAY2", true, TestName = "Any monitor: toast even on another monitor")]
    [TestCase(true, false, @"\\.\DISPLAY1", @"\\.\DISPLAY2", false, TestName = "Game on another monitor: banner")]
    [TestCase(true, false, @"\\.\DISPLAY1", @"\\.\display1", true, TestName = "Game on the banner's monitor: toast")]
    [TestCase(true, false, null, @"\\.\DISPLAY2", true, TestName = "Unknown game monitor: toast")]
    [TestCase(true, false, @"\\.\DISPLAY1", null, true, TestName = "Unknown banner monitor: toast")]
    public void ShouldUseToast(bool fullscreen, bool anyMonitor, string gameScreen, string bannerScreen, bool expected)
    {
        BannerManager.ShouldUseToast(fullscreen, anyMonitor, gameScreen, bannerScreen).Should().Be(expected);
    }

    [Test]
    public void DeviceChangeToasts_ShareOneTag()
    {
        var first = ToastNotificationRenderer.GetTag(new BannerData { Title = "Speakers" });
        var second = ToastNotificationRenderer.GetTag(new BannerData { Title = "Headphones" });

        first.Should().Be(second);
    }

    [Test]
    public void MicrophoneToasts_GetOneTagPerMicrophone()
    {
        const string micA = "{0.0.1.00000000}.{34d212bc-9968-4d4c-ac22-1398ce69679c}";
        const string micB = "{0.0.1.00000000}.{59e4df6f-d9a6-4ce0-9899-49dede000000}";

        var a = ToastNotificationRenderer.GetTag(new BannerData { MicrophoneId = micA });
        var aAgain = ToastNotificationRenderer.GetTag(new BannerData { MicrophoneId = micA.ToUpperInvariant() });
        var b = ToastNotificationRenderer.GetTag(new BannerData { MicrophoneId = micB });
        var device = ToastNotificationRenderer.GetTag(new BannerData());

        a.Should().Be(aAgain);
        a.Should().NotBe(b);
        a.Should().NotBe(device);
        a.Length.Should().BeLessThanOrEqualTo(64);
    }
}
