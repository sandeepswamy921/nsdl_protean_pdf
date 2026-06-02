/*
SQL_Patch_fn_TransactionQueryPfmKey.sql
Optional standalone — each BalanceFilter patch also creates this function.
Use SQL_Patch_TRANSACTION_QUERY_V4_Deploy_ALL.sql for deploy checklist.
*/
USE [NSDLProteanSG];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER FUNCTION dbo.fn_TransactionQueryPfmKey(@SchemeName nvarchar(500))
RETURNS nvarchar(300)
WITH RETURNS NULL ON NULL INPUT
AS
BEGIN
    DECLARE @s nvarchar(500) = UPPER(LTRIM(RTRIM(ISNULL(@SchemeName, N''))));
    IF @s = N'' RETURN N'';

    DECLARE @ac int = NULLIF(CHARINDEX(N' A/C ', @s), 0);
    IF @s LIKE N'NPS TRUST%' AND @ac > 0
        SET @s = LTRIM(SUBSTRING(@s, @ac + 5, 500));

    DECLARE @sch int = NULLIF(CHARINDEX(N' SCHEME ', @s), 0);
    IF @sch > 0
        SET @s = LEFT(@s, @sch - 1);

    RETURN NULLIF(LTRIM(RTRIM(@s)), N'');
END;
GO

PRINT 'dbo.fn_TransactionQueryPfmKey ready. Deploy SP patches 1–3 from SQL_Patch_TRANSACTION_QUERY_V4_Deploy_ALL.sql';
GO
