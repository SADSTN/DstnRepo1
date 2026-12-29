---
id: 2
type: story
title: "UPS estimates, retries, and daily cache"
parent: "epic-ups-shipping-estimates"
covers: [REQ-06, REQ-07, REQ-09, REQ-18, REQ-19, REQ-21]
okrs: []
invariants: [INV-1, INV-2, INV-3]
context: ["_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md"]
after: [1]
refined: true
hitl: false
risk: high
---

# UPS estimates, retries, and daily cache

## Description

Consume eligible rows and the batch configuration snapshot from story 1. Own the OAuth, Rating, Time in Transit, and cache contracts. Return a complete cost (amount and currency) plus delivery date, or a safe row issue, to story 3 keyed by `(RunId, SourceRowOrdinal)`. Do not format `ShipmentCost` in this seam.

## Requirements

- **REQ-09 — Load UPS integration settings:** ApiService shall resolve the architecture's `Shipping--UPS--*` settings through Key Vault, without using placeholders for live requests.
- **REQ-06 — Request OAuth token:** ApiService shall call `POST /security/v1/oauth/token` using HTTP Basic client authentication and form `grant_type=client_credentials` under the public fixture baseline; `x-merchant-id` is optional in that baseline.
- **REQ-06 — Validate token:** ApiService shall accept a nonempty `access_token`, bearer `token_type`, and positive `expires_in` parsed from seconds (string in the baseline).
- **REQ-06 — Reuse token:** ApiService shall keep tokens in memory per environment and credential revision, renewing before expiry through one in-flight new-token request, not a refresh token.
- **REQ-06 — Obtain rating:** ApiService shall use the bearer-authenticated Rating contract (public fixture `POST /api/rating/v2409/Rate`) with `RateRequest.Shipment` containing the configured shipper/account, origin, destination, service, and package.
- **REQ-06 — Validate rating:** ApiService shall validate `RateResponse.Response.ResponseStatus` and read `MonetaryValue` plus `CurrencyCode` from the matching `RatedShipment[]` service's `TotalCharges` or `NegotiatedRateCharges.TotalCharge` according to the approved rate mode, with no silent fallback to published rates.
- **REQ-06 — Obtain transit:** ApiService shall use the bearer-authenticated Time in Transit contract (public fixture `POST /api/shipments/v1/transittimes`) with `transId`, `transactionSrc`, origin/destination country, state, city and postal fields, `shipDate` in `yyyy-MM-dd`, and applicable weight, units, package count, billing and customs inputs.
- **REQ-06 — Validate matching transit:** ApiService shall match `emsResponse.services[].serviceLevel` using the approved Rating-to-Transit service map and parse its `deliveryDate` as `DateOnly`.
- **REQ-07 — Reject invalid or partial estimates:** IF rating or transit fails, yields an invalid response or address pick list, or does not yield cost and date for the same service, THEN ApiService shall return a safe issue for the affected row without a successful estimate or guessed address.
- **REQ-07 — Fail authentication safely:** IF a quote receives a repeated `401` after its permitted replay or a `403`, THEN ApiService shall record a safe integration failure rather than treating it as a quote success.
- **REQ-21 — Bound retries:** ApiService shall use one retry owner per Graph or UPS HTTP operation, with `Shipping:Retry:MaxAttempts=3` total attempts, `Shipping:Retry:BaseDelay=00:00:01`, and `Shipping:Retry:MaxDelay=00:00:30` by default, exponential backoff with jitter, and validated App Configuration overrides.
- **REQ-21 — Restrict retries:** ApiService shall retry transport errors, timeouts, `408`, `429`, and selected transient `5xx` only where safe, never shutdown cancellation or ordinary validation/permission errors.
- **REQ-21 — Honor throttling:** WHEN Graph or UPS supplies a valid `Retry-After`, ApiService shall honor it or defer/fail if it exceeds the operation budget, rather than retrying early.
- **REQ-21 — Bound auth replay:** WHEN a quote receives its first `401`, ApiService shall allow at most one refresh-and-replay within that quote operation's existing attempt budget.
- **REQ-21 — Limit concurrency:** ApiService shall start MVP with one in-flight UPS quote operation.
- **REQ-18 — Key complete estimates:** ApiService shall reuse a complete successful estimate only on an exact match of the versioned canonical key: normalized destination, shipment date, UPS environment/account, origin, service, package type/count/weight/dimensions/units and all other effective quote inputs including rate mode and applicable residential/customs inputs.
- **REQ-18 — Preserve row identity:** WHEN a cache hit occurs, ApiService shall reuse only the estimate; `SalesId` and `CustAccount` are excluded from the key unless they affect the provider request.
- **REQ-19 — Expire successes:** ApiService shall store only complete successful estimates in bounded per-process `IMemoryCache` with absolute expiry no later than 24 hours after success (`Shipping:Cache:Ttl=24:00:00` by default).

## Invariants & Boundaries

- `INV-1` — Order traceability; `INV-2` — Secret handling; `INV-3` — No false estimates.
- Use factory-managed typed clients scoped to each batch; replace, do not stack, the inherited standard resilience handler. Retry UPS quote POSTs only once confirmed side-effect-free; Graph mutation recovery belongs to the calling lifecycle seam, not transparent retries. Do not log credentials, tokens, provider bodies, PII, or secret-bearing URLs.
- The public wire contract and fixture service mapping are provisional. Confirm account-approved paths/versions, chosen rate mode, service mapping, and whether the approved Rating option incorporates shipment date if pricing is date-sensitive. Cache restart persistence, purchase/booking calls, and production throttle provocation are out of scope.

## Verification

| Case | Input / condition | Expected observable output |
| --- | --- | --- |
| OAuth and two quote calls | Sanitized US and Canadian requests, token expiry or credential revision, matching service | Expected wire fields, isolated token cache with one refresh in flight, amount/currency and date for the same service, row identity intact. |
| Invalid provider outcome | Mismatched service, pick list, missing/invalid cost or date, no approved negotiated price | Safe row issue, no guessed address or published-rate fallback, nothing cached. |
| Retry policy | Script `429` with/without valid hint, over-budget hint, transient timeout/`5xx`, permanent validation error, `401` then `401` or `403`, and cancellation | At most three attempts by default with no hidden retries; honors valid waits, otherwise uses configured local backoff when safe; at most one auth replay and no success after repeated auth failure. |
| Cache | Fake clock; duplicate rows; change each quote-affecting input in turn; inject failure, advance to expiry, restart | Fresh full-key success reuses estimate but keeps separate rows; changed input/failure/expiry causes miss; cold restart cache is acceptable. |

Verify: Run sanitized fixtures through the typed-client and cache seam with a fake clock, capturing request count, headers, and row outcomes without logging secrets.

## Pre-Dev gates (open)

- **GATE-3 — UPS sandbox contract:** Account owner and architect confirm approved versions, mappings, quota windows, throttle header names/semantics/units, safe-to-retry errors, same-day behavior, and invalid/ambiguous responses. A fixture result is not sandbox evidence.
- **GATE-4 — Deployment and poller protection:** Operations verifies approved store/network access, managed identity and rotation, and configuration freshness for runtime clients.

## References

- Parent — `_bmad-output/epic-ups-shipping-estimates/epic-ups-shipping-estimates.md`, Requirements.
- Architecture — `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`, Internal normalized contracts; UPS OAuth, Rating, and Time in Transit; HTTP client and retry composition; Cache and identity; Story handoff; Tracked pre-Dev gates.

## Notes

- High risk: a mismatched service or rate mode produces a false estimate. As an additional gate check, compare the selected sandbox service and price with the account owner's approved fixture for a negotiated-rate case.