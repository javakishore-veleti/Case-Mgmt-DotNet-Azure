using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CaseMgmt.Contracts;

namespace CaseMgmt.Web.Services;

public sealed class CaseApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<CaseSummaryDto>> GetCasesAsync(
        CaseStatus? status,
        CasePriority? priority,
        CancellationToken cancellationToken = default)
    {
        var parts = new List<string>();
        if (status is not null)
        {
            parts.Add($"status={Uri.EscapeDataString(status.Value.ToString())}");
        }

        if (priority is not null)
        {
            parts.Add($"priority={Uri.EscapeDataString(priority.Value.ToString())}");
        }

        var path = parts.Count == 0 ? "api/cases" : $"api/cases?{string.Join('&', parts)}";
        using var response = await http.GetAsync(path, cancellationToken);
        return await ReadAsync<List<CaseSummaryDto>>(response, cancellationToken);
    }

    public async Task<CaseDetailDto> GetCaseAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync($"api/cases/{id}", cancellationToken);
        return await ReadAsync<CaseDetailDto>(response, cancellationToken);
    }

    public async Task<CaseDetailDto> CreateCaseAsync(
        CreateCaseRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("api/cases", request, ApiJson.Options, cancellationToken);
        return await ReadAsync<CaseDetailDto>(response, cancellationToken);
    }

    public async Task<CaseDetailDto> UpdateCaseAsync(
        Guid id,
        UpdateCaseRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync($"api/cases/{id}", request, ApiJson.Options, cancellationToken);
        return await ReadAsync<CaseDetailDto>(response, cancellationToken);
    }

    public async Task<CaseNoteDto> AddNoteAsync(
        Guid id,
        AddCaseNoteRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync($"api/cases/{id}/notes", request, ApiJson.Options, cancellationToken);
        return await ReadAsync<CaseNoteDto>(response, cancellationToken);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadFromJsonAsync<T>(ApiJson.Options, cancellationToken);
            return payload ?? throw new CaseApiException("The case API returned an empty response.");
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new CaseApiException(Describe(response.StatusCode, body));
    }

    private static string Describe(HttpStatusCode statusCode, string body)
    {
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("detail", out var detail)
                    && detail.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(detail.GetString()))
                {
                    return detail.GetString()!;
                }

                if (document.RootElement.TryGetProperty("title", out var title)
                    && title.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(title.GetString()))
                {
                    return title.GetString()!;
                }
            }
            catch (JsonException)
            {
                return body;
            }
        }

        return $"The case API returned {(int)statusCode}.";
    }
}

public sealed class CaseApiException(string message) : Exception(message);
