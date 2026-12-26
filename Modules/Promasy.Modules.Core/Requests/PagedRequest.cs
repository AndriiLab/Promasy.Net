using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Promasy.Modules.Core.Requests;

/// <summary>
/// Page of a list. <c>Offset</c> is the size of the page, <c>OrderBy</c> the name of an entity property.
/// </summary>
public record PagedRequest(
    int Page = 1,
    int Offset = 10,
    string? Search = null,
    [FromQuery(Name = "order")] string? OrderBy = null,
    [FromQuery(Name = "desc")] bool IsDescending = false,
    int? Year = null);

public class PagedRequestValidator : AbstractValidator<PagedRequest>
{
    public PagedRequestValidator()
    {
        RuleFor(r => r.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(r => r.Offset)
            .GreaterThanOrEqualTo(1);

        RuleFor(r => r.Search)
            .MaximumLength(100);

        RuleFor(r => r.OrderBy)
            .MaximumLength(100);

        RuleFor(r => r.Year)
            .GreaterThan(2000);
    }
}