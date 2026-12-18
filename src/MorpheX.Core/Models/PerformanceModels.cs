namespace MorpheX.Core.Models;

public enum PauseRule
{
    Never,

    OnFullscreen,

    OnMaximized,

    OnAnyFocused,

    OnCompletelyCovered
}

public enum PerformancePreset
{
    MaximumQuality,

    Balanced,

    MaximumEfficiency,

    Custom
}

public enum AppPlaybackAction
{
    Pause,
    KeepPlaying,
    Mute
}
