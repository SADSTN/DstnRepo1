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
companions: []
after: []
refined: false
risk: high
---

# UPS Shipping Estimates from SharePoint Orders

## Description

`MyAspireApp.ApiService` polls SharePoint in batches at an Azure App Configuration interval. It processes no more than one file per day and no more than 5,000 data rows per file. The source columns are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`. Destinations are limited to the United States and Canada. ApiService requests UPS estimates, writes those eight source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes` to a new result file, and moves the source after the output write succeeds. `Notes` is populated only for row issues.

## Outcome

ApiService produces a result row for every source row, continues after row-level failures, and archives the source after successfully writing the result file. `ShipmentDate` is date-only in `YYYY-MM-DD` format.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |

## Invariants

- **INV-1 - Order traceability:** The service shall preserve `SalesId` in every result row.
- **INV-2 - Secret handling:** The service shall not expose credentials in source code, logs, or result payloads.
- **INV-3 - No false estimates:** IF a required input or provider response is invalid, THEN the service shall not report a successful shipping estimate for that row.

## Done when

- Given a CSV with the exact eight source columns and valid integrations, ApiService writes all source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes` to a new result file.
- Given a successful UPS response, ApiService writes the shipment cost and delivery date and leaves `Notes` empty.
- Given a destination outside US/CA, a country value other than ISO alpha-2 `US`/`CA`, a missing or non-two-letter State/province, or an invalid `ShipmentDate`, ApiService records a row issue in `Notes`, skips the UPS request for that row, and continues to the next row.
- Given duplicate source rows, ApiService preserves and processes every row.
- Given more than 5,000 data rows, ApiService reports a file-level validation failure and makes no UPS requests for that file.
- Given a day with a configured polling interval and an eligible source, ApiService processes no more than one source file for that day.
- Given retryable Graph or UPS failures, ApiService retries according to limits in Azure App Configuration and records a row or file failure after exhaustion.
- Given a matching cached UPS estimate, ApiService reuses it only when all estimate-affecting inputs match and the cache entry is less than 24 hours old.
- Given a previously processed or partially completed source selected again, ApiService processes it as a new run, preserves all rows, and creates a result filename with a distinct date-time component.
- Within one processing run, ApiService does not duplicate completed output/archive effects when retrying the same operation.
- Given a result-file write failure, ApiService leaves the source in its current processing/input location.
- Given a successful result-file write, ApiService moves the source to its configured outcome location; failure routing is still to be confirmed.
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
- Code — `MyAspireApp.ApiService/Program.cs`
- Code — `MyAspireApp.AppHost/AppHost.cs`
- Azure configuration — ASP.NET Core Key Vault provider and Azure App Configuration .NET provider, listed in `sources:`

## Notes

- Decision (2026-12-27): Source headers are `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, and `ShipmentDate`; destination countries are US and Canada using ISO 3166-1 alpha-2 values; State/province is required as a two-letter code; ShipmentDate is date-only `YYYY-MM-DD`.
- Decision (2026-12-27): Process no more than one source file per day and no more than 5,000 data rows per file; poll using an interval in Azure App Configuration.
- Decision (2026-12-27): Output columns are the eight source columns plus `ShipmentCost`, `DeliveryDate`, and `Notes`; populate `Notes` only when a record has an issue.
- Decision (2026-12-27): Continue after a row failure and preserve duplicate source rows. Reprocess repeated or partial files as new runs; include a date-time component in each result filename.
- Decision (2026-12-27): Configure retry behavior in Azure App Configuration. Store Graph/SharePoint and UPS integration settings and credentials in Azure Key Vault; use standard Azure naming conventions. An administrator provisions identities and Graph site grants.
- Decision (2026-12-27): Functional success means UPS results, a generated result file, and archive of the original source; no extra numeric target is required.
- Note (2026-12-27): `Incoming`, `Processing`, `Processed`, `Failed`, and `Results` are proposed folder roles from the user; exact paths and transitions are not confirmed.
- Open question: Product owner - what ZIP/postal formats and normalization rules are accepted for U.S. and Canadian postal codes?
- Open question: Product owner - what does the date-only `ShipmentDate` mean to UPS, and what same-day cutoff policy applies?
- Open question: Product owner - confirm exact SharePoint library/folder paths and whether file-level failures go to `Failed` while successful or row-partial files go to `Processed`.
- Open question: Product owner - confirm result file format and exact date-time filename format/timezone and collision policy.
- Open question: Product owner - define partial-run recovery without dropping duplicate rows or duplicating output/archive effects within one run; intentional reprocessing creates a new run.
- Open question: Product owner - confirm retry count/delay, retryable error classes, and cache key behavior when shipment date, origin, package, service, or destination differs.
- Open question: Administrator/Architect - confirm App Configuration endpoint, Key Vault URI, runtime identity, and least-privilege Graph/SharePoint grants.
- Open question: Architect - verify current UPS OAuth parameters, hosts, API versions, required fields, rate limits, and configured account/origin/package/service values stored in Key Vault before implementation.
