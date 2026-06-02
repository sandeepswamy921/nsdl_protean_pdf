USE [NSDLProteanSG]
GO
SET ANSI_NULLS ON;
GO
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
    IF @sch > 0 SET @s = LEFT(@s, @sch - 1);
    RETURN NULLIF(LTRIM(RTRIM(@s)), N'');
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERY]    Script Date: 26-05-2026 23:53:31 ******/
/* BalanceFilter (fast) + DedupeZeroDup:
   Same as BalanceFilter, then: if two Opening (or two Closing) rows share the same PRAN, TableSeq,
   calendar date, and scheme name set (Scheme/Scheme1/Scheme2), omit the row whose Units/Amount/NAV
   (all three slots) and DeductionUnits are all zero when another row in that group has non-zero data.
   Single all-zero balance rows are kept (no duplicate). */
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

ALTER   PROCEDURE [dbo].[SP_TRANSACTION_QUERY]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH EligiblePran AS (
        SELECT DISTINCT gsi.PRAN
        FROM dbo.State_GlobalSortIndex AS gsi WITH (NOLOCK)
        WHERE gsi.ImportId = @ImportId
          AND gsi.TierNo = 1
          AND gsi.Category = N'SUBSCRIBER'
          AND (
                (@StartRow IS NOT NULL AND @EndRow IS NOT NULL AND gsi.RowNo BETWEEN @StartRow AND @EndRow)
             OR (@StartRow IS NULL AND @Pran IS NOT NULL AND gsi.PRAN = @Pran)
             OR (@StartRow IS NULL AND @Pran IS NULL AND @StartPran IS NOT NULL AND @EndPran IS NOT NULL
                 AND gsi.PRAN BETWEEN @StartPran AND @EndPran)
             OR (@StartRow IS NULL AND @Pran IS NULL AND @StartPran IS NULL AND @EndPran IS NULL)
          )
    ),
    BaseRows AS (
        SELECT
            1 AS SourceOrder,
            CAST(NULL AS varchar(10)) AS S,
            u.PRAN AS Id,
            u.FROM_DATE AS OBDate,
            N'Opening Balance (Units till date)' AS OBHeading,
            u.SCHEME_NAME_1 AS Scheme,
            CAST(NULL AS decimal(18, 4)) AS Amount,
            CAST(NULL AS decimal(18, 4)) AS NAV,
            u.SCHEME_UNITS_1 AS Units,
            u.SCHEME_NAME_2 AS Scheme1,
            CAST(NULL AS decimal(18, 4)) AS Amount1,
            CAST(NULL AS decimal(18, 4)) AS NAV1,
            u.SCHEME_UNITS_2 AS Units1,
            u.SCHEME_NAME_3 AS Scheme2,
            CAST(NULL AS decimal(18, 4)) AS Amount2,
            CAST(NULL AS decimal(18, 4)) AS NAV2,
            u.SCHEME_UNITS_3 AS Units2,
            CAST(NULL AS decimal(18, 4)) AS DeductionUnits,
            TRY_CAST(u.NUMBER_OF_SCHEMES AS int) AS NumberOfSchemes,
            u.Id AS SrcRowId
        FROM dbo.UNIT_OPEN_BAL AS u WITH (NOLOCK)
        INNER JOIN EligiblePran AS e ON e.PRAN = u.PRAN
        WHERE u.ImportId = @ImportId
          AND u.TIER_TYPE = N'T1'

        UNION ALL

        SELECT
            2,
            CAST(NULL AS varchar(10)),
            TRY_CAST(t.PRAN AS bigint),
            t.TRANS_DATE,
            t.PARTICULARS,
            t.SCHEME_NAME_1,
            t.SCHEME_AMOUNT_1,
            t.SCHEME_NAV_1,
            t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2,
            t.SCHEME_AMOUNT_2,
            t.SCHEME_NAV_2,
            t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3,
            t.SCHEME_AMOUNT_3,
            t.SCHEME_NAV_3,
            t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS,
            TRY_CAST(t.NUMBER_OF_SCHEMES AS int),
            t.Id AS SrcRowId
        FROM dbo.TXN_DTLS_PART AS t WITH (NOLOCK)
        INNER JOIN EligiblePran AS e ON e.PRAN = TRY_CAST(t.PRAN AS bigint)
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'

        UNION ALL

        SELECT
            3,
            CAST(NULL AS varchar(10)),
            s.PRAN,
            s.STATEMENT_DATE,
            N'Closing Balance',
            s.SCHEME_NAME_1,
            s.SCHEME_AMOUNT_1,
            CAST(NULL AS decimal(18, 4)),
            s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2,
            s.SCHEME_AMOUNT_2,
            CAST(NULL AS decimal(18, 4)),
            s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3,
            s.SCHEME_AMOUNT_3,
            CAST(NULL AS decimal(18, 4)),
            s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(18, 4)),
            CAST(NULL AS int),
            s.Id AS SrcRowId
        FROM dbo.TOTAL_TXN_DTLS_PART2 AS s WITH (NOLOCK)
        INNER JOIN EligiblePran AS e ON e.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TIER_TYPE = N'T1'
    ),
    WithActive AS (
        SELECT
            b.*,
            CASE
                WHEN b.Units2 IS NOT NULL OR b.Amount2 IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme2)), N'')
                WHEN b.Units1 IS NOT NULL OR b.Amount1 IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme1)), N'')
                WHEN b.Units IS NOT NULL OR b.Amount IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme)), N'')
                WHEN NULLIF(LTRIM(RTRIM(b.Scheme2)), N'') IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme2)), N'')
                WHEN NULLIF(LTRIM(RTRIM(b.Scheme1)), N'') IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme1)), N'')
                WHEN NULLIF(LTRIM(RTRIM(b.Scheme)), N'') IS NOT NULL
                    THEN NULLIF(LTRIM(RTRIM(b.Scheme)), N'')
                ELSE NULL
            END AS ActiveSchemeName
        FROM BaseRows AS b
    ),
    WithSuffix AS (
        SELECT
            w.*,
            CASE
                WHEN w.OBHeading LIKE N'%Opening Balance%'
                  OR w.OBHeading LIKE N'%Closing Balance%'
                    THEN CASE
                        WHEN (NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%STATE%')
                         AND NOT (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%')
                            THEN 2
                        WHEN (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%')
                            THEN 1
                        WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                        WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                        ELSE 3
                    END
                WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                ELSE 3
            END AS GovSuffix
        FROM WithActive AS w
    ),
    WithSchemeSt AS (
        SELECT
            s.*,
            CASE
                WHEN s.GovSuffix = 1 THEN
                    (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme)), N'') IS NOT NULL AND s.Scheme LIKE N'%CENTRAL%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme1)), N'') IS NOT NULL AND s.Scheme1 LIKE N'%CENTRAL%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme2)), N'') IS NOT NULL AND s.Scheme2 LIKE N'%CENTRAL%' THEN 1 ELSE 0 END)
                WHEN s.GovSuffix = 2 THEN
                    (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme)), N'') IS NOT NULL AND s.Scheme LIKE N'%STATE%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme1)), N'') IS NOT NULL AND s.Scheme1 LIKE N'%STATE%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme2)), N'') IS NOT NULL AND s.Scheme2 LIKE N'%STATE%' THEN 1 ELSE 0 END)
                ELSE
                    (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme)), N'') IS NOT NULL
                           AND s.Scheme NOT LIKE N'%CENTRAL%' AND s.Scheme NOT LIKE N'%STATE%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme1)), N'') IS NOT NULL
                           AND s.Scheme1 NOT LIKE N'%CENTRAL%' AND s.Scheme1 NOT LIKE N'%STATE%' THEN 1 ELSE 0 END)
                  + (CASE WHEN NULLIF(LTRIM(RTRIM(s.Scheme2)), N'') IS NOT NULL
                           AND s.Scheme2 NOT LIKE N'%CENTRAL%' AND s.Scheme2 NOT LIKE N'%STATE%' THEN 1 ELSE 0 END)
            END AS RowSchemeCount
        FROM WithSuffix AS s
    ),
    WithPfmKey AS (
        SELECT
            s.*,
            UPPER(LTRIM(RTRIM(COALESCE(
                CASE WHEN s.SourceOrder IN (1, 3)
                    THEN NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme)), N'')), N'') END,
                CASE WHEN s.SourceOrder IN (1, 3)
                    THEN NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme1)), N'')), N'') END,
                CASE WHEN s.SourceOrder IN (1, 3)
                    THEN NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme2)), N'')), N'') END,
                NULLIF(dbo.fn_TransactionQueryPfmKey(
                    CASE WHEN s.Units IS NOT NULL OR s.Amount IS NOT NULL OR s.NAV IS NOT NULL
                        THEN NULLIF(LTRIM(RTRIM(s.Scheme)), N'') END), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(
                    CASE WHEN s.Units1 IS NOT NULL OR s.Amount1 IS NOT NULL OR s.NAV1 IS NOT NULL
                        THEN NULLIF(LTRIM(RTRIM(s.Scheme1)), N'') END), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(
                    CASE WHEN s.Units2 IS NOT NULL OR s.Amount2 IS NOT NULL OR s.NAV2 IS NOT NULL
                        THEN NULLIF(LTRIM(RTRIM(s.Scheme2)), N'') END), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(s.ActiveSchemeName), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme)), N'')), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme1)), N'')), N''),
                NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(s.Scheme2)), N'')), N'')
            )))) AS PfmKey
        FROM WithSchemeSt AS s
    ),
    WithTableGroup AS (
        SELECT
            p.*,
            CASE
                WHEN p.GovSuffix = 1 THEN N'~GOV~CENTRAL~'
                WHEN p.GovSuffix = 2 THEN N'~GOV~STATE~'
                ELSE p.PfmKey
            END AS TableGroupKey
        FROM WithPfmKey AS p
    ),
    TableKeysExploded AS (
        SELECT
            w.Id,
            w.SrcRowId,
            w.SourceOrder,
            w.OBDate,
            w.GovSuffix,
            w.Units,
            w.Units1,
            w.Units2,
            tg.TableGroupKey
        FROM WithTableGroup AS w
        CROSS APPLY (
            SELECT DISTINCT x.TableGroupKey
            FROM (
                SELECT
                    CASE
                        WHEN w.GovSuffix = 1 THEN N'~GOV~CENTRAL~'
                        WHEN w.GovSuffix = 2 THEN N'~GOV~STATE~'
                        ELSE NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(w.Scheme)), N'')), N'')
                    END AS TableGroupKey
                UNION ALL
                SELECT
                    CASE
                        WHEN w.GovSuffix IN (1, 2) THEN NULL
                        ELSE NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(w.Scheme1)), N'')), N'')
                    END
                UNION ALL
                SELECT
                    CASE
                        WHEN w.GovSuffix IN (1, 2) THEN NULL
                        ELSE NULLIF(dbo.fn_TransactionQueryPfmKey(NULLIF(LTRIM(RTRIM(w.Scheme2)), N'')), N'')
                    END
            ) AS x
            WHERE x.TableGroupKey IS NOT NULL
              AND x.TableGroupKey <> N''
        ) AS tg
    ),
    PfmTableMap AS (
        SELECT
            k.Id,
            k.TableGroupKey,
            DENSE_RANK() OVER (
                PARTITION BY k.Id
                ORDER BY
                    MIN(CASE WHEN k.SourceOrder = 1 THEN 0 ELSE 1 END),
                    MAX(CASE
                        WHEN k.SourceOrder = 1
                        THEN ABS(ISNULL(k.Units, 0)) + ABS(ISNULL(k.Units1, 0)) + ABS(ISNULL(k.Units2, 0))
                        ELSE 0
                    END) DESC,
                    MIN(k.SrcRowId),
                    CASE MIN(k.GovSuffix) WHEN 1 THEN 0 WHEN 3 THEN 1 WHEN 2 THEN 2 ELSE 1 END,
                    MIN(k.SourceOrder)
            ) AS TableSeq
        FROM TableKeysExploded AS k
        GROUP BY k.Id, k.TableGroupKey
    ),
    WithTableSeq AS (
        SELECT
            p.*,
            CASE
                WHEN p.SourceOrder = 3
                    THEN COALESCE(m.TableSeq, mLast.MaxTableSeq, CAST(1 AS int))
                ELSE COALESCE(m.TableSeq, CAST(1 AS int))
            END AS TableSeq
        FROM WithTableGroup AS p
        LEFT JOIN PfmTableMap AS m
            ON m.Id = p.Id
           AND m.TableGroupKey = p.TableGroupKey
        LEFT JOIN (
            SELECT Id, MAX(TableSeq) AS MaxTableSeq
            FROM PfmTableMap
            GROUP BY Id
        ) AS mLast
            ON mLast.Id = p.Id
    ),
    WithTableTotals AS (
        SELECT
            t.*,
            MAX(t.TableSeq) OVER (PARTITION BY t.Id) AS TotalTables
        FROM WithTableSeq AS t
    ),
    FilteredBalance AS (
        SELECT w.*
        FROM WithTableTotals AS w
        WHERE
            w.TotalTables <= 1
            OR (w.TableSeq = 1 AND w.SourceOrder <> 3)
            OR (w.TableSeq = w.TotalTables AND w.TotalTables > 1 AND w.SourceOrder <> 1)
            OR (w.TableSeq > 1 AND w.TableSeq < w.TotalTables AND w.SourceOrder = 2)
    ),
    DedupePrep AS (
        SELECT
            w.*,
            CAST(w.OBDate AS date) AS OBDateOnly,
            ISNULL(NULLIF(LTRIM(RTRIM(w.Scheme)), N''), N'') AS SchemeKey,
            ISNULL(NULLIF(LTRIM(RTRIM(w.Scheme1)), N''), N'') AS SchemeKey1,
            ISNULL(NULLIF(LTRIM(RTRIM(w.Scheme2)), N''), N'') AS SchemeKey2,
            ABS(ISNULL(w.Units, 0)) + ABS(ISNULL(w.Units1, 0)) + ABS(ISNULL(w.Units2, 0))
                + ABS(ISNULL(w.Amount, 0)) + ABS(ISNULL(w.Amount1, 0)) + ABS(ISNULL(w.Amount2, 0))
                + ABS(ISNULL(w.NAV, 0)) + ABS(ISNULL(w.NAV1, 0)) + ABS(ISNULL(w.NAV2, 0))
                + ABS(ISNULL(w.DeductionUnits, 0)) AS RowMagnitude
        FROM FilteredBalance AS w
    ),
    DedupeMarks AS (
        SELECT
            d.*,
            COUNT(*) OVER (
                PARTITION BY d.Id, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS DupCount,
            MAX(CASE WHEN d.RowMagnitude > 0 THEN 1 ELSE 0 END) OVER (
                PARTITION BY d.Id, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS HasNonZeroTwin
        FROM DedupePrep AS d
    )
    SELECT
        CAST(w.TableSeq AS decimal(10, 0)) AS S,
        w.Id,
        w.OBDate,
        w.OBHeading,
        w.Scheme,
        w.Amount,
        w.NAV,
        w.Units,
        w.Scheme1,
        w.Amount1,
        w.NAV1,
        w.Units1,
        w.Scheme2,
        w.Amount2,
        w.NAV2,
        w.Units2,
        CAST(NULL AS varchar(50)) AS Scheme3,
        CAST(NULL AS decimal(18, 4)) AS Amount3,
        CAST(NULL AS decimal(18, 4)) AS NAV3,
        CAST(NULL AS decimal(18, 4)) AS Units3,
        w.DeductionUnits,
        CAST(N'T1' AS varchar(10)) AS T,
        CAST(CAST(w.Id AS varchar(20)) + N'T1' + CAST(w.TableSeq AS varchar(10)) AS varchar(40)) AS TId,
        CAST(CASE WHEN w.RowSchemeCount > 0 THEN w.RowSchemeCount ELSE 1 END AS int) AS ST,
        w.Id AS PRAN,
        CAST(N'T1' AS varchar(10)) AS DATA_TIER
    FROM DedupeMarks AS w
    WHERE
        NOT (
            w.SourceOrder IN (1, 3)
            AND w.RowMagnitude = 0
            AND w.DupCount > 1
            AND w.HasNonZeroTwin = 1
        )
    ORDER BY
        w.Id,
        w.TableSeq,
        w.SourceOrder,
        w.OBDate;
END;
