namespace TableAndTaste.Web.Models.Admin;

public sealed class SearchResultItem
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Badge { get; set; } = string.Empty;
    public string BadgeTone { get; set; } = "bg-secondary-lt";
    public string Url { get; set; } = "#";
    public string Icon { get; set; } = "search";
    public string Meta { get; set; } = string.Empty;
}

public sealed class SearchResultGroup
{
    public string Title { get; set; } = string.Empty;
    public IReadOnlyList<SearchResultItem> Items { get; set; } = [];
}

public sealed class SearchViewModel
{
    public string Query { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public IReadOnlyList<SearchResultGroup> Groups { get; set; } = [];
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);
    public bool HasResults => Groups.Count > 0;
    public int ResultCount => Groups.Sum(g => g.Items.Count);
}

