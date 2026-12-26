using Microsoft.EntityFrameworkCore;
using Promasy.Application.Interfaces;
using Promasy.Modules.Cpv.Dtos;
using Promasy.Modules.Cpv.Interfaces;
using Promasy.Modules.Cpv.Models;

namespace Promasy.Modules.Cpv.Repositories;

internal class CpvsRepository : ICpvsRepository
{
    private readonly IDatabase _database;

    public CpvsRepository(IDatabase database)
    {
        _database = database;
    }

    public async Task<List<CpvDto>> GetCpvsAsync(GetCpvsRequest request)
    {
        var query = _database.Cpvs
            .AsNoTracking();

        if (request.Id.HasValue)
        {
            query = query.Where(c => c.Id == request.Id);
        } 
        else if (request.ParentId.HasValue)
        {
            query = query.Where(c => c.ParentId == request.ParentId);
        } 
        else if (!string.IsNullOrEmpty(request.Search))
        {
            var isCode = request.Search.Length <= 10 && request.Search.Any(c => char.IsDigit(c) || c == '-');
            if (isCode)
            {
                var code = TrimCode(request.Search);
                var codeLevel = code.Length > 8 ? 8 : code.Length - 1;
                query = query.Where(c => c.Code.StartsWith(code));
                query = query.Where(c => c.Level == codeLevel);
            }
            else
            {
                query = query.Where(c => EF.Functions.ToTsVector("simple", c.DescriptionUkrainian)
                                             .Matches(EF.Functions.PlainToTsQuery("simple", request.Search)) ||
                                         EF.Functions.ToTsVector("english", c.DescriptionEnglish)
                                             .Matches(EF.Functions.PlainToTsQuery("english", request.Search)));
            }
        }
        else
        {
            query = query.Where(c => c.Level == 1);
        }

        var list = await CpvMapper.MapFromQueryableSource(query).ToListAsync();

        return list;
    }

    public Task<CpvDto?> GetCpvByCodeAsync(string code)
    {
        return CpvMapper.MapFromQueryableSource(_database.Cpvs
            .AsNoTracking()
            .Where(c => c.Code == code))
            .FirstOrDefaultAsync();
    }
    
    /// <summary>
    /// Returns the significant digits of the code, without the check digit and the zeros at the end. A division has two
    /// digits, so its zero is kept.
    /// </summary>
    private static string TrimCode(string search)
    {
        var digits = string.Concat(search.TakeWhile(char.IsAsciiDigit));
        var code = digits.TrimEnd('0');

        return code.Length < 2 ? digits[..Math.Min(2, digits.Length)] : code;
    }
}