using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Branta;

internal class BrantaClient(IHttpClientFactory httpClientFactory, IOptions<BrantaApiOptions> brantaApiOptions) : IBrantaClient
{
    internal const string SdkHeaderName = "X-Branta-SDK";

    /// <summary>
    /// The named <see cref="HttpClient"/> the DI setup registers for Branta. Its own <c>Timeout</c> is infinite and
    /// this class enforces <see cref="BrantaApiOptions.Timeout"/> with a cancellation token, so no other
    /// <see cref="HttpClient"/> in the host app is affected by the setting.
    /// </summary>
    internal const string HttpClientName = "Branta";

    // dotnet/<major>.<minor>.<build>, read from the assembly so it follows <AssemblyVersion> in Branta.csproj.
    internal static readonly string SdkHeaderValue = BuildSdkHeaderValue();

    private readonly BrantaApiOptions? _defaultOptions = brantaApiOptions?.Value;

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<List<Payment>> GetPaymentsAsync(string destinationValue, BrantaApiOptions? options = null, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        var baseUri = _defaultOptions.GetUri(options);
        var url = new Uri(baseUri, $"/v2/payments/{Uri.EscapeDataString(destinationValue)}");

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_defaultOptions.GetTimeout());

        HttpResponseMessage response;
        try
        {
            response = await httpClient.GetAsync(url, timeoutSource.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            throw new IncompleteError(ex.Message);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                await DrainAsync(response, cancellationToken);
                return [];
            }

            if (!response.IsSuccessStatusCode)
            {
                await DrainAsync(response, cancellationToken);
                throw new IncompleteError(response.StatusCode.ToString());
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrEmpty(body))
            {
                return [];
            }

            List<Payment> payments;
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    // Match the other SDKs: non-array 200 bodies decode as an empty list.
                    payments = [];
                }
                else
                {
                    payments = JsonSerializer.Deserialize<List<Payment>>(body, _jsonOptions) ?? [];
                    // The deserializer accepts JSON null for a row, a destinations list, or a destination.
                    // None of them can be read, so the lookup did not finish.
                    if (payments.Any(p => p is null || p.Destinations is null || p.Destinations.Any(d => d is null)))
                    {
                        throw new JsonException("Null payment or destination.");
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
            {
                // Malformed JSON or a bad row shape — unfinished lookup, not a crash.
                throw new IncompleteError("MalformedResponse");
            }

            VerifyLogoUrls(baseUri, payments);

            return payments;
        }
    }

    public async Task<Payment?> PostPaymentAsync(Payment payment, BrantaApiOptions? options = null, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        var baseUri = _defaultOptions.GetUri(options);
        var apiKey = _defaultOptions.GetApiKey(options)
            ?? throw new BrantaPaymentException("Unauthorized");
        var wrongEnvironment = _defaultOptions.CheckApiKeyEnvironment(options, apiKey);
        if (wrongEnvironment != null)
        {
            throw wrongEnvironment;
        }

        var json = JsonSerializer.Serialize(payment, _jsonOptions);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "/v2/payments"))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add(SdkHeaderName, SdkHeaderValue);
        SetHmacHeaders(request, json, baseUri, options);

        using var response = await SendWithTimeoutAsync(httpClient, request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            await DrainAsync(response, cancellationToken);
            throw new BrantaPaymentException(response.StatusCode.ToString());
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (responseBody.Length == 0)
        {
            return null;
        }

        return JsonSerializer.Deserialize<Payment>(responseBody, _jsonOptions);
    }

    public async Task<bool> IsApiKeyValidAsync(BrantaApiOptions? options = null, CancellationToken cancellationToken = default)
    {
        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        var baseUri = _defaultOptions.GetUri(options);
        var apiKey = _defaultOptions.GetApiKey(options)
            ?? throw new BrantaPaymentException("Unauthorized");
        // A key for another environment is not valid here. Say so without a request.
        if (_defaultOptions.CheckApiKeyEnvironment(options, apiKey) != null)
        {
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, "/v2/api-keys/health-check"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await SendWithTimeoutAsync(httpClient, request, cancellationToken);
        await DrainAsync(response, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    // Sends with the service's wall-clock limit. A caller cancel is rethrown as is. A limit that runs out, whether it is
    // ours or the HttpClient's own, is a BrantaPaymentException because a post cannot be reported as a status.
    private async Task<HttpResponseMessage> SendWithTimeoutAsync(
        HttpClient httpClient, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var timeout = _defaultOptions.GetTimeout();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            return await httpClient.SendAsync(request, timeoutSource.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BrantaPaymentException($"Request timed out after {timeout.TotalSeconds:0.###} seconds.", ex);
        }
    }

    private static string BuildSdkHeaderValue()
    {
        var version = typeof(BrantaClient).Assembly.GetName().Version!;
        return $"dotnet/{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";
    }

    private void SetHmacHeaders(HttpRequestMessage request, string json, Uri baseUri, BrantaApiOptions? options)
    {
        var hmacSecret = _defaultOptions.GetHmacSecret(options);
        if (hmacSecret == null) return;

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var baseUrl = baseUri.ToString().TrimEnd('/');
        var message = $"POST|{baseUrl}/v2/payments|{json}|{timestamp}";

        var keyBytes = Encoding.UTF8.GetBytes(hmacSecret);
        var messageBytes = Encoding.UTF8.GetBytes(message);
        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(messageBytes);
        var signature = Convert.ToHexString(hashBytes).ToLowerInvariant();

        request.Headers.Add("X-HMAC-Signature", signature);
        request.Headers.Add("X-HMAC-Timestamp", timestamp);
    }

    private static void VerifyLogoUrls(Uri baseUri, List<Payment> payments)
    {
        var baseOrigin = baseUri.GetLeftPart(UriPartial.Authority);

        foreach (var payment in payments)
        {
            CheckLogoUrl(payment.PlatformLogoUrl, "platformLogoUrl", baseOrigin);
            CheckLogoUrl(payment.PlatformLogoLightUrl, "platformLogoLightUrl", baseOrigin);
            CheckLogoUrl(payment.ParentPlatform?.LogoUrl, "parentPlatform.logoUrl", baseOrigin);
            CheckLogoUrl(payment.ParentPlatform?.LogoLightUrl, "parentPlatform.logoLightUrl", baseOrigin);
            CheckLogoUrl(payment.Brand?.LogoUrl, "brand.logoUrl", baseOrigin);
            CheckLogoUrl(payment.Brand?.LogoLightUrl, "brand.logoLightUrl", baseOrigin);
        }
    }

    private static void CheckLogoUrl(string? logoUrl, string fieldName, string baseOrigin)
    {
        if (string.IsNullOrEmpty(logoUrl)) return;

        if (!Uri.TryCreate(logoUrl, UriKind.Absolute, out var logoUri) ||
            logoUri.GetLeftPart(UriPartial.Authority) != baseOrigin)
        {
            throw new BrantaPaymentException($"{fieldName} domain does not match the configured API domain");
        }
    }

    private static async Task DrainAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content == null) return;
        try
        {
            await response.Content.CopyToAsync(Stream.Null, cancellationToken);
        }
        catch
        {
            // Best-effort drain so the connection can return to the pool.
        }
    }
}
