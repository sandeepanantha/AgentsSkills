-- RLS predicate + policy for every tenant table. Fail-closed: NULL/missing
-- SESSION_CONTEXT('TenantId') returns false. No login-based check.
-- Every record in every table must have a TenantId association AND an
-- IsDeleted flag (soft-delete). Soft-deleted rows are excluded by FILTER.
--
-- Prerequisite per tenant table (e.g. dbo.Orders):
--   ALTER TABLE dbo.Orders
--     ADD TenantId uniqueidentifier NOT NULL,
--         IsDeleted bit NOT NULL DEFAULT 0;
--
-- Predicate functions must be WITH SCHEMABINDING and return bit.

CREATE FUNCTION dbo.fn_TenantFilter(@TenantId uniqueidentifier, @IsDeleted bit)
RETURNS bit
WITH SCHEMABINDING
AS
BEGIN
    RETURN CASE
        WHEN SESSION_CONTEXT(N'TenantId') IS NULL THEN 0
        WHEN TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'TenantId')) <> @TenantId THEN 0
        WHEN @IsDeleted = 1 THEN 0
        ELSE 1
    END;
END
GO

CREATE FUNCTION dbo.fn_TenantBlock(@TenantId uniqueidentifier)
RETURNS bit
WITH SCHEMABINDING
AS
BEGIN
    RETURN CASE
        WHEN SESSION_CONTEXT(N'TenantId') IS NULL THEN 0
        WHEN TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'TenantId')) <> @TenantId THEN 0
        ELSE 1
    END;
END
GO

-- Apply per table (repeat for every tenant table):
CREATE SECURITY POLICY dbo.Policy_TenantFilter
    ADD FILTER (WHERE dbo.fn_TenantFilter(TenantId, IsDeleted)) ON dbo.Orders;
GO

CREATE SECURITY POLICY dbo.Policy_TenantBlock
    ADD BLOCK (WHERE dbo.fn_TenantBlock(TenantId)) ON dbo.Orders;
GO
