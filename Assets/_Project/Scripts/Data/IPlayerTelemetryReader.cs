namespace AdaptiveArena.Data
{
    /// <summary>Read-only boundary for observers. ResetVersion changes even when counters were zero.</summary>
    public interface IPlayerTelemetryReader
    {
        int ResetVersion { get; }
        TelemetrySnapshot Capture();
    }
}
