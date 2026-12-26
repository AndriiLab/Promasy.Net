using Promasy.Application.Interfaces;
using Promasy.Modules.Cpv.Dtos;
using Promasy.Modules.Cpv.Models;

namespace Promasy.Modules.Cpv.Interfaces;

internal interface ICpvsRepository : IRepository
{
    /// <summary>
    /// Returns the item with the id, else the children of the parent, else the search results by code or description,
    /// else the first level.
    /// </summary>
    Task<List<CpvDto>> GetCpvsAsync(GetCpvsRequest request);
    /// <summary>
    /// Finds an item by its full code with the check digit, null when there is none.
    /// </summary>
    Task<CpvDto?> GetCpvByCodeAsync(string code);
}