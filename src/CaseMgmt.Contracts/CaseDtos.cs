using System.ComponentModel.DataAnnotations;

namespace CaseMgmt.Contracts;

public sealed record CaseSummaryDto(
    Guid Id,
    string CaseNumber,
    string Title,
    CaseStatus Status,
    CasePriority Priority,
    string? Assignee,
    DateTimeOffset UpdatedAt);

public sealed record CaseNoteDto(
    Guid Id,
    string Author,
    string Body,
    DateTimeOffset CreatedAt);

public sealed record CaseDetailDto(
    Guid Id,
    string CaseNumber,
    string Title,
    string Description,
    CaseStatus Status,
    CasePriority Priority,
    string? Assignee,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CaseNoteDto> Notes);

public sealed class CreateCaseRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = "";

    [Required]
    [MaxLength(4000)]
    public string Description { get; set; } = "";

    public CasePriority Priority { get; set; } = CasePriority.Medium;

    [MaxLength(200)]
    public string? Assignee { get; set; }
}

public sealed class UpdateCaseRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = "";

    [Required]
    [MaxLength(4000)]
    public string Description { get; set; } = "";

    public CaseStatus Status { get; set; }

    public CasePriority Priority { get; set; }

    [MaxLength(200)]
    public string? Assignee { get; set; }
}

public sealed class AddCaseNoteRequest
{
    [Required]
    [MaxLength(200)]
    public string Author { get; set; } = "";

    [Required]
    [MaxLength(4000)]
    public string Body { get; set; } = "";
}
