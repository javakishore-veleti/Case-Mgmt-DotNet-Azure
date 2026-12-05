namespace CaseMgmt.Api.Data;

public sealed class CaseNote
{
    public Guid Id { get; set; }

    public Guid CaseId { get; set; }

    public CaseRecord? Case { get; set; }

    public string Author { get; set; } = "";

    public string Body { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
