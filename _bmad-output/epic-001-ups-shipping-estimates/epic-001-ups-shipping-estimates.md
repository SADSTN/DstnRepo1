---
title: "UPS Shipping Cost and Delivery Estimate Enrichment"
template: prd-epic
version: 1.2.0
status: draft
created: "2026-12-27"
updated: "2026-12-27"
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
- [Chunky story slice map](#chunky-story-slice-map)
- [Open questions](#open-questions)

## Context
<!-- open -->

The existing solution has an Aspire AppHost, a minimal ASP.NET Core ApiService, and shared ServiceDefaults. The requested capability reads a CSV exported from Dynamics 365 Finance & Operations and stored in SharePoint, obtains UPS shipping cost and estimated delivery date for each sales order, writes a new enriched result file to another SharePoint location, and moves the source file to a SharePoint archive location after the result file is written successfully.

The source CSV columns are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`. Destinations are limited to the United States and Canada. Country uses ISO 3166-1 alpha-2 (`US` or `CA`); State/province is required as a two-letter code. `ShipmentDate` is date-only in `YYYY-MM-DD` format. ApiService processes at most one file per day, with no more than 5,000 data rows per file, using a polling interval from Azure App Configuration. Row failures do not stop processing the next row, and duplicate source rows remain in the output. MVP includes configured bounded retries, idempotent recovery within one processing run, and an estimate cache refreshed daily. Intentional repeat processing creates a new run with a distinct date-time result filename. Store Graph/SharePoint and UPS integration settings and credentials in Azure Key Vault; store polling and retry settings in Azure App Configuration. This capability remains inside the existing `MyAspireApp.ApiService`; it does not add a web frontend, change the D365 F&O extract, or purchase labels / create shipments.

[ASSUMPTION: This is an internal operations capability. Its primary consumer, file arrival trigger, expected batch size, and result retention are not yet confirmed.]

Key results and target bands are open. Candidate measures are the proportion of valid rows receiving both estimates and end-to-end batch completion time; targets require owner input.

## Invariants
<!-- open -->

- **INV-1 - Order traceability:** The service shall preserve `SalesId` in every row outcome.
- **INV-2 - Secret handling:** The service shall not expose credentials in source code, logs, or result payloads.
- **INV-3 - No false estimates:** IF a required input or provider response is invalid, THEN the service shall not report a successful shipping estimate for that row.

## Journeys and flows
<!-- open -->

### UJ-1 - Fulfillment receives per-order shipping estimates

[ASSUMPTION: A fulfillment operator or internal system initiates or observes processing of a SharePoint CSV.]

1. At the configured Azure App Configuration interval, ApiService checks the configured SharePoint input location, identifies a source CSV, and retrieves it through Microsoft Graph. (REQ-01, REQ-02, REQ-15)
2. The service checks the required headers and validates each order's US/Canada destination fields and date-only `ShipmentDate`. Invalid rows receive an order-linked failure outcome, and processing continues to the next row. (REQ-02, REQ-03, REQ-04, REQ-05, REQ-13, REQ-16)
3. For eligible rows, the service requests a UPS rating and time-in-transit estimate using the destination, shipment date, and configured shipper/package inputs. Matching duplicate rows may reuse a valid cached estimate; duplicate source rows remain in the output. (REQ-06, REQ-17, REQ-18, REQ-19)
4. The service writes a new enriched result file to the configured SharePoint output location. Each row retains all eight source columns and adds `ShipmentCost`, `DeliveryDate`, and `Notes`; `Notes` is populated only for row issues. (REQ-07, REQ-08, REQ-14)
5. After the result file is written successfully, the service moves the source file to the configured SharePoint archive location. (REQ-10)
6. The consumer can distinguish successful estimates from validation, provider, or processing failures in the result file without losing the order identifier. (REQ-07, REQ-08, REQ-12)

## Requirements
<!-- open -->

- **REQ-01 - Read configured source:** When a configured CSV is selected for processing, the service shall retrieve that file from the configured SharePoint site and document library.
- **REQ-02 - Validate CSV structure:** When the service reads a CSV, the service shall verify that the file contains `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate` columns before processing rows.
- **REQ-03 - Preserve source row:** The service shall include each of the eight source columns in the corresponding result row.
- **REQ-04 - Reject invalid address:** IF a row has a missing or invalid required US/Canada destination field, including a country value other than ISO 3166-1 alpha-2 `US` or `CA` or a missing/non-two-letter State/province, THEN the service shall return a row-level failure outcome and shall not request a UPS estimate for that row.
- **REQ-05 - Reject invalid date:** IF a row has a missing or unparseable `ShipmentDate` in `YYYY-MM-DD` format, THEN the service shall return a row-level failure outcome and shall not request a UPS estimate for that row.
- **REQ-06 - Enrich eligible row:** WHEN a row passes input validation and has all required rating inputs, the service shall obtain a UPS shipping cost and estimated delivery date for that order.
- **REQ-07 - Report provider failures:** IF Microsoft Graph or UPS cannot complete a request, THEN the service shall identify the affected file or `SalesId` and shall not report an unavailable estimate as successful.
- **REQ-08 - Write structured results:** WHEN row processing completes, the service shall write a new file to the configured SharePoint output location with the eight source columns and `ShipmentCost`, `DeliveryDate`, and `Notes` columns.
- **REQ-09 - Load integration configuration:** The service shall load Graph/SharePoint and UPS integration settings and credentials from Azure Key Vault or configured Key Vault references.
- **REQ-10 - Archive source after output:** WHEN the service writes the result file successfully, the service shall move the source file to the configured SharePoint archive location.
- **REQ-11 - Preserve source when output fails:** IF the service cannot write the result file, THEN the service shall leave the source file in its input location.
- **REQ-12 - Report archive failure:** IF the service writes the result file but cannot move the source file, THEN the service shall retain the result file and report that the source file was not archived.
- **REQ-13 - Parse shipment date:** The service shall parse `ShipmentDate` as a date-only value in `YYYY-MM-DD` format.
- **REQ-14 - Include failed rows:** IF a source row fails processing, THEN the service shall include that row in the generated result file with failure-only fields populated.
- **REQ-15 - Schedule batch polling:** The service shall check the configured SharePoint input location at the batch interval stored in Azure App Configuration.
- **REQ-16 - Continue after row failure:** IF processing of a source row fails, THEN the service shall continue processing the next source row.
- **REQ-17 - Preserve duplicate rows:** IF the source CSV contains duplicate order records, THEN the service shall process each source row and include each row in the result file.
- **REQ-18 - Reuse matching cached estimates:** WHEN all estimate-affecting inputs match a valid cached UPS estimate, the service shall use that cached estimate for the row.
- **REQ-19 - Refresh estimate cache daily:** The service shall refresh or expire cached UPS estimates at least once every 24 hours.
- **REQ-20 - Allow repeated processing:** IF the same or a partially completed source file is selected again, THEN the service shall process it as a new run and preserve every source row.
- **REQ-21 - Retry transient failures:** IF Microsoft Graph or UPS returns a throttling or transient failure, THEN the service shall retry the request up to the retry limit stored in Azure App Configuration.
- **REQ-22 - Enforce file row limit:** IF a source file contains more than 5,000 data rows, THEN the service shall report a file-level validation failure and shall not send UPS requests for that file.
- **REQ-23 - Limit daily file count:** The service shall process no more than one source file per day.
- **REQ-24 - Distinguish result runs:** The service shall include a date-time component in each result filename so repeated processing creates a distinct result file.

## Rules, edge cases and failure modes
<!-- open -->

| Condition | Required behavior |
| --- | --- |
| Required header is absent or duplicated | Reject the file before UPS requests and report the structural validation error. |
| Address is incomplete, ambiguous, or rejected by UPS | Report the row in `Notes`; do not fabricate an estimate. Country must be ISO 3166-1 alpha-2 `US` or `CA`, and State/province must be a required two-letter code. ZIP/postal formatting and normalization remain open. |
| Shipment date is malformed or outside UPS's supported range | Accept only date-only `ShipmentDate` values in `YYYY-MM-DD` format and report invalid rows in `Notes`. |
| CSV contains duplicate order records | Process and retain every source row; caching may reuse an estimate only when all estimate-affecting inputs match. |
| CSV contains more than 5,000 data rows | Report a file-level validation failure and do not send UPS requests for the file. The failed-folder routing is open. |
| The daily source file is encountered again or a partial run is retried | Process it as a new run and create a distinct timestamped result; do not remove duplicate rows within one run. |
| Microsoft Graph returns unauthorized, forbidden, not found, or throttling | Report an input-access failure; retry transient/throttled responses up to the limit in Azure App Configuration and honor `Retry-After` when supplied. |
| UPS returns throttling or a transient server error | Honor `Retry-After` when supplied and apply the retry policy in Azure App Configuration; after exhaustion report a row failure in `Notes`. Exact retry count and delay are open. |
| UPS returns a permanent validation or authorization error | Report the row or run failure with a safe diagnostic; do not return a successful estimate. |
| A row-level failure occurs | Include that source row in the generated result file with `Notes` populated, then continue with the next row. |
| Graph returns a preauthenticated download redirect | Follow the redirect promptly; the URL is temporary and must not be logged or persisted. |
| Result-file creation fails | Do not move the source file; retain it in the input location for recovery. |
| Source-file move fails after result creation | Keep the result file, report the archive failure, and leave the source file in its current location. |
| A result file is generated for a repeat run | Include a date-time component in the filename so the result is distinct from earlier runs; exact format/timezone and collision policy are open. |
| A matching UPS estimate is cached | Reuse the estimate only when all estimate-affecting inputs match and the cache entry is less than 24 hours old. |
| App Configuration or Key Vault is unavailable or a required setting is missing | Do not call Graph or UPS without required configuration; report a safe configuration failure without logging secret values. |

## Instrumentation
<!-- open -->

### First-version acceptance checks

- Given a valid fixture CSV with the exact eight source headers and configured test integrations, the service writes a new result file with all eight source columns followed by `ShipmentCost`, `DeliveryDate`, and `Notes`.
- Given a successful UPS response for a row, the service writes the returned cost/currency and estimated delivery date and leaves `Notes` empty.
- Given a missing or invalid US/Canada destination field, the service includes that row with `Notes` populated and makes no UPS request for that row.
- Given an invalid `ShipmentDate`, the service includes that row with `Notes` populated and makes no UPS request for that row.
- Given a valid `ShipmentDate` in `YYYY-MM-DD` format, the service parses it as a date-only value and supplies that date to the UPS estimate request.
- Given one row-level failure, the service writes the failure details to `Notes` and processes the next row.
- Given duplicate order rows, the service writes a result row for each source row and does not remove duplicates.
- Given a CSV with more than 5,000 data rows, the service reports a file-level validation failure and makes no UPS requests for the file.
- Given a day with a configured polling interval and an eligible source, the service processes no more than one file for that day.
- Given a previously processed source file selected again, the service processes it as a new run and writes a result file with a distinct date-time filename component.
- Given a repeated estimate request whose full rate-affecting inputs match, the service may use the cache only when the cached estimate is less than 24 hours old.
- Given a throttling or transient Graph/UPS failure, the service honors `Retry-After` when supplied and retries up to the configured limit; after exhaustion it records the relevant failure.
- Given a partially completed processing run, the service can retry/reprocess it without dropping source rows; the new run writes a distinct result file.
- Given the configured interval in Azure App Configuration, ApiService checks the configured SharePoint input at that interval.
- Given Graph authorization failure or a missing source file, the service reports an ingestion failure and does not report a successful batch.
- Given successful result-file creation, the service moves the source file to the configured SharePoint archive location.
- Given result-file creation failure, the service leaves the source file in the input location.
- Given archive-move failure after result-file creation, the service retains the result file and reports that the source file remains unarchived.
- Given missing App Configuration or Key Vault access or a required setting, the service reports a safe configuration error and does not send an incomplete request to Graph or UPS.

End-to-end success means the service obtains UPS results for eligible rows, generates a new result file containing every source row and row failures, and archives the original source file. No numeric throughput or completion-time target is required.

### Production measures

Track row outcomes by success, validation failure, Graph failure, UPS failure, and retry exhaustion; track batch duration and rows processed. Do not log full addresses, customer account values, credentials, bearer tokens, or preauthenticated download URLs. Target bands and retention are open.

## Seams
<!-- open -->

| External side | Contract needed by this epic | Access and failure behavior |
| --- | --- | --- |
| SharePoint / Microsoft Graph | Locate and retrieve the source CSV using `GET /sites/{siteId}/drive/items/{itemId}/content`; create a new output file using the drive upload route; move the source by updating its `parentReference` with `PATCH /drives/{drive-id}/items/{item-id}`. | Use app-only access. The app needs read access to the input and write access to output and archive locations. Prefer `Sites.Selected` with explicit site-level grants where supported. Entra app registration and SharePoint site grants must be provisioned separately; Key Vault stores runtime configuration and secrets but does not grant Graph access. The `/content` response can redirect to a short-lived preauthenticated URL. Confirm whether the configured locations share a drive because cross-drive move behavior differs. |
| Azure App Configuration / Key Vault | Read the non-secret polling interval and runtime settings from App Configuration; resolve secret values from Key Vault directly or through Key Vault references. | Administrator provisions ApiService identity access. App Configuration refresh must be triggered during batch activity so interval changes take effect; define the refresh interval and missing-setting behavior. |
| UPS OAuth | Acquire and renew an access token for the selected UPS environment. Candidate route: `POST /security/v1/oauth/token`, using UPS sandbox or production host. | Client ID and secret are secrets; do not log token responses. Verify grant parameters, scope, token lifetime, and host with the UPS developer account. |
| UPS Rating | Request a rate. Candidate route: `POST /api/rating/{version}/Rate` (commonly documented version `v2409`; not verified against the current UPS portal in this environment). | Rating needs shipper/origin and package characteristics in addition to the destination; those inputs are absent from the CSV and must be provided as configuration or added to the source contract. |
| UPS Time in Transit | Request an estimated delivery date. Candidate route: `POST /api/shipments/v1/transittimes` (verify the current UPS contract and required request fields). | Use the selected shipment date as the requested ship/pickup date only after date semantics, cutoff, origin, destination, and service options are confirmed. |
| Aspire ApiService / consumer | Expose results or job status to the authorized consumer. Exact route, response schema, auth policy, and retention are open. | Existing ApiService is the only application service in AppHost; ServiceDefaults already configures HTTP resilience, service discovery, health checks, and OpenTelemetry. |

## Product specifics
<!-- open -->

### Suggested .NET Aspire shape

**Decision (2026-12-27):** Implement the capability inside the existing `MyAspireApp.ApiService` project. Do not add a separate Worker Service project or a web frontend. If batch processing needs background execution, keep that implementation inside ApiService; its hosting and persistence behavior still need architecture review.

### Configuration and secrets

- Azure App Configuration: store the batch interval and retry policy, including retry count/delay settings. Use standard Azure configuration key naming and refresh settings during batch processing.
- Azure Key Vault: store Graph/SharePoint settings and credentials and all UPS integration settings, including OAuth configuration, hosts/API versions, account/service, origin/package values, and secret credentials. Use standard Azure Key Vault secret naming. Do not put secret values in chat or committed `appsettings*.json` files.
- An administrator provisions the Entra application identity, access to App Configuration and Key Vault, and least-privilege Microsoft Graph/SharePoint site grants. Storing settings in Key Vault does not grant Graph access.
- Proposed SharePoint folder roles are `Incoming`, `Processing`, `Processed`, `Failed`, and `Results`; confirm the library root and exact folder paths. The actual result file format and filename pattern remain open, except that each result name includes a date-time component.
- Development can use .NET User Secrets for local secrets; deployed secret values use Key Vault. The runtime identity/bootstrap and config refresh behavior need architecture confirmation.

### Result fields

The result file contains these columns in order: `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, `ShipmentDate`, `ShipmentCost`, `DeliveryDate`, and `Notes`. `Notes` is populated only when the row has an issue. The file format and exact date-time filename format/timezone remain open. The result file includes every row, including duplicate source rows and failed records; each processing run creates a distinct timestamped result.

## Changes to the parent
<!-- settled out: no parent PRD exists in the output tree -->

## Chunky story slice map
<!-- open -->

[ASSUMPTION: Three end-to-end stories remain a workable first decomposition; exact file-selection, retry, cache-key, and idempotent-recovery contracts need confirmation before child tickets are ready.]

| Story | Outcome | Journey beats |
| --- | --- | --- |
| Scheduled SharePoint CSV ingestion and validation | Poll at the App Configuration interval, process no more than one file per day or 5,000 data rows per file, validate the exact source headers, preserve duplicate records, and continue after row failures. | UJ-1 1-2; REQ-01-05, REQ-13, REQ-15-17, REQ-22-23 |
| UPS estimates with retry and daily cache | Obtain cost and delivery estimates for eligible rows; apply bounded retries and reuse only matching, fresh cached estimates. | UJ-1 3; REQ-06-07, REQ-18-19, REQ-21 |
| SharePoint result and archive lifecycle | Write a distinct timestamped result for each run, then move the source file to its configured outcome folder and report failures without losing the source. | UJ-1 4-6; REQ-08-12, REQ-14, REQ-20, REQ-24 |

### 100% REQ Coverage Matrix

| Requirement or invariant | Owning story |
| --- | --- |
| INV-1, INV-2, INV-3 | SharePoint CSV ingestion and validation; UPS estimates with failure handling |
| REQ-01 through REQ-05, REQ-13, REQ-15 through REQ-17, and REQ-22-23 | Scheduled SharePoint CSV ingestion and validation |
| REQ-06, REQ-07, REQ-18, REQ-19, and REQ-21 | UPS estimates with retry and daily cache |
| REQ-08, REQ-10 through REQ-12, REQ-14, REQ-20, and REQ-24 | SharePoint result and archive lifecycle |
| REQ-09 | SharePoint CSV ingestion and validation; UPS estimates with failure handling |
| OKR measurement requirements | None defined; targets are open. |

## Open questions
<!-- open -->

- **OQ-1 - Postal normalization:** What postal-code formats and normalization rules are accepted for U.S. ZIP codes and Canadian postal codes?
- **OQ-2 - Shipment-date semantics:** What does the date-only `ShipmentDate` mean to UPS (ship/pickup date), and what same-day cutoff policy applies?
- **OQ-3 - File routing:** Confirm exact SharePoint library/folder paths and whether file-level failures go to `Failed` while successful or row-partial files go to `Processed`. The suggested folder roles are `Incoming`, `Processing`, `Processed`, `Failed`, and `Results`.
- **OQ-4 - Result naming/format:** Confirm result file format and the exact date-time filename format/timezone and collision policy. The 11 columns are listed in Product specifics.
- **OQ-5 - Partial-run recovery:** Define how the service identifies and recovers a partially completed run without dropping duplicate source rows or creating duplicate outputs within that same run. Intentional repeat processing creates a new run.
- **OQ-6 - Retry/cache details:** Retry is configured in Azure App Configuration and cache refresh is daily. Confirm retry count/delay, retryable error classes, and the cache key when shipment date, origin, package, service, or destination differs.
- **OQ-7 - Azure access provisioning:** Confirm App Configuration endpoint and Key Vault URI, and who provisions the runtime identity and least-privilege Graph/SharePoint grants. Use standard Azure naming conventions; do not share secret values in chat.
- **OQ-8 - UPS contract values:** Verify current UPS OAuth parameters, sandbox/production hosts, Rating/Time-in-Transit API versions, required fields, rate limits, and the configured account/origin/package/service values stored in Key Vault before implementation. The UPS portal was inaccessible during drafting.
