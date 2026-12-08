-- Autocommit statements deliberately use different transactions.
-- A stale PostgreSQL xmin must not match after another update.
INSERT INTO identity.users ("Id","Phone","Name","Status","CreatedAt")
VALUES (gen_random_uuid(),'synthetic-concurrency','Synthetic','Initial',now())
RETURNING "Id" AS user_id, xmin::text AS old_version \gset
UPDATE identity.users SET "Status" = 'FirstWriter' WHERE "Id" = :'user_id'::uuid;
WITH stale AS (
    UPDATE identity.users SET "Status" = 'StaleWriter'
    WHERE "Id" = :'user_id'::uuid AND xmin = :'old_version'::xid
    RETURNING 1
)
SELECT count(*) = 0 AS stale_rejected FROM stale \gset
\if :stale_rejected
    \echo stale version rejected
\else
    SELECT 1 / 0;
\endif
DELETE FROM identity.users WHERE "Id" = :'user_id'::uuid;
