using Promasy.Application.Interfaces;
using Promasy.Domain.Finances;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Finances.Interfaces;

internal interface IFinanceSourceRules : IRules<FinanceSource>
{
    /// <summary>
    /// Returns true when no source which starts in the year has the number in any case.
    /// </summary>
    Task<bool> IsNumberUniqueAsync(string number, int year, CancellationToken ct);
    /// <summary>
    /// Returns true when no other source which starts in the year has the number.
    /// </summary>
    Task<bool> IsNumberUniqueAsync(string number, int year, int id, CancellationToken ct);
}