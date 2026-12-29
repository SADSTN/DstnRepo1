---
tracker_id: ""
type: epic
title: "UPS Shipping Estimates from SharePoint Orders"
parent: ""
covers: []
okrs: []
invariants: [INV-1, INV-2, INV-3]
sources:
  - "_bmad-output/epic-001-ups-shipping-estimates/epic-001-ups-shipping-estimates.md"
  - "https://learn.microsoft.com/aspnet/core/security/key-vault-configuration?view=aspnetcore-11.0"
  - "https://learn.microsoft.com/azure/azure-app-configuration/reference-dotnet-provider"
  - "https://learn.microsoft.com/azure/azure-app-configuration/use-key-vault-references-dotnet-core"
  - "MyAspireApp.ApiService/Program.cs"
  - "MyAspireApp.AppHost/AppHost.cs"
companions:
  - "_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md"
after: []
refined: true
risk: high
---

# UPS Shipping Estimates from SharePoint Orders

## Description

`MyAspireApp.ApiService` polls SharePoint in batches at an Azure App Configuration interval. It processes no more than one file per day and no more than 5,000 data rows per file. The source columns are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`. Destinations are limited to the United States and Canada. ApiService requests UPS estimates, writes those eight source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes` to a new result file, and moves the source after the output write succeeds. `Notes` is populated only for row issues.

## Outcome

ApiService produces a result row for every source row, continues after row-level failures, and archives the source after confirming the result file. Confirmed terminal failures before output route to `Failed`. `ShipmentDate` is date-only in `YYYY-MM-DD` format.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |

## Invariants

- **INV-1 - Order traceability:** The service shall preserve `SalesId` in every result row.
- **INV-2 - Secret handling:** The service shall not expose credentials in source code, logs, or result payloads.
- **INV-3 - No false estimates:** IF a required input or provider response is invalid, THEN the service shall not report a successful shipping estimate for that row.

## Requirements

Requirement IDs are inherited from the final PRD. The architecture companion controls the implementation seams and distinguishes confirmed failures, interruptions, and unknown publication outcomes.

- **REQ-01 — Read configured source:** WHEN a configured CSV is claimed, ApiService shall retrieve it from the configured SharePoint drive.
- **REQ-02 — Validate CSV structure:** Before sending rows to UPS, ApiService shall validate the CSV structure and the presence of all eight distinct required headers.
- **REQ-03 — Preserve source row:** ApiService shall retain each of the eight source fields in the corresponding result row.
- **REQ-04 — Reject invalid address:** IF a required US/CA address field is invalid or missing, THEN ApiService shall return a row issue without requesting a UPS estimate.
- **REQ-05 — Reject invalid date:** IF `ShipmentDate` is missing or unparseable, THEN ApiService shall return a row issue without requesting a UPS estimate.
- **REQ-06 — Enrich eligible row:** WHEN a row is eligible and required inputs are available, ApiService shall obtain a UPS cost and delivery date for the same service.
- **REQ-07 — Report provider failures:** IF Graph or UPS cannot complete an operation, THEN ApiService shall report a safe diagnostic for the affected file or `SalesId` without claiming success.
- **REQ-08 — Write structured results:** WHEN row processing completes, ApiService shall write a CSV with the eight source columns followed by `ShipmentCost`, `DeliveryDate`, and `Notes`.
- **REQ-09 — Load integration configuration:** ApiService shall load Graph and UPS integration configuration and credentials from Key Vault or Key Vault references.
- **REQ-10 — Archive source after output:** WHEN ApiService confirms the result file committed, it shall move the source to the configured archive.
- **REQ-11 — Route output failure:** IF a terminal output failure is confirmed before commit, THEN ApiService shall route the source to `Failed` instead of `Processed`.
- **REQ-12 — Report archive failure:** IF archive cannot be confirmed after output commit, THEN ApiService shall report pending routing while retaining the committed result.
- **REQ-13 — Parse shipment date:** ApiService shall parse `ShipmentDate` as date-only `yyyy-MM-dd`.
- **REQ-14 — Include failed rows:** WHEN a row fails, ApiService shall include it in the output with blank cost/date and a safe issue in `Notes`.
- **REQ-15 — Schedule batch polling:** ApiService shall poll on the Azure App Configuration interval, defaulting to 15 minutes.
- **REQ-16 — Continue after row failure:** WHEN a row fails, ApiService shall continue to the next row.
- **REQ-17 — Preserve duplicate rows:** WHEN input contains duplicate records, ApiService shall retain each source row as a separate output row.
- **REQ-18 — Reuse matching estimates:** WHEN a fresh successful cache entry matches every effective quote input, ApiService shall reuse the estimate for that row.
- **REQ-19 — Expire daily:** ApiService shall expire a cached estimate no later than 24 hours after success.
- **REQ-20 — Replay unfinished files:** WHEN a run is interrupted and confirmed to have no output, or a requeue is admitted, ApiService shall replay from row one under a new run ID.
- **REQ-21 — Retry transient failures:** WHEN a safe Graph or UPS operation encounters a retryable failure, ApiService shall use the configured single attempt budget and backoff policy.
- **REQ-22 — Enforce row limit:** IF input exceeds 5,000 data rows, THEN ApiService shall report a file failure before any UPS request.
- **REQ-23 — Limit daily admissions:** ApiService shall admit at most one new source per UTC calendar day.
- **REQ-24 — Distinguish result runs:** ApiService shall include a millisecond-precision UTC timestamp and unique run ID in each result filename.
- **REQ-25 — Normalize address:** ApiService shall trim address fields, collapse repeated spaces in street/city, and uppercase country, state/province, and postal code in the quote input.
- **REQ-26 — Normalize postal codes:** ApiService shall validate and normalize US ZIP/ZIP+4 and Canadian postal codes using the PRD rules.
- **REQ-27 — Reject past dates:** IF `ShipmentDate` precedes the current UTC date, THEN ApiService shall record a row issue without a UPS quote.
- **REQ-28 — Mark selected file:** Before reading selected input, ApiService shall conditionally move it from `Incoming` to `Processing`.
- **REQ-29 — Route completed file:** WHEN result commit is confirmed, ApiService shall route the source to `Processed` regardless of row-level issues.
- **REQ-30 — Route failed file:** IF a terminal file failure prevents result creation, THEN ApiService shall route the source to `Failed`, retaining pending state if the move is not confirmed.
- **REQ-31 — Select next source:** WHEN more than one eligible CSV exists, ApiService shall select the earliest SharePoint creation time across all pages, breaking ties by item ID.
- **REQ-32 — Keep schema fixed:** ApiService shall emit exactly eleven columns in the PRD order.
- **REQ-33 — Allow current-day date:** WHEN `ShipmentDate` is the current UTC date, ApiService shall accept the date without applying a local cutoff.

## Done when

- Given a CSV with the exact eight source columns and valid integrations, ApiService writes all source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes` to a new result file.
- Given a successful UPS response, ApiService writes the shipment cost and delivery date and leaves `Notes` empty.
- Given a destination outside US/CA, a country value other than ISO alpha-2 `US`/`CA`, a missing or non-two-letter State/province, or an invalid `ShipmentDate`, ApiService records a row issue in `Notes`, skips the UPS request for that row, and continues to the next row.
- Given duplicate source rows, ApiService preserves and processes every row.
- Given more than 5,000 data rows, ApiService reports a file-level validation failure and makes no UPS requests for that file.
- Given a UTC day with eligible sources, ApiService admits at most one new source, including across restart.
- Given retryable Graph or UPS failures, ApiService retries according to limits in Azure App Configuration and records a row or file failure after exhaustion.
- Given a matching cached UPS estimate, ApiService reuses it only when all estimate-affecting inputs match and the cache entry is less than 24 hours old.
- Given an intentionally requeued source admitted under the UTC-day limit or an interrupted run confirmed to have no output, ApiService replays from row one under a new run ID. An interrupted run reuses the existing admission.
- Given a lost or ambiguous write response, ApiService adopts only a result matching the manifest; if commit remains unknown, it alerts and leaves the run pending without upload, routing, or replacement.
- Given a confirmed terminal pre-output failure, ApiService routes the source to `Failed`; if the move is unconfirmed, failure routing remains pending.
- Given confirmed output, ApiService preserves the result and routes the source to `Processed`; if the move fails, it reports the failure and retries routing only.
- Given App Configuration or Key Vault settings and administrator-provisioned identities, ApiService reads required values without committing secrets or logging secret values.
- End-to-end acceptance passes when eligible UPS estimates are obtained, every source row appears in a new result file, and the original source is archived. No additional numeric performance target is required.

## Boundaries

- Decision (2026-12-27): Keep all application code inside `MyAspireApp.ApiService`; do not add a separate Worker Service project or web frontend.
- Decision (2026-12-27): Bounded retries, daily-refreshed estimate caching, and within-run idempotent recovery are MVP scope. Intentional repeat processing creates a new run and distinct result file.
- Non-goal: Change the D365 F&O export or write data back to D365 F&O.
- Non-goal: Purchase UPS labels, book shipments, or alter shipment state in UPS.
- Non-goal: Add a separate worker project, frontend, or persistence service before its need is confirmed.

## References

- PRD — `_bmad-output/epic-001-ups-shipping-estimates/epic-001-ups-shipping-estimates.md`, Requirements and Open questions
- Architecture — `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`, Story handoff and Tracked pre-Dev gates
- Code — `MyAspireApp.ApiService/Program.cs`
- Code — `MyAspireApp.AppHost/AppHost.cs`
- Azure configuration — ASP.NET Core Key Vault provider and Azure App Configuration .NET provider, listed in `sources:`

## Notes

- Decision (2026-12-27): Source headers are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`; destination countries are US and Canada using ISO 3166-1 alpha-2 values; State/province is required as a two-letter code; ShipmentDate is date-only `YYYY-MM-DD`.
- Decision (2026-12-27): Process no more than one source file per day and no more than 5,000 data rows per file; poll using an interval in Azure App Configuration.
- Decision (2026-12-27): Output columns are the eight source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes`; populate `Notes` only when a record has an issue.
- Decision (2026-12-27): Continue after a row failure and preserve duplicate source rows. Include a UTC timestamp and run ID in each result filename.
- Decision (2026-12-27): Configure retry behavior in Azure App Configuration. Store Graph/SharePoint and UPS integration settings and credentials in Azure Key Vault; use standard Azure naming conventions. An administrator provisions identities and Graph site grants.
- Decision (2026-12-27): Functional success means UPS results, a generated result file, and archive of the original source; no extra numeric target is required.
- Decision (2026-12-29): Adopt the final PRD's failure-routing rule instead of leaving the source in place after a confirmed terminal write failure. Use the architecture companion to distinguish confirmed absence, unknown publication, and committed output during recovery.
- Decision (2026-12-29): Adopt the three approved story slices in handoff order. Estimation needs ingestion's validated-row seam; publication needs ingestion's run control and the estimator's row outcomes. The poller and routing share the run contract; fixture seams allow each story's checks without a circular build prerequisite.

## Pre-Dev gates (open)

These gate the implementation or live verification they cover, not refinement. Fixtures and placeholders do not count as live evidence. Closure evidence is defined in the architecture companion.

| Gate | Owner | Affected stories |
| --- | --- | --- |
| GATE-1 — Output and byte limits | Product Owner + result consumer | 1 (input cap), 3 (cost format and output cap) |
| GATE-2 — SharePoint tenant and permissions | SharePoint admin + architect | 1, 3 |
| GATE-3 — UPS sandbox contract | UPS account owner + architect | 2 |
| GATE-4 — Deployment and poller protection | Operations | 1, 2, 3 |
