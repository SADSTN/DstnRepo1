---
title: "UPS Shipping Estimates: Epic Architecture"
template: arch-epic
version: 1.3.0
status: final
created: "2026-12-28"
updated: "2026-12-31"
view: offer
mode: freeform
sources:
  - "_bmad-output/epic-ups-shipping-estimates/epic-ups-shipping-estimates.md"
  - "_bmad-output/epic-001-ups-shipping-estimates/epic-001-ups-shipping-estimates.md"
  - "_bmad-output/epic-ups-shipping-estimates/.memlog.md"
  - "MyAspireApp.ApiService/Program.cs"
  - "MyAspireApp.ApiService/MyAspireApp.ApiService.csproj"
  - "MyAspireApp.AppHost/AppHost.cs"
  - "MyAspireApp.AppHost/MyAspireApp.AppHost.csproj"
  - "MyAspireApp.ServiceDefaults/Extensions.cs"
  - "MyAspireApp.ServiceDefaults/MyAspireApp.ServiceDefaults.csproj"
  - "https://learn.microsoft.com/graph/api/driveitem-list-children?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/api/driveitem-get-content?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/api/driveitem-put-content?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/api/driveitem-move?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/throttling"
  - "https://learn.microsoft.com/sharepoint/dev/sp-add-ins-modernize/understanding-rsc-for-msgraph-and-sharepoint-online"
  - "https://learn.microsoft.com/azure/azure-app-configuration/enable-dynamic-configuration-dotnet-background-service"
  - "https://learn.microsoft.com/azure/azure-app-configuration/reference-dotnet-provider"
  - "https://learn.microsoft.com/azure/azure-app-configuration/use-key-vault-references-dotnet-core"
  - "https://learn.microsoft.com/dotnet/core/resilience/http-resilience"
  - "https://learn.microsoft.com/en-us/graph/api/resources/driveitem?view=graph-rest-1.0"
  - "https://learn.microsoft.com/en-us/graph/api/driveitem-createuploadsession?view=graph-rest-1.0"
  - "https://learn.microsoft.com/en-us/graph/permissions-selected-overview"
  - "https://github.com/UPS-API/api-documentation/blob/main/OAuthClientCredentials-Ready.yaml"
  - "https://github.com/UPS-API/api-documentation/blob/main/Rating.yaml"
  - "https://github.com/UPS-API/api-documentation/blob/main/TimeInTransit.yaml"
---

# UPS Shipping Estimates: Epic Architecture

**Ready for story refinement.** The four pre-Dev gates are open and apply to the implementation or verification work they cover. They do not prevent writing or refining any of the three MVP stories.

## Table of Contents
- [Context and inherited spine](#context-and-inherited-spine)
- [Codebase grounding](#codebase-grounding)
- [Story seam contracts](#story-seam-contracts)
- [Data schema and migrations](#data-schema-and-migrations)
- [Component and state flows](#component-and-state-flows)
- [Invariants and decisions](#invariants-and-decisions)
- [Stack](#stack)
- [Spine impact and deferred](#spine-impact-and-deferred)
- [Tracked pre-Dev gates](#tracked-pre-dev-gates)

## Context and inherited spine

This standalone capability is governed by the [epic ticket](../epic-ups-shipping-estimates.md) and its [PRD](../../epic-001-ups-shipping-estimates/epic-001-ups-shipping-estimates.md). No parent `arch-spine` exists, so there are no inherited `AD-n` decisions or Contract Index rows.

The epic owns `INV-1` order traceability, `INV-2` secret handling, and `INV-3` no false estimates. The implementation target remains the existing `MyAspireApp.ApiService`; the AppHost continues to run that project only. The product output is the 11-column SharePoint CSV. The product flow and limits are settled in the PRD; this document specifies technical seams, crash recovery, auth, and hosting.

**Reconciliation:** The final PRD supersedes the older epic acceptance wording that leaves the source in place after a confirmed output failure. Route confirmed pre-output file failures to `Failed`. Interrupted runs without committed output replay from row one under a new run ID; if output committed, recover only routing. Use the PRD behavior in child stories and align the older epic wording during refinement.

**MVP deployment proposal:** One active ApiService instance polls and processes one file at a time, including during deployment and rollback. SharePoint holds durable input, output, and control records. No relational database, frontend, or separate worker project is introduced. Enforce non-overlap at deployment or add a shared lease before enabling overlap.

## Codebase grounding

- [`Program.cs`](../../../MyAspireApp.ApiService/Program.cs) is a minimal ASP.NET Core API. It registers `AddServiceDefaults`, problem details, OpenAPI, a sample weather route, and default health endpoints. It has no application clients, hosted processor, or persistence.
- [`Program.cs`](../../../MyAspireApp.ApiService/Program.cs) now also defensively composes Azure App Configuration and Key Vault during startup, binds `UpsOptions`, guards local/development startup validation, and exposes `GET /config-check` with boolean-only configuration presence flags.
- [`AppHost.cs`](../../../MyAspireApp.AppHost/AppHost.cs) registers only `MyAspireApp.ApiService` and its `/health` check. The architecture adds no project to AppHost.
- [`AppHost.cs`](../../../MyAspireApp.AppHost/AppHost.cs) currently provisions `keyvault` and `appconfig`, passes both references to `apiservice`, and waits on both resources before startup.
- [`Extensions.cs`](../../../MyAspireApp.ServiceDefaults/Extensions.cs) configures OpenTelemetry, service discovery, health checks, and global `HttpClient` defaults. It currently adds `AddStandardResilienceHandler()` to every client.
- The API targets `net10.0`. Existing pinned packages include `Microsoft.AspNetCore.OpenApi` `10.0.15`, `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet` `17.0.2`, `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` `10.10.0`, OpenTelemetry packages `1.18.0`, `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1`, and `Azure.Data.AppConfiguration` `1.11.0`.
- The solution has no database, cache service, Graph client, UPS client, or Azure App Configuration/Key Vault provider registration. The codebase does not establish a CSV parsing convention.

## Story seam contracts

### SharePoint / Microsoft Graph

All five configured folders (`Incoming`, `Processing`, `Processed`, `Failed`, `Results`) must be in the same SharePoint document library/drive. Graph's documented move operation cannot move an item between drives.

Use these logical Key Vault reference names and inert values during refinement. Real IDs belong in the approved environment configuration, and placeholders must not be used for live calls.

| Logical setting | Refinement placeholder |
| --- | --- |
| `Shipping:Graph:SiteId` | `<SHAREPOINT_SITE_ID>` |
| `Shipping:Graph:DriveId` | `<SHAREPOINT_DRIVE_ID>` |
| `Shipping:Graph:IncomingFolderId` | `<INCOMING_FOLDER_ID>` |
| `Shipping:Graph:ProcessingFolderId` | `<PROCESSING_FOLDER_ID>` |
| `Shipping:Graph:ProcessedFolderId` | `<PROCESSED_FOLDER_ID>` |
| `Shipping:Graph:FailedFolderId` | `<FAILED_FOLDER_ID>` |
| `Shipping:Graph:ResultsFolderId` | `<RESULTS_FOLDER_ID>` |
| `Shipping:Graph:ControlLocation` | `<RESTRICTED_CONTROL_LOCATION>` |

| Operation | Documented contract | Design use |
| --- | --- | --- |
| List folder children | `GET /drives/{drive-id}/items/{folder-id}/children`. The response is a `driveItem` collection; it can include `@odata.nextLink` when the page exceeds the default 200 items. `$select`, `$top`, `$orderby`, and paging tokens are supported. | Poll `Incoming`, request only item id/name/size/created time/eTag/cTag/facets, follow every next link, keep `.csv` files, and choose the oldest eligible creation time. |
| Version strategy | SharePoint does not return a folder `cTag`; folder eTags are not reliable content-change tokens. | Do not skip inventory based on a folder tag. Select oldest by `createdDateTime`, breaking ties by item ID. Use item eTags to guard mutations. |
| Read source content | `GET /drives/{drive-id}/items/{item-id}/content`; Graph can return `302 Found` to a short-lived preauthenticated URL. | Read only after claim. Stream under an approved byte limit and hash the downloaded bytes. Do not forward Graph credentials to the transfer host or log or persist the URL. |
| Create result CSV | `POST /drives/{drive-id}/items/{results-id}:/{filename}:/createUploadSession` with `item.@microsoft.graph.conflictBehavior` set to `fail`; upload bytes to the returned `uploadUrl` without a Graph bearer token. | Persist the intended path and expected bytes' size/hash before upload. Verify commit before archiving. Never overwrite a conflict; reconcile the existing file against the manifest. Do not log or persist the upload URL. |
| Move source | `PATCH /drives/{drive-id}/items/{item-id}` with `If-Match` and `parentReference.id` set to the destination. Success returns the updated `driveItem`; a stale tag can produce `412`. | Capture the post-claim eTag; verify it after download and immediately before publication. Use conditional routing, never overwrite another file, and reconcile `409`, `412`, or a lost response against current item state. If quarantine is itself blocked, retain pending state and alert. |

### Identity and permission boundary

- **Target:** Azure-hosted ApiService uses a system-assigned managed identity (or a user-assigned managed identity if the deployment needs stable identity across slots) to obtain tokens for Azure App Configuration, Key Vault, and Microsoft Graph. No client secret is needed for managed identity authentication to those services.
- **Graph scope:** Prefer `Lists.SelectedOperations.Selected` with a `write` grant on the document library if all required drive and control operations pass a tenant smoke test. Otherwise use `Sites.Selected` with a `write` grant on a dedicated integration site; this is site-scoped, not library-scoped. The administrator assigns the Graph application role and resource grant separately. If managed identity is not viable, a separately approved Entra application identity must meet the same resource boundary; keep any credential in Key Vault.
- **Permission verification gate:** The current Graph download permission table lists application `Files.Read.All` as least privileged, and the upload/move tables list application `Files.ReadWrite.All`. Those broad scopes conflict with the product's least-privilege intent. Verify that the exact list/read/upload/move operations work with the selected-site model and the managed identity. Do not silently grant `Files.Read.All`, `Files.ReadWrite.All`, or tenant-wide `Sites.ReadWrite.All`; any broader grant requires an explicit security approval before Dev.
- **Provisioning boundary:** The workload identity does not grant itself permissions. An administrator provisions the identity, `App Configuration Data Reader` runtime access, `Key Vault Secrets User` runtime access, Graph application consent, and the selected-site role. Portal/resource administrators use `App Configuration Data Owner` and `Key Vault Secrets Officer` only for control-plane management. Store site/drive/folder identifiers and credentials in approved external stores, not in source or this document.

### Internal normalized contracts

These are application-domain contracts only. They are not vendor wire schemas.

```text
ShippingOrderInput
  SalesId: string
  CustAccount: string
  DeliveryAddressStreet: string
  DeliveryAddressCity: string
  DeliveryAddressState: string
  DeliveryAddressZipcode: string
  DeliveryAddressCountry: string
  ShipmentDate: DateOnly
  SourceRowOrdinal: int

NormalizedDestination
  Street: string
  City: string
  StateOrProvince: string
  PostalCode: string
  CountryCode: "US" | "CA"

EstimateCacheKey
  KeyVersion + NormalizedDestination + ShipmentDate + UPSEnvironment
  + UPSAccount + Origin + Service + PackageType + Count + Weight
  + Dimensions + Units + OtherEffectiveQuoteInputs

ShippingResultRow
  [the eight source columns]
  ShipmentCost: <SHIPMENT_COST_FORMAT> (numeric only or "amount currency")
  DeliveryDate: yyyy-MM-dd
  Notes: string? (empty on success; safe row issue on failure)
```

Keep `SourceRowOrdinal` as the row identity within a run. Do not key results or cache by `SalesId`; duplicate SalesIds and identical rows must remain distinct output rows. A cache hit reuses only the estimate, not the output row.

### UPS OAuth, Rating, and Time in Transit

**Public wire baseline, not account certification.** Refine the OAuth, Rating, and Time in Transit typed-client contracts against the linked public OpenAPI baseline and sanitized fixtures. Fixture-based expectations are provisional; live wire mappings, pinned versions, and account-specific throttling behavior require sandbox evidence. Configuration names below are logical keys; placeholders are not usable values.

| Key Vault setting (placeholder name) | Value before Dev |
| --- | --- |
| `Shipping--UPS--SandboxBaseUrl` | `<UPS_SANDBOX_HOST_FROM_PORTAL>` |
| `Shipping--UPS--ProductionBaseUrl` | `<UPS_PRODUCTION_HOST_FROM_PORTAL>` |
| `Shipping--UPS--OAuthTokenPath` | `<APPROVED_TOKEN_PATH>` |
| `Shipping--UPS--OAuthClientId` | `<UPS_CLIENT_ID_SECRET_OR_SECURE_SETTING>` |
| `Shipping--UPS--OAuthClientSecret` | `<UPS_CLIENT_SECRET>` |
| `Shipping--UPS--RatingPath` / `RatingVersion` | `<APPROVED_RATING_PATH_AND_VERSION>` |
| `Shipping--UPS--TransitPath` / `TransitVersion` | `<APPROVED_TRANSIT_PATH_AND_VERSION>` |
| `Shipping--UPS--AccountNumber` | `<ACCOUNT_NUMBER>` |
| `Shipping--UPS--Origin` | `<SHIP_FROM_ADDRESS>` |
| `Shipping--UPS--Service` | `<SERVICE_SELECTION>` |
| `Shipping--UPS--Package` | `<TYPE_WEIGHT_DIMENSIONS_UNITS>` |
| `Shipping--UPS--RateLimitPolicy` | `<ACCOUNT_THROTTLE_POLICY>` |

`POST /security/v1/oauth/token` uses HTTP Basic client authentication with a form body of `grant_type=client_credentials`; `x-merchant-id` is optional in the public spec. Require a valid `access_token`, bearer `token_type`, and positive `expires_in` (documented as a string in seconds). Keep the token in memory per environment and credential revision, renew before expiry with one refresh in flight, and request a new token rather than expecting a refresh token. A quote `401` permits one refresh-and-replay within the quote attempt budget; repeated `401` or `403` is an integration failure. Never log token or credential fields.

| Client operation | Wire request baseline | Response and acceptance |
| --- | --- | --- |
| Rating | `POST /api/rating/v2409/Rate` with bearer auth. Map `RateRequest.Shipment` from `Shipper` (account), `ShipFrom`, `ShipTo`, `Service.Code`, and `Package` (type, weight, dimensions, units). Verify whether the approved Rating option incorporates `ShipmentDate` if pricing needs to be date-sensitive. | Validate `RateResponse.Response.ResponseStatus`; select the matching `RatedShipment[]` service. Read `TotalCharges` or `NegotiatedRateCharges.TotalCharge` per the approved rate policy (`MonetaryValue` and `CurrencyCode`). Do not silently substitute published for negotiated rates. |
| Time in Transit | `POST /api/shipments/v1/transittimes` with bearer auth and `transId`/`transactionSrc`. Map `origin*` and `destination*` country/state/city/postal fields, `shipDate` (`YYYY-MM-DD`), and applicable weight, units, package count, billing, and customs inputs. | Check validation/pick lists; do not guess an address. Match `emsResponse.services[].serviceLevel` using the approved Rating-to-Transit service map; parse its `deliveryDate` as `DateOnly`. A row succeeds only with a valid cost and date for the same service. |

UPS documents `429` for OAuth, Rating, and Transit. The checked specs do not establish account-wide quota windows or guaranteed `Retry-After` or `X-RateLimit-*` headers. Start with one in-flight quote operation. Honor a valid `Retry-After` if returned; otherwise use local backoff. Confirm actual quota, header names and units, and safe-to-retry errors with the UPS account owner; do not provoke production throttling.

## Data schema and migrations

There is no relational database or migration in the current solution. The output is a CSV with the exact PRD columns. Use `DateOnly` for `ShipmentDate` and `DeliveryDate`, and serialize both as `yyyy-MM-dd`. Parameterize byte-limit acceptance criteria with `<MAX_INPUT_BYTES>` and `<MAX_OUTPUT_BYTES>` until approved; the 5,000-row ceiling still applies independently.

Use a restricted SharePoint control location for one admission record per UTC day and one manifest per run. Atomically create the daily record under a deterministic date key before moving a new source; it records the admitted drive/item IDs and initial run ID. If the daily record already exists, reconcile it, never admit a different source that day. Keep control records outside the polled folder. A run manifest contains no row contents, secrets, or preauthenticated URLs:

```json
{
  "schemaVersion": 1,
  "runId": "<guid>",
  "sourceDriveId": "<drive-id>",
  "sourceItemId": "<item-id>",
  "sourceETag": "<etag>",
  "sourceSha256": "<sha256-of-downloaded-bytes>",
  "startedAtUtc": "<ISO-8601-UTC>",
  "state": "Reserved | Processing | Publishing | ResultWritten | SourceRouted | FailureRouting | Failed | Superseded",
  "resultName": "<deterministic-result-name>",
  "expectedResultSize": null,
  "expectedResultSha256": null,
  "resultItemId": null,
  "rowCount": 0
}
```

The manifest is an internal control record, not an extra output column or service. Preserve source row order and original field values; normalize only the quote inputs. Emit exactly the eight PRD fields followed by `ShipmentCost`, `DeliveryDate`, and `Notes`. Failed rows leave cost/date empty and carry a safe issue in `Notes`; successful rows leave `Notes` empty. Resolve the one-column `ShipmentCost` currency encoding before Dev.

## Component and state flows

### Components inside ApiService

```text
Program.cs
  App Configuration + Key Vault providers
  DI: ShippingBatchWorker (BackgroundService)
      SharePointPoller / GraphSharePointClient (typed HttpClient)
      CsvOrderParser + AddressNormalizer
      UpsTokenProvider (typed HttpClient)
      UpsRatingClient + UpsTransitClient (typed HttpClients)
      EstimateCache (IMemoryCache, 24-hour TTL)
      ResultCsvWriter + RunControlStore (SharePoint)
```

`AppHost.cs` continues to start only `MyAspireApp.ApiService`. `ShippingBatchWorker` is a hosted service in that project, not a second Worker Service project. The HTTP API remains available for health/OpenAPI but does not become a frontend or a second file-processing trigger in MVP. Run one active ApiService instance per environment; add a distributed lease before enabling replicas.

### Poll and file state

```mermaid
stateDiagram-v2
    [*] --> Incoming
    Incoming --> Processing: persist admission and run intent before conditional claim
    Processing --> Processing: invalid row -> Notes; continue
    Processing --> Processing: provider retryable error -> retry policy
    Processing --> Results: complete all rows and write CSV
    Results --> Processed: move source after result exists
    Processing --> Failed: file-level error before result exists
    Processing --> Processing: interrupted with no output; replay under new run ID
    Results --> Results: source move failed; retain output and retry only the move
```

Poll every 15 minutes by default. Refresh configuration and reconcile outstanding admissions and runs before selecting a new source. Page through all of `Incoming`, select the oldest eligible file (created time, then item ID), and move it to `Processing` before downloading. Parse and validate the file structure and enforce the 5,000-data-row limit before the first UPS call.

After claim, record the post-move source eTag and hash the source bytes. Verify the item identity/version after download and before publication; treat a changed source as a file-level conflict. SHA-256 fingerprints bytes for reconciliation, not deduplication. Before sending output bytes, persist `Publishing`, the deterministic `<sourceBase>_shipping_<yyyyMMddTHHmmssfffZ>_<runId>.csv` name, and the output size and digest.

After an ambiguous write, adopt an existing result only when its path and content match the manifest. If commit cannot be confirmed or ruled out, keep the run pending and alert rather than re-uploading, quarantining, or starting a replacement. Once output is confirmed, retry only routing and preserve that CSV. For an interrupted run confirmed to have no output, link a new run to the existing admission, supersede the old run, and replay from row one; there is no row checkpoint. An intentional requeue is a new admission subject to the daily gate. For a confirmed terminal failure before output, route the source to `Failed`; if the move cannot be confirmed, keep failure routing pending. Row failures do not quarantine the file.

### HTTP client and retry composition

The existing `ServiceDefaults` applies `AddStandardResilienceHandler()` globally. Microsoft documents default standard retries as three retries (four total attempts), exponential jitter with a two-second starting delay, and automatic retries for all methods unless disabled. This conflicts with the PRD's three total attempts and one-second starting delay.

Register factory-managed typed clients for Graph, UPS OAuth, Rating, and Time in Transit and a separate credential-free client for preauthenticated Graph transfers. Create a DI scope per batch; do not capture typed clients in the singleton hosted service. Replace the global resilience handler for these clients, rather than stacking policies. Use one retry owner per operation and three total attempts by default, with a one-second exponential base, jitter, and a 30-second local cap. Retry transport errors, timeouts, `408`, `429`, and selected transient `5xx` only where safe. Do not retry shutdown cancellation or ordinary validation/permission errors. Honor Graph's documented `Retry-After` and a valid UPS hint when present; if the provider wait exceeds the operation budget, defer or fail rather than retry early. Reconcile Graph mutations before resending them. Retry UPS quote POSTs only after confirming they have no side effects.

### Cache and identity

Use a bounded, per-process `IMemoryCache` with absolute expiry no later than 24 hours after a complete successful estimate. Include every quote-affecting input in the versioned canonical key, including rate mode and residential/customs inputs where applicable. Exclude `SalesId` and `CustAccount` unless they affect the provider request. A hit reuses the estimate, not the row; failures are never cached. A cold cache after restart is acceptable for MVP; no cross-restart persistence is required.

Use an approved development identity locally and managed identity in Azure. AppHost passes only environment/bootstrap selectors, not secret values. Grant `App Configuration Data Reader` and `Key Vault Secrets User` at approved runtime scopes; reserve `App Configuration Data Owner` and `Key Vault Secrets Officer` for portal management and provisioning workflows. At each poll boundary, resolve a validated configuration snapshot for the batch. Block admissions when required configuration is missing, invalid, or older than the approved freshness window; a failed refresh does not establish freshness. Verify the deployed readiness probe separately: `/health` is currently mapped only in Development. Redact credentials, provider bodies, PII, and preauthenticated URLs from logs and traces.

## Invariants and decisions

### AD-1 — Hosted processing stays in ApiService [PROPOSED]
- **Binds:** All three MVP stories and AppHost registration.
- **Prevents:** A second Worker Service project, split configuration, and competing file state machines.
- **Rule:** `MyAspireApp.ApiService` hosts the batch `BackgroundService`; `MyAspireApp.AppHost` continues to register only ApiService.
- **Why:** The epic explicitly keeps application code in ApiService and excludes a separate worker project.

### AD-2 — One SharePoint drive for lifecycle [ADOPTED]
- **Binds:** Ingestion, result, and archive stories.
- **Prevents:** A move request that cannot cross drives and inconsistent file-routing behavior.
- **Rule:** The five configured folders reside in one document library/drive. ApiService moves source files by driveItem id and updates only the target parent.
- **Why:** Microsoft Graph documents that a driveItem move request cannot move an item between drives.

### AD-3 — Narrow SharePoint application access [PROPOSED]
- **Binds:** Graph polling, content reads, result writes, and file moves.
- **Prevents:** Tenant-wide file/site access without explicit approval.
- **Rule:** Prove library-scoped `Lists.SelectedOperations.Selected` first; use `Sites.Selected` with a dedicated-site `write` grant only if required. No silent tenant-wide fallback.
- **Why:** The PRD requires least privilege. Verify operation-level support for `Sites.Selected` before development because Graph endpoint permission tables list broader app permissions for file upload and move.

### AD-4 — Preserve row identity and duplicate rows [ADOPTED]
- **Binds:** Parser, estimate engine, cache use, and result writer.
- **Prevents:** Collapsing duplicate `SalesId` or identical destination rows.
- **Rule:** Use `(RunId, SourceRowOrdinal)` as the output row identity; preserve each source row. Use normalized shipment inputs, not `SalesId`, as the quote cache key.

### AD-5 — Durable run state uses SharePoint [PROPOSED]
- **Binds:** Polling, crash recovery, result output, and source routing.
- **Prevents:** A restart from losing which output belongs to an in-flight source or uploading duplicate output in the same run.
- **Rule:** Store a UTC-day admission record and non-secret run manifests in the restricted control location. Persist publish intent and content fingerprint before upload. Adopt only a verified matching result; replay unfinished rows as a new run, not a row cursor.
- **Why:** The solution has no database and does not add one in MVP.

### AD-6 — Cache successful quotes in process [ADOPTED]
- **Binds:** UPS estimates and duplicate rows in one daily file.
- **Prevents:** Extra UPS quote calls for identical complete shipment inputs within the cache lifetime.
- **Rule:** Use a bounded `IMemoryCache`; cache only successful estimates for 24 hours with the complete key in Data schema. A restart clears the cache; a cache miss never changes output correctness.

### AD-7 — One retry owner per HTTP operation [PROPOSED]
- **Binds:** Graph and UPS typed clients.
- **Prevents:** Four-plus hidden attempts from the global Aspire handler plus three application attempts, or unsafe replay of a write.
- **Rule:** Configure one retry pipeline for each client with three total attempts and App Configuration overrides. Honor verified server retry guidance. Disable automatic retry for Graph upload/move and reconcile those operations from manifest/item state.
- **Why:** Existing `ServiceDefaults` adds a standard handler globally; its documented defaults do not match the product retry bound.

### AD-8 — Configuration and secrets stay in approved stores [ADOPTED]
- **Binds:** ApiService startup, poller, and all provider clients.
- **Prevents:** Credentials, endpoint-specific secrets, or operational controls in source code or committed settings.
- **Rule:** App Configuration stores `Shipping:Polling:*`, `Shipping:Batch:*`, `Shipping:Retry:*`, and `Shipping:Cache:*`. Register `Shipping:Config:Sentinel` for full reload; update related settings first and the sentinel last. Call `IConfigurationRefresher.TryRefreshAsync` before polling. Key Vault holds all Graph/SharePoint and UPS integration settings and secrets; App Configuration contains references, not their values. Rotate via versionless references with explicit secret refresh or switch a pinned reference and bump the sentinel.

### AD-9 — Single active poller for MVP [PROPOSED]
- **Binds:** Poll scheduling, daily-file limit, and run manifest ownership.
- **Prevents:** Two ApiService replicas claiming or processing the same `Incoming` file concurrently.
- **Rule:** Run one active ApiService poller per environment, including rollout and rollback; enforce non-overlap or require a shared lease before enabling overlap.
- **Why:** The current solution has no distributed lock or shared database; the PRD does not require horizontal scale.

### AD-10 — Secret and metadata separation for UPS bootstrap [ADOPTED]
- **Binds:** ApiService startup, UPS options binding, diagnostics, and deployment configuration.
- **Prevents:** Storing UPS credentials in App Configuration or source-controlled settings, and exposing raw values through diagnostics.
- **Rule:** Key Vault stores credentials only, including `Ups--ClientSecret` which binds as `Ups:ClientSecret`. App Configuration stores non-secret metadata such as `Ups:ClientId`, `Ups:BaseUrl`, optional `Ups:TokenUrl`, and `SharePoint:SiteUrl`. `GET /config-check` may return only presence booleans.
- **Why:** Recent implementation split the `Ups` configuration model across approved stores while keeping runtime binding in a single options object.

## Stack

| Component | Current verified version/state |
| --- | --- |
| ApiService target | `net10.0` |
| AppHost | `Aspire.Hosting.AppHost` `17.0.2`; `Aspire.Hosting.Dotnet` `17.0.2` |
| ServiceDefaults resilience/discovery | `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` `10.10.0` |
| OpenTelemetry packages | `1.18.0` |
| New Azure/Graph packages | Azure App Configuration packages are now pinned in `MyAspireApp.ApiService`: `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1` and `Azure.Data.AppConfiguration` `1.11.0`. Additional Graph-specific package strategy remains implementation-specific. |

## Spine impact and deferred

No parent `arch-spine` exists; there are no Contract Index rows or parent decisions to update. The capability exposes no new public HTTP contract; the SharePoint result CSV is the external delivery contract. No `contract.yaml` is needed for this epic.

**Story handoff:**

1. **Scheduled SharePoint ingestion and validation** (`REQ-01`–`REQ-05`, `REQ-09`, `REQ-13`, `REQ-15`–`REQ-17`, `REQ-22`–`REQ-23`, `REQ-25`–`REQ-28`, `REQ-31`, `REQ-33`): own the hosted poller, admission/claim, and validated-row seam. Prove oldest across pages, no second admission after restart, no UPS calls for structurally invalid or oversized input, and distinct ordinals for duplicate rows. Pass file-level failures to the routing seam.
2. **UPS estimates, retries, and daily cache** (`REQ-06`–`REQ-07`, `REQ-09`, `REQ-18`–`REQ-19`, `REQ-21`): own the OAuth and quote clients and return a validated estimate or safe row issue. Prove same-service cost/date matching, one retry budget, correct throttling, cache misses when quote-affecting inputs change, and no caching of failures.
3. **Timestamped results and SharePoint routing** (`REQ-08`, `REQ-10`–`REQ-12`, `REQ-14`, `REQ-20`, `REQ-24`, `REQ-29`–`REQ-30`, `REQ-32`): own publication and final routing, sharing the run control contract with ingestion. Prove exact output and source order, new run ID and full replay after confirmed pre-output interruption, no duplicate result after lost upload response, and retention of a committed result after archive failure. Use the PRD's failure-routing rule and track the cost format and byte ceilings as parameters for acceptance tests.

## Tracked pre-Dev gates

All four gates are **open**. Reference their IDs in the affected stories and refine now using the defaults, contracts, fixtures, and configuration placeholders below. Do not treat placeholders or fixture results as verification of a live integration.

| Gate and owner | Refinement can use | Evidence needed to close |
| --- | --- | --- |
| **GATE-1 — Output and byte limits** · Product Owner + result consumer | `<SHIPMENT_COST_FORMAT>` (numeric only vs. `amount currency`); `<MAX_INPUT_BYTES>` and `<MAX_OUTPUT_BYTES>`; fixed `DeliveryDate` as `yyyy-MM-dd`. A cold cache after restart is accepted for MVP. | Agree on the one-column cost encoding with a sample CSV and approve both byte ceilings before finalizing the writer and size-limit checks. No further approval of date format or cache persistence is needed. |
| **GATE-2 — SharePoint tenant and permissions** · SharePoint admin + architect | The five folder IDs and control-location placeholders, Graph request contracts, and a least-privilege managed identity design. | Populate approved site/drive/folder and control-location settings. With the exact runtime identity, prove paged list, read, conditional same-drive moves, create-only publication, and admission/manifest operations; verify denial outside the approved scope and test conflicts, retention, and checkout restrictions. |
| **GATE-3 — UPS sandbox contract** · UPS account owner + architect | Typed OAuth, Rating, and Time in Transit contracts plus sanitized fixtures for US/Canada inputs and provider outcomes. | Confirm account-approved API versions, service and rate mappings, quota windows, and throttling headers (names, meanings, and units) from sandbox evidence. Confirm same-day and invalid/ambiguous response behavior before finalizing live mappings and throttling. |
| **GATE-4 — Deployment and poller protection** · Operations | Managed identity, Key Vault references, and single-active-poller protection as design requirements. | Provision and verify identity, store and network access, rotation, configuration freshness, and readiness. Prove one active poller during startup, rollout, and rollback, or validate a shared lease before permitting overlap. |

## Implementation notes recorded on 2026-12-31

- `MyAspireApp.ApiService` explicitly pins `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1` and `Azure.Data.AppConfiguration` `1.11.0` to resolve the recent `NU1605` downgrade conflict.
- `MyAspireApp.ApiService/Options/UpsOptions.cs` is now the technical contract for the `Ups` section with `ClientId`, `ClientSecret`, `BaseUrl`, and optional `TokenUrl`.
- `Program.cs` guards `AddAzureKeyVaultSecrets(connectionName: "keyvault")` against missing local Aspire injection and guards App Configuration loading on `Endpoints:AppConfiguration` or `ConnectionStrings:appconfig`.
- `Program.cs` currently guards `ShippingOptions.ValidateOnStart()` in Development and Local-like environments; keep this behavior under review during deployment validation.
- `AppHost.cs` currently references both `keyVault` and `appConfig`; preserve that wiring during infrastructure refactors.
- Before deployment validation, recreate `Ups--ClientSecret` in Key Vault if necessary and run `aspire deploy --environment Development`.
