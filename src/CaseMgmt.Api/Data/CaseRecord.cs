using CaseMgmt.Contracts;

namespace CaseMgmt.Api.Data;

public sealed class CaseRecord
{
    public Guid Id { get; set; }

    public string CaseNumber { get; set; } = "";

    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    public CaseStatus Status { get; set; }

    public CasePriority Priority { get; set; }

    public string? Assignee { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public List<CaseNote> Notes { get; set; } = [];
}
