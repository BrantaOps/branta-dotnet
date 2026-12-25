# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [5.0.1] - 2026-12-25

### Fixed
- `VerifyUrl` no longer carries a readable destination. Opening the link sends its path to Branta. A bolt11, Ark, silent payment, or Spark invoice now links its encrypted value instead of the readable one, including on `incomplete`. An `ethereum:`, `solana:`, `tron:`, or `ton:` URI that the SDK cannot bind used to put the whole URI in the link, including any `branta_secret` in it. A result with nothing safe to link, such as a raw on-chain address, now has an empty `VerifyUrl`, so show no link for it.

## [5.0.0] - 2026-12-22

### Changed
- **Breaking:** `BrantaEnvironment` hosts. Production is `https://api.branta.pro` and staging is `https://api.staging.branta.pro`. They were `https://guardrail.branta.pro` and `https://staging.guardrail.branta.pro`. Localhost is unchanged. `VerifyUrl` and the logo-domain check use the new hosts.
- **Breaking:** an API key issued for one environment is rejected in another, before any request. A key is `branta_live_…` (Production), `branta_staging_…` (Staging), or `branta_dev_…` (Localhost). The match is case-sensitive. If the prefix does not match the environment the call goes to (a per-call `Environment` wins, then the one the service was built with, then staging), `AddPaymentAsync` throws a `BrantaPaymentException` whose `Reason` is `BrantaPaymentErrorReason.ApiKeyWrongEnvironment` (`ReasonCode` `api_key_wrong_environment`), and `IsApiKeyValidAsync` returns `false`. The message never contains the key. A key with no prefix, issued before prefixes existed, is not checked. A missing key is still `Unauthorized`. `VerifyAsync` sends no key and is unchanged.
- An unset `Environment` is now staging, as in the other Branta SDKs. It used to throw `Branta: Environment is a required option.` on the first call.
- **Breaking:** `IsApiKeyValidAsync` that times out now throws a `BrantaPaymentException` (with the cancellation as its `InnerException`). It used to let the `TaskCanceledException` from `HttpClient` through. A canceled `CancellationToken` is still rethrown as `OperationCanceledException`.
- `ConfigureBrantaServices` no longer sets a 30 second timeout on every `HttpClient` in the host app. 4.x used `ConfigureHttpClientDefaults`, which changed all of them. It now registers a named `"Branta"` client, so the app's other clients keep their own timeout (100 seconds by default, unless the app sets one). Branta's calls are limited by `BrantaApiOptions.Timeout`, 30 seconds by default.

### Added
- `BrantaPaymentException.Reason` (a `BrantaPaymentErrorReason?`) and `BrantaPaymentException.ReasonCode`. They are `null` except for `ApiKeyWrongEnvironment`. `new BrantaPaymentException(message)` still compiles.
- `BrantaApiOptions.Timeout`, a `TimeSpan?`: the wall-clock limit for each HTTP call. The default is still 30 seconds, and `null`, zero, or negative means the default. A value over about 24.8 days is capped at that. It is read from the options you build the service with (including `ConfigureBrantaServices`), not from a per-call `BrantaApiOptions`, and it applies to Branta's calls only. A lookup that times out is `Incomplete`. A post, or `IsApiKeyValidAsync`, that times out throws a `BrantaPaymentException` (with the cancellation as its `InnerException`). A canceled `CancellationToken` is still rethrown as `OperationCanceledException`.

### Removed
- **Breaking:** `PaymentBuilder.SetChildPlatform` and `Payment.ChildPlatform`, deprecated since `brand` was added in 4.5.0. Use `SetBrand` and `Payment.Brand`.
- The SDK no longer reads `child_platform` from a response. Only `brand` is read. A response that still carries `child_platform` has it ignored, so it is not exposed on `Payment` and its logo URLs are not checked. The SDK has not sent `child_platform` since 4.5.0.

### Upgrading from 4.x
- Use a key that matches the environment, or change the environment. Check `BrantaPaymentException.Reason` for `ApiKeyWrongEnvironment` to tell this apart from other failures.
- Replace `SetChildPlatform(...)` with `SetBrand(...)`, and `payment.ChildPlatform` with `payment.Brand`.
- Stop pinning the old `guardrail.branta.pro` hosts. Set `Environment` and the SDK picks the host. If you allow-list outbound hosts, add `api.branta.pro` and `api.staging.branta.pro`. The old hosts keep serving the API, so an older SDK version keeps working.
- Raise the package reference to `5.0.0`.

## [4.8.0] - 2026-12-07

### Added
- `DestinationType.SparkInvoice` (`spark_invoice`) for Spark invoices, for sats or a Spark token such as USDB. It is a derived-key type like bolt11: `AddPaymentAsync` encrypts it with the SHA-256 of the lowercased invoice, and `VerifyAsync` looks it up from the invoice alone. The invoice is not decoded, so the asset and amount are not read.
- `VerifyAsync` accepts a bare Spark invoice: one of `spark1`, `sparkrt1`, `sparkt1`, `sparks1`, or `sparkl1`, then only Bech32 characters, in any letter case, and more than 100 characters.
  - `unknown`, with no lookup: a Spark address (68 to 70 characters, an identity key with no signature), a `spark:` URI, or any string that is not a bare invoice.
  - `AddPaymentAsync` throws for a `spark_invoice` destination that is not an invoice.

## [4.7.0] - 2026-12-05

### Added
- `DestinationType.EthEthereum` (`eth_ethereum`) for native ETH on Ethereum mainnet. `AddPaymentAsync` encrypts it with a random secret like every other secret-key type.
- `VerifyAsync` accepts native ETH transfer URIs: `ethereum:<0x address>@1?value=<wei>&branta_id=<id>&branta_secret=<secret>`.
  - The URI selects only `eth_ethereum`. The recipient is the path, matched with case ignored, like a token recipient. `value`, `gas`, `gasLimit`, and `gasPrice` are not bound.
  - `unknown`, with no lookup: no chain id, any chain id other than exactly `@1` (including `@01`), a function or any other path segment (`/transfer`, `;key=value`), an ENS name or `pay-` form, a recipient that is not a lowercase `0x` plus 40 hex characters (`0X…` and percent-encoded forms are `unknown`), or an `address` query key in any letter case. A bare `0x…` address is still `unknown`.
- `VerifyAsync` accepts `ton://transfer` jetton transfer URIs for USDT on TON (`usdt_ton`): `ton://transfer/<recipient>?jetton=<master>&branta_id=<id>&branta_secret=<secret>`.
  - The `jetton` master selects the type. The recipient is the bound value, matched as the exact string. Both are case-sensitive, so another form of the same wallet (`UQ…` for `EQ…`) is `tampered`. `amount`, `text`, `bin`, and `exp` are not bound.
  - `unknown`, with no lookup: no `jetton` (native Toncoin), an unlisted master, a host other than lowercase `transfer`, userinfo or a port before the path (`ton://x@transfer/…`, `ton://transfer:80/…`), a `..` or `.` segment, or a recipient that is not a 48-character base64url address.

## [4.6.0] - 2026-12-02

### Added
- `verify` accepts `tron:` transfer URIs for USDT on Tron (`usdt_tron`): `tron:<recipient>?token=<contract>&branta_id=<id>&branta_secret=<secret>`.
  - The `token` contract selects the type. The recipient is the bound value. Both are case-sensitive. `amount` is not bound.
  - `unknown`, with no lookup: no `token` (native TRX), an unlisted contract, or a recipient that is not a 34-character Tron address.

## [4.5.0] - 2026-12-01

### Added
- `verify` accepts Solana Pay transfer URIs for USDT and USDC on Solana (`usdt_solana`, `usdc_solana`): `solana:<recipient>?spl-token=<mint>&amount=<decimal>&branta_id=<id>&branta_secret=<secret>`.
  - The `spl-token` mint selects the type. The recipient is the bound value. Both are case-sensitive. `amount` is not bound.
  - `unknown`, with no lookup: no `spl-token` (native SOL), an unlisted mint, or a transaction-request URL.
- `PaymentBuilder.SetBrand(name, logoUrl, logoLightUrl)` and `Payment.Brand`. A brand is the payee a shared-key platform tags a payment with. Responses accept `brand` or `child_platform` (`brand` wins) and populate both `Brand` and the deprecated `ChildPlatform`.
- `POST /v2/payments` now sends an `X-Branta-SDK` header (language and SDK version). GETs are unchanged.

### Changed
- `AddPaymentAsync` now sends `brand` (`name`, `logo_url`, `logo_light_url`) and never `child_platform`.
- The logo-domain mismatch message for a brand reads `brand.logoUrl` / `brand.logoLightUrl` (was `childPlatform.…`).
- `HmacSecret` on `BrantaApiOptions` is no longer `[Obsolete]`. Platforms with Require HMAC on need it to sign `AddPaymentAsync`. Only the per-client parent-platform flow is deprecated; a shared `ApiKey` with `SetBrand` replaces it.

### Deprecated
- `PaymentBuilder.SetChildPlatform` and `Payment.ChildPlatform` are `[Obsolete]`. Use `SetBrand` and `Brand`. They keep working.

### Documentation
- README documents HMAC signing and links the developer docs.

## [4.4.0] - 2026-11-17

### Added
- `DestinationType.UsdtBase`, `UsdcBase`, `UsdtArbitrum`, and `UsdcArbitrum`. `AddPaymentAsync` encrypts them with a random secret.
- `VerifyAsync` accepts an ERC-681 token transfer, `ethereum:<contract>@<chainId>/transfer?address=<deposit>`, with `branta_id` / `branta_secret`, for USDT and USDC on Ethereum, Polygon, BNB Smart Chain, Base, and Arbitrum. The chain id and token contract select exactly one destination type. `uint256` is not bound. The contract and the deposit compare case-insensitively.
- Live staging coverage for all ten EVM rails and the fifteen ERC-681 example QR codes from the developer docs.

### Changed
- **Breaking:** `pol:`, `eth:`, `bsc:`, `tron:`, `ton:`, and `sol:` URIs no longer verify. They are `Unknown` and do not GET. Use the ERC-681 form for EVM stablecoins. `AddPaymentAsync` still encrypts `usdt_tron`, `usdt_ton`, `usdt_solana`, and `usdc_solana`, but they have no verify URI yet.
- A scan binds only the destination type named by its chain id and contract. It no longer binds any sibling in a family. A USDC scan against a USDT-only payment is `Unknown`.
- `ethereum://` authority forms, `/approve`, `/transferFrom`, path parameters, ENS names, a missing chain id, hex or signed chain ids, and a missing or malformed `address` are untyped and `Unknown`. A chain id of more than 15 digits is rejected.
- The query is read before any URL fragment. A `?` after a `#` belongs to the fragment.

### Fixed
- `VerifyAsync` no longer throws `NullReferenceException` when a GET body holds a JSON `null` payment row (`[null]`), a `null` `destinations` list, or a `null` destination. The lookup did not finish, so the result is `Incomplete` with a `VerifyUrl`, like any other malformed body.

## [4.3.0] - 2026-11-12

### Added
- Multi-rail stablecoin destination types `UsdtEthereum`, `UsdcEthereum`, `UsdtBsc`, `UsdcBsc`, `UsdtTron`, `UsdtTon`, `UsdtSolana`, `UsdcSolana`. `AddPaymentAsync` encrypts them with a random secret. `VerifyAsync` parses `eth:`, `bsc:`, `tron:`, `ton:`, and `sol:` URIs with `branta_id` / `branta_secret`, match-if-any within the scheme's family. A bare address is `Unknown`. Token is on `MatchedDestinations[].Type`, not the URI scheme.

### Changed
- **Breaking for 4.2.0 callers:** `DestinationTypes` / family lists / `IsSecretKeyAddress` are `internal`.
- Malformed GET JSON / bad payment rows map to `Incomplete` (not a thrown decode error). Non-array 200 bodies decode as an empty list.
- Default `HttpClient` uses a 30s timeout so hung networks become `Incomplete` on verify.
- HTTP responses are disposed on every path; the non-DI constructor shares one pooled `HttpClient` (absolute URIs / per-request auth — no BaseAddress mutation).
- `HmacSecret` on `BrantaApiOptions` is obsolete; prefer a shared `ApiKey` with `PaymentBuilder.SetChildPlatform`.

### Removed
- **Breaking for 4.2.0 callers:** `DestinationTypes.IsPolygonEvm` (superseded by `SecretKeyUriFamilies` / `IsSecretKeyAddress`).

### Notes
- `usdc_ton` is deferred until a platform names a concrete TON USDC jetton.

## [4.2.0] - 2026-11-10

### Added
- `DestinationType.UsdtPolygon` for Polygon USDT. `AddPaymentAsync` encrypts the recipient with a random secret (same pattern as bitcoin). `VerifyAsync` parses `pol:` URIs with `branta_id` / `branta_secret`; other query params (`value`, `currency`, `user`) are ignored for binding. A bare `0x` address is `Unknown`. EVM address compare is case-insensitive.
- `DestinationType.UsdcPolygon` for Polygon USDC. Same secret-key encrypt / `pol:` verify path as `usdt_polygon`. Token is the destination type on the payment; `pol:` remains the Polygon EVM scheme for both.
- `VerifyAsync` `Match` includes `MatchedDestinations`: the rails this scan bound (plaintext + `Type`). Wallets should send from that list instead of filtering `Payments[].Destinations`.
- `DestinationTypes.PolygonEvm` / `IsPolygonEvm` / `IsSecretKeyAddress` helpers.

### Changed
- `VerifyAsync` of a `pol:` URI binds any Polygon EVM family member whose decrypted address matches (match-if-any).
- `pol:` parsing no longer stamps a token `DestinationType` on the QR address. The scheme maps to the Polygon EVM family for verify; the token still comes from the matched payment destination.

## [4.0.3] - 2026-11-01

### Fixed
- `VerifyAsync` of a bolt11, Ark, or silent payment returns `Tampered` when the decrypted plaintext is not the scanned value. Case differences still match.
- `AddPaymentAsync` encrypts a copy of the caller's `Payment`. A failed post leaves that object plaintext, so a retry encrypts the original destination again.

## [4.0.2] - 2026-11-01

### Changed
- `SetDescription` writes encrypted `metadata.description`. The SDK does not POST or GET Guardrail's plaintext `description` field. After metadata decrypt, `Payment.Description` is lifted from `metadata.description` for wallets.

## [4.0.1] - 2026-11-01

### Added
- Restored `Payment.BtcPayServerPluginVersion` / `PaymentBuilder.SetBtcPayServerPluginVersion()`. Guardrail still stores `btc_pay_server_plugin_version` from the BTCPay plugin.

## [4.0.0] - 2026-10-31

Port of `@branta-ops/branta` 4.0.2.

### Removed
- **BREAKING:** `PrivacyMode` and the `Privacy` client option. The SDK encrypts every destination: on-chain lookups need `branta_id` / `branta_secret`; bolt11, Ark, and silent payments still resolve from the value.
- **BREAKING:** `PaymentBuilder.SetZk()` and `Destination.IsZk` / `Destination.ZkId`.
- **BREAKING:** `GetPaymentsAsync` and `GetPaymentsByQrCodeAsync`. Wallets call `VerifyAsync(input)` for both QR scan and clipboard paste.
- **BREAKING:** `BrantaClient` and `IBrantaClient` are no longer public. A GET of `branta_id` without `VerifyAsync` skips decrypt and the address bind, so a swapped QR can still show a merchant card.
- **BREAKING:** `QRParser`, `AesEncryption`, `AesEncryptionService`, `IAesEncryption`, `GuidSecretGenerator`, `ISecretGenerator`, `BrantaExtensions`, and `UrlAttribute` are no longer public. Call `IBrantaService`.
- **BREAKING:** `VerifyAsync` returns `{ Status, VerifyUrl }` with `Status` of `Match`, `Unknown`, `Tampered`, or `Incomplete`. A swapped address is `Tampered`, not a thrown exception. `Payments` is present only on `Match`. `PaymentsResult` and `BrantaPaymentExceptionReason` are gone.
- **BREAKING:** `DestinationType.Bolt12`, `LnUrl`, `TetherAddress`, and `LnAddress`. `DestinationType` is the set of types `AddPaymentAsync` accepts: bitcoin, bolt11, Ark, and silent payments.
- **BREAKING:** `BrantaClientOptions` is `BrantaApiOptions`. `BaseUrl` is `Environment`; `BrantaServerBaseUrl` is `BrantaEnvironment`; `DefaultApiKey` is `ApiKey`.
- **BREAKING:** `QRParseException`. Nothing threw it.
- **BREAKING:** `Payment.BtcPayServerPluginVersion`.
- **BREAKING:** `Payment.GetDefaultValue()`.
- **BREAKING:** `Destination.ZkId` is `Destination.Id`. Guardrail still receives `zk_id`.
- **BREAKING:** Public types live in `namespace Branta`. `ConfigureBrantaServices` is in `Microsoft.Extensions.DependencyInjection`.
- **BREAKING:** `CreatePaymentBuilder()` is gone. Use `new PaymentBuilder()`.
- **BREAKING:** `AddPaymentAsync` returns `AddPaymentResult` (`Payment`, `Secret`, `VerifyUrl`) instead of a tuple.
- **BREAKING:** `Destination.Zk` and `Payment.IsMetadataDecrypted` are no longer public. POST still sends `zk: true`. Use `Destination.IsEncrypted` after verify.
- **BREAKING:** `Payment.TTL` is `Ttl`. `Payment.CreatedDate` is `CreatedAt`. `ConfigureBrantaServices` requires options.

### Added
- `VerifyAsync` status `Incomplete` when the lookup does not finish (5xx, 429, or no network). A 404 is still `Unknown`.
- `new BrantaService(BrantaEnvironment)` and `new BrantaService(BrantaEnvironment, apiKey)` for apps that are not using DI. HMAC and other options still use `BrantaApiOptions`. `ConfigureBrantaServices(options)` still registers `IBrantaService`.

### Fixed
- `VerifyAsync` of a `bitcoin:` URI with `branta_id` / `branta_secret` and no payable destination is `Unknown`. Finding the record is not a match.
- `VerifyAsync` of a bolt11, Ark, or silent payment is `Unknown` unless a destination of that type decrypts. A Guardrail hit is not a match by itself.

### Changed
- README is the .NET surface (install, DI, samples). Product rules live in the [developer docs](https://developer.branta.pro).
- A bolt11 / Ark / silent-payment miss no longer retries the raw string.
- A raw on-chain address is not looked up. `VerifyAsync` returns `Unknown` for those destinations, including testnet `tb1` / `bcrt1`.
- `AddPaymentAsync` infers `bitcoin_address` from the value when `Type` is omitted, so `AddDestination(value)` still encrypts.
- POST always sends `zk: true` (Guardrail wire field).

## [[3.2.4](https://github.com/BrantaOps/branta-dotnet/compare/3.2.3...3.2.4)] - 2026-10-29

### Fixed
- `GetPaymentsByQrCodeAsync` returns a payment only when every payable instruction in the QR matches a decrypted destination on that record. A swapped address with a rewritten `branta_secret`, an added `lightning=`, `ark=`, or `sp=` leg, or a conflicting `bc=` / `tb=` no longer comes back as verified. `bolt12`, `lno=`, `pay=`, and LNURL return no payments (ported from `branta-js` [#78](https://github.com/BrantaOps/branta-js/pull/78)).

## [[3.2.3](https://github.com/BrantaOps/branta-dotnet/compare/3.2.2...3.2.3)] - 2026-10-28

### Added
- Recognize signet and regtest Ark addresses (`tark1`) as `ark_address`, alongside mainnet `ark1`. Strict-mode hash-ZK lookup and registration treat them the same way as `ark1`.

## [[3.2.2](https://github.com/BrantaOps/branta-dotnet/compare/3.2.1...3.2.2)] - 2026-09-30

### Fixed
- Fixed a same-origin validation gap: if the first payment in a `GetPaymentsAsync` response had no `PlatformLogoUrl`, validation silently stopped checking every later payment's logo URLs entirely. Logo-URL checks now run independently per payment, and now also cover `PlatformLogoLightUrl`, `ParentPlatform.LogoUrl`/`LogoLightUrl`, and `ChildPlatform.LogoUrl`/`LogoLightUrl` (previously only `PlatformLogoUrl` was checked)

## [[3.2.1](https://github.com/BrantaOps/branta-dotnet/compare/3.2.0...3.2.1)] - 2026-08-29

### Fixed
- `GetPaymentsByQrCodeAsync` now verifies that the plaintext Bitcoin address parsed from a scanned QR code matches the address decrypted via `branta_id`/`branta_secret`, throwing `BrantaPaymentException` with `Reason: BrantaPaymentExceptionReason.Tampered` on mismatch. Closes a gap where an attacker could swap the visible address in a `bitcoin:` URI while leaving a legitimate, verified `branta_id`/`branta_secret` pair untouched (ported from `branta-js` 3.2.1)

## [[3.2.0](https://github.com/BrantaOps/branta-dotnet/compare/3.1.6...3.2.0)] - 2026-07-17

### Added
- Child platform flow support ([#74](https://github.com/BrantaOps/branta-dotnet/pull/74))

## [[3.1.6](https://github.com/BrantaOps/branta-dotnet/compare/3.1.5...3.1.6)] - 2026-06-22

### Added
- Silent payment support ([#67](https://github.com/BrantaOps/branta-dotnet/pull/67))
- Encrypted metadata support ([#69](https://github.com/BrantaOps/branta-dotnet/pull/69))

## [[3.1.5](https://github.com/BrantaOps/branta-dotnet/compare/3.1.4...3.1.5)] - 2026-05-29

### Changed
- Updated release instructions

## [[3.1.4](https://github.com/BrantaOps/branta-dotnet/compare/3.1.3...3.1.4)] - 2026-05-29

### Added
- No-QR-Code Flows section in the integration guide with three options for copy/paste-only flows

## [[3.1.3](https://github.com/BrantaOps/branta-dotnet/compare/3.1.2...3.1.3)] - 2026-05-29

### Added
- Integration guide for developers and AI assistants ([#60](https://github.com/BrantaOps/branta-dotnet/pull/60))

## [[3.1.2](https://github.com/BrantaOps/branta-dotnet/compare/3.1.1...3.1.2)] - 2026-05-29

### Added
- Parent platform model included in payment response ([#58](https://github.com/BrantaOps/branta-dotnet/pull/58))
- Integration tests and expanded test coverage ([#59](https://github.com/BrantaOps/branta-dotnet/pull/59))

## [[3.1.1](https://github.com/BrantaOps/branta-dotnet/compare/3.1.0...3.1.1)] - 2026-05-19

### Fixed
- Allow encrypted bitcoin address lookups in strict mode when a secret is provided ([#54](https://github.com/BrantaOps/branta-dotnet/pull/54))

## [[3.1.0](https://github.com/BrantaOps/branta-dotnet/compare/3.0.4...3.1.0)] - 2026-05-15

### Changed
- **BREAKING:** Return both the list of payments and `verifyUrl`; removed `verifyUrl` from the payment model ([#51](https://github.com/BrantaOps/branta-dotnet/pull/51))

## [[3.0.4](https://github.com/BrantaOps/branta-dotnet/compare/3.0.3...3.0.4)] - 2026-05-15

### Changed
- Do not throw an exception when a payment destination cannot be decrypted; expose an `IsEncrypted` value instead

## [[3.0.3](https://github.com/BrantaOps/branta-dotnet/compare/3.0.2...3.0.3)] - 2026-05-14

### Fixed
- Hashing of uppercase values ([#47](https://github.com/BrantaOps/branta-dotnet/pull/47))

## [[3.0.2](https://github.com/BrantaOps/branta-dotnet/compare/3.0.0...3.0.2)] - 2026-05-06

### Changed
- QR code query params are now URL-encoded by default ([#44](https://github.com/BrantaOps/branta-dotnet/pull/44))

## [[3.0.1](https://github.com/BrantaOps/branta-dotnet/compare/3.0.0...3.0.2)] - 2026-05-06

### Fixed
- Register all required services and move services into the correct folders ([#41](https://github.com/BrantaOps/branta-dotnet/pull/41))

## [[3.0.0](https://github.com/BrantaOps/branta-dotnet/compare/2.1.1...3.0.0)] - 2026-05-02

### Changed
- **BREAKING:** Remove business logic from `BrantaClient` and move it into a dedicated service class ([#38](https://github.com/BrantaOps/branta-dotnet/pull/38))

## [[2.1.1](https://github.com/BrantaOps/branta-dotnet/compare/2.1.0...2.1.1)] - 2026-04-29

### Fixed
- Properly set keys in the verify link when both on-chain and lightning addresses are posted ([#36](https://github.com/BrantaOps/branta-dotnet/pull/36))

## [[2.1.0](https://github.com/BrantaOps/branta-dotnet/compare/2.0.0...2.1.0)] - 2026-04-28

### Added
- bolt11 ZK support using hash ([#34](https://github.com/BrantaOps/branta-dotnet/pull/34))
- QR scan tests ([#34](https://github.com/BrantaOps/branta-dotnet/pull/34))

### Changed
- Each ZK item now gets its own secret; ZK is only allowed for bitcoin addresses ([#34](https://github.com/BrantaOps/branta-dotnet/pull/34))
- Move QR parsing logic into a separate class and tidy tests ([#31](https://github.com/BrantaOps/branta-dotnet/pull/31))

### Removed
- Unused methods ([#31](https://github.com/BrantaOps/branta-dotnet/pull/31))
- URI parsing in QR scan path ([#31](https://github.com/BrantaOps/branta-dotnet/pull/31))

## [[2.0.0](https://github.com/BrantaOps/branta-dotnet/compare/1.0.3...2.0.0)] - 2026-04-20

### Added
- `Privacy` config option ([#26](https://github.com/BrantaOps/branta-dotnet/pull/26))

### Fixed
- Properly serialize JSON ([#28](https://github.com/BrantaOps/branta-dotnet/pull/28))

### Changed
- Clarify confusing privacy wording ([#26](https://github.com/BrantaOps/branta-dotnet/pull/26))

## [[1.0.3](https://github.com/BrantaOps/branta-dotnet/compare/1.0.2...1.0.3)] - 2026-04-14

### Added
- `PlatformLogoLightUrl` field ([#23](https://github.com/BrantaOps/branta-dotnet/pull/23))

## [[1.0.2](https://github.com/BrantaOps/branta-dotnet/compare/1.0.1...1.0.2)] - 2026-04-04

### Added
- `ln` and `ark` destination types ([#20](https://github.com/BrantaOps/branta-dotnet/pull/20))

## [[1.0.1](https://github.com/BrantaOps/branta-dotnet/compare/1.0.0...1.0.1)] - 2026-04-02

### Added
- .NET 10 as a target framework ([#19](https://github.com/BrantaOps/branta-dotnet/pull/19))

## [[1.0.0](https://github.com/BrantaOps/branta-dotnet/compare/0.0.6...1.0.1)] - 2026-04-02

### Added
- Destination type support on payments ([#17](https://github.com/BrantaOps/branta-dotnet/pull/17))
- SDK parity with sibling SDKs ([#16](https://github.com/BrantaOps/branta-dotnet/pull/16))
- CI/CD workflow ([#16](https://github.com/BrantaOps/branta-dotnet/pull/16))
- README documentation of feature support ([#16](https://github.com/BrantaOps/branta-dotnet/pull/16))

## [[0.0.6](https://github.com/BrantaOps/branta-dotnet/compare/0.0.1...0.0.6)] - 2026-01-26

### Added
- GitHub CI ([#14](https://github.com/BrantaOps/branta-dotnet/pull/14))
- API key health-check endpoint ([#11](https://github.com/BrantaOps/branta-dotnet/pull/11))
- BTCPay Server version on payment ([#8](https://github.com/BrantaOps/branta-dotnet/pull/8))
- Optional cancellation tokens ([#6](https://github.com/BrantaOps/branta-dotnet/pull/6))
- Test project and initial tests ([#5](https://github.com/BrantaOps/branta-dotnet/pull/5))
- Server base URL enum ([#3](https://github.com/BrantaOps/branta-dotnet/pull/3))
- Options for `GetZK` ([#3](https://github.com/BrantaOps/branta-dotnet/pull/3))
- Remaining client methods ([#3](https://github.com/BrantaOps/branta-dotnet/pull/3))

### Changed
- Migrate `staging.branta.pro` to `staging.guardrail.branta.pro` ([#13](https://github.com/BrantaOps/branta-dotnet/pull/13))
- Move `Branta.csproj` into its own folder ([#5](https://github.com/BrantaOps/branta-dotnet/pull/5))

### Fixed
- Don't throw an error when the API key is null; let the unauthorized response surface naturally ([#9](https://github.com/BrantaOps/branta-dotnet/pull/9))
- Throw an exception when POST status code is not success ([#8](https://github.com/BrantaOps/branta-dotnet/pull/8))

### Removed
- Unimplemented timeout option ([#6](https://github.com/BrantaOps/branta-dotnet/pull/6))

## [[0.0.1](https://github.com/BrantaOps/branta-dotnet/releases/tag/0.0.1)] - 2025-12-09

### Added
- Initial release
- NuGet packaging
- README and license

