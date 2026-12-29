---
id: 3
type: story
title: "Timestamped results and SharePoint routing"
parent: "epic-ups-shipping-estimates"
covers: [REQ-08, REQ-10, REQ-11, REQ-12, REQ-14, REQ-20, REQ-24, REQ-29, REQ-30, REQ-32]
okrs: []
invariants: [INV-1, INV-2, INV-3]
context: ["_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md"]
after: [1, 2]
refined: true
hitl: false
risk: high
---

# Timestamped results and SharePoint routing

## Description

Own result publication and final routing. Use story 1's shared admission/run contract and ordered original rows or file-level failure signal; merge story 2's estimate outcomes by `(RunId, SourceRowOrdinal)`. Return a reconciled result/routing state or a pending condition to the poller so a restart cannot publish a second result for a run.

## Requirements

- **REQ-08 — Write ordered rows:** WHEN row processing finishes, ApiService shall write one result row per original source ordinal in source order, preserving original field values and duplicate rows.
- **REQ-32 — Fix CSV schema:** ApiService shall emit only these columns in order: `SalesId`, `CustAccount`, `DeliveryAddressStreet`, `DeliveryAddressCity`, `DeliveryAddressState`, `DeliveryAddressZipcode`, `DeliveryAddressCountry`, `ShipmentDate`, `ShipmentCost`, `DeliveryDate`, `Notes`.
- **REQ-08 — Encode successful results:** WHEN a complete estimate succeeds, ApiService shall write cost using `<SHIPMENT_COST_FORMAT>`, `DeliveryDate` as `yyyy-MM-dd`, and empty `Notes`.
- **REQ-14 — Encode failed rows:** WHEN a row fails, ApiService shall retain it with blank cost/date and a safe `Notes` value.
- **REQ-24 — Name result:** ApiService shall use `<sourceBase>_shipping_<yyyyMMddTHHmmssfffZ>_<runId>.csv` in `Results`, with the run-start UTC instant and a unique run ID.
- **REQ-08 — Enforce output cap:** IF the output exceeds `<MAX_OUTPUT_BYTES>`, THEN ApiService shall treat it as a confirmed pre-output file failure without uploading it.
- **REQ-08 — Recheck source:** Immediately before publication, ApiService shall verify the source's identity and post-claim eTag to detect file-level change conflicts.
- **REQ-08 — Persist publish intent:** Before sending bytes, ApiService shall persist `Publishing`, the intended result name/path, expected size and SHA-256 in the restricted run manifest.
- **REQ-08 — Publish create-only:** ApiService shall create the result via `POST /drives/{drive-id}/items/{results-id}:/{filename}:/createUploadSession` with `item.@microsoft.graph.conflictBehavior=fail`, uploading through the returned `uploadUrl` without a Graph bearer token.
- **REQ-08 — Reconcile upload:** IF publication returns a conflict or the outcome is ambiguous, THEN ApiService shall adopt an existing result only when its path and content match the manifest, never overwrite it.
- **REQ-20 — Hold unknown commit:** IF commit cannot be confirmed or ruled out, THEN ApiService shall keep the run pending and alert without re-uploading, quarantining, or starting a replacement.
- **REQ-10 — Confirm before archive:** Before archiving the source, ApiService shall persist `ResultWritten` and the result item ID only once result commit is confirmed.
- **REQ-29 — Route success:** WHEN output is confirmed, ApiService shall move the source to `Processed` using same-drive `PATCH` with `If-Match` and `parentReference.id`, even if the CSV contains row failures.
- **REQ-12 — Recover archive only:** IF routing fails or is interrupted after confirmed publication, THEN ApiService shall retain the result and report pending archive, retrying only source routing after reconciling current item state.
- **REQ-11 — Route terminal output failure:** IF a terminal result-write failure is confirmed and no output committed, THEN ApiService shall route the source to `Failed`, not `Processed`.
- **REQ-30 — Route terminal file failures:** IF a terminal file failure prevents result creation, THEN ApiService shall route the source to `Failed` using the same conditional move protocol.
- **REQ-30 — Hold failed quarantine:** IF the move to `Failed` cannot be confirmed or is blocked, THEN ApiService shall keep `FailureRouting` pending and alert.
- **REQ-20 — Replay interrupted run:** IF an interrupted run is confirmed to have no output, THEN ApiService shall supersede it, link a new run ID to the existing admission, and replay from row one without a row checkpoint.
- **REQ-20 — Requeue intentionally:** WHEN an operator intentionally requeues a source, ApiService shall treat it as a new admission subject to the UTC-day gate, producing a distinct run and result when admitted.

## Invariants & Boundaries

- `INV-1` — Order traceability; `INV-2` — Secret handling; `INV-3` — No false estimates.
- Use the architecture's schema-version-1 manifest and state vocabulary (`Reserved`, `Processing`, `Publishing`, `ResultWritten`, `SourceRouted`, `FailureRouting`, `Failed`, `Superseded`). Confirm terminal routing before recording `SourceRouted` or `Failed`. Reconcile `409`, `412` or a lost move response against current item state before resending; never overwrite another file.
- All five folders share one drive. Do not persist or log upload/preauthenticated URLs, credentials, or row contents in the control records. SHA-256 is a byte fingerprint for reconciliation, not deduplication. The 11-column CSV is the only external deliverable; no public HTTP contract or extra persistence service.

## Verification

| Case | Input / condition | Expected observable output |
| --- | --- | --- |
| Golden CSV | Mixed valid and invalid outcomes; duplicate rows; equal run-start timestamps on different admitted runs | Exact header and field order; distinct original rows; blank issue or estimate fields as specified; unique filenames and no extra columns. |
| Source and output limits | Source changes after read; output exceeds `<MAX_OUTPUT_BYTES>`; confirmed terminal upload failure | No successful publication for the failed run; `Failed` only when conditional move is confirmed; pending and alert if blocked; never `Processed`. |
| Lost upload response | Existing result matches manifest; different bytes; unknown commit | Match is adopted with one result and no upload replay; different content is not overwritten; unknown commit stays pending with no routing or replacement. |
| Replay versus routing | Restart with confirmed absent output, committed output with archive failure, or lost move response | Absent output supersedes old run and replays from row one under a new ID using the same admission; committed output is retained with only routing retried; lost move reconciles item state first. |
| Intentional requeue | Requeue on same UTC day after admission, then on an eligible UTC day | No second admission on the first day; full replay and a distinct result when admitted. |

Verify: Run the seeded batch through ingestion, scripted UPS, and a Graph stub; compare result bytes and manifest/routing history across injected failures and restarts.

## Pre-Dev gates (open)

- **GATE-1 — Output and byte limits:** Parameterize tests with `<SHIPMENT_COST_FORMAT>` (numeric only or `amount currency`) and `<MAX_OUTPUT_BYTES>` until the result consumer and Product Owner approve a sample and byte ceilings. Date format is settled.
- **GATE-2 — SharePoint tenant and permissions:** Use inert Graph settings; prove create-only upload, same-drive conditional routing, durable control operations, and conflict/retention/checkout behavior before live work.
- **GATE-4 — Deployment and poller protection:** Operations proves non-overlap or a shared lease, including while runs await routing, plus runtime identity, readiness, and store/network access.

## References

- Parent — `_bmad-output/epic-ups-shipping-estimates/epic-ups-shipping-estimates.md`, Requirements.
- Architecture — `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`, Story seam contracts; Data schema and migrations; Poll and file state; Story handoff; Tracked pre-Dev gates.

## Notes

- High risk: false archive or duplicate publication obscures customer order processing. Additionally verify blocked quarantine under tenant retention or checkout restrictions in GATE-2.