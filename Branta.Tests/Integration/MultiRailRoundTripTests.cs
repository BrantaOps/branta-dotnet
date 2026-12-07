using Branta;

namespace Branta.Tests.Integration;

/// <summary>
/// Live staging AddPaymentAsync then VerifyAsync for every secret-key rail.
/// Gated like StagingPostTests (BRANTA_RUN_INTEGRATION=1 + BRANTA_API_KEY).
/// </summary>
public class MultiRailRoundTripTests
{
    private const string Deposit = "0xAbCdEf0123456789aBcDeF0123456789AbCdEf01";
    private const string SwappedDeposit = "0x1111111111111111111111111111111111111111";

    private readonly IBrantaService _service = ServiceFactory.Create(BrantaEnvironment.Staging);

    public static IEnumerable<object[]> EvmRails() =>
        DestinationTypes.EvmTokenRails.Select(r => new object[] { r.Type });

    private const string SolanaUsdcRecipient = "H7yyW3Sf7DMRwpovc3DaAsJrkrZ7qxthwdxi45V1EgvA";
    private const string SolanaUsdtRecipient = "DcMXDhhFJnoutz8oisA9XKUZRAarDVDqtpGjAcjxcQYL";

    public static IEnumerable<object[]> SolanaRails() =>
    [
        [DestinationType.UsdcSolana, SolanaUsdcRecipient, SolanaUsdtRecipient],
        [DestinationType.UsdtSolana, SolanaUsdtRecipient, SolanaUsdcRecipient],
    ];

    private const string TronUsdtRecipient = "TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV";
    private const string TronSwappedRecipient = "TD5gsCwxykWsLN9aPrq2TAfNjByuZKYp4E";

    private static string TronUri(DestinationType type, string recipient, string encrypted, string secret)
    {
        var rail = DestinationTypes.TronTokenRails.Single(r => r.Type == type);
        return $"tron:{recipient}?token={rail.Contract}" +
               $"&branta_id={Uri.EscapeDataString(encrypted)}&branta_secret={Uri.EscapeDataString(secret)}";
    }

    private const string TonUsdtRecipient = "EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by";
    private const string TonSwappedRecipient = "UQDYzZmfsrGzhObKJUw4gzdeIxEai3jAFbiGKGwxvxHinf4K";

    private static string TonUri(DestinationType type, string recipient, string encrypted, string secret)
    {
        var rail = DestinationTypes.TonTokenRails.Single(r => r.Type == type);
        return $"ton://transfer/{recipient}?jetton={rail.Master}" +
               $"&branta_id={Uri.EscapeDataString(encrypted)}&branta_secret={Uri.EscapeDataString(secret)}";
    }

    private const string EthDeposit = "0x278297528c32eCa01295B0d2135984d3442ec963";
    private const string EthSwappedDeposit = "0xAb5801a7D398351b8bE11C439e05C5B3259aeC9B";

    private static string NativeEthUri(string recipient, string encrypted, string secret) =>
        $"ethereum:{recipient}@1?value=1000000000000000000" +
        $"&branta_id={Uri.EscapeDataString(encrypted)}&branta_secret={Uri.EscapeDataString(secret)}";

    private static string SolanaUri(DestinationType type, string recipient, string encrypted, string secret)
    {
        var rail = DestinationTypes.SolanaTokenRails.Single(r => r.Type == type);
        return $"solana:{recipient}?spl-token={rail.Mint}&amount=1" +
               $"&branta_id={Uri.EscapeDataString(encrypted)}&branta_secret={Uri.EscapeDataString(secret)}";
    }

    private static string TransferUri(DestinationType type, string address, string encrypted, string secret)
    {
        var rail = DestinationTypes.EvmTokenRails.Single(r => r.Type == type);
        return $"ethereum:{rail.Contract}@{rail.ChainId}/transfer?address={address}&uint256=50000" +
               $"&branta_id={Uri.EscapeDataString(encrypted)}&branta_secret={Uri.EscapeDataString(secret)}";
    }

    [LivePostTheory]
    [MemberData(nameof(EvmRails))]
    public async Task Staging_EvmRoundTrip(DestinationType type)
    {
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(Deposit, type)
            .SetTtl(120)
            .Build());

        var encrypted = added.Payment.Destinations[0].Value;
        Assert.Equal(type, added.Payment.Destinations[0].Type);

        var match = await _service.VerifyAsync(TransferUri(type, Deposit, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Single(match.MatchedDestinations!);
        Assert.Equal(type, match.MatchedDestinations![0].Type);
        Assert.Equal(Deposit, match.MatchedDestinations[0].Value);

        Assert.Equal(
            VerifyStatus.Match,
            (await _service.VerifyAsync(TransferUri(type, Deposit.ToLowerInvariant(), encrypted, added.Secret))).Status);

        var tampered = await _service.VerifyAsync(TransferUri(type, SwappedDeposit, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, tampered.Status);
        Assert.DoesNotContain('#', tampered.VerifyUrl);

        Assert.Equal(
            VerifyStatus.Unknown,
            (await _service.VerifyAsync(TransferUri(type, Deposit, encrypted, Guid.NewGuid().ToString()))).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(Deposit)).Status);
    }

    [LivePostTheory]
    [MemberData(nameof(SolanaRails))]
    public async Task Staging_SolanaRoundTrip(DestinationType type, string recipient, string swapped)
    {
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(recipient, type)
            .SetTtl(120)
            .Build());

        var encrypted = added.Payment.Destinations[0].Value;
        Assert.Equal(type, added.Payment.Destinations[0].Type);

        var match = await _service.VerifyAsync(SolanaUri(type, recipient, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Single(match.MatchedDestinations!);
        Assert.Equal(type, match.MatchedDestinations![0].Type);
        Assert.Equal(recipient, match.MatchedDestinations[0].Value);

        var tampered = await _service.VerifyAsync(SolanaUri(type, swapped, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, tampered.Status);
        Assert.DoesNotContain('#', tampered.VerifyUrl);

        Assert.Equal(
            VerifyStatus.Unknown,
            (await _service.VerifyAsync(SolanaUri(type, recipient, encrypted, Guid.NewGuid().ToString()))).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(recipient)).Status);

        var rail = DestinationTypes.SolanaTokenRails.Single(r => r.Type == type);
        var noBranta = await _service.VerifyAsync($"solana:{recipient}?spl-token={rail.Mint}&amount=1");
        Assert.Equal(VerifyStatus.Unknown, noBranta.Status);
    }

    [LivePostFact]
    public async Task Staging_SolanaDualTokenPayment_BindsOnlyTheScannedToken()
    {
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(SolanaUsdcRecipient, DestinationType.UsdcSolana)
            .AddDestination(SolanaUsdtRecipient, DestinationType.UsdtSolana)
            .SetTtl(180)
            .Build());

        var usdcEncrypted = added.Payment.Destinations.First(d => d.Type == DestinationType.UsdcSolana).Value;

        var usdc = await _service.VerifyAsync(
            SolanaUri(DestinationType.UsdcSolana, SolanaUsdcRecipient, usdcEncrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, usdc.Status);
        Assert.Single(usdc.MatchedDestinations!);
        Assert.Equal(DestinationType.UsdcSolana, usdc.MatchedDestinations![0].Type);

        // branta_id only locates the payment. The mint picks the rail.
        var usdt = await _service.VerifyAsync(
            SolanaUri(DestinationType.UsdtSolana, SolanaUsdtRecipient, usdcEncrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, usdt.Status);
        Assert.Single(usdt.MatchedDestinations!);
        Assert.Equal(DestinationType.UsdtSolana, usdt.MatchedDestinations![0].Type);

        var swapped = await _service.VerifyAsync(
            SolanaUri(DestinationType.UsdcSolana, SolanaUsdtRecipient, usdcEncrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, swapped.Status);
    }

    [LivePostFact]
    public async Task Staging_TronRoundTrip()
    {
        const DestinationType type = DestinationType.UsdtTron;
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(TronUsdtRecipient, type)
            .SetTtl(120)
            .Build());

        var encrypted = added.Payment.Destinations[0].Value;
        Assert.Equal(type, added.Payment.Destinations[0].Type);

        var match = await _service.VerifyAsync(TronUri(type, TronUsdtRecipient, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Single(match.MatchedDestinations!);
        Assert.Equal(type, match.MatchedDestinations![0].Type);
        Assert.Equal(TronUsdtRecipient, match.MatchedDestinations[0].Value);

        var tampered = await _service.VerifyAsync(TronUri(type, TronSwappedRecipient, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, tampered.Status);
        Assert.DoesNotContain('#', tampered.VerifyUrl);

        Assert.Equal(
            VerifyStatus.Unknown,
            (await _service.VerifyAsync(TronUri(type, TronUsdtRecipient, encrypted, Guid.NewGuid().ToString()))).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(TronUsdtRecipient)).Status);

        var rail = DestinationTypes.TronTokenRails.Single(r => r.Type == type);
        var noBranta = await _service.VerifyAsync($"tron:{TronUsdtRecipient}?token={rail.Contract}");
        Assert.Equal(VerifyStatus.Unknown, noBranta.Status);
    }

    [LivePostFact]
    public async Task Staging_TonRoundTrip()
    {
        const DestinationType type = DestinationType.UsdtTon;
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(TonUsdtRecipient, type)
            .SetTtl(120)
            .Build());

        var encrypted = added.Payment.Destinations[0].Value;
        Assert.Equal(type, added.Payment.Destinations[0].Type);

        var match = await _service.VerifyAsync(TonUri(type, TonUsdtRecipient, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Single(match.MatchedDestinations!);
        Assert.Equal(type, match.MatchedDestinations![0].Type);
        Assert.Equal(TonUsdtRecipient, match.MatchedDestinations[0].Value);

        var tampered = await _service.VerifyAsync(TonUri(type, TonSwappedRecipient, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, tampered.Status);
        Assert.DoesNotContain('#', tampered.VerifyUrl);

        Assert.Equal(
            VerifyStatus.Unknown,
            (await _service.VerifyAsync(TonUri(type, TonUsdtRecipient, encrypted, Guid.NewGuid().ToString()))).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(TonUsdtRecipient)).Status);

        var rail = DestinationTypes.TonTokenRails.Single(r => r.Type == type);
        var noBranta = await _service.VerifyAsync($"ton://transfer/{TonUsdtRecipient}?jetton={rail.Master}");
        Assert.Equal(VerifyStatus.Unknown, noBranta.Status);
    }

    [LivePostFact]
    public async Task Staging_NativeEthRoundTrip()
    {
        const DestinationType type = DestinationType.EthEthereum;
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(EthDeposit, type)
            .SetTtl(120)
            .Build());

        var encrypted = added.Payment.Destinations[0].Value;
        Assert.Equal(type, added.Payment.Destinations[0].Type);

        var match = await _service.VerifyAsync(NativeEthUri(EthDeposit, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Single(match.MatchedDestinations!);
        Assert.Equal(type, match.MatchedDestinations![0].Type);
        Assert.Equal(EthDeposit, match.MatchedDestinations[0].Value);

        Assert.Equal(
            VerifyStatus.Match,
            (await _service.VerifyAsync(NativeEthUri(EthDeposit.ToLowerInvariant(), encrypted, added.Secret))).Status);

        var tampered = await _service.VerifyAsync(NativeEthUri(EthSwappedDeposit, encrypted, added.Secret));
        Assert.Equal(VerifyStatus.Tampered, tampered.Status);
        Assert.DoesNotContain('#', tampered.VerifyUrl);

        Assert.Equal(
            VerifyStatus.Unknown,
            (await _service.VerifyAsync(NativeEthUri(EthDeposit, encrypted, Guid.NewGuid().ToString()))).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(EthDeposit)).Status);

        var noBranta = await _service.VerifyAsync($"ethereum:{EthDeposit}@1?value=1000000000000000000");
        Assert.Equal(VerifyStatus.Unknown, noBranta.Status);
    }

    [LivePostFact]
    public async Task Staging_BitcoinRoundTrip()
    {
        const string address = "bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr";
        const string swapped = "bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4";
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(address, DestinationType.BitcoinAddress)
            .SetTtl(120)
            .Build());
        var enc = Uri.EscapeDataString(added.Payment.Destinations[0].Value);

        var match = await _service.VerifyAsync($"bitcoin:{address}?branta_id={enc}&branta_secret={added.Secret}");
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Equal(DestinationType.BitcoinAddress, match.MatchedDestinations![0].Type);
        Assert.Equal(
            VerifyStatus.Tampered,
            (await _service.VerifyAsync($"bitcoin:{swapped}?branta_id={enc}&branta_secret={added.Secret}")).Status);
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync($"bitcoin:{address}")).Status);
    }

    [LivePostFact]
    public async Task Staging_SparkInvoiceRoundTrip()
    {
        // Long enough to be an invoice, with only Bech32 characters. b, i, o, and 1 are not in the set.
        static string Invoice()
        {
            var uniq = Guid.NewGuid().ToString("N");
            var suffix = string.Concat(uniq.Select(c => c is 'b' or 'i' or 'o' or '1' ? 'q' : c));
            return "spark1" + new string('q', 100) + suffix;
        }

        var value = Invoice();
        var added = await _service.AddPaymentAsync(new PaymentBuilder()
            .AddDestination(value, DestinationType.SparkInvoice)
            .SetTtl(180)
            .Build());

        Assert.Equal(DestinationType.SparkInvoice, added.Payment.Destinations[0].Type);
        Assert.NotEqual(value, added.Payment.Destinations[0].Value);

        var match = await _service.VerifyAsync(value);
        Assert.Equal(VerifyStatus.Match, match.Status);
        Assert.Equal(DestinationType.SparkInvoice, match.MatchedDestinations![0].Type);
        Assert.Equal(value.ToLowerInvariant(), match.MatchedDestinations[0].Value.ToLowerInvariant());

        // Different payable value → different derived lookup → unknown (not tampered).
        Assert.Equal(VerifyStatus.Unknown, (await _service.VerifyAsync(Invoice())).Status);
    }
}

internal sealed class LivePostTheoryAttribute : TheoryAttribute
{
    public LivePostTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("BRANTA_RUN_INTEGRATION") != "1")
            Skip = "Live lookups skipped unless BRANTA_RUN_INTEGRATION=1";
        else if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BRANTA_API_KEY")))
            Skip = "Live POST skipped unless BRANTA_API_KEY is set";
    }
}
