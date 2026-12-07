using System.Text.Json;
using Branta;

namespace Branta.Tests.Classes;

public class QRParserTests
{
    [Fact]
    public void QRParser_BitcoinUri_SetsBitcoinAddressTypeAndDestination()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa");

        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey);
        Assert.Equal([DestinationType.BitcoinAddress], result.ExpectedSecretKeyTypes);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.OnChainEncryptionSecret);
    }

    private const string BaseUsdc = "0x833589fCD6eDb6E08f4c7C32D4f71b54bdA02913";
    private const string Deposit = "0x1111111111111111111111111111111111111111";

    public static IEnumerable<object[]> EvmRails() =>
        DestinationTypes.EvmTokenRails.Select(r => new object[] { r.Type });

    [Fact]
    public void QRParser_Erc681Transfer_BindsTheDepositAndOneToken()
    {
        var result = new QRParser(
            $"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}&uint256=1000000&branta_id=abc%2Bdef%3D&branta_secret=1234");

        Assert.Equal(Deposit, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey);
        Assert.Equal([DestinationType.UsdcBase], result.ExpectedSecretKeyTypes);
        Assert.Equal("abc+def=", result.OnChainEncryptionText);
        Assert.Equal("1234", result.OnChainEncryptionSecret);
    }

    [Theory]
    [MemberData(nameof(EvmRails))]
    public void QRParser_Erc681_EveryRailBindsItsOwnType(DestinationType type)
    {
        var rail = DestinationTypes.EvmTokenRails.Single(r => r.Type == type);
        var result = new QRParser(
            $"ethereum:{rail.Contract}@{rail.ChainId}/transfer?address={Deposit}&branta_id=a&branta_secret=b");

        Assert.Equal(Deposit, result.Destination);
        Assert.Equal(type, result.DestinationType);
        Assert.Equal([type], result.ExpectedSecretKeyTypes);
    }

    [Fact]
    public void QRParser_Erc681_ContractMatchesCaseInsensitively()
    {
        var result = new QRParser($"ethereum:{BaseUsdc.ToLowerInvariant()}@8453/transfer?address={Deposit}");

        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("50000000")]
    [InlineData("999999999999999999999")]
    public void QRParser_Erc681_Uint256IsNotPartOfTheBinding(string amount)
    {
        var result = new QRParser($"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}&uint256={amount}");

        Assert.Equal(Deposit, result.Destination);
        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
    }

    [Theory]
    [InlineData("ethereum:/{0}@8453/transfer?address={1}")]
    [InlineData("ETHEREUM:{0}@8453/transfer?address={1}")]
    public void QRParser_Erc681_ToleratesOneLeadingSlashAndUpperCaseScheme(string template)
    {
        var result = new QRParser(string.Format(template, BaseUsdc, Deposit));

        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
    }

    [Fact]
    public void QRParser_Erc681_AcceptsUpperCase0xDepositPrefix()
    {
        var result = new QRParser($"ethereum:{BaseUsdc}@8453/transfer?address=0X{Deposit[2..]}");

        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
    }

    [Fact]
    public void QRParser_Erc681_FirstAddressParamWins()
    {
        var result = new QRParser($"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}&address=0x{new string('f', 40)}");

        Assert.Equal(Deposit, result.Destination);
    }

    [Fact]
    public void QRParser_Erc681_PercentEncodedAmpersandStaysInsideBrantaId()
    {
        var result = new QRParser(
            $"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}&branta_id=a%26b&branta_secret=s");

        Assert.Equal("a&b", result.OnChainEncryptionText);
        Assert.Equal("s", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_Erc681_ParamsInTheFragmentAreNotRead()
    {
        var result = new QRParser(
            $"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}#&branta_id=abc&branta_secret=1234");

        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
        Assert.Null(result.OnChainEncryptionText);
        Assert.False(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_Erc681_AQueryAfterAFragmentIsNotRead()
    {
        var result = new QRParser(
            $"ethereum:{BaseUsdc}@8453/transfer#x?address={Deposit}&branta_id=a&branta_secret=b");

        Assert.Null(result.DestinationType);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.ExpectedSecretKeyTypes);
    }

    [Fact]
    public void QRParser_Erc681_AFragmentAfterTheQueryIsDropped()
    {
        var result = new QRParser(
            $"ethereum:{BaseUsdc}@8453/transfer?address={Deposit}&branta_id=a&branta_secret=b#address=0x2");

        Assert.Equal(Deposit, result.Destination);
        Assert.Equal("a", result.OnChainEncryptionText);
        Assert.Equal("b", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_BitcoinQueryAfterAFragmentIsNotRead()
    {
        var afterFragment = new QRParser("bitcoin:bc1qtest#x?branta_id=a&branta_secret=b");
        Assert.Null(afterFragment.OnChainEncryptionText);

        var beforeFragment = new QRParser("bitcoin:bc1qtest?branta_id=a&branta_secret=b#frag");
        Assert.Equal("b", beforeFragment.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_Erc681_ChainIdBeyond15DigitsIsUntyped()
    {
        var result = new QRParser($"ethereum:{BaseUsdc}@{new string('9', 5000)}/transfer?address={Deposit}");

        Assert.Null(result.DestinationType);
    }

    [Fact]
    public void QRParser_Erc681_LeadingZeroChainIdStillSelectsTheRail()
    {
        var result = new QRParser($"ethereum:{BaseUsdc}@{new string('0', 4500)}8453/transfer?address={Deposit}");

        Assert.Equal(DestinationType.UsdcBase, result.DestinationType);
    }

    public static IEnumerable<object[]> UnsupportedErc681Forms()
    {
        var tail = $"address={Deposit}&branta_id=abc&branta_secret=1234";
        string[] forms =
        [
            // No chain id.
            $"ethereum:{BaseUsdc}/transfer?{tail}",
            // Payment-request prefix and ENS-style forms.
            $"ethereum:pay-{BaseUsdc}@8453/transfer?{tail}",
            $"ethereum:vitalik.eth@8453/transfer?{tail}",
            // // makes the contract an authority, not a path.
            $"ethereum://{BaseUsdc}@8453/transfer?{tail}",
            // Only transfer is a payment.
            $"ethereum:{BaseUsdc}@8453/approve?{tail}",
            $"ethereum:{BaseUsdc}@8453/transferFrom?{tail}",
            // Path parameters after the function name.
            $"ethereum:{BaseUsdc}@8453/transfer;x=1?{tail}",
            // Chain id forms that are not plain digits.
            $"ethereum:{BaseUsdc}@0x2105/transfer?{tail}",
            $"ethereum:{BaseUsdc}@-8453/transfer?{tail}",
            $"ethereum:{BaseUsdc}@+8453/transfer?{tail}",
            $"ethereum:{BaseUsdc}@/transfer?{tail}",
            // No address, a truncated address, or an ENS recipient.
            $"ethereum:{BaseUsdc}@8453/transfer?branta_id=abc&branta_secret=1234",
            $"ethereum:{BaseUsdc}@8453/transfer?address=0x1234&branta_id=abc&branta_secret=1234",
            $"ethereum:{BaseUsdc}@8453/transfer?address=vitalik.eth&branta_id=abc&branta_secret=1234",
            // Unknown contract and the right contract on the wrong chain.
            $"ethereum:0x{new string('2', 40)}@8453/transfer?{tail}",
            $"ethereum:{BaseUsdc}@1/transfer?{tail}",
        ];
        return forms.Select(f => new object[] { f });
    }

    [Theory]
    [MemberData(nameof(UnsupportedErc681Forms))]
    public void QRParser_Erc681_UnsupportedFormsDoNotBind(string qr)
    {
        var result = new QRParser(qr);

        Assert.Null(result.DestinationType);
        Assert.Null(result.ExpectedSecretKeyTypes);
        Assert.Null(result.OnChainEncryptionText);
        Assert.False(result.Destinations[0].SecretKey);
    }

    private const string SolanaRecipient = "DcMXDhhFJnoutz8oisA9XKUZRAarDVDqtpGjAcjxcQYL";
    private const string UsdcMint = "EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v";
    private const string UsdtMint = "Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB";

    public static IEnumerable<object[]> SolanaRails() =>
        DestinationTypes.SolanaTokenRails.Select(r => new object[] { r.Type });

    [Theory]
    [MemberData(nameof(SolanaRails))]
    public void QRParser_SolanaPay_EveryRailBindsTheRecipientAndOneType(DestinationType type)
    {
        var rail = DestinationTypes.SolanaTokenRails.Single(r => r.Type == type);
        var result = new QRParser(
            $"solana:{SolanaRecipient}?spl-token={rail.Mint}&amount=50.0&branta_id=abc%2Bdef%3D&branta_secret=sec");

        Assert.Equal(SolanaRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal(type, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey);
        Assert.Equal([type], result.ExpectedSecretKeyTypes);
        Assert.Equal("abc+def=", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_SolanaPay_MintsSelectUsdcAndUsdt()
    {
        Assert.Equal(DestinationType.UsdcSolana, new QRParser($"solana:{SolanaRecipient}?spl-token={UsdcMint}").DestinationType);
        Assert.Equal(DestinationType.UsdtSolana, new QRParser($"solana:{SolanaRecipient}?spl-token={UsdtMint}").DestinationType);
    }

    [Fact]
    public void QRParser_SolanaPay_SchemeAndKeysAreCaseInsensitive_FirstRepeatedKeyWins()
    {
        var result = new QRParser(
            $"SOLANA:{SolanaRecipient}?SPL-Token={UsdtMint}&spl-token={UsdcMint}&Branta_Id=id&BRANTA_SECRET=sec&branta_id=other");

        Assert.Equal(SolanaRecipient, result.Destination);
        Assert.Equal(DestinationType.UsdtSolana, result.DestinationType);
        Assert.Equal("id", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("999999")]
    public void QRParser_SolanaPay_AmountIsNotPartOfTheBinding(string amount)
    {
        var result = new QRParser(
            $"solana:{SolanaRecipient}?spl-token={UsdtMint}&amount={amount}&branta_id=abc&branta_secret=1234");

        Assert.Equal(SolanaRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal([DestinationType.UsdtSolana], result.ExpectedSecretKeyTypes);
    }

    [Fact]
    public void QRParser_SolanaPay_FragmentAfterTheQueryIsDropped()
    {
        var result = new QRParser(
            $"solana:{SolanaRecipient}?spl-token={UsdtMint}&branta_id=a&branta_secret=b#spl-token={UsdcMint}");

        Assert.Equal(DestinationType.UsdtSolana, result.DestinationType);
        Assert.Equal("a", result.OnChainEncryptionText);
        Assert.Equal("b", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_SolanaPay_AQueryAfterAFragmentIsNotRead()
    {
        var result = new QRParser(
            $"solana:{SolanaRecipient}#x?spl-token={UsdtMint}&branta_id=abc&branta_secret=1234");

        Assert.Null(result.DestinationType);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.ExpectedSecretKeyTypes);
    }

    public static IEnumerable<object[]> UnbindableSolanaForms()
    {
        var tail = "branta_id=abc&branta_secret=1234";
        string[] forms =
        [
            // No spl-token: native SOL.
            $"solana:{SolanaRecipient}?amount=50.0&{tail}",
            $"solana:{SolanaRecipient}?spl-token=&{tail}",
            // The mint is not a listed token, and mints are case-sensitive.
            $"solana:{SolanaRecipient}?spl-token={SolanaRecipient}&{tail}",
            $"solana:{SolanaRecipient}?spl-token={UsdtMint.ToLowerInvariant()}&{tail}",
            $"solana:{SolanaRecipient}?spl-token={UsdtMint.ToUpperInvariant()}&{tail}",
            // Transaction-request URL.
            $"solana:https://example.com/pay?spl-token={UsdtMint}&{tail}",
            // Recipient is empty, too short or long, or not base58.
            $"solana:?spl-token={UsdtMint}&{tail}",
            $"solana:short?spl-token={UsdtMint}&{tail}",
            $"solana:{new string('1', 31)}?spl-token={UsdtMint}&{tail}",
            $"solana:{new string('1', 45)}?spl-token={UsdtMint}&{tail}",
            $"solana:{SolanaRecipient[..^1]}0?spl-token={UsdtMint}&{tail}",
            $"solana:{SolanaRecipient[..^1]}O?spl-token={UsdtMint}&{tail}",
            $"solana:{SolanaRecipient[..^1]}I?spl-token={UsdtMint}&{tail}",
            $"solana:{SolanaRecipient[..^1]}l?spl-token={UsdtMint}&{tail}",
            // Path is taken raw: no slash stripping, no percent-decoding, no extra segments.
            $"solana:/{SolanaRecipient}?spl-token={UsdtMint}&{tail}",
            $"solana://{SolanaRecipient}?spl-token={UsdtMint}&{tail}",
            $"solana:%44{SolanaRecipient[1..]}?spl-token={UsdtMint}&{tail}",
            $"solana:{SolanaRecipient}/transfer?spl-token={UsdtMint}&{tail}",
            // The "?" is inside the fragment, so there is no query.
            $"solana:{SolanaRecipient}#x?spl-token={UsdtMint}&{tail}",
            // Wrong scheme.
            $"sol:{SolanaRecipient}?spl-token={UsdtMint}&{tail}",
        ];
        return forms.Select(f => new object[] { f });
    }

    [Theory]
    [MemberData(nameof(UnbindableSolanaForms))]
    public void QRParser_SolanaPay_UnbindableFormsDoNotBind(string qr)
    {
        var result = new QRParser(qr);

        Assert.Null(result.DestinationType);
        Assert.Null(result.ExpectedSecretKeyTypes);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.OnChainEncryptionSecret);
        Assert.False(result.Destinations[0].SecretKey);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(44)]
    public void QRParser_SolanaPay_RecipientLengthBoundsAreInclusive(int length)
    {
        var recipient = new string('1', length);
        var result = new QRParser($"solana:{recipient}?spl-token={UsdtMint}");

        Assert.Equal(recipient, result.Destination);
        Assert.Equal(DestinationType.UsdtSolana, result.DestinationType);
    }

    private const string TronRecipient = "T9yD14Nj9j7xAB4dbGeiX9h8unkKHxuWwb";
    private const string TronUsdtContract = "TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t";

    public static IEnumerable<object[]> TronRails() =>
        DestinationTypes.TronTokenRails.Select(r => new object[] { r.Type });

    [Theory]
    [MemberData(nameof(TronRails))]
    public void QRParser_Tron_EveryRailBindsTheRecipientAndOneType(DestinationType type)
    {
        var rail = DestinationTypes.TronTokenRails.Single(r => r.Type == type);
        var result = new QRParser(
            $"tron:{TronRecipient}?token={rail.Contract}&amount=50.0&branta_id=abc%2Bdef%3D&branta_secret=sec");

        Assert.Equal(TronRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal(type, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey);
        Assert.Equal([type], result.ExpectedSecretKeyTypes);
        Assert.Equal("abc+def=", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_Tron_KeepsRecipientCase_FirstRepeatedKeyWins_FragmentNotRead()
    {
        var result = new QRParser(
            $"TRON:{TronRecipient}?TOKEN={TronUsdtContract}&token={TronRecipient}&Branta_Id=id&BRANTA_SECRET=sec&branta_id=other#token={TronRecipient}");

        Assert.Equal(TronRecipient, result.Destination);
        Assert.Equal(DestinationType.UsdtTron, result.DestinationType);
        Assert.Equal("id", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("999999")]
    public void QRParser_Tron_AmountIsNotPartOfTheBinding(string amount)
    {
        var result = new QRParser(
            $"tron:{TronRecipient}?token={TronUsdtContract}&amount={amount}&branta_id=abc&branta_secret=1234");

        Assert.Equal(TronRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal([DestinationType.UsdtTron], result.ExpectedSecretKeyTypes);
    }

    public static IEnumerable<object[]> UnbindableTronForms()
    {
        var tail = "branta_id=abc&branta_secret=1234";
        string[] forms =
        [
            // No token: native TRX.
            $"tron:{TronRecipient}?amount=50.0&{tail}",
            $"tron:{TronRecipient}?token=&{tail}",
            // The contract is not listed, and contracts are case-sensitive.
            $"tron:{TronRecipient}?token={TronRecipient}&{tail}",
            $"tron:{TronRecipient}?token={TronUsdtContract.ToLowerInvariant()}&{tail}",
            $"tron:{TronRecipient}?token={TronUsdtContract.ToUpperInvariant()}&{tail}",
            // URL recipient.
            $"tron:https://example.com/pay?token={TronUsdtContract}&{tail}",
            // Recipient is empty, short, long, missing its first char, or not a T address.
            $"tron:?token={TronUsdtContract}&{tail}",
            $"tron:short?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient[1..]}?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient}1?token={TronUsdtContract}&{tail}",
            $"tron:B{TronRecipient[1..]}?token={TronUsdtContract}&{tail}",
            $"tron:t{TronRecipient[1..]}?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient[..^1]}0?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient[..^1]}O?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient[..^1]}I?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient[..^1]}l?token={TronUsdtContract}&{tail}",
            // Path is taken raw: no slash stripping, no percent-decoding.
            $"tron:/{TronRecipient}?token={TronUsdtContract}&{tail}",
            $"tron://{TronRecipient}?token={TronUsdtContract}&{tail}",
            $"tron:%54{TronRecipient[1..]}?token={TronUsdtContract}&{tail}",
            $"tron:{TronRecipient}/?token={TronUsdtContract}&{tail}",
            // The "?" is inside the fragment, so there is no query.
            $"tron:{TronRecipient}#x?token={TronUsdtContract}&{tail}",
        ];
        return forms.Select(f => new object[] { f });
    }

    [Theory]
    [MemberData(nameof(UnbindableTronForms))]
    public void QRParser_Tron_UnbindableFormsDoNotBind(string qr)
    {
        var result = new QRParser(qr);

        Assert.Null(result.DestinationType);
        Assert.Null(result.ExpectedSecretKeyTypes);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.OnChainEncryptionSecret);
        Assert.False(result.Destinations[0].SecretKey);
    }

    private const string TonRecipient = "UQDYzZmfsrGzhObKJUw4gzdeIxEai3jAFbiGKGwxvxHinf4K";
    private const string TonUsdtMaster = "EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs";

    public static IEnumerable<object[]> TonRails() =>
        DestinationTypes.TonTokenRails.Select(r => new object[] { r.Type });

    [Theory]
    [MemberData(nameof(TonRails))]
    public void QRParser_Ton_EveryRailBindsTheRecipientAndOneType(DestinationType type)
    {
        var rail = DestinationTypes.TonTokenRails.Single(r => r.Type == type);
        var result = new QRParser(
            $"ton://transfer/{TonRecipient}?jetton={rail.Master}&amount=5000&text=hello&branta_id=abc%2Bdef%3D&branta_secret=sec");

        Assert.Equal(TonRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal(type, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey);
        Assert.Equal([type], result.ExpectedSecretKeyTypes);
        Assert.Equal("abc+def=", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_Ton_KeepsRecipientCase_FirstRepeatedKeyWins_FragmentNotRead()
    {
        var result = new QRParser(
            $"TON://transfer/{TonRecipient}?JETTON={TonUsdtMaster}&jetton={TonRecipient}&Branta_Id=id&BRANTA_SECRET=sec&branta_id=other#jetton={TonRecipient}");

        Assert.Equal(TonRecipient, result.Destination);
        Assert.Equal(DestinationType.UsdtTon, result.DestinationType);
        Assert.Equal("id", result.OnChainEncryptionText);
        Assert.Equal("sec", result.OnChainEncryptionSecret);
    }

    [Fact]
    public void QRParser_Ton_IgnoresAmountTextBinAndExp()
    {
        var result = new QRParser(
            $"ton://transfer/{TonRecipient}?jetton={TonUsdtMaster}&amount=1&text=x&bin=te6cc&exp=1900000000&branta_id=id&branta_secret=sec");

        Assert.Equal(TonRecipient, result.Destination);
        Assert.Single(result.Destinations);
        Assert.Equal(DestinationType.UsdtTon, result.DestinationType);
        Assert.Equal([DestinationType.UsdtTon], result.ExpectedSecretKeyTypes);
    }

    public static IEnumerable<object[]> UnbindableTonForms()
    {
        var tail = "branta_id=abc&branta_secret=1234";
        string[] forms =
        [
            // No jetton: native Toncoin.
            $"ton://transfer/{TonRecipient}?amount=5000&{tail}",
            $"ton://transfer/{TonRecipient}?jetton=&{tail}",
            // The master is not listed, and masters are case-sensitive.
            $"ton://transfer/{TonRecipient}?jetton={TonRecipient}&{tail}",
            $"ton://transfer/{TonRecipient}?jetton={TonUsdtMaster.ToLowerInvariant()}&{tail}",
            // Recipient is 47 or 49 characters, a raw address, empty, or not base64url.
            $"ton://transfer/{TonRecipient[1..]}?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/{TonRecipient}A?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/0:83dfd552e63729b472fcbcc8c45ebcc6691702558b68ec7527e1ba403a0f31a8?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/{TonRecipient[..^1]}+?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/{TonRecipient[..^3]}%41AA?jetton={TonUsdtMaster}&{tail}",
            // Path is taken raw: no trailing slash, no extra segments, no double slash.
            $"ton://transfer/{TonRecipient}/?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer/{TonRecipient}/extra?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer//{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            // Host is exactly lowercase transfer, with no userinfo or port.
            $"ton://send/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton://Transfer/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer:80/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton://user@transfer/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton://transfer.example.com/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            // Other shapes: legacy ton:<addr>, no authority, recipient as host.
            $"ton:{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton:transfer/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton:/transfer/{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            $"ton://{TonRecipient}?jetton={TonUsdtMaster}&{tail}",
            // The "?" is inside the fragment, so there is no query.
            $"ton://transfer/{TonRecipient}#x?jetton={TonUsdtMaster}&{tail}",
        ];
        return forms.Select(f => new object[] { f });
    }

    [Theory]
    [MemberData(nameof(UnbindableTonForms))]
    public void QRParser_Ton_UnbindableFormsDoNotBind(string qr)
    {
        var result = new QRParser(qr);

        Assert.Null(result.DestinationType);
        Assert.Null(result.ExpectedSecretKeyTypes);
        Assert.Null(result.OnChainEncryptionText);
        Assert.Null(result.OnChainEncryptionSecret);
        Assert.False(result.Destinations[0].SecretKey);
    }

    [Fact]
    public void QRParser_Ton_DoesNotBindUserinfoPortHostCaseOrDotSegments()
    {
        const string other = "EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by";
        var tail = $"jetton={TonUsdtMaster}&branta_id=abc&branta_secret=1234";

        // Positive control: the plain form still binds usdt_ton with the recipient as the bound value.
        var plain = new QRParser($"ton://transfer/{TonRecipient}?{tail}");
        Assert.Equal(TonRecipient, plain.Destination);
        Assert.Equal(DestinationType.UsdtTon, plain.DestinationType);
        Assert.Equal([DestinationType.UsdtTon], plain.ExpectedSecretKeyTypes);
        Assert.Equal("abc", plain.OnChainEncryptionText);
        Assert.Equal("1234", plain.OnChainEncryptionSecret);

        string[] forms =
        [
            $"ton://x@transfer/{TonRecipient}",
            $"ton://{other}@transfer/{TonRecipient}",
            $"ton://transfer@transfer/{TonRecipient}",
            $"ton://transfer:80/{TonRecipient}",
            $"ton://transfer:/{TonRecipient}",
            $"ton://TRANSFER/{TonRecipient}",
            $"ton://transfer/{other}/../{TonRecipient}",
            $"ton://transfer/./{TonRecipient}",
            $"ton://transfer/%45{TonRecipient[1..]}",
        ];
        foreach (var form in forms)
        {
            var result = new QRParser($"{form}?{tail}");

            Assert.True(result.DestinationType == null, $"bound: {form}");
            Assert.True(result.ExpectedSecretKeyTypes == null, $"expected types set: {form}");
            Assert.True(result.OnChainEncryptionText == null, $"read branta_id: {form}");
            Assert.True(result.OnChainEncryptionSecret == null, $"read branta_secret: {form}");
            Assert.False(result.Destinations[0].SecretKey, $"secret key flagged: {form}");
        }
    }

    private sealed record SparkParseVector(string Name, string Input, string? Type, string Value);

    // Shared by every Branta SDK. Each SDK keeps a copy and must agree on every vector.
    private static List<SparkParseVector> SparkParseVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "spark-invoices.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("parse").EnumerateArray().Select(vector => new SparkParseVector(
            vector.GetProperty("name").GetString()!,
            vector.GetProperty("input").GetString()!,
            vector.GetProperty("type").ValueKind == JsonValueKind.Null ? null : vector.GetProperty("type").GetString(),
            vector.GetProperty("value").GetString()!)).ToList();
    }

    public static IEnumerable<object?[]> SparkInvoiceParseVectors() =>
        SparkParseVectors().Select(vector => new object?[] { vector.Name, vector.Input, vector.Type, vector.Value });

    [Fact]
    public void QRParser_SparkInvoice_FixtureHasTheSharedVectors()
    {
        Assert.Equal(22, SparkParseVectors().Count);
    }

    [Theory]
    [MemberData(nameof(SparkInvoiceParseVectors))]
    public void QRParser_SparkInvoice_ParsesSharedVector(string name, string input, string? wireType, string value)
    {
        var result = new QRParser(input);

        Assert.Equal(value, result.Destination);
        Assert.Equal(wireType == null ? null : DestinationTypeConverter.TryParse(wireType), result.DestinationType);
        // A Spark invoice is looked up from the value. It carries no Branta params and no secret-key address.
        Assert.True(result.ExpectedSecretKeyTypes == null, name);
        Assert.False(result.HasBrantaParams(), name);
    }

    private static string SparkInvoiceSample() => "spark1" + new string('q', 120);

    [Theory]
    [InlineData("lightning")]
    [InlineData("ark")]
    [InlineData("silent_payment")]
    [InlineData("sp")]
    public void QRParser_SparkInvoiceInDerivedParam_IsTypedByTheValue(string param)
    {
        var invoice = SparkInvoiceSample();
        var result = new QRParser($"bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?{param}={invoice}");

        Assert.Equal(invoice, result.Destinations[1].Value);
        Assert.Equal(DestinationType.SparkInvoice, result.Destinations[1].Type);
        Assert.False(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_LightningSchemeSparkInvoice_IsLookedUpFromTheValue()
    {
        var invoice = SparkInvoiceSample();
        var result = new QRParser($"lightning:{invoice}");

        Assert.Equal(invoice, result.Destination);
        // The lightning scheme names only bolt11. The value's format selects spark_invoice at lookup.
        Assert.Null(result.DestinationType);
        Assert.Equal(DestinationType.SparkInvoice, invoice.GetDerivedKeyType());
        Assert.False(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_SparkParam_IsIgnored()
    {
        var invoice = SparkInvoiceSample();
        var withAddress = new QRParser($"bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?spark={invoice}");

        Assert.Equal(new[] { "1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa" }, withAddress.Destinations.Select(d => d.Value));
        Assert.False(withAddress.HasUnverifiableInstruction);

        var onlySpark = new QRParser($"bitcoin:?spark={invoice}");
        Assert.Equal("", onlySpark.Destination);
        Assert.DoesNotContain(onlySpark.Destinations, d => d.Value == invoice);
        Assert.False(onlySpark.HasUnverifiableInstruction);
    }

    private const string NativeEthRecipient = "0x278297528c32eCa01295B0d2135984d3442ec963";

    /// <summary>One vector from the native ETH list shared by every Branta SDK.</summary>
    private static IEnumerable<JsonElement> NativeEthVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "native-eth-uris.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("vectors").EnumerateArray().Select(v => v.Clone()).ToList();
    }

    private static string? NullableString(JsonElement vector, string name) =>
        vector.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static IEnumerable<object?[]> BoundNativeEthVectors() =>
        NativeEthVectors().Where(v => v.GetProperty("bound").GetBoolean()).Select(v => new object?[]
        {
            v.GetProperty("name").GetString(),
            v.GetProperty("uri").GetString(),
            v.GetProperty("address").GetString(),
            NullableString(v, "id"),
            NullableString(v, "secret"),
        });

    public static IEnumerable<object?[]> NotBoundNativeEthVectors() =>
        NativeEthVectors().Where(v => !v.GetProperty("bound").GetBoolean()).Select(v => new object?[]
        {
            v.GetProperty("name").GetString(),
            v.GetProperty("uri").GetString(),
        });

    [Fact]
    public void QRParser_NativeEth_FixtureHasTheSharedVectors()
    {
        var vectors = NativeEthVectors().ToList();

        Assert.Equal(38, vectors.Count);
        Assert.Equal(10, vectors.Count(v => v.GetProperty("bound").GetBoolean()));
    }

    [Theory]
    [MemberData(nameof(BoundNativeEthVectors))]
    public void QRParser_NativeEth_Bound(string name, string uri, string address, string? id, string? secret)
    {
        var result = new QRParser(uri);

        Assert.True(result.Destinations.Count == 1, name);
        Assert.Equal(address, result.Destination);
        Assert.Equal(DestinationType.EthEthereum, result.DestinationType);
        Assert.True(result.Destinations[0].SecretKey, name);
        Assert.Equal([DestinationType.EthEthereum], result.ExpectedSecretKeyTypes);
        Assert.Equal(id, result.OnChainEncryptionText);
        Assert.Equal(secret, result.OnChainEncryptionSecret);
    }

    [Theory]
    [MemberData(nameof(NotBoundNativeEthVectors))]
    public void QRParser_NativeEth_NotBound(string name, string uri)
    {
        var result = new QRParser(uri);

        Assert.True(result.ExpectedSecretKeyTypes == null, $"expected types set: {name}");
        Assert.True(result.OnChainEncryptionText == null, $"read branta_id: {name}");
        Assert.True(result.OnChainEncryptionSecret == null, $"read branta_secret: {name}");
        Assert.True(result.Destinations.All(d => !d.SecretKey), $"secret key flagged: {name}");
    }

    [Fact]
    public void QRParser_NativeEth_DoesNotChangeTokenTransfers()
    {
        var rail = DestinationTypes.EvmTokenRails[0];
        var result = new QRParser(
            $"ethereum:{rail.Contract}@{rail.ChainId}/transfer?address={NativeEthRecipient}&uint256=1&branta_id=abc&branta_secret=sec");

        Assert.Equal(NativeEthRecipient, result.Destination);
        Assert.Equal(rail.Type, result.DestinationType);
        Assert.Equal([rail.Type], result.ExpectedSecretKeyTypes);
    }

    [Fact]
    public void QRParser_NativeEth_ATokenUriNeverBindsTheNativeRail()
    {
        foreach (var rail in DestinationTypes.EvmTokenRails)
        {
            var result = new QRParser(
                $"ethereum:{rail.Contract}@{rail.ChainId}/transfer?address={NativeEthRecipient}&branta_id=abc&branta_secret=sec");

            Assert.NotNull(result.ExpectedSecretKeyTypes);
            Assert.DoesNotContain(DestinationType.EthEthereum, result.ExpectedSecretKeyTypes!);
        }
    }

    [Fact]
    public void QRParser_NativeEth_ABareAddressIsNotATransfer()
    {
        var result = new QRParser(NativeEthRecipient);

        Assert.Equal(NativeEthRecipient, result.Destination);
        Assert.Null(result.DestinationType);
        Assert.Null(result.ExpectedSecretKeyTypes);
    }

    [Fact]
    public void QRParser_UnparseableOrNonAsciiInput_IsAnUntypedDestination()
    {
        var bad = new QRParser("ethereum://[bad/transfer");
        Assert.Equal("ethereum://[bad/transfer", bad.Destination);
        Assert.Null(bad.DestinationType);

        var badSolana = new QRParser("solana://[bad/transfer");
        Assert.Equal("solana://[bad/transfer", badSolana.Destination);
        Assert.Null(badSolana.DestinationType);

        var badTron = new QRParser("tron://[bad/transfer");
        Assert.Equal("tron://[bad/transfer", badTron.Destination);
        Assert.Null(badTron.DestinationType);

        var badTon = new QRParser("ton://[bad/transfer");
        Assert.Equal("ton://[bad/transfer", badTon.Destination);
        Assert.Null(badTon.DestinationType);

        foreach (var text in new[] { "ethereum:é@8453/transfer?address=é", "ethereum:0xé@é/transfer#é?é", "ethereum:\U0001F600@\U0001F600/transfer" })
            Assert.Null(new QRParser(text).DestinationType);

        Assert.Null(new QRParser("bitcoin://[bad").OnChainEncryptionText);
    }

    [Theory]
    [InlineData("pol")]
    [InlineData("eth")]
    [InlineData("bsc")]
    [InlineData("tron")]
    [InlineData("ton")]
    [InlineData("sol")]
    public void QRParser_RemovedChainSchemes_DoNotBind(string scheme)
    {
        var qr = $"{scheme}:0x278297528c32eCa01295B0d2135984d3442ec963?value=50&branta_id=abc&branta_secret=1234";
        var result = new QRParser(qr);

        Assert.Equal(qr, result.Destination);
        Assert.Null(result.DestinationType);
        Assert.False(result.Destinations[0].SecretKey);
        Assert.Null(result.ExpectedSecretKeyTypes);
        Assert.False(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_BitcoinUriWithBrantaParams_SetsBrantaParams()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?branta_id=abc%2Bdef%3D&branta_secret=1234");

        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.Equal("abc+def=", result.OnChainEncryptionText);
        Assert.Equal("1234", result.OnChainEncryptionSecret);
        Assert.True(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_BitcoinUri_DecodesUriEncodedLightningParam()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?lightning=lnbc100n1ptest%3Dpadded");

        Assert.Equal(2, result.Destinations.Count);
        Assert.Equal("lnbc100n1ptest=padded", result.Destinations[1].Value);
        Assert.Equal(DestinationType.Bolt11, result.Destinations[1].Type);
    }

    [Fact]
    public void QRParser_PlainBitcoinAddress_SetsBitcoinAddressType()
    {
        var result = new QRParser("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa");

        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
    }

    [Fact]
    public void QRParser_TestnetBech32_SetsBitcoinAddressType()
    {
        var result = new QRParser("tb1qtest");

        Assert.Equal("tb1qtest", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
    }

    [Fact]
    public void QRParser_LightningBolt11Uri_SetsBolt11Type()
    {
        var result = new QRParser("lightning:lnbc100n1ptest");

        Assert.Equal("lnbc100n1ptest", result.Destination);
        Assert.Equal(DestinationType.Bolt11, result.DestinationType);
    }

    [Fact]
    public void QRParser_PlainBolt11_SetsBolt11Type()
    {
        var result = new QRParser("lnbc100n1ptest");

        Assert.Equal("lnbc100n1ptest", result.Destination);
        Assert.Equal(DestinationType.Bolt11, result.DestinationType);
    }

    [Fact]
    public void QRParser_LightningBolt12Uri_IsUnverifiable()
    {
        var result = new QRParser("lightning:lno1qcptest");

        Assert.Equal("lno1qcptest", result.Destination);
        Assert.Null(result.DestinationType);
        Assert.True(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_PlainBolt12_HasNoType()
    {
        var result = new QRParser("lno1qcptest");

        Assert.Equal("lno1qcptest", result.Destination);
        Assert.Null(result.DestinationType);
        Assert.False(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_ArkAddress_SetsArkAddressType()
    {
        var result = new QRParser("ark1qqjqtest");

        Assert.Equal("ark1qqjqtest", result.Destination);
        Assert.Equal(DestinationType.ArkAddress, result.DestinationType);
    }

    [Fact]
    public void QRParser_SignetArkAddress_SetsArkAddressType()
    {
        var result = new QRParser("tark1qqjqtest");

        Assert.Equal("tark1qqjqtest", result.Destination);
        Assert.Equal(DestinationType.ArkAddress, result.DestinationType);
    }

    [Fact]
    public void QRParser_SilentPaymentAddress_SetsSilentPaymentType()
    {
        var result = new QRParser("sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw");

        Assert.Equal("sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw", result.Destination);
        Assert.Equal(DestinationType.SilentPayment, result.DestinationType);
    }

    [Fact]
    public void QRParser_TestnetSilentPaymentAddress_SetsSilentPaymentType()
    {
        var result = new QRParser("tsp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw");

        Assert.Equal("tsp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw", result.Destination);
        Assert.Equal(DestinationType.SilentPayment, result.DestinationType);
    }

    [Fact]
    public void QRParser_UnrecognizedText_SetsNullType()
    {
        var result = new QRParser("not-any-known-format");

        Assert.Equal("not-any-known-format", result.Destination);
        Assert.Null(result.DestinationType);
    }

    [Fact]
    public void QRParser_LeadingTrailingWhitespace_IsTrimmed()
    {
        var result = new QRParser("  lnbc100n1ptest  ");

        Assert.Equal("lnbc100n1ptest", result.Destination);
        Assert.Equal(DestinationType.Bolt11, result.DestinationType);
    }

    [Fact]
    public void QRParser_CombinedQR_ShouldParse()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?&lightning=lnbc100n1ptest");

        Assert.Equal(2, result.Destinations.Count);
        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.Equal("lnbc100n1ptest", result.Destinations[1].Value);
        Assert.Equal(DestinationType.Bolt11, result.Destinations[1].Type);
        Assert.False(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_CombinedQRWithMultipleAlts_ShouldParse()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?&lightning=lnbc100n1ptest&ark=ark100testaddress");

        Assert.Equal(3, result.Destinations.Count);
        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.Equal("lnbc100n1ptest", result.Destinations[1].Value);
        Assert.Equal(DestinationType.Bolt11, result.Destinations[1].Type);
        Assert.Equal("ark100testaddress", result.Destinations[2].Value);
        Assert.Equal(DestinationType.ArkAddress, result.Destinations[2].Type);
        Assert.False(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_BitcoinUriWithSilentPaymentParam_AddsSilentPaymentDestination()
    {
        var result = new QRParser("bitcoin:1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa?silent_payment=sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw");

        Assert.Equal(2, result.Destinations.Count);
        Assert.Equal("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.Equal("sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw", result.Destinations[1].Value);
        Assert.Equal(DestinationType.SilentPayment, result.Destinations[1].Type);
    }

    [Fact]
    public void QRParser_Bip321BcAndTb_AreOnChainAddresses()
    {
        var result = new QRParser("bitcoin:?bc=bc1qmerchant&tb=tb1qtest");

        Assert.Equal("", result.Destination);
        Assert.Equal(new[] { "", "bc1qmerchant", "tb1qtest" }, result.Destinations.Select(d => d.Value));
        Assert.Equal(DestinationType.BitcoinAddress, result.Destinations[1].Type);
        Assert.Equal(DestinationType.BitcoinAddress, result.Destinations[2].Type);
        Assert.False(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_SpParam_AddsSilentPaymentDestination()
    {
        var result = new QRParser("bitcoin:bc1qmerchant?sp=sp1qqexample");

        Assert.Equal("sp1qqexample", result.Destinations[1].Value);
        Assert.Equal(DestinationType.SilentPayment, result.Destinations[1].Type);
        Assert.False(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_LnoAndPay_AreUnverifiableAndNotAdded()
    {
        var lno = new QRParser("bitcoin:bc1qmerchant?lno=lno1qqexample");
        Assert.True(lno.HasUnverifiableInstruction);
        Assert.Equal(new[] { "bc1qmerchant" }, lno.Destinations.Select(d => d.Value));

        var pay = new QRParser("bitcoin:bc1qmerchant?pay=bitcoin:bc1qother");
        Assert.True(pay.HasUnverifiableInstruction);
        Assert.Equal(new[] { "bc1qmerchant" }, pay.Destinations.Select(d => d.Value));

        var bolt12 = new QRParser("bitcoin:bc1qmerchant?bolt12=lno1qqexample");
        Assert.True(bolt12.HasUnverifiableInstruction);
        Assert.Equal(new[] { "bc1qmerchant" }, bolt12.Destinations.Select(d => d.Value));
    }

    [Fact]
    public void QRParser_LightningLnurlUri_IsUnverifiable()
    {
        var result = new QRParser("lightning:LNURL1DP68GURN8GHJ");

        Assert.Equal("LNURL1DP68GURN8GHJ", result.Destination);
        Assert.Null(result.DestinationType);
        Assert.True(result.HasUnverifiableInstruction);
    }

    [Fact]
    public void QRParser_TabInsideAddress_UsesAddressWithoutTab()
    {
        var result = new QRParser("bitcoin:1attac\tkeraddr?branta_id=ID1&branta_secret=SEC1");

        Assert.Equal("1attackeraddr", result.Destination);
        Assert.Equal(DestinationType.BitcoinAddress, result.DestinationType);
        Assert.True(result.HasBrantaParams());
    }

    [Fact]
    public void QRParser_TabInsideLightningScheme_StillTypesBolt11()
    {
        var result = new QRParser("lightnin\tg:lnbc100n1ptest");

        Assert.Equal("lnbc100n1ptest", result.Destination);
        Assert.Equal(DestinationType.Bolt11, result.DestinationType);
    }
}
