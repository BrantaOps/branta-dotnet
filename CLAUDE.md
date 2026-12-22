# Branta .NET SDK

.NET SDK published as the `Branta` NuGet package. Consumers (wallets, platforms, parent platforms) call `BrantaService` to look up or post payments to Branta. `README.md` is the install, constructor, and samples guide.

## Behavior contract

What `verify` returns and how native ETH, ERC-681, Solana Pay, `tron:`, and `ton://transfer` URIs and Spark invoices are parsed: [Status rules](https://developer.branta.pro/setup/send/status-rules). Which rails encrypt with what key: [Encryption](https://developer.branta.pro/setup/receive/encryption). Send handling is on [Send](https://developer.branta.pro/setup/send), and the type list on [Destination types](https://developer.branta.pro/destination-types). Do not restate them here. Change the docs first, then the SDK.

Invariants that break silently. Check them before you change `verify` or `addPayment`:

- A raw on-chain address (including `tb1` / `bcrt1` / bare `0x`) is `unknown` and does not GET.
- A swapped address is `tampered`. `unknown`, `tampered`, and `incomplete` are returned, never thrown.
- The token is `matchedDestinations[].type`, never the URI scheme.
- A logo-domain mismatch throws. Every other lookup failure is a status.
- `addPayment` encrypts a copy and leaves the caller's `Payment` unchanged.
- The payment POST sends `X-Branta-SDK: <language>/<version>`. A GET never does. [SDK header](https://developer.branta.pro/tech/api/receive#sdk-header)
- `Branta.Tests/Fixtures/native-eth-uris.json` is the native ETH URI vector list shared by every Branta SDK. Change a vector in all of them together.
- `Branta.Tests/Fixtures/spark-invoices.json` is the Spark invoice list shared by every Branta SDK: parse vectors (what is and is not an invoice) and the derived-key vector (secret and ciphertext). Change a vector in all of them together.
- `Branta.Tests/Fixtures/brand-lookups.json` is the shared-key brand lookup list shared by every Branta SDK: the raw GET body and what `verify` must expose. Change a case in all of them together.
- Keep parity with every 5.x Branta SDK. A public method added or changed here is mirrored in each of them.

## .NET specifics

- The contract's names are `VerifyAsync`, `AddPaymentAsync`, `VerifyStatus` (`Match`, `Unknown`, `Tampered`, `Incomplete`), `MatchedDestinations[].Type`, and `VerifyUrl`.
- A logo-domain mismatch throws `BrantaPaymentException`.
- `DestinationType` is only what `AddPaymentAsync` accepts. There is no `usdc_ton`. It waits on a named TON USDC jetton master.
- `HmacSecret` signs `POST /v2/payments` for platforms with Require HMAC on. It is not obsolete. For parent platforms, a shared `ApiKey` plus `SetBrand` replaces the deprecated per-client HMAC flow.
- `SetBrand(name, logoUrl, logoLightUrl)` and `Payment.Brand` are the brand API. The wire field is `brand`. `SetChildPlatform`, `Payment.ChildPlatform`, and the `child_platform` field were removed in 5.0. Only `Brand` is read and sent. Do not read `child_platform` from a response, and never send it. Logo-domain checks use only `Brand`.
- Hosts: Production `https://api.branta.pro`, Staging `https://api.staging.branta.pro`, Localhost `http://localhost:3000`. An unset `Environment` is staging (a per-call value wins, then the one the service was built with).
- API keys are `branta_live_<hex>` (Production), `branta_staging_<hex>` (Staging) or `branta_dev_<hex>` (Localhost), matched ordinally. A key whose prefix names another environment than the call goes to makes `AddPaymentAsync` throw `BrantaPaymentException` with `Reason` `BrantaPaymentErrorReason.ApiKeyWrongEnvironment` (`ReasonCode` `api_key_wrong_environment`), and `IsApiKeyValidAsync` return `false`, before any request. The check is in `BrantaClient`. A missing key is still `Unauthorized` first. A key with no known prefix is not checked. `VerifyAsync` uses no key and is not checked. The message never contains the key.
- `BrantaApiOptions.Timeout` (`TimeSpan?`) sets the per-call HTTP limit. Default 30s. `null`, zero, or negative means the default, and a value over about 24.8 days is capped. It is read from the service options only, never from a per-call `BrantaApiOptions`. `BrantaClient` enforces it with a linked `CancellationTokenSource`, so the `HttpClient` Branta owns (the shared default one, and the named `"Branta"` client `ConfigureBrantaServices` registers) has its own `Timeout` switched off. `ConfigureBrantaServices` must never change the timeout of the host app's other `HttpClient`s, so it registers a named client and never uses `ConfigureHttpClientDefaults`. A lookup that times out is `Incomplete`. A post or `IsApiKeyValidAsync` that times out throws `BrantaPaymentException`. A caller's canceled token is rethrown as `OperationCanceledException`.

## Solution layout

- `Branta/` — the SDK that ships as the `Branta` NuGet package. `Branta.csproj` targets `net8.0;net10.0`.
- `Branta.Tests/` — xUnit test project mirroring the SDK folders (`Services`, `Classes`, `Integration`).
- `Branta.sln` — wires the two projects together.

Public API lives in `namespace Branta` (plus the DI extension under `Microsoft.Extensions.DependencyInjection`):

- `IBrantaService` / `BrantaService` (`VerifyAsync`, `AddPaymentAsync`, `IsApiKeyValidAsync`). Construct with `new BrantaService(BrantaEnvironment)` or DI.
- `PaymentBuilder`, `Payment`, `Destination`, `Platform`, `VerifyResult` / `VerifyStatus` (including `MatchedDestinations` on Match), `AddPaymentResult`.
- `BrantaApiOptions`, `BrantaEnvironment`, `DestinationType`, `BrantaPaymentException`, `BrantaPaymentErrorReason`.

Do **not** make public: `BrantaClient`, `QRParser`, AES helpers, `DestinationTypes` (the rail tables `EvmTokenRails` / `EvmTokenType` / `SolanaTokenRails` / `SolanaTokenType` / `IsSolanaType` / `TronTokenRails` / `TronTokenType` / `IsTronType` / `TonTokenRails` / `TonTokenType` / `IsTonType` / `IsSecretKeyAddress`), `IncompleteError`, or `TamperedError`. Prefer `internal`. `PublicApiTests` locks the exported surface with reflection.

`ConfigureBrantaServices(BrantaApiOptions)` is the DI entry point.

## Build / test / release

- Build: `dotnet build Branta.sln`
- Test + coverage gate (line coverage ≥80% in CI): `dotnet test Branta.sln /p:CollectCoverage=true /p:Threshold=80 /p:ThresholdType=line /p:ThresholdStat=total /p:Exclude="[Branta.Tests]*"`
- Live multi-rail: `BRANTA_RUN_INTEGRATION=1 BRANTA_API_KEY=… dotnet test --filter FullyQualifiedName~MultiRailRoundTrip`
- Live example-QR lookups: `BRANTA_RUN_INTEGRATION=1 dotnet test --filter FullyQualifiedName~ExampleQRCode`
- Release: bump `<AssemblyVersion>` in `Branta/Branta.csproj` (the `X-Branta-SDK` header reads it, and a test checks it against the top `CHANGELOG.md` release), build in Release, upload `Branta/bin/Release/Branta.X.X.X.nupkg` to nuget.org, then tag the release commit `vX.X.X` and push the tag.

## Conventions

- `BrantaApiOptions` can be passed per-call to override DI-registered defaults.
- Tests mirror SDK folders: `Branta.Tests/Services/...` mirrors `Branta/Services/...`. Public types are `namespace Branta` regardless of folder. Guardrail HTTP paths stay `/v2/...`.
