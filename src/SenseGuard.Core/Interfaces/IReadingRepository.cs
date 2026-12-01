using SenseGuard.Core.Models;

namespace SenseGuard.Core.Interfaces;

/// <summary>
/// Stores sensor readings. The Service depends only on this interface,
/// not on any specific database technology.
/// </summary>
public interface IReadingRepository
{
    Task SaveAsync(SensorReading reading, CancellationToken cancellationToken = default);
}