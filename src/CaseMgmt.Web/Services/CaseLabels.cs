using CaseMgmt.Contracts;

namespace CaseMgmt.Web.Services;

public static class CaseLabels
{
    public static string Status(CaseStatus status) => status switch
    {
        CaseStatus.InProgress => "In progress",
        _ => status.ToString()
    };

    public static string Priority(CasePriority priority) => priority.ToString();

    public static string Person(string? name) => string.IsNullOrWhiteSpace(name) ? "Unassigned" : name;

    public static string When(DateTimeOffset value) => value.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
}
