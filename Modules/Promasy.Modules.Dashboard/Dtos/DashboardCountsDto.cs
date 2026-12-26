namespace Promasy.Modules.Dashboard.Dtos;

/// <summary>
/// Value for the whole year and for the last month.
/// </summary>
public record DashboardCountsDto<T>(T CountTotal, T CountByPeriod);