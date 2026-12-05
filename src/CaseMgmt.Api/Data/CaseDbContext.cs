using Microsoft.EntityFrameworkCore;

namespace CaseMgmt.Api.Data;

public sealed class CaseDbContext(DbContextOptions<CaseDbContext> options) : DbContext(options)
{
    public DbSet<CaseRecord> Cases => Set<CaseRecord>();

    public DbSet<CaseNote> Notes => Set<CaseNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CaseRecord>(entity =>
        {
            entity.HasKey(caseRecord => caseRecord.Id);
            entity.HasIndex(caseRecord => caseRecord.CaseNumber).IsUnique();
            entity.Property(caseRecord => caseRecord.CaseNumber).HasMaxLength(32);
            entity.Property(caseRecord => caseRecord.Title).HasMaxLength(200);
            entity.Property(caseRecord => caseRecord.Description).HasMaxLength(4000);
            entity.Property(caseRecord => caseRecord.Assignee).HasMaxLength(200);
            entity.Property(caseRecord => caseRecord.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(caseRecord => caseRecord.Priority).HasConversion<string>().HasMaxLength(32);
            entity.HasMany(caseRecord => caseRecord.Notes)
                .WithOne(note => note.Case)
                .HasForeignKey(note => note.CaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CaseNote>(entity =>
        {
            entity.HasKey(note => note.Id);
            entity.Property(note => note.Author).HasMaxLength(200);
            entity.Property(note => note.Body).HasMaxLength(4000);
        });
    }
}
