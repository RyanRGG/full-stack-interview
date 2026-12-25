using FullStackInterview.Domain.Questions;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public static class Paging
{
    public const int PageSize = 20;

    public static async Task<PagedResponse<TItem>> ToPageAsync<TRow, TItem>(
        this IQueryable<TRow> query, int? page, Func<TRow, TItem> map, CancellationToken cancellationToken)
    {
        var number = Math.Clamp(page ?? 1, 1, 10_000);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.Skip((number - 1) * PageSize).Take(PageSize).ToListAsync(cancellationToken);
        return new PagedResponse<TItem>([.. rows.Select(map)], total, number, PageSize);
    }

    /// <summary>Splits a search into lowercase words. Every word must match.</summary>
    public static IEnumerable<string> Words(string? search) =>
        (search is { Length: > 100 } ? search[..100] : search ?? "").Replace("\0", "").ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct().Take(8);
}

/// <summary>An enum in a query string, spelled as it is in JSON. Anything else is a bad request.</summary>
public readonly record struct Named<T>(T Value) where T : struct, Enum
{
    public static bool TryParse(string? text, out Named<T> result)
    {
        var value = QuestionInput.Parse<T>(text);
        result = new Named<T>(value.GetValueOrDefault());
        return value is not null;
    }
}
