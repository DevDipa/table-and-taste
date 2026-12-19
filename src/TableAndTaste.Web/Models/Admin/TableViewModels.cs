using System.ComponentModel.DataAnnotations;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public class TableIndexViewModel
{
    public List<TableRowViewModel> Tables { get; set; } = new();
    public bool CanManage { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int TotalSeats { get; set; }
    public int QrReadyCount { get; set; }
}

public sealed record TableLiveStatus(Guid Id, string Status, int? ActiveOrderNumber);

public class TableRowViewModel
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public int Seats { get; set; }
    public DiningTableStatus Status { get; set; }
    public bool HasQr { get; set; }
}

public class TableCreateViewModel
{
    [Required(ErrorMessage = "Enter a table label.")]
    [StringLength(40)]
    public string Label { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a zone.")]
    [StringLength(80)]
    public string Zone { get; set; } = "Ground Floor";

    [Range(1, 50, ErrorMessage = "Seats must be between 1 and 50.")]
    public int Seats { get; set; } = 4;
}

public class TableEditViewModel
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Enter a table label.")]
    [StringLength(40)]
    public string Label { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a zone.")]
    [StringLength(80)]
    public string Zone { get; set; } = string.Empty;

    [Range(1, 50, ErrorMessage = "Seats must be between 1 and 50.")]
    public int Seats { get; set; } = 4;

    public DiningTableStatus Status { get; set; } = DiningTableStatus.Available;
}

public class TableQrViewModel
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public int Seats { get; set; }
    public string PublicUrl { get; set; } = string.Empty;
    public bool IsLoopbackUrl { get; set; }
    public string? Error { get; set; }
}

