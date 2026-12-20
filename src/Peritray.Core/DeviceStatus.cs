namespace Peritray.Core;

/// <summary>Battery state reported by a peripheral.</summary>
/// <param name="Percent">0-100, or null when the device did not report a level.</param>
/// <param name="IsCharging">True when the device reports it is charging.</param>
public sealed record DeviceStatus(int? Percent, bool IsCharging);
