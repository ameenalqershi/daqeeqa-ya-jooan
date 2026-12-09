# BE-03 — Catalog, restaurants and meals

Trello: https://trello.com/c/FRMGPRKR. Base: 2e5df31 (BE-02 #14 and #15 merged after 28/28 checks each). BE-02's document-file lifecycle, enrollment qualification and independent review remain open. This increment implements only persistence-neutral domain rules from BE-03's explicit acceptance criteria, not its dependent administrative endpoints.

## Implemented
- Weekly local opening intervals, inclusive start/exclusive end, split overnight and week-boundary intervals, explicit full-day and empty schedules, rejection of invalid/overlapping intervals. No implicit timezone conversion; the caller supplies the local day/minute.
- Meal availability combines restaurant accepting orders, active menu/category, and meal availability. Selection validation rejects invalid or foreign groups/options, duplicate identifiers, unavailable options, mixed currencies and min/max violations. Required groups with insufficient available options make the meal unavailable. Prices remain existing integer minor-unit values; no amount conversion or rounding policy chosen.
- 25 new domain test cases: 16 opening-hours and 9 meal/option cases. Full local non-PostgreSQL suite 143/143, 0 failures.

## Boundaries
These internal rules are not a complete catalog service. No persistence migration, HTTP route, OpenAPI/Dart contract, application UI, or production data changes. Existing Figma C06–12/A09–15 need direct validation before endpoint/DTO design. The interval representation and distinct option IDs are proposed internal semantics, not approved UI or business decisions. ARC-07 currency rounding, basket scope, and preparation permissions remain pending. The next increments require application use cases, persistence, bounded pagination, image policy, admin permission review, audited changes, historical snapshots in the ordering module, integration tests and independent acceptance.
