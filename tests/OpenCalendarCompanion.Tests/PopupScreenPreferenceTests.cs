using System.Drawing;
using Companion;
using Xunit;

namespace OpenCalendarCompanion.Tests;

public class PopupScreenPreferenceTests
{
    [Fact]
    public void LauncherAndHotkeyReturnToTheLastMonitor()
    {
        var preference = new PopupScreenPreference();
        var launchPoint = new Point(-1800, 400);
        var leftMonitor = new Point(-2560, 0);
        var otherMonitor = new Point(400, 400);

        Assert.Equal(launchPoint, preference.Select(preference.LauncherAnchor(launchPoint), otherMonitor));
        preference.Remember(leftMonitor);

        Assert.Null(preference.LauncherAnchor(otherMonitor));
        Assert.Equal(leftMonitor, preference.Select(preference.LauncherAnchor(otherMonitor), otherMonitor));
        Assert.Equal(leftMonitor, preference.Select(null, otherMonitor));
    }

    [Fact]
    public void ClickingAnotherTaskbarChangesTheRememberedMonitor()
    {
        var preference = new PopupScreenPreference();
        var leftMonitor = new Point(-2560, 0);
        var otherMonitor = new Point(0, 0);
        var taskbarButton = new Point(500, 1400);
        preference.Remember(leftMonitor);

        Assert.Equal(taskbarButton, preference.Select(taskbarButton, leftMonitor));
        preference.Remember(otherMonitor);

        Assert.Equal(otherMonitor, preference.Select(null, leftMonitor));
    }

    [Fact]
    public void FirstOpenWithoutAnAnchorUsesTheCursorMonitor()
    {
        var preference = new PopupScreenPreference();
        var cursor = new Point(500, 400);

        Assert.Equal(cursor, preference.Select(null, cursor));
    }

    [Fact]
    public void RelaunchFromTaskbarUsesItsMonitorInsteadOfTheRememberedMonitor()
    {
        var preference = new PopupScreenPreference();
        var rememberedMonitor = new Point(-2560, 0);
        var taskbarButton = new Point(500, 1400);
        preference.Remember(rememberedMonitor);

        Assert.Equal(taskbarButton, preference.LauncherAnchor(taskbarButton, onTaskbar: true));
        Assert.Null(preference.LauncherAnchor(taskbarButton));
    }
}
