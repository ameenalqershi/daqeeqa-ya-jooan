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

## Increment 3 — provisioning and protected courier identity
PR #7 merged as 93f483c; follow-up started on 114add8, after FND-07. The original attached Figma canvas was reopened and text extracted from its binary: A20 contains name, phone, vehicle and identity number, not a password; A32 lists administrator, order supervisor, accountant and customer support. D20 includes documents; D22 and C26 include preferences. The courier creation API accepts exactly the four A20 data fields. Support is an explicit subrole with no implicit administrative permissions pending the support module.

- POST /api/v1/admin/staff: explicit administrator only, creates staff credentials using existing PBKDF2 protector, unique phone and case-insensitive admin email. No raw password persisted or returned.
- POST /api/v1/admin/couriers: explicit administrator only, creates a Pending user/profile without a password. Identity number protected using AES-256-GCM with random nonce, owner ID authenticated as associated data and separate deployment-managed Identity:DocumentEncryptionKey (base64 32 bytes). No default key; 503 if unavailable. Masked suffix only retained alongside ciphertext. The initial input validation of 4–32 ASCII alphanumeric characters is provisional, pending actual document-format requirements. No identity number or ciphertext returned in directories.
- PATCH /api/v1/admin/staff/{id}/role: replaces the explicit subrole, protects the last active administrator with the same transaction lock as blocking, advances row version, invalidates old sessions and unused OTPs and audits the action.
- Generic account restore cannot activate a courier whose profile has not been approved. Secure courier password enrollment and approval/document review are not implemented yet. Do not create production users or approve a pending courier manually. The password enrollment/delivery workflow and first administrator bootstrap remain open, as do independent review and document access/retention/key rotation policy.
- Migration CourierIdentityMetadata adds two nullable fields without modifying existing migrations. Local 76/76 non-PostgreSQL tests, Dart analysis and three consumer probes, compatibility 6/6, immutable migrations 12/12. Real PostgreSQL provisioning integration added; CI pending.

PR #8 contained an overlapping internal-only draft from the preceding interrupted turn. Its additional boundary cases (case/null roles, vehicle validation, duplicate phones, permissions after role replacement, stale versions and audit counts) have been incorporated into the follow-up PR #10. Local non-PostgreSQL tests now 84/84. PR #8 must not be merged independently; retain its history for reference.
