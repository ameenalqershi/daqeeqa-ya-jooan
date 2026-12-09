# BE-02 — Shared account credential boundary

A customer profile update uses the shared user record. For a user with an admin or courier membership (or a staff credential), changing its email through the customer-profile endpoint could also change a staff sign-in identifier. Preserve the existing profile API and reject that email change with the existing Forbidden outcome. Updating the display name with the unchanged email remains permitted. Customer-only profiles retain their existing behavior.

Profile mutations now hold the existing user-level transaction lock, recheck active status and role membership, enforce the supplied row version, and commit the audit record atomically. No schema, API or UI change. Dedicated PostgreSQL tests cover shared customer/admin and customer/courier membership, forbidden email change, allowed name update, and audit persistence. The tests compile; execution requires the existing disposable PostgreSQL CI job. No real accounts or credentials were used.

The remaining full courier enrollment integration qualification, actual document storage/replacement and independent review are outside this change.
