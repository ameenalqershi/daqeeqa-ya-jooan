# BE-02 — profile and staff authorization foundation (increment 1)

Trello: https://trello.com/c/HK9Qm547
Depends on merged BE-01 (347d82a). No application UI code changed.

## Profile contract
- GET /api/v1/me uses the authenticated session principal, never a caller-selected user ID. All three audiences can read their own profile; access requires an active account with the matching audience role.
- PATCH /api/v1/me currently permits customer sessions only, with an explicit name and nullable email. Phone, role, ID and account status are not writable. A strong If-Match ETag is mandatory; stale updates return 412, absent precondition 428. Profile version is an opaque string. Updates and audit entries are committed together.
- Staff identifier/credential changes require a separately verified workflow. No admin account management routes are exposed in this increment.
- The OpenAPI contract is additive, and the generated Dart transport supports authenticated GET/PATCH and If-Match without redirects.

## Staff authorization foundation
The admin audience alone grants no staff capability. Explicit administrator, supervisor and accountant subroles are proposed; permissions deny by default. Supervisors can read customers/couriers and manage couriers; accountants can read financial data but cannot approve settlement by default. Administrator receives enumerated capabilities. These are conservative initial policy decisions, subject to owner confirmation before exposing staff-management APIs. The last-administrator predicate and phone-masking utility are implemented but must still be connected to transactional admin operations and tested under concurrency.

## Evidence and outstanding work
Local non-PostgreSQL suite: 66/66 passing. HTTP ownership/authorization and precondition tests use test doubles. Dedicated PostgreSQL test checks profile ownership, optimistic concurrency and audit persistence in CI. Dart analysis and all three consumer probes passed; existing OpenAPI operations unchanged.
Remaining: staff/customer/courier admin APIs, provisioning and approval, verified credential changes, blocking plus session revocation, transactional last-administrator protection, masked admin responses and corresponding tests. Production SMS and complete BE-01 auth HTTP qualification remain separately tracked. Independent review required before completion.
