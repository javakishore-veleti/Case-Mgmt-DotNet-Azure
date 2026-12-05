using CaseMgmt.Api.Data;
using CaseMgmt.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CaseMgmt.Api.Controllers;

[ApiController]
[Route("api/cases")]
public sealed class CasesController(CaseDbContext db, ILogger<CasesController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CaseSummaryDto>>> List(
        [FromQuery] CaseStatus? status,
        [FromQuery] CasePriority? priority,
        CancellationToken cancellationToken)
    {
        var query = db.Cases.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(caseRecord => caseRecord.Status == status);
        }

        if (priority is not null)
        {
            query = query.Where(caseRecord => caseRecord.Priority == priority);
        }

        var rows = await query
            .OrderByDescending(caseRecord => caseRecord.UpdatedAt)
            .Select(caseRecord => new
            {
                caseRecord.Id,
                caseRecord.CaseNumber,
                caseRecord.Title,
                caseRecord.Status,
                caseRecord.Priority,
                caseRecord.Assignee,
                caseRecord.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var cases = rows
            .Select(row => new CaseSummaryDto(
                row.Id,
                row.CaseNumber,
                row.Title,
                row.Status,
                row.Priority,
                row.Assignee,
                AsUtc(row.UpdatedAt)))
            .ToList();

        logger.LogInformation(
            "Listed {Count} cases status={Status} priority={Priority}",
            cases.Count,
            status,
            priority);
        return Ok(cases);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CaseDetailDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var caseRecord = await db.Cases
            .AsNoTracking()
            .Include(record => record.Notes)
            .FirstOrDefaultAsync(record => record.Id == id, cancellationToken);

        if (caseRecord is null)
        {
            logger.LogInformation("Case {CaseId} was not found", id);
            return NotFound();
        }

        logger.LogInformation("Loaded case {CaseNumber} {CaseId}", caseRecord.CaseNumber, caseRecord.Id);
        return Ok(ToDetail(caseRecord));
    }

    [HttpPost]
    public async Task<ActionResult<CaseDetailDto>> Create(
        CreateCaseRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var count = await db.Cases.CountAsync(cancellationToken);
        var caseRecord = new CaseRecord
        {
            Id = Guid.NewGuid(),
            CaseNumber = $"CASE-{1001 + count}",
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Status = CaseStatus.New,
            Priority = request.Priority,
            Assignee = Normalize(request.Assignee),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Cases.Add(caseRecord);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Created case {CaseNumber} {CaseId} priority={Priority}",
            caseRecord.CaseNumber,
            caseRecord.Id,
            caseRecord.Priority);
        return CreatedAtAction(nameof(Get), new { id = caseRecord.Id }, ToDetail(caseRecord));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CaseDetailDto>> Update(
        Guid id,
        UpdateCaseRequest request,
        CancellationToken cancellationToken)
    {
        var caseRecord = await db.Cases
            .Include(record => record.Notes)
            .FirstOrDefaultAsync(record => record.Id == id, cancellationToken);

        if (caseRecord is null)
        {
            logger.LogInformation("Case {CaseId} was not found for update", id);
            return NotFound();
        }

        caseRecord.Title = request.Title.Trim();
        caseRecord.Description = request.Description.Trim();
        caseRecord.Status = request.Status;
        caseRecord.Priority = request.Priority;
        caseRecord.Assignee = Normalize(request.Assignee);
        caseRecord.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Updated case {CaseNumber} {CaseId} status={Status} priority={Priority}",
            caseRecord.CaseNumber,
            caseRecord.Id,
            caseRecord.Status,
            caseRecord.Priority);
        return Ok(ToDetail(caseRecord));
    }

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<CaseNoteDto>> AddNote(
        Guid id,
        AddCaseNoteRequest request,
        CancellationToken cancellationToken)
    {
        var caseRecord = await db.Cases.FirstOrDefaultAsync(record => record.Id == id, cancellationToken);
        if (caseRecord is null)
        {
            logger.LogInformation("Case {CaseId} was not found for a note", id);
            return NotFound();
        }

        var note = new CaseNote
        {
            Id = Guid.NewGuid(),
            CaseId = caseRecord.Id,
            Author = request.Author.Trim(),
            Body = request.Body.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        db.Notes.Add(note);
        caseRecord.UpdatedAt = note.CreatedAt;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Added note {NoteId} to case {CaseNumber} {CaseId}",
            note.Id,
            caseRecord.CaseNumber,
            caseRecord.Id);
        return CreatedAtAction(
            nameof(Get),
            new { id = caseRecord.Id },
            new CaseNoteDto(note.Id, note.Author, note.Body, AsUtc(note.CreatedAt)));
    }

    private static CaseDetailDto ToDetail(CaseRecord caseRecord)
    {
        var notes = caseRecord.Notes
            .OrderByDescending(note => note.CreatedAt)
            .Select(note => new CaseNoteDto(note.Id, note.Author, note.Body, AsUtc(note.CreatedAt)))
            .ToList();

        return new CaseDetailDto(
            caseRecord.Id,
            caseRecord.CaseNumber,
            caseRecord.Title,
            caseRecord.Description,
            caseRecord.Status,
            caseRecord.Priority,
            caseRecord.Assignee,
            AsUtc(caseRecord.CreatedAt),
            AsUtc(caseRecord.UpdatedAt),
            notes);
    }

    private static DateTimeOffset AsUtc(DateTime value)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
