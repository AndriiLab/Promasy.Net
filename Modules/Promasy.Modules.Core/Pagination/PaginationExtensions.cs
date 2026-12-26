using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;

namespace Promasy.Modules.Core.Pagination;

public static class PaginationExtensions
{
    /// <summary>
    /// Returns one page of the query and the total number of items.
    /// </summary>
    /// <param name="query">filtered query</param>
    /// <param name="request">page, its size and the order. <c>OrderBy</c> is the exact name of an entity property, <c>Id</c> by default.</param>
    /// <param name="mapper">converts an entity to the item of the response</param>
    /// <param name="orderBy">used instead of <c>OrderBy</c> of the request, for a column which is not a property. Equal values are ordered by <c>Id</c>.</param>
    public static async Task<PagedResponse<TObject>> PaginateAsync<TEntity, TObject>(this IQueryable<TEntity> query, PagedRequest request, Expression<Func<TEntity, TObject>> mapper,
        Expression<Func<TEntity, object>>? orderBy = null)
    {
        var response = new PagedResponse<TObject>
        {
            Page = request.Page,
            Total = await query.CountAsync()
        };
        if (response.Total < 1)
        {
            return response;
        }

        var orderExpression = orderBy ??
            (p => EF.Property<object>(p, !string.IsNullOrEmpty(request.OrderBy) ? request.OrderBy : "Id"));
        
        var orderedQuery = request.IsDescending 
            ? query.OrderByDescending(orderExpression) 
            : query.OrderBy(orderExpression);
        query = orderBy is null
            ? orderedQuery
            : orderedQuery.ThenBy(p => EF.Property<object>(p, "Id"));

        response.Collection = await query
            .Skip((request.Page - 1) * request.Offset)
            .Take(request.Offset)
            .Select(mapper)
            .ToListAsync();
        
        return response;
    }
}