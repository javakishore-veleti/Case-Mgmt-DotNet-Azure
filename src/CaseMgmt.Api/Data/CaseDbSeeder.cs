using CaseMgmt.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CaseMgmt.Api.Data;

public static class CaseDbSeeder
{
    public static async Task SeedAsync(CaseDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Cases.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var billing = CreateCase(
            "CASE-1001",
            "Billing dispute for March invoice",
            "Customer reports a duplicate charge on invoice INV-2048. Confirm the payment ledger and reply with the adjustment.",
            CaseStatus.InProgress,
            CasePriority.High,
            "Priya Shah",
            now.AddDays(-6));
        billing.Notes.Add(CreateNote(billing.Id, "Priya Shah", "Ledger shows two captures for the same authorization. Waiting on the processor refund id.", now.AddDays(-2)));

        var access = CreateCase(
            "CASE-1002",
            "New hire needs case access",
            "Request access to the case queue for Jordan Alvarez, starting Monday. Manager approval is attached in the source email.",
            CaseStatus.New,
            CasePriority.Medium,
            null,
            now.AddDays(-1));

        var vendor = CreateCase(
            "CASE-1003",
            "Vendor onboarding packet incomplete",
            "Northwind Supplies submitted a W-9 with a mismatched legal name. Hold onboarding until the corrected form arrives.",
            CaseStatus.Pending,
            CasePriority.Low,
            "Jordan Lee",
            now.AddDays(-12));
        vendor.Notes.Add(CreateNote(vendor.Id, "Jordan Lee", "Asked the vendor for a corrected W-9. Follow up on Friday if nothing arrives.", now.AddDays(-4)));

        var outage = CreateCase(
            "CASE-1004",
            "Portal outage follow-up",
            "Customers could not open case attachments for 22 minutes. Confirm the storage failover and close the incident once the report is filed.",
            CaseStatus.Resolved,
            CasePriority.Critical,
            "Alex Chen",
            now.AddDays(-9));
        outage.UpdatedAt = now.AddDays(-3);
        outage.Notes.Add(CreateNote(outage.Id, "Alex Chen", "Failover completed. Incident report is in the operations folder.", now.AddDays(-3)));

        db.Cases.AddRange(billing, access, vendor, outage);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static CaseRecord CreateCase(
        string caseNumber,
        string title,
        string description,
        CaseStatus status,
        CasePriority priority,
        string? assignee,
        DateTime createdAt)
    {
        return new CaseRecord
        {
            Id = Guid.NewGuid(),
            CaseNumber = caseNumber,
            Title = title,
            Description = description,
            Status = status,
            Priority = priority,
            Assignee = assignee,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };
    }

    private static CaseNote CreateNote(Guid caseId, string author, string body, DateTime createdAt)
    {
        return new CaseNote
        {
            Id = Guid.NewGuid(),
            CaseId = caseId,
            Author = author,
            Body = body,
            CreatedAt = createdAt
        };
    }
}
