namespace TableAndTaste.Web.Models.Domain;

public enum DiningTableStatus
{
    Available,
    Occupied,
    Reserved,
    Inactive
}

public class DiningTable
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public string Label { get; set; } = string.Empty;
    public string Zone { get; set; } = "Ground Floor";
    public int Seats { get; set; } = 4;
    public DiningTableStatus Status { get; set; } = DiningTableStatus.Available;
    public string? QrTokenHash { get; set; }
    public string? QrTokenEncrypted { get; set; }
    public DateTime? QrGeneratedAtUtc { get; set; }
    public uint RowVersion { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

