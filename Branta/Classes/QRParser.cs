using System.Globalization;
using System.Text.RegularExpressions;
using DestinationKind = Branta.DestinationType;

namespace Branta;

internal class QrDestination
{
    public required string Value { get; init; }

    /// <summary>
    /// Known rail type when the scheme or payload names one (e.g. bitcoin, or the token an ERC-681 chain id and contract name).
    /// </summary>
    public DestinationKind? Type { get; init; }

    /// <summary>True when this instruction is a secret-key address rail for verify.</summary>
    public bool SecretKey { get; init; }
}

internal class QRParser
{
    private static readonly Regex ColonToQuestion = new(@"(?<=:)[^?]*", RegexOptions.Compiled);

    public List<QrDestination> Destinations { get; } = [];
    public string? OnChainEncryptionText { get; private set; }
    public string? OnChainEncryptionSecret { get; private set; }

    /// <summary>
    /// Destination types this scan may decrypt. An ERC-681 scan sets exactly one type, from its chain id
    /// and token contract. A Solana Pay scan sets exactly one type, from its <c>spl-token</c> mint.
    /// A <c>tron:</c> scan sets exactly one type, from its <c>token</c> contract. A <c>ton://transfer</c> scan sets exactly one type,
    /// from its <c>jetton</c> master. A native ETH scan, <c>ethereum:&lt;address&gt;@1</c>, sets <c>EthEthereum</c>. A bitcoin scan sets <c>BitcoinAddress</c>.
    /// </summary>
    public IReadOnlyList<DestinationKind>? ExpectedSecretKeyTypes { get; private set; }

    public bool HasUnverifiableInstruction { get; private set; }

    public QRParser(string qrText)
    {
        var text = NormalizeQrText(qrText);

        var isEthereum = text.StartsWith("ethereum:", StringComparison.OrdinalIgnoreCase);
        var isTron = text.StartsWith("tron:", StringComparison.OrdinalIgnoreCase);
        var isTon = text.StartsWith("ton:", StringComparison.OrdinalIgnoreCase);
        if (isEthereum || isTron || isTon || text.StartsWith("solana:", StringComparison.OrdinalIgnoreCase))
        {
            var transfer = isEthereum ? ParseEthereum(text)
                : isTron ? ParseTron(text)
                : isTon ? ParseTon(text)
                : ParseSolanaPay(text);
            if (transfer == null)
            {
                // Not a supported token transfer. Reads no branta params and cannot verify.
                Destinations.Add(new QrDestination { Value = text });
                return;
            }

            Destinations.Add(new QrDestination { Value = transfer.Value.Address, Type = transfer.Value.Type, SecretKey = true });
            ExpectedSecretKeyTypes = [transfer.Value.Type];

            var transferParams = ParseQueryString(ExtractQuery(text));
            if (transferParams.TryGetValue("branta_id", out var transferId))
                OnChainEncryptionText = transferId;
            if (transferParams.TryGetValue("branta_secret", out var transferSecret))
                OnChainEncryptionSecret = transferSecret;
            return;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            Destinations.Add(new QrDestination { Value = text, Type = DetectDestinationType(text) });
            return;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme is "bitcoin" or "lightning")
        {
            var dest = GetDestination(text);
            if (dest != null)
            {
                var destType = GetDestinationType(text);
                Destinations.Add(new QrDestination
                {
                    Value = dest,
                    Type = destType,
                    SecretKey = destType == DestinationKind.BitcoinAddress,
                });
                if (dest != "" && destType != DestinationKind.BitcoinAddress && dest.GetDerivedKeyType() == null)
                {
                    HasUnverifiableInstruction = true;
                }
            }

            var queryParams = ParseQueryString(uri.Query);
            if (queryParams.TryGetValue("branta_id", out var brantaId))
                OnChainEncryptionText = brantaId;
            if (queryParams.TryGetValue("branta_secret", out var brantaSecret))
                OnChainEncryptionSecret = brantaSecret;

            AddBindable(queryParams, "lightning", onChain: false);
            AddBindable(queryParams, "ark", onChain: false);
            AddBindable(queryParams, "silent_payment", onChain: false);
            if (queryParams.TryGetValue("bc", out var bc))
                AddBindableValue(bc, DestinationKind.BitcoinAddress, onChain: true);
            if (queryParams.TryGetValue("tb", out var tb))
                AddBindableValue(tb, DestinationKind.BitcoinAddress, onChain: true);
            AddBindable(queryParams, "sp", onChain: false);
            if (queryParams.ContainsKey("bolt12")) HasUnverifiableInstruction = true;
            if (queryParams.ContainsKey("lno")) HasUnverifiableInstruction = true;
            if (queryParams.ContainsKey("pay")) HasUnverifiableInstruction = true;

            if (Destinations.Any(d => d.SecretKey))
            {
                ExpectedSecretKeyTypes = [DestinationKind.BitcoinAddress];
            }

            return;
        }

        Destinations.Add(new QrDestination { Value = text });
    }

    public string? Destination => Destinations.Count > 0 ? Destinations[0].Value : null;

    public DestinationKind? DestinationType => Destinations.Count > 0 ? Destinations[0].Type : null;

    public bool HasBrantaParams() => OnChainEncryptionText != null && OnChainEncryptionSecret != null;

    public static DestinationKind? DetectDestinationType(string value)
    {
        if (value.IsBolt11()) return DestinationKind.Bolt11;
        if (value.IsArk()) return DestinationKind.ArkAddress;
        if (value.IsSilentPayment()) return DestinationKind.SilentPayment;
        if (value.IsSparkInvoice()) return DestinationKind.SparkInvoice;
        if (value.StartsWith('1') ||
            value.StartsWith('3') ||
            value.StartsWith("bc1", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("tb1", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("bcrt1", StringComparison.OrdinalIgnoreCase))
        {
            return DestinationKind.BitcoinAddress;
        }
        return null;
    }

    private void AddBindable(Dictionary<string, string> queryParams, string key, bool onChain)
    {
        if (!queryParams.TryGetValue(key, out var value)) return;
        AddBindableValue(value, DetectDestinationType(value), onChain);
    }

    private void AddBindableValue(string value, DestinationKind? type, bool onChain)
    {
        if (value != "" && !onChain && value.GetDerivedKeyType() == null)
        {
            HasUnverifiableInstruction = true;
            return;
        }
        Destinations.Add(new QrDestination { Value = value, Type = type, SecretKey = onChain });
    }

    /// <summary>The query of a URI, read before any fragment. A "?" after a "#" belongs to the fragment.</summary>
    private static string ExtractQuery(string text)
    {
        var hash = text.IndexOf('#');
        if (hash >= 0) text = text[..hash];
        var after = text[(text.IndexOf(':') + 1)..];
        var question = after.IndexOf('?');
        return question < 0 ? "" : after[(question + 1)..];
    }

    /// <summary>Path of an <c>ethereum:</c> URI, without scheme, query, or fragment. One leading slash is dropped.</summary>
    private static string Erc681Path(string text)
    {
        var after = text[(text.IndexOf(':') + 1)..];
        var end = after.IndexOfAny(['?', '#']);
        var path = end < 0 ? after : after[..end];
        return path.StartsWith('/') ? path[1..] : path;
    }

    /// <summary>
    /// The raw text split once, the same way in every Branta SDK: after the first <c>:</c>, cut at the first <c>#</c>, then split
    /// at the first <c>?</c>. Nothing is decoded or normalised, so the shape checks do not depend on a URL library.
    /// </summary>
    private static (string Path, string Query) SplitRaw(string text)
    {
        var afterScheme = text[(text.IndexOf(':') + 1)..];
        var hash = afterScheme.IndexOf('#');
        var beforeFragment = hash < 0 ? afterScheme : afterScheme[..hash];
        var question = beforeFragment.IndexOf('?');
        return question < 0
            ? (beforeFragment, "")
            : (beforeFragment[..question], beforeFragment[(question + 1)..]);
    }

    /// <summary>True when a raw query has <paramref name="key"/>, in any letter case, with any value, even empty or malformed.</summary>
    private static bool HasQueryKey(string query, string key)
    {
        foreach (var part in query.Split('&'))
        {
            var eq = part.IndexOf('=');
            var rawKey = eq < 0 ? part : part[..eq];
            var decoded = rawKey;
            try
            {
                decoded = Uri.UnescapeDataString(rawKey);
            }
            catch (UriFormatException)
            {
                // A key that does not decode is compared as written.
            }
            if (string.Equals(decoded, key, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Native ETH path: a lowercase <c>0x</c>, 40 hex digits in any case, and exactly <c>@1</c>. <c>0X</c> is not bound.</summary>
    private static bool TryMatchNativeEthPath(string path, out string address)
    {
        const string suffix = "@1";
        address = "";
        if (path.Length != 42 + suffix.Length) return false;
        if (!path.EndsWith(suffix, StringComparison.Ordinal)) return false;
        if (path[0] != '0' || path[1] != 'x') return false;
        for (var i = 2; i < 42; i++)
        {
            if (!char.IsAsciiHexDigit(path[i])) return false;
        }
        address = path[..42];
        return true;
    }

    /// <summary>
    /// Native ETH, <c>ethereum:&lt;recipient&gt;@1</c>. The chain id is part of the type, and there is no contract or function.
    /// The shape is checked on the raw text: the path must be exactly <c>&lt;0x address&gt;@1</c>, so a function (<c>/transfer</c>),
    /// a leading slash, <c>;</c> parameters, an ENS name, a percent-encoded character, and any other chain are not bound.
    /// An <c>address</c> query key is not bound either. The recipient is the path, and a wallet might read that key as the recipient.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseNativeEth(string address, string query)
    {
        if (HasQueryKey(query, "address")) return null;
        return (DestinationKind.EthEthereum, address);
    }

    /// <summary>
    /// <c>ethereum:</c> is either a native transfer or an ERC-681 token transfer. The two are told apart by the raw path:
    /// a path of exactly <c>&lt;0x address&gt;@1</c> is native and is decided there, native or not bound, and never reaches the token parser.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseEthereum(string text)
    {
        var (path, query) = SplitRaw(text);
        return TryMatchNativeEthPath(path, out var address) ? ParseNativeEth(address, query) : ParseErc681(text);
    }

    private static bool IsEvmAddress(string value) =>
        value.Length == 42
        && value[0] == '0'
        && (value[1] == 'x' || value[1] == 'X')
        && value.Skip(2).All(char.IsAsciiHexDigit);

    /// <summary>
    /// ERC-681 token transfer <c>ethereum:&lt;contract&gt;@&lt;chainId&gt;/transfer?address=&lt;deposit&gt;</c>.
    /// The chain id and contract select one destination type. <c>uint256</c> is not bound.
    /// Returns null for anything else: authority forms, other functions, ENS, hex or signed chain ids,
    /// an unknown rail, or a missing or malformed <c>address</c>.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseErc681(string text)
    {
        var path = Erc681Path(text);
        var at = path.IndexOf('@');
        if (at < 0) return null;

        var contract = path[..at];
        var rest = path[(at + 1)..];
        if (contract.Length != 42
            || !contract.StartsWith("0x", StringComparison.Ordinal)
            || !contract.Skip(2).All(char.IsAsciiHexDigit))
            return null;

        const string function = "/transfer";
        if (!rest.EndsWith(function, StringComparison.Ordinal)) return null;
        var chain = rest[..^function.Length];
        if (chain.Length == 0 || !chain.All(char.IsAsciiDigit)) return null;

        var digits = chain.TrimStart('0');
        // No supported chain id has more than 15 digits.
        if (digits.Length > 15) return null;
        var chainId = digits.Length == 0 ? 0 : long.Parse(digits, CultureInfo.InvariantCulture);

        var type = DestinationTypes.EvmTokenType(chainId, contract);
        if (type == null) return null;

        var query = ParseQueryString(ExtractQuery(text));
        if (!query.TryGetValue("address", out var address) || !IsEvmAddress(address)) return null;
        return (type.Value, address);
    }

    private static bool IsBase58(IEnumerable<char> value) =>
        value.All(c => char.IsAsciiLetterOrDigit(c) && c is not ('0' or 'O' or 'I' or 'l'));

    private static bool IsSolanaAddress(string value) =>
        value.Length is >= 32 and <= 44 && IsBase58(value);

    /// <summary>
    /// Solana Pay transfer <c>solana:&lt;recipient&gt;?spl-token=&lt;mint&gt;</c>. The mint selects one destination type.
    /// The recipient is the raw text up to the first <c>?</c> or <c>#</c> and must be base58. It is case-sensitive.
    /// <c>solana:/&lt;addr&gt;</c> is not the documented shape. <c>amount</c> is not bound.
    /// Returns null for anything else: a missing or unlisted mint (native SOL), a transaction-request URL,
    /// or a recipient that is not base58.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseSolanaPay(string text)
    {
        var after = text[(text.IndexOf(':') + 1)..];
        var end = after.IndexOfAny(['?', '#']);
        var recipient = end < 0 ? after : after[..end];
        if (!IsSolanaAddress(recipient)) return null;

        var query = ParseQueryString(ExtractQuery(text));
        if (!query.TryGetValue("spl-token", out var mint)) return null;
        var type = DestinationTypes.SolanaTokenType(mint);
        if (type == null) return null;
        return (type.Value, recipient);
    }

    private static bool IsTronAddress(string value) =>
        value.Length == 34
        && value[0] == 'T'
        && IsBase58(value.Skip(1));

    /// <summary>
    /// Tron transfer <c>tron:&lt;recipient&gt;?token=&lt;contract&gt;</c>. The <c>token</c> contract selects one destination type.
    /// The recipient is the raw text up to the first <c>?</c> or <c>#</c>: a 34-character base58 address that starts with
    /// <c>T</c>, case-sensitive. No slash stripping and no percent-decoding. <c>amount</c> is not bound.
    /// Returns null for anything else: a missing or unlisted contract (native TRX), a URL recipient,
    /// or a recipient that is not a Tron address.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseTron(string text)
    {
        var after = text[(text.IndexOf(':') + 1)..];
        var end = after.IndexOfAny(['?', '#']);
        var recipient = end < 0 ? after : after[..end];
        if (!IsTronAddress(recipient)) return null;

        var query = ParseQueryString(ExtractQuery(text));
        if (!query.TryGetValue("token", out var contract)) return null;
        var type = DestinationTypes.TronTokenType(contract);
        if (type == null) return null;
        return (type.Value, recipient);
    }

    private static bool IsTonAddress(string value) =>
        value.Length == 48
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    /// <summary>
    /// TON jetton transfer <c>ton://transfer/&lt;recipient&gt;?jetton=&lt;master&gt;</c>. The <c>jetton</c> master selects one destination type.
    /// The raw text must start with <c>//transfer/</c> after the scheme (lowercase host, no userinfo or port). The recipient is the raw text
    /// up to the first <c>?</c> or <c>#</c>: a 48-character base64url address, case-sensitive, matched as the exact string.
    /// <c>amount</c>, <c>text</c>, <c>bin</c>, and <c>exp</c> are not bound.
    /// Returns null for anything else: a missing or unlisted master (native Toncoin), another host, or a recipient that is not a 48-character base64url address.
    /// </summary>
    private static (DestinationKind Type, string Address)? ParseTon(string text)
    {
        const string prefix = "//transfer/";
        var after = text[(text.IndexOf(':') + 1)..];
        if (!after.StartsWith(prefix, StringComparison.Ordinal)) return null;
        after = after[prefix.Length..];
        var end = after.IndexOfAny(['?', '#']);
        var recipient = end < 0 ? after : after[..end];
        if (!IsTonAddress(recipient)) return null;

        var query = ParseQueryString(ExtractQuery(text));
        if (!query.TryGetValue("jetton", out var master)) return null;
        var type = DestinationTypes.TonTokenType(master);
        if (type == null) return null;
        return (type.Value, recipient);
    }

    private static string? GetDestination(string text)
    {
        var match = ColonToQuestion.Match(text);
        return match.Success ? match.Value : null;
    }

    private static DestinationKind? GetDestinationType(string text)
    {
        if (text.StartsWith("bitcoin:", StringComparison.OrdinalIgnoreCase))
            return DestinationKind.BitcoinAddress;
        if (text.StartsWith("lightning:", StringComparison.OrdinalIgnoreCase))
        {
            var dest = GetDestination(text);
            if (dest != null && dest.IsBolt11()) return DestinationKind.Bolt11;
        }
        return null;
    }

    private static string NormalizeQrText(string qrText)
    {
        var value = qrText.Trim();
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= 0x20) start++;
        while (end > start && value[end - 1] <= 0x20) end--;
        value = value[start..end];
        return value.Replace("\t", "").Replace("\n", "").Replace("\r", "");
    }

    private static Dictionary<string, string> ParseQueryString(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        if (trimmed.Length == 0) return result;

        foreach (var part in trimmed.Split('&'))
        {
            if (part.Length == 0) continue;
            var idx = part.IndexOf('=');
            var rawKey = idx == -1 ? part : part[..idx];
            var rawValue = idx == -1 ? "" : part[(idx + 1)..];
            if (rawKey.Length == 0) continue;
            try
            {
                var key = Uri.UnescapeDataString(rawKey).ToLowerInvariant();
                var value = Uri.UnescapeDataString(rawValue);
                result.TryAdd(key, value);
            }
            catch (UriFormatException)
            {
                // skip malformed parameter
            }
        }

        return result;
    }
}
