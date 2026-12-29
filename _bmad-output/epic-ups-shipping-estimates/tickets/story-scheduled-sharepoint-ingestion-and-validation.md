---
id: 1
type: story
title: "Scheduled SharePoint ingestion and validation"
parent: "epic-ups-shipping-estimates"
covers: [REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-09, REQ-13, REQ-15, REQ-16, REQ-17, REQ-22, REQ-23, REQ-25, REQ-26, REQ-27, REQ-28, REQ-31, REQ-33]
okrs: []
invariants: [INV-1, INV-2, INV-3]
context: ["_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md"]
after: []
refined: true
hitl: false
risk: high
---

# Scheduled SharePoint ingestion and validation

## Description

Own the ApiService hosted poller, admission and claim, source validation, and validated-row seam. Supply story 2 with `ShippingOrderInput` and `NormalizedDestination` for eligible rows. Supply story 3 with ordered row identities and original source fields, safe validation issues, the shared admission/run record, or a confirmed file failure for routing. Exercise the seams with fixtures before either consumer is implemented.

## Requirements

- **REQ-15 — Poll:** ApiService shall poll on `Shipping:Polling:Interval` (default `00:15:00`) using one active hosted poller per environment.
- **REQ-09 — Resolve configuration:** Before each poll, ApiService shall resolve a validated batch snapshot using App Configuration and the architecture's `Shipping:Graph:*` Key Vault references.
- **REQ-09 — Fail closed:** IF required configuration is missing, invalid, or beyond the approved freshness window, THEN ApiService shall prevent new admissions with a safe diagnostic.
- **REQ-31 — Select oldest:** After reconciling outstanding admissions and runs, ApiService shall select the oldest eligible `.csv` file across every page of `GET /drives/{drive-id}/items/{folder-id}/children`, ordered by `createdDateTime` then item ID.
- **REQ-23 — Admit once:** Before moving a new source, ApiService shall atomically create the deterministic UTC-day admission record with drive ID, item ID, and initial run ID in the restricted control location.
- **REQ-23 — Recover admission:** IF the UTC-day record already exists, THEN ApiService shall reconcile the admitted item without admitting a different source that day.
- **REQ-28 — Claim:** Before download, ApiService shall persist run intent and conditionally claim the source into `Processing` via `PATCH` on the drive item with `If-Match` and `parentReference.id`.
- **REQ-01 — Read claimed source:** After claim, ApiService shall stream `GET /drives/{drive-id}/items/{item-id}/content` under `<MAX_INPUT_BYTES>` using a credential-free client for any preauthenticated transfer.
- **REQ-01 — Establish source version:** ApiService shall record the post-claim eTag and downloaded-byte SHA-256 in the run manifest.
- **REQ-01 — Detect source change:** IF item identity or eTag changes at the post-download check, THEN ApiService shall send the conflict to story 3 as a file-level failure.
- **REQ-02 — Reject malformed input:** IF the eight PRD headers are missing or duplicated, the CSV is structurally unreadable, or the input byte cap is exceeded, THEN ApiService shall pass a safe file failure to the routing seam before any UPS call.
- **REQ-22 — Limit rows:** IF input contains more than 5,000 data rows, THEN ApiService shall pass a file failure to the routing seam before any UPS call, independently of the byte cap.
- **REQ-03 — Preserve input:** ApiService shall pass the original eight source fields through without replacing address text with normalized values.
- **REQ-17 — Preserve duplicates:** ApiService shall assign a distinct `SourceRowOrdinal` to each source row in source order, including duplicate `SalesId` values and identical rows.
- **REQ-25 — Normalize quote inputs:** ApiService shall trim address fields, collapse repeated spaces in street/city, and uppercase country, state/province, and postal code in `NormalizedDestination`.
- **REQ-26 — Normalize postal codes:** ApiService shall preserve leading zeros in US ZIP and canonicalize ZIP+4 with a hyphen, or canonicalize Canadian postal codes to uppercase `A1A 1A1` from inputs with or without one space.
- **REQ-04 — Reject invalid destinations:** IF required destination information is invalid or missing, including postal code, `US`/`CA` country, or valid two-letter state/province/territory code, THEN ApiService shall emit a safe row issue without a UPS request.
- **REQ-13 — Parse date:** ApiService shall parse a valid `ShipmentDate` as `DateOnly` in `yyyy-MM-dd` with no timezone conversion.
- **REQ-05 — Reject malformed dates:** IF `ShipmentDate` is missing or fails strict date parsing, THEN ApiService shall emit a safe row issue without a UPS request.
- **REQ-27 — Reject past dates:** IF `ShipmentDate` precedes the current UTC calendar date, THEN ApiService shall emit a safe row issue without a UPS request.
- **REQ-33 — Accept same-day dates:** WHEN `ShipmentDate` equals the current UTC date, ApiService shall accept it without a local time-of-day cutoff if the other fields validate.
- **REQ-16 — Continue:** WHEN a row fails validation, ApiService shall continue to the next row.

## Invariants & Boundaries

- `INV-1` — Order traceability; `INV-2` — Secret handling; `INV-3` — No false estimates.
- Use the architecture's exact normalized contracts, Graph projection, paging, app identity, run manifest and configuration refresh rules (AD-1 through AD-5, AD-7 through AD-9). Never skip inventory using folder tags. Reconcile moves before resend; never overwrite. Do not forward Graph credentials to the transfer host, or log transfer URLs, provider bodies, secrets, or PII. AppHost still starts only ApiService; no new trigger or project.
- Refresh with `IConfigurationRefresher.TryRefreshAsync`, using `Shipping:Config:Sentinel` for full reload (settings first, sentinel last). A failed refresh does not establish freshness. Scope factory-managed clients per batch; apply the single retry contract from story 2 to safe Graph operations.

## Verification

| Case | Input / condition | Expected observable output |
| --- | --- | --- |
| Poll, claim, restart | Fake clock, oldest CSV on a later page, creation-time tie, crash after reservation or ambiguous claim | First default poll interval is 15 minutes; follows next links; lower sort key wins; one UTC-day record; reconciles claim before download; no second source that day. |
| File validation | Missing or duplicate header, malformed CSV, 5,001 rows, or bytes over `<MAX_INPUT_BYTES>` | File diagnostic and routing handoff; zero UPS calls. A structurally valid 5,000-row input within the byte cap can proceed. |
| Row handoff | Duplicate orders, valid ZIP with leading zero, ZIP+4, Canadian postal variants, bad address and malformed/past/current UTC dates | Ordered distinct ordinals, original `SalesId` and fields, expected normalized addresses, no calls for bad rows, same-day accepted, later rows still evaluated. |
| Access and configuration | Invalid/stale configuration, download redirect, eTag change | No admission on invalid/stale configuration; no bearer header at transfer host; source change handed off as a file conflict. No PII, credentials or preauthenticated URL in diagnostics. |

Verify: Run the hosted poll with a fake clock and scripted Graph calls; inspect the admission store, captured HTTP, and row/file seam outputs. Gate evidence is separate from fixture verification.

## Pre-Dev gates (open)

- **GATE-1 — Output and byte limits:** Use `<MAX_INPUT_BYTES>` pending the Product Owner and result consumer's approval; the 5,000-row limit is fixed.
- **GATE-2 — SharePoint tenant and permissions:** Use the architecture's inert IDs and control location; administrator and architect prove the required operations and out-of-scope denial with the runtime identity before live work.
- **GATE-4 — Deployment and poller protection:** Operations proves readiness, configuration freshness/rotation and a single active poller through rollout and rollback, or proves a shared lease before overlap.

## References

- Parent — `_bmad-output/epic-ups-shipping-estimates/epic-ups-shipping-estimates.md`, Requirements.
- Architecture — `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`, Story seam contracts; Data schema and migrations; Component and state flows; Story handoff; Tracked pre-Dev gates.

## Notes

- High risk: an incorrect claim can skip or double-admit customer orders. Additionally test a deployment rollback with an admitted file still in `Processing` under GATE-4.