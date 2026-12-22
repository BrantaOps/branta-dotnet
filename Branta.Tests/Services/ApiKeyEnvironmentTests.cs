using System.Net;
using System.Text;
using Branta;
using Microsoft.Extensions.DependencyInjection;

namespace Branta.Tests.Services;

/// <summary>
/// The 5.0 API key and environment check, the API hosts, and the HTTP timeout, all through the real
/// <see cref="BrantaService"/> and <see cref="BrantaClient"/> with a fake transport.
/// </summary>
public class ApiKeyEnvironmentTests
{
    private const string LiveKey = "branta_live_0123456789abcdef";
    private const string StagingKey = "branta_staging_0123456789abcdef";
    private const string DevKey = "branta_dev_0123456789abcdef";
    private const string LegacyKey = "0123456789abcdef0123456789abcdef";

    private const string Address = "bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr";
    private const string ScanUri = $"bitcoin:{Address}?branta_id=abc&branta_secret=secret";

    private sealed class RecordingHandler(HttpStatusCode status = HttpStatusCode.OK, string body = """{"destinations":[]}""") : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    // Never answers. Ends only when the request is canceled.
    private sealed class HangingHandler : HttpMessageHandler
    {
        public int Calls;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }

    private sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw exception;
    }

    private sealed class FixedFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static BrantaService NewService(HttpMessageHandler handler, BrantaApiOptions options)
        => new(options, new FixedFactory(handler));

    private static Payment NewPayment() => new PaymentBuilder()
        .AddDestination(Address, DestinationType.BitcoinAddress)
        .Build();

    private static string KeyFor(BrantaEnvironment environment) => environment switch
    {
        BrantaEnvironment.Production => LiveKey,
        BrantaEnvironment.Staging => StagingKey,
        _ => DevKey,
    };

    public static IEnumerable<object[]> Environments() =>
        Enum.GetValues<BrantaEnvironment>().Select(e => new object[] { e });

    public static IEnumerable<object[]> MismatchedPairs() =>
        from keyEnvironment in Enum.GetValues<BrantaEnvironment>()
        from environment in Enum.GetValues<BrantaEnvironment>()
        where keyEnvironment != environment
        select new object[] { keyEnvironment, environment };

    // Hosts

    [Theory]
    [InlineData(BrantaEnvironment.Production, "https://api.branta.pro")]
    [InlineData(BrantaEnvironment.Staging, "https://api.staging.branta.pro")]
    [InlineData(BrantaEnvironment.Localhost, "http://localhost:3000")]
    public async Task Requests_GoToTheApiHosts(BrantaEnvironment environment, string host)
    {
        var handler = new RecordingHandler(body: "[]");
        var service = NewService(handler, new BrantaApiOptions { Environment = environment });

        var result = await service.VerifyAsync(ScanUri);

        var request = Assert.Single(handler.Requests);
        Assert.Equal($"{host}/v2/payments/abc", request.RequestUri!.ToString());
        Assert.StartsWith($"{host}/v2/verify/abc", result.VerifyUrl);
    }

    [Fact]
    public async Task LogoUrls_AreCheckedAgainstTheApiHost()
    {
        var logo = "https://api.branta.pro/rails/logo.png";
        var handler = new RecordingHandler(body: $$"""[{"destinations":[],"platform_logo_url":"{{logo}}"}]""");
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production });
        // Same origin as the API: accepted (no payment binds, so the status is unknown, not an error).
        Assert.Equal(VerifyStatus.Unknown, (await service.VerifyAsync(ScanUri)).Status);

        var oldHost = new RecordingHandler(body: """[{"destinations":[],"platform_logo_url":"https://guardrail.branta.pro/logo.png"}]""");
        var oldHostService = NewService(oldHost, new BrantaApiOptions { Environment = BrantaEnvironment.Production });
        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => oldHostService.VerifyAsync(ScanUri));
        Assert.Contains("platformLogoUrl", ex.Message);
    }

    [Fact]
    public async Task UnsetEnvironment_IsStaging()
    {
        var handler = new RecordingHandler(body: "[]");
        var service = NewService(handler, new BrantaApiOptions());

        var result = await service.VerifyAsync(ScanUri);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("api.staging.branta.pro", request.RequestUri!.Host);
        Assert.StartsWith("https://api.staging.branta.pro/v2/verify/abc", result.VerifyUrl);
    }

    // Prefix to environment

    [Theory]
    [InlineData(LiveKey, BrantaEnvironment.Production)]
    [InlineData(StagingKey, BrantaEnvironment.Staging)]
    [InlineData(DevKey, BrantaEnvironment.Localhost)]
    [InlineData("branta_live_", BrantaEnvironment.Production)]
    [InlineData("branta_staging_", BrantaEnvironment.Staging)]
    [InlineData("branta_dev_", BrantaEnvironment.Localhost)]
    public void GetKeyEnvironment_MapsThePrefixToItsEnvironment(string key, BrantaEnvironment expected)
    {
        Assert.Equal(expected, key.GetKeyEnvironment());
    }

    [Theory]
    [InlineData("")]
    [InlineData(LegacyKey)]
    [InlineData("BRANTA_LIVE_0123")]
    [InlineData("Branta_Staging_0123")]
    [InlineData("branta_Dev_0123")]
    [InlineData(" branta_live_0123")]
    [InlineData("branta_live0123")]
    [InlineData("branta_prod_0123")]
    [InlineData("xbranta_live_0123")]
    [InlineData("branta_live")]
    public void GetKeyEnvironment_IsNullWithoutAnExactPrefix(string key)
    {
        Assert.Null(key.GetKeyEnvironment());
    }

    [Fact]
    public void GetLabel_NamesEachEnvironment_AndRejectsAnUnknownOne()
    {
        Assert.Equal("Production", BrantaEnvironment.Production.GetLabel());
        Assert.Equal("Staging", BrantaEnvironment.Staging.GetLabel());
        Assert.Equal("Localhost", BrantaEnvironment.Localhost.GetLabel());
        Assert.Throws<ArgumentException>(() => ((BrantaEnvironment)99).GetLabel());
        Assert.Throws<ArgumentException>(() => ((BrantaEnvironment)99).GetUrl());
    }

    // AddPayment

    [Theory]
    [MemberData(nameof(Environments))]
    public async Task AddPayment_MatchingKey_Posts(BrantaEnvironment environment)
    {
        var handler = new RecordingHandler();
        var key = KeyFor(environment);
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = key });

        var result = await service.AddPaymentAsync(NewPayment());

        Assert.NotNull(result);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.StartsWith(environment.GetUrl(), request.RequestUri!.ToString());
        Assert.Equal($"Bearer {key}", request.Headers.Authorization!.ToString());
    }

    [Theory]
    [MemberData(nameof(MismatchedPairs))]
    public async Task AddPayment_WrongEnvironment_ThrowsBeforeAnyRequest(BrantaEnvironment keyEnvironment, BrantaEnvironment environment)
    {
        var handler = new RecordingHandler();
        var key = KeyFor(keyEnvironment);
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = key });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Empty(handler.Requests);
        Assert.Equal(BrantaPaymentErrorReason.ApiKeyWrongEnvironment, ex.Reason);
        Assert.Equal("api_key_wrong_environment", ex.ReasonCode);
        Assert.Equal(
            $"This API key was issued for {keyEnvironment} but the SDK is set to {environment}. Use a {environment} key, or change the environment.",
            ex.Message);
        Assert.DoesNotContain(key, ex.Message);
        Assert.DoesNotContain("0123456789abcdef", ex.ToString());
    }

    [Fact]
    public async Task AddPayment_WrongEnvironment_MessageIsExact()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = LiveKey });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Equal(
            "This API key was issued for Production but the SDK is set to Staging. Use a Staging key, or change the environment.",
            ex.Message);
    }

    [Fact]
    public async Task AddPayment_UnsetEnvironment_IsCheckedAsStaging()
    {
        var handler = new RecordingHandler();

        var staging = NewService(handler, new BrantaApiOptions { ApiKey = StagingKey });
        await staging.AddPaymentAsync(NewPayment());
        Assert.Single(handler.Requests);
        Assert.Equal("api.staging.branta.pro", handler.Requests[0].RequestUri!.Host);

        var live = NewService(handler, new BrantaApiOptions { ApiKey = LiveKey });
        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => live.AddPaymentAsync(NewPayment()));
        Assert.Equal(BrantaPaymentErrorReason.ApiKeyWrongEnvironment, ex.Reason);
        Assert.Equal(
            "This API key was issued for Production but the SDK is set to Staging. Use a Staging key, or change the environment.",
            ex.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task AddPayment_PerCallEnvironment_IsTheOneChecked()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production, ApiKey = LiveKey });

        // The default matches the key, but this call goes to staging.
        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() =>
            service.AddPaymentAsync(NewPayment(), new BrantaApiOptions { Environment = BrantaEnvironment.Staging }));
        Assert.Equal(BrantaPaymentErrorReason.ApiKeyWrongEnvironment, ex.Reason);
        Assert.Contains("issued for Production but the SDK is set to Staging", ex.Message);
        Assert.Empty(handler.Requests);

        // The default does not match the key, but this call goes where the key was issued.
        var stagingDefault = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = LiveKey });
        await stagingDefault.AddPaymentAsync(NewPayment(), new BrantaApiOptions { Environment = BrantaEnvironment.Production });
        var request = Assert.Single(handler.Requests);
        Assert.Equal("api.branta.pro", request.RequestUri!.Host);
    }

    [Fact]
    public async Task AddPayment_PerCallKey_IsTheOneChecked()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() =>
            service.AddPaymentAsync(NewPayment(), new BrantaApiOptions { ApiKey = LiveKey }));
        Assert.Equal(BrantaPaymentErrorReason.ApiKeyWrongEnvironment, ex.Reason);
        Assert.DoesNotContain(LiveKey, ex.Message);
        Assert.Empty(handler.Requests);

        await service.AddPaymentAsync(NewPayment(), new BrantaApiOptions { ApiKey = "branta_staging_override" });
        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer branta_staging_override", request.Headers.Authorization!.ToString());
    }

    [Theory]
    [MemberData(nameof(Environments))]
    public async Task AddPayment_UnprefixedKey_IsNeverChecked(BrantaEnvironment environment)
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = LegacyKey });

        await service.AddPaymentAsync(NewPayment());

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("BRANTA_LIVE_0123")]
    [InlineData("Branta_live_0123")]
    [InlineData("branta_live0123")]
    public async Task AddPayment_PrefixInTheWrongCase_IsTreatedAsUnprefixed(string key)
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = key });

        await service.AddPaymentAsync(NewPayment());

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task AddPayment_MissingKey_IsUnauthorizedBeforeAnyRequest()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Equal("Unauthorized", ex.Message);
        Assert.Null(ex.Reason);
        Assert.Null(ex.ReasonCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task AddPayment_ServerErrors_HaveNoReason()
    {
        var handler = new RecordingHandler(HttpStatusCode.Unauthorized);
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Equal("Unauthorized", ex.Message);
        Assert.Null(ex.Reason);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task AddPayment_WrongEnvironment_LeavesTheCallersPaymentReusable()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production, ApiKey = StagingKey });
        var payment = NewPayment();
        var id = payment.Destinations[0].Id;

        await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(payment));

        Assert.Equal(Address, payment.Destinations[0].Value);
        Assert.Equal(id, payment.Destinations[0].Id);

        // Fix the environment and the same payment posts.
        var fixedService = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey });
        await fixedService.AddPaymentAsync(payment);
        Assert.Single(handler.Requests);
    }

    // IsApiKeyValid

    [Theory]
    [MemberData(nameof(MismatchedPairs))]
    public async Task IsApiKeyValid_WrongEnvironment_IsFalseWithoutARequest(BrantaEnvironment keyEnvironment, BrantaEnvironment environment)
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = KeyFor(keyEnvironment) });

        Assert.False(await service.IsApiKeyValidAsync());

        Assert.Empty(handler.Requests);
    }

    [Theory]
    [MemberData(nameof(Environments))]
    public async Task IsApiKeyValid_MatchingKey_AsksTheServer(BrantaEnvironment environment)
    {
        var handler = new RecordingHandler();
        var key = KeyFor(environment);
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = key });

        Assert.True(await service.IsApiKeyValidAsync());

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"{environment.GetUrl()}/v2/api-keys/health-check", request.RequestUri!.ToString());
        Assert.Equal($"Bearer {key}", request.Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task IsApiKeyValid_MatchingKeyTheServerRejects_IsFalseAfterARequest()
    {
        var handler = new RecordingHandler(HttpStatusCode.Unauthorized);
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production, ApiKey = LiveKey });

        Assert.False(await service.IsApiKeyValidAsync());

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task IsApiKeyValid_UnprefixedKey_IsNotChecked()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production, ApiKey = LegacyKey });

        Assert.True(await service.IsApiKeyValidAsync());

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task IsApiKeyValid_PerCallOverrides_AreChecked()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production, ApiKey = LiveKey });

        Assert.False(await service.IsApiKeyValidAsync(new BrantaApiOptions { Environment = BrantaEnvironment.Staging }));
        Assert.False(await service.IsApiKeyValidAsync(new BrantaApiOptions { ApiKey = StagingKey }));
        Assert.Empty(handler.Requests);

        Assert.True(await service.IsApiKeyValidAsync(new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey }));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task IsApiKeyValid_UnsetEnvironment_IsCheckedAsStaging()
    {
        var handler = new RecordingHandler();

        Assert.False(await NewService(handler, new BrantaApiOptions { ApiKey = LiveKey }).IsApiKeyValidAsync());
        Assert.Empty(handler.Requests);

        Assert.True(await NewService(handler, new BrantaApiOptions { ApiKey = StagingKey }).IsApiKeyValidAsync());
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task IsApiKeyValid_MissingKey_IsUnauthorized()
    {
        var handler = new RecordingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Production });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.IsApiKeyValidAsync());

        Assert.Equal("Unauthorized", ex.Message);
        Assert.Null(ex.Reason);
        Assert.Empty(handler.Requests);
    }

    // Verify

    [Theory]
    [MemberData(nameof(MismatchedPairs))]
    public async Task Verify_SendsNoKey_AndIsNotChecked(BrantaEnvironment keyEnvironment, BrantaEnvironment environment)
    {
        var handler = new RecordingHandler(body: "[]");
        var service = NewService(handler, new BrantaApiOptions { Environment = environment, ApiKey = KeyFor(keyEnvironment) });

        var result = await service.VerifyAsync(ScanUri);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Null(request.Headers.Authorization);
    }

    // BrantaPaymentException

    [Fact]
    public void BrantaPaymentException_HasNoReasonUnlessGivenOne()
    {
        var plain = new BrantaPaymentException("boom");
        Assert.Null(plain.Reason);
        Assert.Null(plain.ReasonCode);

        var inner = new InvalidOperationException("inner");
        var wrapped = new BrantaPaymentException("boom", inner);
        Assert.Same(inner, wrapped.InnerException);
        Assert.Null(wrapped.Reason);

        var reasoned = new BrantaPaymentException("boom", BrantaPaymentErrorReason.ApiKeyWrongEnvironment);
        Assert.Equal(BrantaPaymentErrorReason.ApiKeyWrongEnvironment, reasoned.Reason);
        Assert.Equal("api_key_wrong_environment", reasoned.ReasonCode);

        var unnamed = new BrantaPaymentException("boom", (BrantaPaymentErrorReason)99);
        Assert.Null(unnamed.ReasonCode);
    }

    // Timeout

    [Fact]
    public void GetTimeout_DefaultsToThirtySeconds()
    {
        Assert.Null(new BrantaApiOptions().Timeout);
        Assert.Equal(TimeSpan.FromSeconds(30), BrantaExtensions.DefaultTimeout);
        Assert.Equal(TimeSpan.FromSeconds(30), new BrantaApiOptions().GetTimeout());
        Assert.Equal(TimeSpan.FromSeconds(30), ((BrantaApiOptions?)null).GetTimeout());
    }

    [Fact]
    public void GetTimeout_UsesAPositiveValue()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), new BrantaApiOptions { Timeout = TimeSpan.FromSeconds(5) }.GetTimeout());
        Assert.Equal(TimeSpan.FromMilliseconds(1), new BrantaApiOptions { Timeout = TimeSpan.FromMilliseconds(1) }.GetTimeout());
        Assert.Equal(TimeSpan.FromMinutes(10), new BrantaApiOptions { Timeout = TimeSpan.FromMinutes(10) }.GetTimeout());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5000)]
    public void GetTimeout_ZeroOrNegative_MeansTheDefault(int milliseconds)
    {
        var options = new BrantaApiOptions { Timeout = TimeSpan.FromMilliseconds(milliseconds) };

        Assert.Equal(TimeSpan.FromSeconds(30), options.GetTimeout());
    }

    [Fact]
    public void GetTimeout_InfiniteTimeSpan_MeansTheDefault_NotNoLimit()
    {
        var options = new BrantaApiOptions { Timeout = Timeout.InfiniteTimeSpan };

        Assert.Equal(TimeSpan.FromSeconds(30), options.GetTimeout());
    }

    [Fact]
    public void GetTimeout_TooLong_IsCappedAtWhatTheHttpStackAccepts()
    {
        var max = TimeSpan.FromMilliseconds(int.MaxValue);

        Assert.Equal(max, new BrantaApiOptions { Timeout = TimeSpan.FromDays(365) }.GetTimeout());
        Assert.Equal(max, new BrantaApiOptions { Timeout = TimeSpan.MaxValue }.GetTimeout());
        // The capped value is one HttpClient and CancelAfter really take.
        using var client = new HttpClient { Timeout = new BrantaApiOptions { Timeout = TimeSpan.MaxValue }.GetTimeout() };
        using var source = new CancellationTokenSource();
        source.CancelAfter(new BrantaApiOptions { Timeout = TimeSpan.MaxValue }.GetTimeout());
    }

    [Fact]
    public void TheDefaultHttpClient_LeavesTheLimitToBrantaClient()
    {
        var factoryType = typeof(BrantaService).GetNestedType("DefaultHttpClientFactory", System.Reflection.BindingFlags.NonPublic)!;
        var factory = (IHttpClientFactory)Activator.CreateInstance(factoryType)!;

        // Every limit comes from BrantaApiOptions.Timeout, enforced per call, so a later change to the option counts.
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.CreateClient("").Timeout);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(10)]
    public void ConfigureBrantaServices_DoesNotChangeTheTimeoutOfOtherHttpClients(int? seconds)
    {
        var options = new BrantaApiOptions
        {
            Environment = BrantaEnvironment.Localhost,
            Timeout = seconds is null ? null : TimeSpan.FromSeconds(seconds.Value),
        };
        using var provider = new ServiceCollection().ConfigureBrantaServices(options).BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();

        // The framework default (100 seconds), the same as without Branta.
        Assert.Equal(TimeSpan.FromSeconds(100), factory.CreateClient().Timeout);
        Assert.Equal(TimeSpan.FromSeconds(100), factory.CreateClient("some-other-client").Timeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.CreateClient(BrantaClient.HttpClientName).Timeout);
    }

    [Fact]
    public void ConfigureBrantaServices_KeepsAnotherClientsOwnTimeout()
    {
        var services = new ServiceCollection();
        services.AddHttpClient("mine", client => client.Timeout = TimeSpan.FromSeconds(3));
        services.ConfigureBrantaServices(new BrantaApiOptions { Environment = BrantaEnvironment.Localhost, Timeout = TimeSpan.FromSeconds(10) });
        using var provider = services.BuildServiceProvider();

        Assert.Equal(TimeSpan.FromSeconds(3), provider.GetRequiredService<IHttpClientFactory>().CreateClient("mine").Timeout);
    }

    [Fact]
    public async Task ConfigureBrantaServices_ServiceEnforcesTheTimeout()
    {
        var handler = new HangingHandler();
        var services = new ServiceCollection();
        services.ConfigureBrantaServices(new BrantaApiOptions
        {
            Environment = BrantaEnvironment.Staging,
            Timeout = TimeSpan.FromMilliseconds(100),
        });
        services.AddHttpClient(BrantaClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IBrantaService>();

        var result = await service.VerifyAsync(ScanUri);

        Assert.Equal(VerifyStatus.Incomplete, result.Status);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Verify_TimesOut_AsIncomplete()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, Timeout = TimeSpan.FromMilliseconds(100) });

        var result = await service.VerifyAsync(ScanUri);

        Assert.Equal(VerifyStatus.Incomplete, result.Status);
        Assert.StartsWith("https://api.staging.branta.pro/v2/verify/abc", result.VerifyUrl);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Verify_HttpClientTimeout_IsIncomplete()
    {
        // What a real HttpClient throws when its own Timeout runs out.
        var timeout = new TaskCanceledException("timed out", new TimeoutException());
        var service = NewService(new ThrowingHandler(timeout), new BrantaApiOptions { Environment = BrantaEnvironment.Staging });

        var result = await service.VerifyAsync(ScanUri);

        Assert.Equal(VerifyStatus.Incomplete, result.Status);
    }

    [Fact]
    public async Task Verify_CallerCancel_IsStillRethrown()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.VerifyAsync(ScanUri, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task AddPayment_TimesOut_Throws()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions
        {
            Environment = BrantaEnvironment.Staging,
            ApiKey = StagingKey,
            Timeout = TimeSpan.FromMilliseconds(100),
        });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Contains("timed out", ex.Message);
        Assert.Null(ex.Reason);
        Assert.IsAssignableFrom<OperationCanceledException>(ex.InnerException);
        Assert.DoesNotContain(StagingKey, ex.Message);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task AddPayment_HttpClientTimeout_Throws()
    {
        var timeout = new TaskCanceledException("timed out", new TimeoutException());
        var service = NewService(new ThrowingHandler(timeout), new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(NewPayment()));

        Assert.Contains("timed out", ex.Message);
        Assert.Same(timeout, ex.InnerException);
    }

    [Fact]
    public async Task AddPayment_CallerCancel_IsNotWrapped()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = StagingKey });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.AddPaymentAsync(NewPayment(), cancellationToken: cts.Token));
    }

    [Fact]
    public async Task IsApiKeyValid_TimesOut_Throws()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions
        {
            Environment = BrantaEnvironment.Staging,
            ApiKey = StagingKey,
            Timeout = TimeSpan.FromMilliseconds(100),
        });

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.IsApiKeyValidAsync());

        Assert.Contains("timed out", ex.Message);
        Assert.Null(ex.Reason);
    }

    [Fact]
    public async Task Timeout_IsReadFromTheServiceOptions_NotPerCall()
    {
        var handler = new HangingHandler();
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, Timeout = TimeSpan.FromMilliseconds(100) });

        // A per-call Timeout of an hour must not stretch the limit the service was built with.
        var started = DateTime.UtcNow;
        var result = await service.VerifyAsync(ScanUri, new BrantaApiOptions { Timeout = TimeSpan.FromHours(1) });

        Assert.Equal(VerifyStatus.Incomplete, result.Status);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Timeout_DoesNotCutOffAFastCall()
    {
        var handler = new RecordingHandler(body: "[]");
        var service = NewService(handler, new BrantaApiOptions { Environment = BrantaEnvironment.Staging, Timeout = TimeSpan.FromSeconds(10) });

        var result = await service.VerifyAsync(ScanUri);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Single(handler.Requests);
    }
}
