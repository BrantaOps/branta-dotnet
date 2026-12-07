using System.Text.Json;
using Branta;
using Microsoft.Extensions.Options;
using Moq;

namespace Branta.Tests.Services;

/// <summary>
/// Spark invoices are a derived-key type. The vectors in Fixtures/spark-invoices.json are shared by every
/// Branta SDK: the ciphertext must match, and a posted invoice must be the deterministic ciphertext.
/// </summary>
public class SparkInvoiceTests
{
    private static readonly AesEncryption Aes = new();

    private const string SparkAddress = "spark1pgssyuuuhnrrdjswal5c3s3rafw9w3y5dd4cjy3duxlf7hjzkp0rqx6dj6mrhu";

    private sealed record CryptoVector(string Name, string Invoice, string Secret, string LookupValue);

    // Shared by every Branta SDK. The crypto vectors pin the derived key and the deterministic ciphertext.
    private static List<CryptoVector> CryptoVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "spark-invoices.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("crypto").EnumerateArray().Select(vector => new CryptoVector(
            vector.GetProperty("name").GetString()!,
            vector.GetProperty("invoice").GetString()!,
            vector.GetProperty("secret").GetString()!,
            vector.GetProperty("lookupValue").GetString()!)).ToList();
    }

    public static IEnumerable<object[]> SharedCryptoVectors() =>
        CryptoVectors().Select(vector => new object[] { vector.Name, vector.Invoice, vector.Secret, vector.LookupValue });

    [Fact]
    public void CryptoFixture_HasTheTwoSharedVectors()
    {
        Assert.Equal(2, CryptoVectors().Count);
    }

    [Theory]
    [MemberData(nameof(SharedCryptoVectors))]
    public void DerivedKey_MatchesEverySdk(string name, string invoice, string secret, string lookupValue)
    {
        var lowered = invoice.ToLowerInvariant();

        Assert.Equal(secret, invoice.ToNormalizedHash());
        Assert.Equal(lookupValue, Aes.Encrypt(lowered, secret, true));
        Assert.Equal(lowered, Aes.Decrypt(lookupValue, secret));
        // The same ciphertext whatever case the invoice was scanned in.
        Assert.Equal(secret, invoice.ToUpperInvariant().ToNormalizedHash());
        Assert.NotEmpty(name);
    }

    [Fact]
    public async Task AddPayment_SparkInvoice_PostsTheDerivedKeyCiphertextAndNoPlaintext()
    {
        var vector = CryptoVectors()[0];
        var (service, posted, _, _, _) = FakeServer();
        var payment = new PaymentBuilder()
            .AddDestination(vector.Invoice, DestinationType.SparkInvoice)
            .SetTtl(3600)
            .Build();

        await service.AddPaymentAsync(payment);

        var submitted = Assert.Single(posted);
        Assert.Equal(DestinationType.SparkInvoice, submitted.Destinations[0].Type);
        Assert.Equal(vector.LookupValue, submitted.Destinations[0].Value);
        var json = JsonSerializer.Serialize(posted);
        Assert.DoesNotContain(vector.Invoice, json);
        Assert.DoesNotContain(vector.Invoice[..40], json);
        // The caller's Payment is unchanged, so a failed post can be retried.
        Assert.Equal(vector.Invoice, payment.Destinations[0].Value);
    }

    [Fact]
    public async Task AddPayment_SparkInvoiceWithoutType_IsDetectedAndEncryptedTheSameWay()
    {
        var vector = CryptoVectors()[1];
        var (service, posted, _, _, _) = FakeServer();
        var payment = new PaymentBuilder().AddDestination(vector.Invoice).Build();

        await service.AddPaymentAsync(payment);

        Assert.Equal(DestinationType.SparkInvoice, posted[0].Destinations[0].Type);
        Assert.Equal(vector.LookupValue, posted[0].Destinations[0].Value);
    }

    [Fact]
    public async Task AddPayment_SparkAddress_ThrowsBecauseItIsNotAnInvoice()
    {
        var (service, posted, _, _, client) = FakeServer();
        var payment = new PaymentBuilder().AddDestination(SparkAddress, DestinationType.SparkInvoice).Build();

        var ex = await Assert.ThrowsAsync<BrantaPaymentException>(() => service.AddPaymentAsync(payment));
        Assert.Contains("cannot be encrypted", ex.Message);
        Assert.Empty(posted);
        client.Verify(
            c => c.PostPaymentAsync(It.IsAny<Payment>(), It.IsAny<BrantaApiOptions?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Equal(SparkAddress, payment.Destinations[0].Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Verify_PostedSparkInvoice_IsAMatch(bool uppercase)
    {
        var vector = CryptoVectors()[0];
        var (service, _, _, _, _) = FakeServer();
        await service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(vector.Invoice, DestinationType.SparkInvoice)
            .Build());

        var scanned = uppercase ? vector.Invoice.ToUpperInvariant() : vector.Invoice;
        var result = await service.VerifyAsync(scanned);

        Assert.Equal(VerifyStatus.Match, result.Status);
        var matched = Assert.Single(result.MatchedDestinations!);
        Assert.Equal(DestinationType.SparkInvoice, matched.Type);
        Assert.Equal(vector.Invoice.ToLowerInvariant(), matched.Value);
    }

    [Fact]
    public async Task Verify_ADifferentInvoice_IsUnknown()
    {
        var vector = CryptoVectors()[0];
        var (service, _, _, _, _) = FakeServer();
        await service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(vector.Invoice, DestinationType.SparkInvoice)
            .Build());

        // Same address and fields, so the invoice differs only in its last character.
        var altered = vector.Invoice[..^1] + (vector.Invoice.EndsWith('v') ? "w" : "v");
        var result = await service.VerifyAsync(altered);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [Fact]
    public async Task Verify_SparkAddress_IsUnknownWithoutALookup()
    {
        var (service, _, _, gets, _) = FakeServer();

        var result = await service.VerifyAsync(SparkAddress);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Empty(gets);
    }

    [Fact]
    public async Task Verify_AtMost100Characters_IsUnknownWithoutALookup()
    {
        var (service, _, _, gets, _) = FakeServer();

        var result = await service.VerifyAsync("spark1" + new string('q', 94));

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Empty(gets);
    }

    [Fact]
    public async Task Verify_SparkUri_IsUnknownWithoutALookup()
    {
        var vector = CryptoVectors()[0];
        var (service, _, _, gets, _) = FakeServer();
        await service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(vector.Invoice, DestinationType.SparkInvoice)
            .Build());
        gets.Clear();

        var result = await service.VerifyAsync($"spark:{vector.Invoice}");

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Empty(gets);
    }

    [Fact]
    public async Task Verify_BitcoinUriWithOnlyASparkParam_IsUnknownWithoutALookup()
    {
        var (service, _, _, gets, _) = FakeServer();
        var invoice = CryptoVectors()[0].Invoice;

        var result = await service.VerifyAsync($"bitcoin:?spark={invoice}");

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Empty(gets);
    }

    [Fact]
    public async Task Verify_HitWithNoDecryptingSparkInvoice_IsUnknown()
    {
        var vector = CryptoVectors()[0];
        var (service, _, stored, _, _) = FakeServer();
        stored[vector.LookupValue] = new Payment
        {
            Destinations = [new Destination { Value = "encrypted-bitcoin", Type = DestinationType.BitcoinAddress, Id = "btc" }]
        };

        var result = await service.VerifyAsync(vector.Invoice);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
        Assert.Null(result.Payments);
    }

    [Fact]
    public async Task Verify_SparkInvoiceDecryptFailure_IsUnknown()
    {
        var vector = CryptoVectors()[0];
        var (service, _, stored, _, _) = FakeServer();
        stored[vector.LookupValue] = new Payment
        {
            Destinations =
            [
                new Destination
                {
                    Value = Aes.Encrypt("not-the-invoice", "different-key", true),
                    Type = DestinationType.SparkInvoice,
                    Id = "spark"
                }
            ]
        };

        var result = await service.VerifyAsync(vector.Invoice);

        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [Fact]
    public async Task Verify_SparkInvoiceDecryptingToADifferentInvoice_IsTampered()
    {
        var vector = CryptoVectors()[0];
        var lowered = vector.Invoice.ToLowerInvariant();
        var other = lowered[..^1] + (lowered.EndsWith('v') ? "w" : "v");
        var (service, _, stored, _, _) = FakeServer();
        stored[vector.LookupValue] = new Payment
        {
            Destinations =
            [
                new Destination
                {
                    Value = Aes.Encrypt(other, vector.Secret, true),
                    Type = DestinationType.SparkInvoice,
                    Id = "spark"
                }
            ]
        };

        var result = await service.VerifyAsync(vector.Invoice);

        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.Payments);
    }

    [Fact]
    public async Task Verify_LightningScheme_LooksUpTheSparkInvoice()
    {
        var vector = CryptoVectors()[0];
        var (service, _, _, _, _) = FakeServer();
        await service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(vector.Invoice, DestinationType.SparkInvoice)
            .Build());

        var result = await service.VerifyAsync($"lightning:{vector.Invoice}");

        Assert.Equal(VerifyStatus.Match, result.Status);
        var matched = Assert.Single(result.MatchedDestinations!);
        Assert.Equal(DestinationType.SparkInvoice, matched.Type);
        Assert.Equal(vector.Invoice.ToLowerInvariant(), matched.Value);
    }

    [Fact]
    public async Task Verify_ArkParam_BindsTheSparkInvoiceByValueFormat()
    {
        const string address = "1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa";
        const string secret = "branta-secret";
        var invoice = "spark1" + new string('q', 120);
        var encAddress = Aes.Encrypt(address, secret, false);
        var encInvoice = Aes.Encrypt(invoice.ToLowerInvariant(), invoice.ToNormalizedHash(), true);
        var (service, _, stored, _, _) = FakeServer();
        stored[encAddress] = new Payment
        {
            Destinations =
            [
                new Destination { Value = encAddress, Type = DestinationType.BitcoinAddress, Id = "btc" },
                new Destination { Value = encInvoice, Type = DestinationType.SparkInvoice, Id = "spark" }
            ]
        };

        var qr = $"bitcoin:{address}?ark={invoice}&branta_id={Uri.EscapeDataString(encAddress)}&branta_secret={secret}";
        var result = await service.VerifyAsync(qr);

        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.Equal(2, result.MatchedDestinations!.Count);
        Assert.Equal(DestinationType.BitcoinAddress, result.MatchedDestinations[0].Type);
        Assert.Equal(DestinationType.SparkInvoice, result.MatchedDestinations[1].Type);
        Assert.Equal(invoice, result.MatchedDestinations[1].Value);
    }

    [Fact]
    public async Task Verify_SparkParam_IsIgnoredAndTheAddressStillMatches()
    {
        const string address = "1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa";
        const string secret = "branta-secret";
        var invoice = "spark1" + new string('q', 120);
        var encAddress = Aes.Encrypt(address, secret, false);
        var (service, _, stored, _, _) = FakeServer();
        stored[encAddress] = new Payment
        {
            Destinations = [new Destination { Value = encAddress, Type = DestinationType.BitcoinAddress, Id = "btc" }]
        };

        var qr = $"bitcoin:{address}?spark={invoice}&branta_id={Uri.EscapeDataString(encAddress)}&branta_secret={secret}";
        var result = await service.VerifyAsync(qr);

        Assert.Equal(VerifyStatus.Match, result.Status);
        var matched = Assert.Single(result.MatchedDestinations!);
        Assert.Equal(DestinationType.BitcoinAddress, matched.Type);
        Assert.Equal(address, matched.Value);
    }

    private static BrantaService Service(IBrantaClient client) =>
        new(
            client,
            new AesEncryption(),
            Options.Create(new BrantaApiOptions { Environment = BrantaEnvironment.Localhost, ApiKey = "test-api-key" }),
            new GuidSecretGenerator());

    private static (BrantaService Service, List<Payment> Posted, Dictionary<string, Payment> Stored, List<string> Gets, Mock<IBrantaClient> Client) FakeServer()
    {
        var stored = new Dictionary<string, Payment>();
        var posted = new List<Payment>();
        var gets = new List<string>();
        var client = new Mock<IBrantaClient>();
        client.Setup(c => c.GetPaymentsAsync(It.IsAny<string>(), It.IsAny<BrantaApiOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<string, BrantaApiOptions?, CancellationToken>((lookup, _, _) => gets.Add(lookup))
            .ReturnsAsync((string lookup, BrantaApiOptions? _, CancellationToken _) =>
                stored.TryGetValue(lookup, out var payment) ? [Clone(payment)] : []);
        client.Setup(c => c.PostPaymentAsync(It.IsAny<Payment>(), It.IsAny<BrantaApiOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment payment, BrantaApiOptions? _, CancellationToken _) =>
            {
                posted.Add(Clone(payment));
                foreach (var destination in payment.Destinations)
                    stored[destination.Value] = Clone(payment);
                return Clone(payment);
            });
        return (Service(client.Object), posted, stored, gets, client);
    }

    private static Payment Clone(Payment payment) => new()
    {
        Description = payment.Description,
        Ttl = payment.Ttl,
        Metadata = payment.Metadata,
        Destinations = payment.Destinations.Select(destination => new Destination
        {
            Value = destination.Value,
            Type = destination.Type,
            Id = destination.Id,
            IsEncrypted = destination.IsEncrypted,
            IsPrimary = destination.IsPrimary,
            EncryptedDek = destination.EncryptedDek,
        }).ToList(),
    };
}
