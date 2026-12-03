namespace ShopSphere.Application.Common;

// One page of a long list, plus the numbers the UI needs to show page buttons.
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }
}
