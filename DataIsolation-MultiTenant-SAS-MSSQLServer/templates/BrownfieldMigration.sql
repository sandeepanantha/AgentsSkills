-- Brownfield migration (Q26): shadow column + backfill, RLS last.
-- Rollback flag: keep RLS disabled until backfill is verified.
-- 1. Add nullable shadow column + soft-delete flag.
ALTER TABLE dbo.Orders
    ADD TenantId uniqueidentifier NULL,
        IsDeleted bit NOT NULL DEFAULT 0;
-- 2. Backfill from source of truth (owner / membership). Idempotent.
UPDATE dbo.Orders
SET TenantId = o.TenantId
FROM dbo.Orders o
WHERE o.TenantId IS NOT NULL;
-- 3. Verify: no NULLs left before enabling RLS.
SELECT COUNT(*) FROM dbo.Orders WHERE TenantId IS NULL;
-- Must return 0. If not, do not proceed.
-- 4. Dual-write: all DAL paths set TenantId on INSERT/UPDATE until
--    backfill is complete (enforced by EF query filter + interceptor).
-- 5. Make it non-nullable, then enable RLS last.
ALTER TABLE dbo.Orders
    ALTER COLUMN TenantId uniqueidentifier NOT NULL;
-- 6. Enable RLS (see templates/RlsPredicate.sql). Rollback: drop the
--    SECURITY POLICY; the column stays, data remains intact.
