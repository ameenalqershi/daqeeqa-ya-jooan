-- Disposable CI database only. Roll back all synthetic test data.
BEGIN;
DO $$
DECLARE
    u uuid := gen_random_uuid();
    courier uuid := gen_random_uuid();
    addr uuid := gen_random_uuid();
    ord uuid := gen_random_uuid();
    tables_count integer;
BEGIN
    SELECT count(*) INTO tables_count FROM information_schema.tables
      WHERE table_schema IN ('identity','geography','catalog','ordering','delivery','finance','support','notifications','operations')
        AND table_type = 'BASE TABLE';
    IF tables_count <> 38 THEN RAISE EXCEPTION 'Expected 38 tables, got %', tables_count; END IF;
    INSERT INTO identity.users ("Id","Phone","Name","Status","CreatedAt") VALUES (u,'synthetic-phone','Synthetic','Test',now());
    BEGIN
        INSERT INTO identity.users ("Id","Phone","Name","Status","CreatedAt") VALUES (gen_random_uuid(),'synthetic-phone','Duplicate','Test',now());
        RAISE EXCEPTION 'Duplicate phone accepted';
    EXCEPTION WHEN unique_violation THEN NULL;
    END;
    INSERT INTO identity.courier_profiles ("Id","UserId","VehicleType","Status","CreatedAt") VALUES (courier,u,'Test','Test',now());
    INSERT INTO geography.addresses ("Id","UserId","Label","Street","Latitude","Longitude","CreatedAt") VALUES (addr,u,'Test','Test',12.8,45.0,now());
    BEGIN
        INSERT INTO geography.addresses ("Id","UserId","Label","Street","Latitude","Longitude","CreatedAt") VALUES (gen_random_uuid(),u,'Invalid','Test',91,45,now());
        RAISE EXCEPTION 'Invalid latitude accepted';
    EXCEPTION WHEN check_violation THEN NULL;
    END;
    BEGIN
        INSERT INTO geography.addresses ("Id","UserId","Label","Street","Latitude","Longitude","CreatedAt") VALUES (gen_random_uuid(),gen_random_uuid(),'Orphan','Test',12,45,now());
        RAISE EXCEPTION 'Orphan address accepted';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
    INSERT INTO ordering.orders ("Id","CustomerId","AddressId","Status","Currency","CreatedAt","AddressSnapshot","Latitude","Longitude")
      VALUES (ord,u,addr,'Test','YER',now(),'Test',12.8,45);
    INSERT INTO ordering.price_snapshots ("Id","OrderId","SubtotalMinor","DiscountMinor","DeliveryMinor","TotalMinor","Currency","CreatedAt")
      VALUES (gen_random_uuid(),ord,100,10,20,110,'YER',now());
    BEGIN
        UPDATE ordering.price_snapshots SET "TotalMinor" = 999 WHERE "OrderId" = ord;
        RAISE EXCEPTION 'Inconsistent total accepted';
    EXCEPTION WHEN check_violation THEN NULL;
    END;
    INSERT INTO finance.cash_entries ("Id","CourierId","OrderId","Kind","AmountMinor","Currency","Reference","CreatedAt")
      VALUES (gen_random_uuid(),courier,ord,'Test',110,'YER','synthetic-reference',now());
    BEGIN
        INSERT INTO finance.cash_entries ("Id","CourierId","OrderId","Kind","AmountMinor","Currency","Reference","CreatedAt")
          VALUES (gen_random_uuid(),courier,ord,'Test',110,'YER','synthetic-reference',now());
        RAISE EXCEPTION 'Duplicate cash reference accepted';
    EXCEPTION WHEN unique_violation THEN NULL;
    END;
    INSERT INTO operations.idempotency_records ("Id","ActorId","Operation","Key","RequestHash","CreatedAt","ExpiresAt")
      VALUES (gen_random_uuid(),u,'Test','synthetic-key','synthetic-hash',now(),now()+interval '1 hour');
    BEGIN
        INSERT INTO operations.idempotency_records ("Id","ActorId","Operation","Key","RequestHash","CreatedAt","ExpiresAt")
          VALUES (gen_random_uuid(),u,'Test','synthetic-key','synthetic-hash',now(),now()+interval '1 hour');
        RAISE EXCEPTION 'Duplicate idempotency scope accepted';
    EXCEPTION WHEN unique_violation THEN NULL;
    END;
    BEGIN
        DELETE FROM identity.users WHERE "Id" = u;
        RAISE EXCEPTION 'Referenced user deleted';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
END $$;
ROLLBACK;
SELECT '38 tables and relational constraints verified' AS result;
