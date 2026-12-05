using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;

namespace BabylonWealth.Core.Interfaces.Services;

/// <summary>
/// Saves each finished month's spending breakdown once, and serves the saved months for the History tab.
/// Called by SnapshotBackgroundService on every tick, so it must be cheap and idempotent when nothing is due.
/// </summary>
public interface ISpendingHistoryService
{
    /// <summary>All saved months for the user, newest first.</summary>
    Task<IEnumerable<MonthlySpendingSummaryDto>> GetHistoryAsync(Guid userId);

    /// <summary>
    /// True when last month isn't saved yet, it is safe to save it (from the 2nd of the new month, so a
    /// month's last evening in any time zone and late-posting charges are included), and a bank is linked.
    /// </summary>
    Task<bool> ShouldCaptureAsync(Guid userId, DateOnly todayUtc);

    /// <summary>
    /// Saves last month's total and per-category amounts (idempotent: returns the existing row if already saved).
    /// Throws ValidationException if no bank is linked or a linked bank can't be read — nothing partial is stored.
    /// </summary>
    Task<MonthlySpendingSummary> CaptureLastMonthAsync(Guid userId, DateOnly todayUtc);
}
