---
title: "UPS Shipping Cost and Delivery Estimate Enrichment"
template: prd-epic
version: 1.2.0
status: final
created: "2026-12-27"
updated: "2026-12-28"
view: offer
mode: freeform
sources:
  - "User feature brief in conversation"
  - "../../MyAspireApp.AppHost/AppHost.cs"
  - "../../MyAspireApp.ApiService/Program.cs"
  - "../../MyAspireApp.ApiService/MyAspireApp.ApiService.csproj"
  - "../../MyAspireApp.ServiceDefaults/Extensions.cs"
  - "https://learn.microsoft.com/graph/auth-v2-service"
  - "https://learn.microsoft.com/graph/api/driveitem-get-content?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/api/driveitem-put-content?view=graph-rest-1.0"
  - "https://learn.microsoft.com/graph/api/driveitem-update?view=graph-rest-1.0"
  - "https://learn.microsoft.com/sharepoint/dev/sp-add-ins-modernize/understanding-rsc-for-msgraph-and-sharepoint-online"
  - "https://learn.microsoft.com/aspnet/core/security/key-vault-configuration?view=aspnetcore-11.0"
  - "https://learn.microsoft.com/azure/azure-app-configuration/reference-dotnet-provider"
  - "https://learn.microsoft.com/azure/azure-app-configuration/use-key-vault-references-dotnet-core"
  - "https://developer.ups.com/ (official reference; inaccessible from this environment during drafting)"
---

# UPS Shipping Cost and Delivery Estimate Enrichment

## Table of Contents
- [Context](#context)
- [Invariants](#invariants)
- [Journeys and flows](#journeys-and-flows)
- [Requirements](#requirements)
- [Rules, edge cases and failure modes](#rules-edge-cases-and-failure-modes)
- [Instrumentation](#instrumentation)
- [Seams](#seams)
- [Product specifics](#product-specifics)
- [Changes to the parent](#changes-to-the-parent)
- [Chunky story slice map](#chunky-story-slice-map)
- [Open questions](#open-questions)

## Context

The existing solution has an Aspire AppHost, a minimal ASP.NET Core ApiService, and shared ServiceDefaults. The requested capability reads a CSV exported from Dynamics 365 Finance & Operations and stored in SharePoint, obtains UPS shipping cost and estimated delivery date for each sales order, writes a new enriched result file to another SharePoint location, and moves the source file to a SharePoint archive location after the result file is written successfully.

The source CSV columns are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`. Destinations are limited to the United States and Canada. Country uses ISO 3166-1 alpha-2 (`US` or `CA`); State/province is required as a two-letter code. `ShipmentDate` is date-only in `YYYY-MM-DD` format. ApiService processes at most one file per day, with no more than 5,000 data rows per file, using a polling interval from Azure App Configuration. Row failures do not stop processing the next row, and duplicate source rows remain in the output. MVP includes configured bounded retries, idempotent recovery within one processing run, and an estimate cache refreshed daily. Intentional repeat processing creates a new run with a distinct date-time result filename. Store Graph/SharePoint and UPS integration settings and credentials in Azure Key Vault; store polling and retry settings in Azure App Configuration. This capability remains inside the existing `MyAspireApp.ApiService`; it does not add a web frontend, change the D365 F&O extract, or purchase labels / create shipments.

This is an internal batch-processing capability with no web frontend. No separate numeric performance target is required beyond the end-to-end acceptance checks in this document.

## Invariants

- **INV-1 - Order traceability:** The service shall preserve `SalesId` in every row outcome.
- **INV-2 - Secret handling:** The service shall not expose credentials in source code, logs, or result payloads.
- **INV-3 - No false estimates:** IF a required input or provider response is invalid, THEN the service shall not report a successful shipping estimate for that row.

## Journeys and flows

### UJ-1 - Scheduled batch produces and routes estimates

1. Every 15 minutes by default, ApiService checks `Incoming`, selects the oldest eligible CSV if no new file has started that UTC day, moves it to `Processing`, and retrieves it. The interval is configurable. (REQ-01, REQ-15, REQ-28, REQ-31)
2. The service validates the eight headers, normalizes address fields, and checks the date-only `ShipmentDate`. The service records invalid rows in `Notes` and continues to the next row. (REQ-02, REQ-03, REQ-04, REQ-05, REQ-13, REQ-16, REQ-25, REQ-26, REQ-27, REQ-33)
3. For each eligible row, the service requests UPS rating and time-in-transit estimates. The service may reuse a successful estimate only when the normalized destination, shipment date, UPS account, origin, service, and package values match; the cache expires after 24 hours. Duplicate source rows remain in the output. (REQ-06, REQ-17, REQ-18, REQ-19)
4. The service writes a CSV containing exactly the eight source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes`. The service creates a unique filename with a UTC timestamp and run identifier. (REQ-07, REQ-08, REQ-14, REQ-24, REQ-32)
5. After writing the result file, the service moves the source to `Processed`. If a file-level error prevents result creation, the service moves the source to `Failed`. (REQ-10, REQ-28, REQ-29, REQ-30)
6. When the same or a partially completed source is requeued, the service reprocesses the full file as a new run and creates a distinct result; record duplicates remain present. (REQ-20, REQ-24)

## Requirements

- **REQ-01 - Read configured source:** When a configured CSV is selected for processing, the service shall retrieve that file from the configured SharePoint site and document library.
- **REQ-02 - Validate CSV structure:** When the service reads a CSV, the service shall verify that the file contains `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate` columns before processing rows.
- **REQ-03 - Preserve source row:** The service shall include each of the eight source columns in the corresponding result row.
- **REQ-04 - Reject invalid address:** IF a row has a missing or invalid required US/Canada destination field, including a country value other than ISO 3166-1 alpha-2 `US` or `CA` or a missing/non-two-letter State/province, THEN the service shall return a row-level failure outcome and shall not request a UPS estimate for that row.
- **REQ-05 - Reject invalid date:** IF a row has a missing or unparseable `ShipmentDate` in `YYYY-MM-DD` format, THEN the service shall return a row-level failure outcome and shall not request a UPS estimate for that row.
- **REQ-06 - Enrich eligible row:** WHEN a row passes input validation and has all required rating inputs, the service shall obtain a UPS shipping cost and estimated delivery date for that order.
- **REQ-07 - Report provider failures:** IF Microsoft Graph or UPS cannot complete a request, THEN the service shall identify the affected file or `SalesId` and shall not report an unavailable estimate as successful.
- **REQ-08 - Write structured results:** WHEN row processing completes, the service shall write a CSV result with the eight source columns and `ShipmentCost`, `DeliveryDate`, and `Notes` columns.
- **REQ-09 - Load integration configuration:** The service shall load Graph/SharePoint and UPS integration settings and credentials from Azure Key Vault or configured Key Vault references.
- **REQ-10 - Archive source after output:** WHEN the service writes the result file successfully, the service shall move the source file to the configured SharePoint archive location.
- **REQ-11 - Route output failure:** IF the service cannot write the result file, THEN the service shall move the source file to `Failed` and shall not mark the source as `Processed`.
- **REQ-12 - Report archive failure:** IF the service writes the result file but cannot move the source file, THEN the service shall retain the result file and report that the source file was not archived.
- **REQ-13 - Parse shipment date:** The service shall parse `ShipmentDate` as a date-only value in `YYYY-MM-DD` format.
- **REQ-14 - Include failed rows:** IF a source row fails processing, THEN the service shall include that row in the generated result file with failure-only fields populated.
- **REQ-15 - Schedule batch polling:** The service shall check the configured SharePoint input location every 15 minutes by default, with the interval stored in Azure App Configuration.
- **REQ-16 - Continue after row failure:** IF processing of a source row fails, THEN the service shall continue processing the next source row.
- **REQ-17 - Preserve duplicate rows:** IF the source CSV contains duplicate order records, THEN the service shall process each source row and include each row in the result file.
- **REQ-18 - Reuse matching cached estimates:** WHEN the normalized destination, `ShipmentDate`, UPS account, origin, service, and package inputs match a successful cached estimate, the service shall reuse that estimate for the row.
- **REQ-19 - Refresh estimate cache daily:** The service shall refresh or expire cached UPS estimates at least once every 24 hours.
- **REQ-20 - Replay partial files:** IF a source file has an interrupted run or is intentionally selected again, THEN the service shall reprocess the full file from the first row and preserve every source row.
- **REQ-21 - Retry transient failures:** IF Microsoft Graph or UPS returns a transient failure, THEN the service shall retry up to the configured attempt limit using the configured exponential-backoff delay.
- **REQ-22 - Enforce file row limit:** IF a source file contains more than 5,000 data rows, THEN the service shall report a file-level validation failure and shall not send UPS requests for that file.
- **REQ-23 - Limit daily file count:** The service shall process no more than one new source file per UTC calendar day.
- **REQ-24 - Distinguish result runs:** The service shall include a UTC timestamp with millisecond precision and a unique run identifier in each result filename.
- **REQ-25 - Normalize address fields:** WHEN the service reads a source row, the service shall trim surrounding whitespace, collapse repeated spaces in street and city, and uppercase country, state/province, and postal code.
- **REQ-26 - Normalize postal codes:** The service shall validate and normalize US ZIP/ZIP+4 and Canadian postal codes according to the MVP rules in Product specifics.
- **REQ-27 - Reject past shipment date:** IF `ShipmentDate` is earlier than the current UTC calendar date, THEN the service shall record a row issue in `Notes`.
- **REQ-28 - Mark selected file:** WHEN the service selects an input file, the service shall move the file from `Incoming` to `Processing`.
- **REQ-29 - Route completed file:** WHEN the service writes the result file successfully, the service shall move the input file to `Processed`.
- **REQ-30 - Route failed file:** IF a file-level failure prevents result-file creation, THEN the service shall move the input file to `Failed`.
- **REQ-31 - Select next source:** WHEN more than one eligible file is in `Incoming`, the service shall select the file with the earliest SharePoint creation time.
- **REQ-32 - Keep output schema fixed:** The service shall write only the eight source columns and the three result columns in the result CSV.
- **REQ-33 - Allow current-day shipment date:** The service shall allow a `ShipmentDate` equal to the current UTC calendar date without applying a local time-of-day cutoff.

## Rules, edge cases and failure modes

| Condition | Required behavior |
| --- | --- |
| Required header is absent or duplicated | Reject the file before UPS requests and report the structural validation error. |
| Address is incomplete, ambiguous, or rejected by UPS | Trim address fields, collapse repeated spaces in street/city, uppercase country/state/postal values, validate country as `US`/`CA`, require a two-letter State/province, and normalize postal codes per REQ-26. Report invalid rows in `Notes`; do not guess or geocode. |
| Shipment date is malformed, in the past, or outside UPS's supported range | Accept only `YYYY-MM-DD`, reject dates earlier than the current UTC calendar date, allow the current UTC date without a local time cutoff, and record provider-rejected dates in `Notes`. |
| CSV contains duplicate order records | Process and retain every source row; caching may reuse an estimate only when all estimate-affecting inputs match. |
| CSV contains more than 5,000 data rows | Report a file-level validation failure, do not send UPS requests for the file, and move it to `Failed`. |
| The daily source file is encountered again or a partial run is retried | Process it as a new run and create a distinct timestamped result; do not remove duplicate rows within one run. |
| SharePoint access, source-file lookup, or read fails | Report a file-level failure and route the source to `Failed`; retry transient failures under the configured policy. Exact Graph error categorization is Winston's architecture work. |
| UPS returns a transient or throttling failure | Retry for up to three total attempts by default using App Configuration policy; after exhaustion report the row failure in `Notes` and continue with the next row. Exact provider-specific retry hints are Winston's architecture work. |
| UPS returns a permanent validation or authorization error | Report the row or run failure with a safe diagnostic; do not return a successful estimate. |
| A row-level failure occurs | Include that source row in the generated result file with `Notes` populated, then continue with the next row. |
| Result-file creation fails | Route the source to `Failed`; do not mark it `Processed`. |
| Source-file move fails after result creation | Keep the result file, report the move failure, and do not mark the source as `Processed`. |
| A result file is generated for a run | Write CSV under `Results` with a filename shaped as `<source>_shipping_<UTC timestamp>_<run-id>.csv`; use millisecond precision and a unique run ID to prevent collisions. |
| A matching UPS estimate is cached | Reuse the estimate only when all estimate-affecting inputs match and the cache entry is less than 24 hours old. |
| App Configuration or Key Vault is unavailable or a required setting is missing | Do not call Graph or UPS without required configuration; report a safe configuration failure without logging secret values. |
| Logs include diagnostics | Do not log secrets, access tokens, postal street data, or preauthenticated download links. |

## Instrumentation

### First-version acceptance checks

- Given a CSV with the exact eight source headers, ApiService writes a CSV with those columns plus `ShipmentCost`, `DeliveryDate`, and `Notes`; the result contains no other columns.
- Given a successful UPS estimate, ApiService writes its cost and delivery date and leaves `Notes` empty.
- Given a missing/invalid address, postal code, or `ShipmentDate`, ApiService records a row issue in `Notes`, skips the UPS request for that row, and continues with the next row.
- Given a street/city with surrounding whitespace or repeated internal spaces, ApiService trims/collapses whitespace; ApiService uppercases country, state/province, and postal code.
- Given a US postal code, ApiService accepts five digits or ZIP+4 and preserves leading zeros; given a Canadian postal code, ApiService accepts `A1A 1A1` with or without one space and normalizes it to uppercase `A1A 1A1`.
- Given a `ShipmentDate` earlier than today's UTC date, ApiService writes a row issue; given today's date, ApiService applies no local time-of-day cutoff.
- Given more than 5,000 data rows, ApiService creates no estimates and routes the source file to `Failed`.
- Given multiple eligible files in `Incoming`, ApiService selects the oldest-created file; ApiService starts no more than one new source file per UTC calendar day.
- Given the default configuration, ApiService polls every 15 minutes, retries transient failures for three total attempts with 1-second exponential backoff capped at 30 seconds, and honors configuration overrides.
- Given identical normalized destination, shipment date, account, origin, service, and package values, ApiService reuses a successful cache entry only while it is less than 24 hours old.
- Given duplicate rows, ApiService preserves every row in the result and may reuse matching cached estimates.
- Given an interrupted run or an intentionally requeued file, ApiService reprocesses the full file as a new run and creates a distinct UTC timestamped filename with a run identifier.
- Given a row-level failure, ApiService writes the issue in `Notes` and moves the source file to `Processed` after writing the result; given a file-level failure before result creation, ApiService moves the source to `Failed`.
- Given result creation fails, ApiService does not mark the source as `Processed`; given a move failure after result creation, ApiService retains the result and reports the source-move failure.
- Given missing required Azure configuration or identity access, ApiService fails safely without sending incomplete provider requests or exposing secrets.

End-to-end success means ApiService obtains UPS estimates for eligible rows, writes a new result CSV with all source rows and row issues, and routes the original file to `Processed`. File-level failures route to `Failed`. No additional numeric performance target is required.

### Production measures

Track row outcomes by success, validation failure, Graph failure, UPS failure, and retry exhaustion. Do not log full addresses, credentials, access tokens, or secret-bearing URLs. Apply the organization's existing SharePoint retention policy; no additional retention period is an MVP success metric.

## Seams

| External side | Contract needed by this epic | Access and failure behavior |
| --- | --- | --- |
| SharePoint / Microsoft Graph | Read the selected CSV, write the result CSV, and move source files through the configured processing folders. | Use an administrator-provisioned identity with access limited to the required library/folders. Exact permission model, endpoint paths, move constraints, and request/response behavior belong in Winston's architecture companion. |
| Azure App Configuration / Key Vault | App Configuration supplies polling/retry/cache policy; Key Vault supplies Graph/SharePoint and UPS integration settings and credentials. | Use standard Azure naming. The Azure-hosted ApiService identity receives only the required store access. Exact identity bootstrap and configuration refresh implementation belong in Winston's architecture companion. |
| UPS OAuth, Rating, and Time in Transit | Obtain a shipping cost and estimated delivery date for eligible rows using configured UPS account, origin, service, package, and destination values. | Current endpoints, OAuth grant, API versions, request/response models, error classifications, and provider retry hints are pre-Dev inputs for Winston; store approved values in Key Vault and never put secret values in this PRD. |
| ApiService and result consumer | Produce the configured result file and route source files according to the agreed folder lifecycle. | All product behavior remains inside the existing ApiService project; no web frontend or separate worker project is in scope. Exact hosted processing and AppHost wiring belong in Winston's architecture companion. |

## Product specifics

### MVP defaults

| Area | MVP default |
| --- | --- |
| Destination normalization | Accept only country codes `US` and `CA` (ISO 3166-1 alpha-2). Require a valid two-letter US state or Canadian province/territory code. Trim surrounding whitespace, collapse repeated spaces in street/city, uppercase country/state/postal values, and do not geocode or guess corrections. |
| Postal codes | US: accept 5 digits or ZIP+4, preserve leading zeros, normalize ZIP+4 with a hyphen. Canada: accept `A1A 1A1` with or without one space and normalize to uppercase `A1A 1A1`. Invalid values become row issues. |
| Shipment date | Accept only `YYYY-MM-DD`; interpret as a UTC calendar date without time-zone conversion. Reject a date before the current UTC date. Allow today's date with no local time-of-day cutoff; UPS may reject an unsupported same-day request, which becomes a row issue. |
| Batch | Poll every 15 minutes by default. Process at most one new source file per UTC calendar day, with a 5,000-data-row maximum. Select the oldest-created eligible CSV in `Incoming`. |
| SharePoint folders | Default to one document library with `Incoming`, `Processing`, `Processed`, `Failed`, and `Results` folders. Move a selected source to `Processing`; after result creation, move it to `Processed`; send file-level failures to `Failed`. Row failures remain in `Notes` and do not send the file to `Failed`. |
| Result file | CSV with exactly these columns: `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, `ShipmentDate`, `ShipmentCost`, `DeliveryDate`, `Notes`. Add no other source metadata. Populate `Notes` only for row issues. |
| Result filename | `<sourceBase>_shipping_<runStartUTC-yyyyMMddTHHmmssfffZ>_<runId>.csv`. Generate a unique run ID so repeated runs do not overwrite a result. |
| Partial runs and duplicates | On restart, reprocess the whole source from row one as a new run; do not resume a row cursor. Preserve every duplicate source row. Within one run, retries must not create duplicate completed output/archive effects. Intentional reprocessing creates a new result file. |
| Retries | Three total attempts by default. Use exponential backoff starting at 1 second and capped at 30 seconds. Store retry values in Azure App Configuration and allow administrators to override defaults. Exact provider retry hints are architecture work. |
| Estimate cache | Cache successful estimates for 24 hours. Cache key includes normalized street, city, state/province, postal code, country, `ShipmentDate`, UPS account, origin, selected service, and package type/weight/dimensions. A change to any component is a cache miss. |
| Success | Eligible UPS estimates are obtained, a result CSV is written with every source row, and the original source is routed to `Processed`. No additional numeric performance target is required. |

### Configuration and pre-Dev inputs

Use standard hierarchical Azure App Configuration names. The MVP defaults are `Shipping:Polling:Interval=00:15:00`, `Shipping:Batch:MaxFilesPerUtcDay=1`, `Shipping:Batch:MaxRows=5000`, `Shipping:Retry:MaxAttempts=3`, `Shipping:Retry:BaseDelay=00:00:01`, `Shipping:Retry:MaxDelay=00:00:30`, and `Shipping:Cache:Ttl=24:00:00`.

Azure Key Vault holds Graph/SharePoint locations and integration settings plus all UPS integration settings, including environment, host/API version, account/service, origin/package values, and OAuth credentials. Store no actual credential or live endpoint value in this PRD. MVP identity default: Azure-hosted ApiService uses a managed identity for App Configuration and Key Vault, and an administrator grants it access only to the configured SharePoint library operations needed for read, result write, and file moves. Do not grant tenant-wide SharePoint access. Winston confirms the supported Graph application grant; use an Entra application credential stored in Key Vault only if the workload identity cannot receive the required Graph grant.

Before development, an administrator supplies the Azure App Configuration endpoint and Key Vault URI, provisions the runtime identity and Graph permissions, and populates the approved environment's configuration. Winston verifies exact Graph and current UPS contracts. Real credentials and endpoint values are pre-Dev inputs stored in approved Azure configuration, never in the PRD, source control, or chat.

## Changes to the parent

No parent PRD exists for this standalone epic; no parent changes apply.

## Chunky story slice map

The three end-to-end stories below are the MVP split. Exact provider contracts and hosting wiring are deferred to Winston's architecture companion, not product scope.

| Story | Outcome | Journey beats |
| --- | --- | --- |
| Scheduled SharePoint ingestion and validation | Poll on the configured schedule, select the oldest file, enforce the row/file limits, normalize and validate rows, and preserve duplicate inputs. | UJ-1 1-2; REQ-01-05, REQ-13, REQ-15-17, REQ-22-23, REQ-25-27, REQ-31, REQ-33 |
| UPS estimates, retries, and daily cache | Obtain cost and delivery estimates for eligible rows; use the defined retry policy and reuse only successful cache matches younger than 24 hours. | UJ-1 3; REQ-06-07, REQ-18-19, REQ-21 |
| Timestamped results and SharePoint routing | Write the exact result CSV, create unique run outputs, and move source files according to success/failure outcome. | UJ-1 4-6; REQ-08-12, REQ-14, REQ-20, REQ-24, REQ-28-30, REQ-32 |

### 100% REQ Coverage Matrix

| Requirement or invariant | Owning story |
| --- | --- |
| INV-1, INV-2, INV-3 | Scheduled SharePoint ingestion and validation; UPS estimates, retries, and daily cache |
| REQ-01 through REQ-05, REQ-13, REQ-15 through REQ-17, REQ-22-23, REQ-25-27, REQ-31, and REQ-33 | Scheduled SharePoint ingestion and validation |
| REQ-06, REQ-07, REQ-18, REQ-19, and REQ-21 | UPS estimates with retry and daily cache |
| REQ-08, REQ-10 through REQ-12, REQ-14, REQ-20, REQ-24, and REQ-28 through REQ-30 plus REQ-32 | Timestamped results and SharePoint routing |
| REQ-09 | Scheduled SharePoint ingestion and validation; UPS estimates, retries, and daily cache |
| OKR measurement requirements | No additional numeric OKR; use the end-to-end acceptance checks. |

## Open questions

No product or operational decisions remain open. The following are pre-Dev inputs and technical work; no real secret or live endpoint value belongs in this PRD.

- **Pre-Dev input - Administrator:** Provision the Azure App Configuration endpoint, Key Vault URI, and standard hierarchical setting names; populate schedule/retry values and environment-specific Graph/SharePoint and UPS settings in the approved stores.
- **Pre-Dev input - Administrator:** Provision the ApiService identity and grant access only to the required configuration stores and SharePoint library/folders. Provide the actual site/library/folder values through approved configuration, not this document.
- **Pre-Dev input - Administrator:** Provision UPS sandbox and production credentials and account-specific values in Key Vault. Never paste secrets into the PRD, source control, or chat.
- **Architecture companion - Winston:** Specify the exact Microsoft Graph auth/permission model, endpoints, request/response contracts, file move behavior, and error mapping.
- **Architecture companion - Winston:** Verify the approved UPS OAuth grant, live sandbox/production endpoints, Rating and Time-in-Transit versions/payloads, error handling, provider retry hints, and storage needed for cache/replay behavior.
- **Architecture companion - Winston:** Define App Configuration refresh, Key Vault resolution, cache persistence, and ApiService scheduling/hosting without adding a separate Worker Service or web frontend.
