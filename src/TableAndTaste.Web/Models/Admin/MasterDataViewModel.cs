using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Models.Admin;

public class MasterDataViewModel
{
    public MasterDataImportResult? Preview { get; set; }
    public bool CanImport { get; set; }
    public string? Error { get; set; }
    public DateTime? FileModifiedUtc { get; set; }
}

