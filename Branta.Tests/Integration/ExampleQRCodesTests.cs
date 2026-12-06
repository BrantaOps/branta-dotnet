using Branta;

namespace Branta.Tests.Integration;

internal sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BRANTA_RUN_INTEGRATION") != "1")
            Skip = "Live lookups skipped unless BRANTA_RUN_INTEGRATION=1";
    }
}

internal sealed class LiveTheoryAttribute : TheoryAttribute
{
    public LiveTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("BRANTA_RUN_INTEGRATION") != "1")
            Skip = "Live lookups skipped unless BRANTA_RUN_INTEGRATION=1";
    }
}

internal sealed class LivePostFactAttribute : FactAttribute
{
    public LivePostFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BRANTA_RUN_INTEGRATION") != "1")
            Skip = "Live lookups skipped unless BRANTA_RUN_INTEGRATION=1";
        else if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BRANTA_API_KEY")))
            Skip = "Live POST skipped unless BRANTA_API_KEY is set";
    }
}

internal sealed class SimpleHttpClientFactory : IHttpClientFactory
{
    private static readonly HttpClient Shared = CreateShared();

    private static HttpClient CreateShared()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        var token = Environment.GetEnvironmentVariable("BRANTA_INTEGRATION_METRICS_TOKEN");
        if (!string.IsNullOrEmpty(token))
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-Branta-Integration-Token", token);
        return client;
    }

    public HttpClient CreateClient(string name) => Shared;
}

internal static class ServiceFactory
{
    private static readonly string ApiKey =
        Environment.GetEnvironmentVariable("BRANTA_API_KEY") ?? string.Empty;

    public static IBrantaService Create(BrantaEnvironment environment)
    {
        return new BrantaService(
            new BrantaApiOptions { Environment = environment, ApiKey = ApiKey },
            new SimpleHttpClientFactory());
    }
}

public class ProductionExampleQRCodeTests
{
    private readonly IBrantaService _service = ServiceFactory.Create(BrantaEnvironment.Production);

    private const string OnChain =
        "bitcoin:bc1qu3k6geqdjncaarsu2vq56tt8php5vsug9kasmq";

    private const string Lightning =
        "lightning:lnbc17760n1p4r4tqupp5yuapqmxldkc8smuwa6t8shkdg9gezulu0vc7htepfsvweph8kqfsdphgfexzmn5vysygetkv4kx7ur9wgsyc6t8dp6xu6twvusy27rpd4cxcegcqzzsxq97zvuqsp53564rg6w4xjqy7jamcfqxyy83a0j8nzfs0wpevs37t5ln49q6hrs9qxpqysgq47hpqmv34g25le8sceq9jdvul2nz7ucyu0vucv56nlfe40x7n3jsu8duxjrn6tgvdspt872crk9zeatafznm9c57m039z7wyx6g3njsqkchkdh";

    private const string BrantaOnChain =
        "bitcoin:bc1q6745z6cy3u0k9nprurh3x804c4r7u3u8vxca2n?branta_id=Qy4e3KJ9yRs%2BVWq59aSTC6o%2F6vbCnw0v7ZutEs1mxjpGM2i5DgVVl7G0TwFO9CqQ1ws3zNqogQu%2B2%2Bx3U%2BQ8%2FSZtwgjezw%3D%3D&branta_secret=f9b0fd20-b402-4cd2-b68f-3ae3db52dbf5";

    private const string BrantaLightning =
        "lightning:lnbc17760n1p4r4flypp5k56kq3v2935rl3glkqu9vngfueud2zj87hjcff3t0kn0yrge0pfqdzjgfexzmn5vysz6gzyv4mx2mr0wpjhygzvd9nksarwd9hxwgz6v4ex7gztdehhwmr9v3nk2gz90psk6urvv5cqzzsxq97zvuqsp5hut3t0l0s5mvp9yr06v4253kqtf452z6c65s6g9sga445hc03v6s9qxpqysgqqm430zkk9uymjgvllr3aha88hc6q59etxasfqswn8r8pfm3dstlpp46azv906xtcj3wzprxup5fxn65a5wymt7zzq9sw9qdzx8rgdhcpk80nrg";

    private const string BrantaUnified =
        "bitcoin:bc1qu3k6geqdjncaarsu2vq56tt8php5vsug9kasmq?lightning=lnbc17760n1p4r4tqupp5yuapqmxldkc8smuwa6t8shkdg9gezulu0vc7htepfsvweph8kqfsdphgfexzmn5vysygetkv4kx7ur9wgsyc6t8dp6xu6twvusy27rpd4cxcegcqzzsxq97zvuqsp53564rg6w4xjqy7jamcfqxyy83a0j8nzfs0wpevs37t5ln49q6hrs9qxpqysgq47hpqmv34g25le8sceq9jdvul2nz7ucyu0vucv56nlfe40x7n3jsu8duxjrn6tgvdspt872crk9zeatafznm9c57m039z7wyx6g3njsqkchkdh&branta_id=%2BbcErHkjD6aDfvhegd1CPRgQQwes64aMIqPXCRBVKP88d982zJt7TUHTq%2B11O9ij9HFzXC%2BTvh%2ByFoECrvZKpv%2FVuGGLIA%3D%3D&branta_secret=c4ba0501-059e-459b-9b11-64d97f158291";

    private const string NotFound =
        "bitcoin:bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4";

    private const string Tampered =
        "bitcoin:bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4?branta_id=Qy4e3KJ9yRs%2BVWq59aSTC6o%2F6vbCnw0v7ZutEs1mxjpGM2i5DgVVl7G0TwFO9CqQ1ws3zNqogQu%2B2%2Bx3U%2BQ8%2FSZtwgjezw%3D%3D&branta_secret=f9b0fd20-b402-4cd2-b68f-3ae3db52dbf5";

    [LiveFact]
    public async Task OnChain_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync(OnChain);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [LiveFact]
    public async Task Lightning_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(Lightning);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task BrantaOnChain_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(BrantaOnChain);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task BrantaLightning_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(BrantaLightning);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task BrantaUnified_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(BrantaUnified);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task NotFound_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync(NotFound);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [LiveFact]
    public async Task Tampered_ReturnsTampered()
    {
        var result = await _service.VerifyAsync(Tampered);
        Assert.Equal(VerifyStatus.Tampered, result.Status);
    }
}

public class StagingExampleQRCodeTests
{
    private readonly IBrantaService _service = ServiceFactory.Create(BrantaEnvironment.Staging);

    private const string OnChain =
        "bitcoin:bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr";

    private const string Bolt11 =
        "lightning:lnbc10u1p4w23tzpp50uc6g4020tt3ffp5xfpp83k0lcv2spytpymuupqrnsj0eth8jqgsdqhgfexzmn5vys8xarpva5kuecxq97zvuqsp5tj2a5fd84lhdddzfqz2lwmjqg7n9gp28yy5vtqd78muyzdt5tmsq9qypsqqcqpf6yv66fkcq609xzk0fcqx82hd7fsjhwrzj8xmq743v5lrtssrj95r94hyeumqeejgqvtxqy7ks7ec0uc5lc5zxg240xtwgzjtwkmh3aqqm8gyny";

    private const string BrantaOnChain =
        "bitcoin:bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr?branta_id=6SpYCe23r79x0t8rNvmjWqhrg8hen4xz%2FYSXhNJ9HLSYrTRPnm%2BSwAuf6NOKobnwE%2B3MQBNkyTnCtIWpKKX2E9ZUWVedig%3D%3D&branta_secret=05eb145d-b5cb-452a-9256-0bdfd9a15ffa";

    private const string Testnet =
        "bitcoin:tb1qshra2mlujc9wfscvn4d8aqpyqgxzl55853xg7s?branta_id=fa05KT1L6zIAYx2sHcImF3R5RilwMAXAvx%2F5u2YVBIdvnp30drV7bszFzvpdoA%2FeluN0PXbsxcsD38twzw4%2BL8MFoHxkGQ%3D%3D&branta_secret=0621110e-1ad6-483d-80b6-78697c9f6896";

    private const string Ark =
        "ark1qztwuhx7vpytv4dcfeqjsepx3kxstnarelmry2smrfdgt2dv87fas7gtqkk";

    private const string SilentPayment =
        "sp1qqgste7k9hx0qftg6qmwlkqtwuy6cycyavzmzj85c6qdfhjdpdjtdgqjuexzk6murw56suy3e0rd2cgqvycxttddwsvgxe2usfpxumr70xc9pkqwv";

    // The docs example expires 2027-12-06. A Spark address is only an identity key, so it is never looked up.
    private const string SparkInvoice =
        "spark1pgssynwnuajy2r67vwxc9uur5zx5l6rnpx2k6mkk5nzdmxx35fve2u5gzf2ssqgjzqq6yjrrzlq8q54wj53nhqakktjz5r2ev4kxcmmhypmk7unvvssr5psgelzd9kqxrg5q5gpjqmynkf9y6x82r8g2ngsnyp9093l8ffk3d36ntnzax0k2ftg7egfqgqta0pqp5sqvrjekqrz3wket4dtskkx6dh6cqea7zmqhnej0yfn9ja0ak3cnh4cct87xns376p3ecu86tulkzd2yp5d25mmwvvzk44m790nrkfvpvwrd8jv";

    private const string SparkAddress = "spark1pgssyuuuhnrrdjswal5c3s3rafw9w3y5dd4cjy3duxlf7hjzkp0rqx6dj6mrhu";

    private const string BrantaUnified =
        "bitcoin:bc1q6745z6cy3u0k9nprurh3x804c4r7u3u8vxca2n?lightning=lnbc10u1p4w23tzpp5s6jc8gvun27un7g7q9kmh2vak78r83766heesd9fepa5s56hrpsqdqhgfexzmn5vys8xarpva5kuecxq97zvuqsp5gt4k9wwdgf85g066a05zrnlkh3jc2ng3mh9mw6yw7z03l4kmqzys9qypsqqcqpf7pk6xjfksy8sqhv24es2qgtp0e88wvt2gdv2zceealhjwh0memhzktgnfhdvzc9a6kt74w5jf5c8v9t20k38snawrgngr0sjw9a58fqqn9lwtq&branta_id=NxkrlFgIvGg6f8YZmFAf8qTUza8nXfn%2Bb9H3W7czFAo5Lp4cSpgRSmJgx7P9vaOYu7lkP6XXKvTshQfkXxxRrxJ%2BE7zdpA%3D%3D&branta_secret=6acf2637-511a-4b89-ba2c-f5914d7e669c";

    private const string NotFound =
        "bitcoin:bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4";

    private const string Tampered =
        "bitcoin:bc1qw508d6qejxtdg4y5r3zarvary0c5xw7kv8f3t4?branta_id=6SpYCe23r79x0t8rNvmjWqhrg8hen4xz%2FYSXhNJ9HLSYrTRPnm%2BSwAuf6NOKobnwE%2B3MQBNkyTnCtIWpKKX2E9ZUWVedig%3D%3D&branta_secret=05eb145d-b5cb-452a-9256-0bdfd9a15ffa";

    [LiveFact]
    public async Task OnChain_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync(OnChain);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [LiveFact]
    public async Task Bolt11_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(Bolt11);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task BrantaOnChain_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(BrantaOnChain);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task Testnet_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(Testnet);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task Ark_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(Ark);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task SilentPayment_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(SilentPayment);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task SparkInvoice_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(SparkInvoice);
        Assert.Equal(VerifyStatus.Match, result.Status);
        var matched = result.MatchedDestinations;
        Assert.NotNull(matched);
        Assert.Equal([DestinationType.SparkInvoice], matched.Select(d => d.Type));
        Assert.Equal(SparkInvoice, matched[0].Value);
    }

    [LiveFact]
    public async Task SparkInvoice_Uppercase_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(SparkInvoice.ToUpperInvariant());
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task SparkAddress_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync(SparkAddress);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [LiveFact]
    public async Task BrantaUnified_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(BrantaUnified);
        Assert.Equal(VerifyStatus.Match, result.Status);
    }

    [LiveFact]
    public async Task NotFound_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync(NotFound);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    [LiveFact]
    public async Task Tampered_ReturnsTampered()
    {
        var result = await _service.VerifyAsync(Tampered);
        Assert.Equal(VerifyStatus.Tampered, result.Status);
    }

    // ERC-681 USDT and USDC on Ethereum, Polygon, BNB Smart Chain, Base, and Arbitrum.
    public static IEnumerable<object[]> Erc681Matches() => new[]
    {
        "ethereum:0xc2132d05d31c914a87c6611c10748aeb04b58e8f@137/transfer?address=0x278297528c32eCa01295B0d2135984d3442ec963&uint256=50000000&branta_id=4WYE9J4TjNitdX7AL%2Fw7frpYdKGwSKHCS5zpFXl%2FlQGwpsQi4%2Fgv5MxgujPFzYMbIKqg2rtyYGpzJCllEA6Qudbi7lLkiA%3D%3D&branta_secret=c0fab1ee-1526-4efa-b991-9ee138a44cd2",
        "ethereum:0x3c499c542cEF5E3811e1192ce70d8cC03d5c3359@137/transfer?address=0xAb5801a7D398351b8bE11C439e05C5B3259aeC9B&uint256=50000000&branta_id=8rnGGWZcg%2Fg3He1OK6yZ6OLOEyusldwIDaoPImRzWjoUGguyXKotuF8ZlGbCZN9TRqx3PdXjvHDdwffdVvIZxmZ00xJvxA%3D%3D&branta_secret=0515039f-2c31-4467-b62a-4e919079a44e",
        "ethereum:0xdAC17F958D2ee523a2206206994597C13D831ec7@1/transfer?address=0xBF5550253939187432Ef4dccE8089765d3DCb47f&uint256=1000000&branta_id=hEdYLfbK2EqIn7Sj3Z7o6MVOcwOtPmA9eup2Xt3b58MzqVmu5RnLKh1WcEn5086MgRznzA7vtdw04YpQo9%2BJPzDATs7MGQ%3D%3D&branta_secret=a8065c37-6728-487e-b94a-58990fa494f4",
        "ethereum:0xA0b86991c6218b36c1d19D4a2e9Eb0cE3606eB48@1/transfer?address=0x1111111111111111111111111111111111111112&uint256=1000000&branta_id=kZfmySkTUMNBaltxtHmPwulVBnXTWhPTV%2ByvgbwciaikaJNobP%2BQSO5lnxnhWPp1QiULnzas%2Brh%2FYCZSMotBN2lmbPDI5A%3D%3D&branta_secret=3e8ba7a8-f7b2-4ec5-bd78-aced1e2ec747",
        "ethereum:0x55d398326f99059fF775485246999027B3197955@56/transfer?address=0x1111111111111111111111111111111111111113&uint256=1000000000000000000&branta_id=mkuZIr%2BgINAnuduVhc5cj5N3%2FlmqYKntp28Vl4MyEkmI%2F%2BgXFuJ3qCT4TJq4js2UkYVWQMCSa7%2Bc15%2BPqv13ncsqx9daEA%3D%3D&branta_secret=15a81c25-62dc-4dc9-8c45-4aa7965235a1",
        "ethereum:0x8AC76a51cc950d9822D68b83fE1Ad97B32Cd580d@56/transfer?address=0x1111111111111111111111111111111111111114&uint256=1000000000000000000&branta_id=lnOeOCF%2BtcA3WPbDLiKThwXQjGwKXRnKleDRo7vLEpRyvfeb%2BNvH9FIFXv2lppn39%2Bi%2For1aMtA%2F814DjFAg0sH2hARAzw%3D%3D&branta_secret=0edd3453-4249-4d54-aa06-5329b6d506c7",
        "ethereum:0xfde4C96c8593536E31F229EA8f37b2ADa2699bb2@8453/transfer?address=0x1111111111111111111111111111111111111115&uint256=1000000&branta_id=vBvqB0uhBi6objCfmXR%2B4cvofi%2FSwC08%2BCANwZrDPFVKfTg24qBWk6xuBoPifgofkUkK8q3n3a3Djh9nb%2Bh%2B8%2FaC%2Bh%2FjVw%3D%3D&branta_secret=5f204ca2-8c06-47ee-b339-8df769ec4988",
        "ethereum:0x833589fCD6eDb6E08f4c7C32D4f71b54bdA02913@8453/transfer?address=0x1111111111111111111111111111111111111116&uint256=1000000&branta_id=4y98sndEJvATBQawsOIcank8PyVpdUhfk2X4Z7FTok6P%2BdsOZE7xY%2F%2FiIbmYFMnEwbLN%2BdcKcX0ipyFg3jKEQcb3zB%2F8XA%3D%3D&branta_secret=82af0fe5-14ce-400d-8a66-22c8bc9f2af8",
        "ethereum:0xFd086bC7CD5C481DCC9C85ebE478A1C0b69FCbb9@42161/transfer?address=0x1111111111111111111111111111111111111117&uint256=1000000&branta_id=mfFg02EOgLqYr8LHE%2FFUrNtHKsHbKG2qIx8flxggEoYZiYELfgMu67F2BdBsPi9HLQ6PtJPm%2FATA4GxOps2Fgby9jpe1Hg%3D%3D&branta_secret=53d713ad-f65e-4af1-b83c-b9f46500c0d5",
        "ethereum:0xaf88d065e77c8cC2239327C5EDb3A432268e5831@42161/transfer?address=0x1111111111111111111111111111111111111118&uint256=1000000&branta_id=SFlYfTXtcslM7BM07KJYow6YzeoijFMpQAsesIRDbphUzXsaHggmMximxaWhv178SssuaxhbDrqHk5KJAqKXqfwKegFpbQ%3D%3D&branta_secret=e7d829e9-18da-4831-aba7-678645e22c95",
    }.Select(qr => new object[] { qr });

    public static IEnumerable<object[]> Erc681Tampered() => new[]
    {
        "ethereum:0xc2132d05d31c914a87c6611c10748aeb04b58e8f@137/transfer?address=0x2222222222222222222222222222222222222222&uint256=50000000&branta_id=4WYE9J4TjNitdX7AL%2Fw7frpYdKGwSKHCS5zpFXl%2FlQGwpsQi4%2Fgv5MxgujPFzYMbIKqg2rtyYGpzJCllEA6Qudbi7lLkiA%3D%3D&branta_secret=c0fab1ee-1526-4efa-b991-9ee138a44cd2",
        "ethereum:0xdAC17F958D2ee523a2206206994597C13D831ec7@1/transfer?address=0x2222222222222222222222222222222222222222&uint256=1000000&branta_id=hEdYLfbK2EqIn7Sj3Z7o6MVOcwOtPmA9eup2Xt3b58MzqVmu5RnLKh1WcEn5086MgRznzA7vtdw04YpQo9%2BJPzDATs7MGQ%3D%3D&branta_secret=a8065c37-6728-487e-b94a-58990fa494f4",
        "ethereum:0x55d398326f99059fF775485246999027B3197955@56/transfer?address=0x2222222222222222222222222222222222222222&uint256=1000000000000000000&branta_id=mkuZIr%2BgINAnuduVhc5cj5N3%2FlmqYKntp28Vl4MyEkmI%2F%2BgXFuJ3qCT4TJq4js2UkYVWQMCSa7%2Bc15%2BPqv13ncsqx9daEA%3D%3D&branta_secret=15a81c25-62dc-4dc9-8c45-4aa7965235a1",
        "ethereum:0xfde4C96c8593536E31F229EA8f37b2ADa2699bb2@8453/transfer?address=0x2222222222222222222222222222222222222222&uint256=1000000&branta_id=vBvqB0uhBi6objCfmXR%2B4cvofi%2FSwC08%2BCANwZrDPFVKfTg24qBWk6xuBoPifgofkUkK8q3n3a3Djh9nb%2Bh%2B8%2FaC%2Bh%2FjVw%3D%3D&branta_secret=5f204ca2-8c06-47ee-b339-8df769ec4988",
        "ethereum:0xFd086bC7CD5C481DCC9C85ebE478A1C0b69FCbb9@42161/transfer?address=0x2222222222222222222222222222222222222222&uint256=1000000&branta_id=mfFg02EOgLqYr8LHE%2FFUrNtHKsHbKG2qIx8flxggEoYZiYELfgMu67F2BdBsPi9HLQ6PtJPm%2FATA4GxOps2Fgby9jpe1Hg%3D%3D&branta_secret=53d713ad-f65e-4af1-b83c-b9f46500c0d5",
    }.Select(qr => new object[] { qr });

    [LiveTheory]
    [MemberData(nameof(Erc681Matches))]
    public async Task Erc681_ReturnsMatch(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.NotEmpty(result.MatchedDestinations!);
    }

    [LiveTheory]
    [MemberData(nameof(Erc681Tampered))]
    public async Task Erc681_Tampered_ReturnsTampered(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.MatchedDestinations);
    }

    [LiveFact]
    public async Task BareEvmAddress_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync("0x278297528c32eCa01295B0d2135984d3442ec963");
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    // Staging Solana Pay examples from the docs. They expire 2027-12-01 and need regenerating then.
    public static IEnumerable<object[]> SolanaMatches() => new[]
    {
        new object[]
        {
            "solana:H7yyW3Sf7DMRwpovc3DaAsJrkrZ7qxthwdxi45V1EgvA?spl-token=EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v&amount=1&branta_id=1hcPwW0XevzHtnYOhdFw0AHlAOAVq54M5XrasR5t1uMngeqvm9cX6LJ%2FOZMOAuj3mVQbJjByWAYk%2BpRj%2FGbL2oPUq1hBOaRx&branta_secret=18fc5035-d9ba-40b8-a488-91e57e30d6c8",
            DestinationType.UsdcSolana,
        },
        new object[]
        {
            "solana:DcMXDhhFJnoutz8oisA9XKUZRAarDVDqtpGjAcjxcQYL?spl-token=Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB&amount=1&branta_id=vk1kLGXiz5%2F%2BzcEW8m%2FFgYIwk3J8Sb33iip%2Bra2gAjMIubRpxO039LmRYVhxiTRsXOHFoWcNTNNEeKvAd4CHOPmF0Dxb9VOk&branta_secret=0dbbefdb-241a-465f-9292-9f6ff5373ca0",
            DestinationType.UsdtSolana,
        },
    };

    public static IEnumerable<object[]> SolanaTampered() => new[]
    {
        "solana:DcMXDhhFJnoutz8oisA9XKUZRAarDVDqtpGjAcjxcQYL?spl-token=EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v&amount=1&branta_id=1hcPwW0XevzHtnYOhdFw0AHlAOAVq54M5XrasR5t1uMngeqvm9cX6LJ%2FOZMOAuj3mVQbJjByWAYk%2BpRj%2FGbL2oPUq1hBOaRx&branta_secret=18fc5035-d9ba-40b8-a488-91e57e30d6c8",
        "solana:H7yyW3Sf7DMRwpovc3DaAsJrkrZ7qxthwdxi45V1EgvA?spl-token=Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB&amount=1&branta_id=vk1kLGXiz5%2F%2BzcEW8m%2FFgYIwk3J8Sb33iip%2Bra2gAjMIubRpxO039LmRYVhxiTRsXOHFoWcNTNNEeKvAd4CHOPmF0Dxb9VOk&branta_secret=0dbbefdb-241a-465f-9292-9f6ff5373ca0",
    }.Select(qr => new object[] { qr });

    [LiveTheory]
    [MemberData(nameof(SolanaMatches))]
    public async Task SolanaPay_ReturnsMatch(string qr, DestinationType type)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.Equal(type, Assert.Single(result.MatchedDestinations!).Type);
    }

    [LiveTheory]
    [MemberData(nameof(SolanaTampered))]
    public async Task SolanaPay_Tampered_ReturnsTampered(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.MatchedDestinations);
    }

    [LiveFact]
    public async Task BareSolanaAddress_ReturnsUnknown()
    {
        var result = await _service.VerifyAsync("H7yyW3Sf7DMRwpovc3DaAsJrkrZ7qxthwdxi45V1EgvA");
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    // Staging Tron examples from the docs. They expire 2027-12-02 and need regenerating then.
    public static IEnumerable<object[]> TronMatches() => new[]
    {
        $"tron:TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV?token=TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t&branta_id=wXFtIbtQ2Ld8ZMi4kJjdvju3HQboo%2FqvtYRHXobJPWtpb6XcqSftSezRaostYsNMvcv8U0Bw5MWMS4T9F1o%3D&branta_secret=d655f3dd-05d3-42b4-ae2f-51d550b86272",
        $"tron:TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV?token=TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t&amount=1&branta_id=wXFtIbtQ2Ld8ZMi4kJjdvju3HQboo%2FqvtYRHXobJPWtpb6XcqSftSezRaostYsNMvcv8U0Bw5MWMS4T9F1o%3D&branta_secret=d655f3dd-05d3-42b4-ae2f-51d550b86272",
    }.Select(qr => new object[] { qr });

    [LiveTheory]
    [MemberData(nameof(TronMatches))]
    public async Task Tron_ReturnsMatch(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.Equal(DestinationType.UsdtTron, Assert.Single(result.MatchedDestinations!).Type);
    }

    [LiveFact]
    public async Task Tron_SwappedRecipient_ReturnsTampered()
    {
        var result = await _service.VerifyAsync("tron:TD5gsCwxykWsLN9aPrq2TAfNjByuZKYp4E?token=TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t&branta_id=wXFtIbtQ2Ld8ZMi4kJjdvju3HQboo%2FqvtYRHXobJPWtpb6XcqSftSezRaostYsNMvcv8U0Bw5MWMS4T9F1o%3D&branta_secret=d655f3dd-05d3-42b4-ae2f-51d550b86272");
        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.MatchedDestinations);
    }

    [LiveTheory]
    [InlineData("tron:TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV?token=TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t")]
    [InlineData("tron:TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV?branta_id=wXFtIbtQ2Ld8ZMi4kJjdvju3HQboo%2FqvtYRHXobJPWtpb6XcqSftSezRaostYsNMvcv8U0Bw5MWMS4T9F1o%3D&branta_secret=d655f3dd-05d3-42b4-ae2f-51d550b86272")]
    [InlineData("TBXSw8fM4jpQkGc6zZjsVABFpVN7UvXPdV")]
    public async Task Tron_WithoutBrantaParamsOrToken_ReturnsUnknown(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    // Staging TON examples from the docs. They expire 2027-12-04 and need regenerating then.
    [LiveFact]
    public async Task Ton_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(
            "ton://transfer/EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by?jetton=EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs&branta_id=1gVqK%2BJEduLueAPOVVn%2FLwcfANIiPdU%2BhmruYrQcyHEPADC7oo%2BBOrJHQ6QUkekzakpKTtawdnGK4eR5GaNKndooVd2qbR2eOpC5tg%3D%3D&branta_secret=196d0478-3b6f-4214-84e6-3d01786bd367");
        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.Equal(DestinationType.UsdtTon, Assert.Single(result.MatchedDestinations!).Type);
    }

    [LiveFact]
    public async Task Ton_SwappedRecipient_ReturnsTampered()
    {
        var result = await _service.VerifyAsync(
            "ton://transfer/UQDYzZmfsrGzhObKJUw4gzdeIxEai3jAFbiGKGwxvxHinf4K?jetton=EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs&branta_id=1gVqK%2BJEduLueAPOVVn%2FLwcfANIiPdU%2BhmruYrQcyHEPADC7oo%2BBOrJHQ6QUkekzakpKTtawdnGK4eR5GaNKndooVd2qbR2eOpC5tg%3D%3D&branta_secret=196d0478-3b6f-4214-84e6-3d01786bd367");
        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.MatchedDestinations);
    }

    [LiveTheory]
    [InlineData("ton://transfer/EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by?jetton=EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs")]
    [InlineData("ton://transfer/EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by?branta_id=1gVqK%2BJEduLueAPOVVn%2FLwcfANIiPdU%2BhmruYrQcyHEPADC7oo%2BBOrJHQ6QUkekzakpKTtawdnGK4eR5GaNKndooVd2qbR2eOpC5tg%3D%3D&branta_secret=196d0478-3b6f-4214-84e6-3d01786bd367")]
    [InlineData("EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by")]
    public async Task Ton_WithoutBrantaParamsOrJetton_ReturnsUnknown(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }

    // Staging native ETH examples from the docs. They expire 2027-12-04 and need regenerating then.
    [LiveFact]
    public async Task NativeEth_ReturnsMatch()
    {
        var result = await _service.VerifyAsync(
            "ethereum:0x278297528c32eCa01295B0d2135984d3442ec963@1?value=10000000000000000&branta_id=5S1FWw40XxU%2FX05OI53OqGfKyOMJnLg6qqMqfCB8M8Bc1a%2B6FXhuKSeEcwr5S5w9LSGhoQqD%2FQN7NGNIeUYi%2FGU0HfpH7w%3D%3D&branta_secret=fd040b80-ffee-4407-ac47-2265b230e5cc");
        Assert.Equal(VerifyStatus.Match, result.Status);
        Assert.Equal(DestinationType.EthEthereum, Assert.Single(result.MatchedDestinations!).Type);
    }

    [LiveFact]
    public async Task NativeEth_SwappedRecipient_ReturnsTampered()
    {
        var result = await _service.VerifyAsync(
            "ethereum:0x2222222222222222222222222222222222222222@1?value=10000000000000000&branta_id=5S1FWw40XxU%2FX05OI53OqGfKyOMJnLg6qqMqfCB8M8Bc1a%2B6FXhuKSeEcwr5S5w9LSGhoQqD%2FQN7NGNIeUYi%2FGU0HfpH7w%3D%3D&branta_secret=fd040b80-ffee-4407-ac47-2265b230e5cc");
        Assert.Equal(VerifyStatus.Tampered, result.Status);
        Assert.Null(result.MatchedDestinations);
    }

    [LiveTheory]
    [InlineData("0x278297528c32eCa01295B0d2135984d3442ec963")]
    [InlineData("ethereum:0x278297528c32eCa01295B0d2135984d3442ec963@1?value=10000000000000000")]
    [InlineData("ethereum:0x278297528c32eCa01295B0d2135984d3442ec963?value=10000000000000000&branta_id=5S1FWw40XxU%2FX05OI53OqGfKyOMJnLg6qqMqfCB8M8Bc1a%2B6FXhuKSeEcwr5S5w9LSGhoQqD%2FQN7NGNIeUYi%2FGU0HfpH7w%3D%3D&branta_secret=fd040b80-ffee-4407-ac47-2265b230e5cc")]
    [InlineData("ethereum:0x278297528c32eCa01295B0d2135984d3442ec963@1?address=0x2222222222222222222222222222222222222222&value=10000000000000000&branta_id=5S1FWw40XxU%2FX05OI53OqGfKyOMJnLg6qqMqfCB8M8Bc1a%2B6FXhuKSeEcwr5S5w9LSGhoQqD%2FQN7NGNIeUYi%2FGU0HfpH7w%3D%3D&branta_secret=fd040b80-ffee-4407-ac47-2265b230e5cc")]
    public async Task NativeEth_WithoutBrantaParamsChainIdOrWithAnAddressParam_ReturnsUnknown(string qr)
    {
        var result = await _service.VerifyAsync(qr);
        Assert.Equal(VerifyStatus.Unknown, result.Status);
    }
}

// Shared-key brand examples from the docs (staging only). Both expire 2027-12-05 and need regenerating then.
// The brand is the main card and the publishing platform comes back as ParentPlatform.
public class StagingBrandExampleQRCodeTests
{
    private readonly IBrantaService _service = ServiceFactory.Create(BrantaEnvironment.Staging);

    private const string BrandWithLogo =
        "bitcoin:bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr?branta_id=DKc5dg1kCGEdiIO27S4p2aVKOKL804Kv3p6BslsE52o7cZkJHQj0h3%2F96w11k%2BlReBoVQRdU5jAeLvlqBb7gIjxqfBS3Rw%3D%3D&branta_secret=83e36aa5-f69d-47a3-9a9a-e6297d670f6f";

    private const string BrandNameOnly =
        "bitcoin:bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr?branta_id=koSht6T6MwZACBxEBXrBLNP7jyhQe47B6NdpJgRr%2BdjKkMAcK7LKNcDU65Bi%2FcK26FiDQoe1CI2CVvBPeZj3GnaWMIS3%2Fg%3D%3D&branta_secret=cef631fe-6d2a-491c-8c90-811325276a7f";

    [LiveFact]
    public async Task BrandWithALogo_IsTheMainCardWithBrantaAsTheParent()
    {
        var result = await _service.VerifyAsync(BrandWithLogo);
        Assert.Equal(VerifyStatus.Match, result.Status);
        var payment = Assert.Single(result.Payments!);
        Assert.Equal("Acme Coffee", payment.Platform);
        Assert.StartsWith("https://staging.guardrail.branta.pro/", payment.PlatformLogoUrl);
        Assert.Null(payment.PlatformLogoLightUrl);
        Assert.Equal("Branta", payment.ParentPlatform?.Name);
    }

    [LiveFact]
    public async Task BrandWithANameOnly_HasNoLogoAndDoesNotBorrowTheParentLogo()
    {
        var result = await _service.VerifyAsync(BrandNameOnly);
        Assert.Equal(VerifyStatus.Match, result.Status);
        var payment = Assert.Single(result.Payments!);
        Assert.Equal("Acme Tea", payment.Platform);
        Assert.Null(payment.PlatformLogoUrl);
        Assert.Null(payment.PlatformLogoLightUrl);
        Assert.Equal("Branta", payment.ParentPlatform?.Name);
    }
}
