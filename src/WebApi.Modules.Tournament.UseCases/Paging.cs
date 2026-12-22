namespace soft.square.net.WebApi.Modules.Tournament.UseCases;

/// <summary>One page of items and the total across all pages.</summary>
public sealed record ResultPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

/// <summary>Small helpers the use cases share.</summary>
public static class Checks
{
    /// <summary>Checks a requested page against the module's settings.</summary>
    public static Result Page(int page, int pageSize, int maxPageSize) =>
        page < 1 ? Result.Invalid(new ValidationError(nameof(page), "The page starts at 1."))
        : pageSize < 1 || pageSize > maxPageSize ? Result.Invalid(new ValidationError(nameof(pageSize), $"The page size is 1 to {maxPageSize}."))
        : Result.Success();

    public static string NotFound(string what, int id) => $"{what} {id} was not found.";

    public static string Stale(string what, int id, int current, int read) =>
        $"{what} {id} is at version {current}, not {read}; reload it and try again.";
}
