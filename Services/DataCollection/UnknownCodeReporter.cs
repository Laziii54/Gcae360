using System.Net.Http.Json;

namespace CarScanner.Services.DataCollection;

/// <summary>
/// Tells the OBD360 server which trouble codes a scan found that the catalog does not know, so the owner can see what
/// people actually meet and add the most common ones by hand.
///
/// It sends only under the one opt-in data-collection consent (the consent text already names the make, model and
/// trouble codes), only the lines <see cref="UnknownCodePayload"/> allows, with the device header and never the account
/// token. A failed send is silent: it is a convenience for the owner, never something the person should see.
/// </summary>
public sealed class UnknownCodeReporter
{
    private readonly DataCollectionService _collection;
    private readonly AccountService _account;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HashSet<string> _alreadySent = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public UnknownCodeReporter(DataCollectionService collection, AccountService account)
    {
        _collection = collection;
        _account = account;
    }

    public async Task ReportAsync(IEnumerable<string?> codes, string? make, string? model, CancellationToken token = default)
    {
        try
        {
            if (!_collection.IsEnabled)
                return;

            IReadOnlyList<UnknownCodeItem> items;
            lock (_gate)
                items = UnknownCodePayload.Build(codes, make, model, _alreadySent);

            if (items.Count == 0)
                return;

            if (!Uri.TryCreate(AIConfig.BackendBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
                return;

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "/api/unknown-dtc"));
            request.Headers.TryAddWithoutValidation("X-GCS-Device-Id", await _account.GetDeviceIdAsync().ConfigureAwait(false));
            request.Content = JsonContent.Create(new
            {
                appVersion = AppInfo.Current.VersionString,
                items = items.Select(item => new { code = item.Code, make = item.Make, model = item.Model }).ToArray()
            });

            using var response = await _http.SendAsync(request, token).ConfigureAwait(false);

            // Not delivered: forget the lines so the next scan tries again.
            if (!response.IsSuccessStatusCode)
                lock (_gate)
                    foreach (var item in items)
                        _alreadySent.Remove($"{item.Code}|{item.Make.ToUpperInvariant()}|{item.Model.ToUpperInvariant()}");
        }
        catch
        {
            // Offline, server busy, consent changed meanwhile: nothing to show for it.
        }
    }
}
