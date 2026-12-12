using System;
using System.Runtime.InteropServices;
using System.Threading;

using FluentAssertions;
using NUnit.Framework;

using SoundSwitch.Framework.Banner;

namespace SoundSwitch.Tests;

/// <summary>
/// The banner must stay on top through its window style, never through Form.TopMost:
/// WinForms' Form.SetVisibleCore focuses any form whose TopMost is true when it is shown,
/// which activates the banner for a moment and makes exclusive fullscreen games
/// (e.g. Rocket League) lose focus and minimize.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class BannerFocusTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOPMOST = 0x00000008;
    private const long WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [Test]
    public void BannerDoesNotUseFormTopMost()
    {
        using var banner = new BannerForm();

        banner.TopMost.Should().BeFalse("Form.TopMost makes WinForms focus the banner when it is shown");
    }

    [Test]
    public void BannerWindowIsStillTopmostAndNonActivating()
    {
        using var banner = new BannerForm();

        var exStyle = GetWindowLongPtr(banner.Handle, GWL_EXSTYLE).ToInt64();

        (exStyle & WS_EX_TOPMOST).Should().Be(WS_EX_TOPMOST);
        (exStyle & WS_EX_NOACTIVATE).Should().Be(WS_EX_NOACTIVATE);
    }
}
