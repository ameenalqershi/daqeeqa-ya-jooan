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

## Increment 2 — account directories and blocking
- Admin audience plus explicit subrole permissions are required for GET /api/v1/admin/staff, /customers and /couriers. Directories expose masked phone, no raw email/credential fields, bounded offset pagination and version tokens. Staff management is administrator-only; supervisors may read customer/courier directories.
- PATCH /api/v1/admin/accounts/{id}/status supports Active/Blocked with a mandatory strong If-Match version. Actor comes from the authenticated principal. Blocking/restoring revokes prior sessions across all audiences and invalidates unused OTP challenges, within the same transaction as account update and audit record.
- PostgreSQL transaction-level administration lock protects the last active administrator and serializes administrative authorization/count checks. Per-phone and per-user locks coordinate with OTP verification and session issue/refresh. Future role mutations must acquire the same administration lock.
- 67 local tests passed, Dart analyzer and three consumer probes passed. New dedicated PostgreSQL test verifies masking, permissions, blocked/restored credentials, audit persistence and concurrent administrator blocking. CI pending.
- Remaining: staff and courier provisioning, role modification, courier approval and document lifecycle, first administrator bootstrap, independent review. No production accounts or credentials created. Offset pagination is an interim bounded contract; no UI design change.

## Increment 3 — internal staff and courier provisioning
PR #7 merged at 93f483c after all 20 applicable checks succeeded. This follow-up adds internal provisioning and role-change services only; no public HTTP route or client contract is published yet.
- Administrator authorization is rechecked inside the existing administration transaction lock.
- New accounts have normalized unique phone numbers, validated names/email, hashed credentials and server-selected role memberships. No conversion of existing customer accounts. Courier accounts and profiles are Pending until a separate approval operation; generic account restoration rejects a non-approved courier.
- Role replacement uses a whitelist, optimistic concurrency, last-administrator protection, and atomic session/OTP invalidation with an audit event.
- Local tests cover the role whitelist and vehicle validation; PostgreSQL integration test covers permissions, duplicates, membership replacement, stale versions, pending courier and audit.
- Remaining: HTTP/OpenAPI/Dart exposure, first administrator provisioning, courier approval/document lifecycle, and independent review. The vehicle field is a bounded provisional value, not a confirmed Figma vehicle catalog. No production account was created.
