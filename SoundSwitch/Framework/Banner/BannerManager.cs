/********************************************************************
 * Copyright (C) 2015-2017 Antoine Aflalo
 *
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU General Public License
 * as published by the Free Software Foundation; either version 2
 * of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 ********************************************************************/

using System;
using System.Collections.Generic;
using System.Linq;

using System.Windows.Forms;

using Serilog;

using SoundSwitch.Framework.Banner.BannerPosition.Position;
using SoundSwitch.Framework.Telemetry;
using SoundSwitch.Framework.Toast;
using SoundSwitch.Model;

namespace SoundSwitch.Framework.Banner;

/// <summary>
/// Class to manage the banners. This class is the entrypoint to show a notification banner.
/// </summary>
public class BannerManager(INotificationSettings notificationSettings)
{
    private static System.Threading.SynchronizationContext _syncContext;
    private readonly List<BannerForm> _bannerForms = new();
    private BannerForm _singleBanner;
    private BannerForm _customPositionBanner;
    private const int SPACING = 10;

    /// <summary>
    /// Show a banner notification with the given data
    /// </summary>
    /// <param name="data"></param>
    public void ShowNotification(BannerData data)
    {
        TelemetryService.TrackNotificationBanner("shown");
        TelemetryService.AddBreadcrumb("notification", "Banner shown");

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) && ShouldRouteToToast(data))
        {
            ToastNotificationRenderer.Show(data);
            return;
        }

        if (data.CustomPositionMode)
        {
            ShowOrUpdateCustomPositionNotification(data);
            return;
        }

        if (notificationSettings.MaxNumberNotification > 1)
        {
            MultipleBannerShow(data);
            return;
        }

        _syncContext.Send(_ =>
        {
            if (_singleBanner == null)
            {
                _singleBanner = BannerForm.Factory(notificationSettings);
                _singleBanner.Disposed += (s, e) => { _singleBanner = null; };
            }

            _singleBanner.SetData(data);
        }, null);
    }

    /// <summary>
    /// A banner over an exclusive fullscreen game can make the game minimize, so while one runs the
    /// notification goes to a Windows toast instead. Unless the user wants that for any monitor, the
    /// banner is kept when the game is on a different monitor than the banner.
    /// </summary>
    private bool ShouldRouteToToast(BannerData data)
    {
        var gameScreen = ExclusiveFullscreenDetector.GetExclusiveFullscreenScreen();
        if (gameScreen == null)
            return false;

        var anyMonitor = notificationSettings.UseWindowsNotificationWhenAnyMonitorFullscreen;
        var bannerScreen = anyMonitor ? null : GetBannerScreen(data);
        var useToast = ShouldUseToast(true, anyMonitor, gameScreen.DeviceName, bannerScreen?.DeviceName);

        Log.Debug("Exclusive fullscreen game on {GameScreen}, banner screen {BannerScreen}, any-monitor={AnyMonitor}: {Route}",
            gameScreen.DeviceName, bannerScreen?.DeviceName, anyMonitor, useToast ? "Toast notification" : "banner");
        return useToast;
    }

    /// <summary>
    /// Whether a notification should be a Windows toast instead of a banner.
    /// </summary>
    /// <param name="fullscreenGameRunning">An exclusive fullscreen game is in the foreground</param>
    /// <param name="anyMonitor">Use the toast whatever monitor the game is on</param>
    /// <param name="gameScreen">Device name of the game's monitor</param>
    /// <param name="bannerScreen">Device name of the monitor the banner would appear on</param>
    internal static bool ShouldUseToast(bool fullscreenGameRunning, bool anyMonitor, string gameScreen, string bannerScreen)
    {
        if (!fullscreenGameRunning)
            return false;

        if (anyMonitor || string.IsNullOrEmpty(gameScreen) || string.IsNullOrEmpty(bannerScreen))
            return true;

        return string.Equals(gameScreen, bannerScreen, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The monitor the banner for <paramref name="data"/> would appear on.
    /// </summary>
    private Screen GetBannerScreen(BannerData data)
    {
        var screen = BannerForm.ResolveScreen(notificationSettings);
        var position = data.Position ?? notificationSettings.BannerPositionImpl;
        if (position is PositionCustom && notificationSettings.HasCustomBannerPosition)
            return PositionCustom.TargetScreen(screen, notificationSettings.CustomBannerPosition, notificationSettings);

        return screen;
    }

    internal void RemoveMicrophoneNotifications(string microphoneId)
    {
        if (_syncContext == null || string.IsNullOrEmpty(microphoneId)) return;

        _syncContext.Send(_ =>
        {
            foreach (var banner in _bannerForms.Append(_singleBanner).ToArray())
            {
                if (banner != null && string.Equals(banner.MicrophoneId, microphoneId, StringComparison.OrdinalIgnoreCase))
                    banner.Dispose();
            }
        }, null);
    }

    private void ShowOrUpdateCustomPositionNotification(BannerData data)
    {
        _syncContext.Send(_ =>
        {
            if (_customPositionBanner == null)
            {
                _customPositionBanner = BannerForm.Factory(notificationSettings);
                _customPositionBanner.Disposed += (s, e) => { _customPositionBanner = null; };
            }

            _customPositionBanner.SetData(data);
        }, null);
    }

    private void MultipleBannerShow(BannerData data)
    {
        // Execute the banner in the context of the UI thread
        _syncContext.Send(_ =>
        {
            var banner = BannerForm.Factory(notificationSettings);
            banner.Disposed += (s, e) =>
            {
                _bannerForms.Remove(banner);
                RearrangeBanners();
            };
            banner.SetData(data);
            foreach (var bannerForm in _bannerForms.ToArray())
            {
                bannerForm.UpdateLocationOpacity(banner.Height + SPACING,  0.10, 100/notificationSettings.MaxNumberNotification);
            }

            _bannerForms.Add(banner);
            banner.SizeChanged += (_, _) => RearrangeBanners();
        }, null);
    }

    private void RearrangeBanners()
    {
        var offset = 0;
        foreach (var banner in _bannerForms.ToArray().Reverse())
        {
            if (banner.IsDisposed) continue;
            banner.UpdatePosition(offset);
            offset += banner.Height + SPACING;
        }
    }

    /// <summary>
    /// Because notifications dispatched asynchronously, this method must be called in the context of the UI thread
    /// <remarks>This method requires that at least one System.Windows.Form.Control has been created or Application.Run() called</remarks>
    /// </summary>
    internal static void Setup()
    {
        // Grab the synchronization context of the UI thread!
        _syncContext = System.Threading.SynchronizationContext.Current;
        if (!(_syncContext is System.Windows.Forms.WindowsFormsSynchronizationContext))
            throw new InvalidOperationException("BannerManager must be called in the context of the UI thread.");
        Log.Information("Banner manager initialized");
    }
}
