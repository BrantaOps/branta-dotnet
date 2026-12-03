# Branta .NET SDK

.NET SDK for [Branta](https://developer.branta.pro). Targets `net8.0` and `net10.0`.

Status handling and parent platforms are in the [developer docs](https://developer.branta.pro).

## Install

```bash
dotnet add package Branta
```

## Send

```csharp
using Branta;

var service = new BrantaService(BrantaEnvironment.Production);

var result = await service.VerifyAsync(input); // scanned QR or pasted text

switch (result.Status)
{
    case VerifyStatus.Match:
        // verified: result.Payments, result.MatchedDestinations, result.VerifyUrl
        break;
    case VerifyStatus.Unknown:
        break;
    case VerifyStatus.Tampered:
        break;
    case VerifyStatus.Incomplete:
        break;
}
```

`VerifyAsync` also reads ERC-681, Solana Pay, and `tron:` transfer URIs for stablecoins. What to show for each status: [Send](https://developer.branta.pro/setup/send). What produces each status: [Status rules](https://developer.branta.pro/setup/send/status-rules).

## Receive

```csharp
using Branta;

var service = new BrantaService(BrantaEnvironment.Production, apiKey: "<api-key>");

var payment = new PaymentBuilder()
    .SetDescription("Invoice #12345")
    .AddDestination("bc1q…", DestinationType.BitcoinAddress)
    .SetTtl(600) // seconds
    .Build();

var posted = await service.AddPaymentAsync(payment);
// Store posted.Secret with the invoice. Put branta_id and branta_secret on the QR.
// Link the sender to posted.VerifyUrl.
```

`AddPaymentAsync` accepts the types on [Destination types](https://developer.branta.pro/destination-types).

### Brand

A platform that shares one API key across payees can tag a payment with the payee's brand: a name plus optional logo URLs.

```csharp
var payment = new PaymentBuilder()
    .AddDestination("bc1q…", DestinationType.BitcoinAddress)
    .SetBrand("Acme", logoUrl: "https://…/logo.png", logoLightUrl: "https://…/logo-light.png")
    .Build();
```

### HMAC signing

Create a Secret in Guardrail and set it as `HmacSecret`. The service signs each `AddPaymentAsync`. Keep it server-side. See [HMAC signing](https://developer.branta.pro/setup/receive/hmac-signing).

```csharp
var service = new BrantaService(new BrantaApiOptions
{
    Environment = BrantaEnvironment.Production,
    ApiKey = "<api-key>",
    HmacSecret = "<secret>",
});
```

ASP.NET: `services.ConfigureBrantaServices(options)` registers `IBrantaService`.

[Changelog](CHANGELOG.md)
