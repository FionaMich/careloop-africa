using System.Net.Http.Headers;
using System.Text;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;

namespace CareLoop.OpenmrsIntegration.Infrastructure;

public sealed class OpenmrsOptions
{
    public const string Section = "OpenMrs";
    /// <summary>The OpenMRS web root, for example http://openmrs-gateway/openmrs. FHIR lives under /ws/fhir2/R4.</summary>
    public string BaseUrl { get; set; } = "";
    /// <summary>Sign-in is the OpenMRS session with basic credentials (ADR 0005, R-02); the SMART module is not needed for a server-to-server read.</summary>
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public bool PollingEnabled { get; set; } = true;
    public int PollEverySeconds { get; set; } = 20;
    public int PageSize { get; set; } = 100;
    /// <summary>Pages read per type in one pass. Each pass commits on its own, so a long catch-up is saved batch by batch (issue #17).</summary>
    public int PagesPerPass { get; set; } = 5;
    /// <summary>Longer than OpenMRS's slowest catch-up search: under load the first page took 34 s, and a shorter timeout
    /// fails every pass, so the cursor never moves (issue #20).</summary>
    public int TimeoutSeconds { get; set; } = 120;
}

public sealed class OpenmrsUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Reads FHIR R4 from the OpenMRS FHIR2 module. Reads only; this service never writes to OpenMRS and never touches its database.</summary>
public sealed class OpenmrsClient(HttpClient http, OpenmrsOptions options)
{
    private static readonly FhirJsonDeserializer Parser = new();

    public static void Configure(HttpClient http, OpenmrsOptions options)
    {
        http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/ws/fhir2/R4/");
        http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/fhir+json"));
        if (options.Username.Length > 0)
        {
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Username}:{options.Password}")));
        }
    }

    /// <summary>What of a type changed at or after <paramref name="since"/>, oldest first, following <c>next</c> links for
    /// <see cref="OpenmrsOptions.PagesPerPass"/> pages; <c>More</c> says a later pass has more to read.</summary>
    public async Task<(List<Resource> Resources, bool More)> ChangedSinceAsync(string resourceType, DateTimeOffset since, CancellationToken ct)
    {
        var results = new List<Resource>();
        var url = $"{resourceType}?_lastUpdated=ge{since.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss}Z&_sort=_lastUpdated&_count={options.PageSize}";
        // Past the cap only while every resource read is still at the cursor's own time: stopping there would leave the
        // cursor where it was, and every later pass would read the same pages again.
        for (var page = 0; url is not null && (page < options.PagesPerPass || results.LastOrDefault()?.Meta?.LastUpdated <= since); page++)
        {
            var bundle = await GetAsync<Bundle>(url, ct) ?? new Bundle();
            results.AddRange(bundle.Entry.Select(e => e.Resource).OfType<Resource>());
            // OpenMRS returns absolute next links on its own host name (…/R4?_getpages=…, no slash after R4); keep only the
            // query and ask our own base for it, so Docker and laptop addresses both work.
            var query = bundle.NextLink?.Query;
            url = string.IsNullOrEmpty(query) ? null : http.BaseAddress!.ToString().TrimEnd('/') + query;
        }

        return (results, url is not null);
    }

    /// <summary>The read-back check: fetch the resource by id so the event carries the version OpenMRS holds now, not the one the search listed.</summary>
    public Task<T?> ReadAsync<T>(string id, CancellationToken ct) where T : Resource => GetAsync<T>($"{typeof(T).Name}/{id}", ct);

    private async Task<T?> GetAsync<T>(string url, CancellationToken ct) where T : Resource
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, ct);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new OpenmrsUnavailableException($"OpenMRS did not answer within {http.Timeout.TotalSeconds:0} s", e);
        }
        catch (HttpRequestException e)
        {
            throw new OpenmrsUnavailableException("OpenMRS unreachable", e);
        }

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) throw new OpenmrsUnavailableException($"OpenMRS answered {(int)response.StatusCode}");
        // OpenMRS output is not always profile-clean; a resource with validation issues is still read, a resource that cannot be parsed is an error.
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!Parser.TryDeserializeResource(json, out var resource, out var issues) && resource is null) throw new OpenmrsUnavailableException($"OpenMRS returned unreadable FHIR: {issues.FirstOrDefault()?.Message}");
        return (T)resource!;
    }
}
