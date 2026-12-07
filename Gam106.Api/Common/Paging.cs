namespace Gam106.Api.Common;

public record PageResult<T>(IReadOnlyList<T> Items, int TotalItems, int TotalPages, int Page, int PageSize);

public static class Paging
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 20;

    /// <summary>Normalises page/pageSize; throws 400 when pageSize is out of range.</summary>
    public static (int page, int pageSize) Normalise(int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = DefaultPageSize;
        if (pageSize > MaxPageSize) throw ApiException.BadRequest($"pageSize tối đa {MaxPageSize}.");
        return (page, pageSize);
    }
}
