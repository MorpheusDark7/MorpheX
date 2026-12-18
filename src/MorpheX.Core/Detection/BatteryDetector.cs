namespace MorpheX.Core.Detection;

internal static class BatteryDetector
{
    internal static bool ShouldPause(Configuration.PerformanceSettings settings)
    {
        if ((!settings.PauseOnBattery && !settings.PauseOnEnergySaver) ||
            !Desktop.NativeMethods.GetSystemPowerStatus(out var power)) return false;

        bool onBattery = power.ACLineStatus == 0 && (power.BatteryFlag & 128) == 0;
        return (settings.PauseOnBattery && onBattery) ||
               (settings.PauseOnEnergySaver && power.SystemStatusFlag == 1);
    }
}
