using FluentValidation;

namespace StorageAlerts.Application.Common;

/// <summary>Page number + page size, read from the query string (?page=1&amp;pageSize=50).</summary>
public record PagedQuery
{
    public const int MaxPageSize = 200;

    /// <summary>1-based page number.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Items per page, 1 to 200.</summary>
    public int PageSize { get; init; } = 50;

    /// <summary>
    /// How many rows to skip in SQL (LIMIT @PageSize OFFSET @Offset). A method, not a property, so it does
    /// not appear as a query parameter in Swagger (clients only send page + pageSize).
    /// </summary>
    public int GetOffset() => (Page - 1) * PageSize;
}

/// <summary>One page of results plus the total, so a client can build "page 2 of 7".</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Paging rules, reused by every query that inherits from <see cref="PagedQuery"/>.</summary>
public class PagedQueryValidator<T> : AbstractValidator<T> where T : PagedQuery
{
    public PagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PagedQuery.MaxPageSize);
    }
}
