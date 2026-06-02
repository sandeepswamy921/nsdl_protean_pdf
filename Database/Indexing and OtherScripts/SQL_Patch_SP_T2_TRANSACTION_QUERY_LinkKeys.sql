/*
  SP_TRANSACTION_QUERYT2* — aligned with T1 SP_TRANSACTION_QUERY_SCHEME balance-filter / PfmKey split.

  Same core chain as T1 Scheme: WithActive → GovSuffix → PfmKey → TableGroupKey → PfmTableMap
  → BalanceFilter → DedupeZeroDup. T2 keeps EnrichedData / NId / SId / RowNo batch window.

  Output: S = TableSeq (decimal); TId = PRAN + T_STR + TableSeq (e.g. …T11, …T22) for crSGSS links.
  Table partition: PRAN + T (tier int 1/2), not Id alone.

  Deploy all three ALTER blocks, then rebuild app (Tier2CrystalReportLinkHarmonizer).
*/

USE [NSDLProteanSG];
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

/* ===================== SUBSCRIBER ===================== */
ALTER PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT
            1 AS SourceOrder,
            u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE,
            'Opening Balance(Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_1,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_1,
            u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_2,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_2,
            u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_3,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_3,
            u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22, 2)) AS WITHDRAWAL_DEDUCTION_UNITS,
            u.ImportId,
            u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)

        UNION ALL

        SELECT
            2,
            t.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))),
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
            t.ImportId,
            t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

        UNION ALL

        SELECT
            3,
            s.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))),
            s.STATEMENT_DATE,
            'Closing Balance',
            s.SCHEME_NAME_1,
            s.SCHEME_AMOUNT_1,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2,
            s.SCHEME_AMOUNT_2,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3,
            s.SCHEME_AMOUNT_3,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22, 2)),
            s.ImportId,
            s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT
            b.*,
            u.[Subscriber Correspondence PIN Code] AS PIN,
            gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = b.ImportId
           AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = b.ImportId
           AND gsi.PRAN = b.PRAN
           AND gsi.Category = N'SUBSCRIBER'
    ),
    NumberedData AS (
        SELECT
            ROW_NUMBER() OVER (
                ORDER BY
                    PRAN,
                    TRANS_DATE,
                    CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END,
                    SourceOrder,
                    Id
            ) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId,
            Id AS SrcRowId,
            PRAN AS Id,
            PRAN AS PRAN,
            CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
            DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate,
            PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme,
            SCHEME_AMOUNT_1 AS Amount,
            SCHEME_NAV_1 AS NAV,
            SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1,
            SCHEME_AMOUNT_2 AS Amount1,
            SCHEME_NAV_2 AS NAV1,
            SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2,
            SCHEME_AMOUNT_3 AS Amount2,
            SCHEME_NAV_3 AS NAV2,
            SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits,
            SourceOrder,
            RowNo
        FROM EnrichedData
    ),
    WithActive AS (
        SELECT
            n.*,
            CASE
                WHEN n.Units2 IS NOT NULL OR n.Amount2 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN n.Units1 IS NOT NULL OR n.Amount1 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN n.Units IS NOT NULL OR n.Amount IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                ELSE NULL
            END AS ActiveSchemeName
        FROM NumberedData AS n
    ),
    WithSuffix AS (
        SELECT
            w.*,
            CASE
                WHEN w.SourceOrder IN (1, 3) THEN
                    CASE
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
            w.PRAN,
            w.T,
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
            k.PRAN,
            k.T,
            k.TableGroupKey,
            DENSE_RANK() OVER (
                PARTITION BY k.PRAN, k.T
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
        GROUP BY k.PRAN, k.T, k.TableGroupKey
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
            ON m.PRAN = p.PRAN
           AND m.T = p.T
           AND m.TableGroupKey = p.TableGroupKey
        LEFT JOIN (
            SELECT PRAN, T, MAX(TableSeq) AS MaxTableSeq
            FROM PfmTableMap
            GROUP BY PRAN, T
        ) AS mLast
            ON mLast.PRAN = p.PRAN
           AND mLast.T = p.T
    ),
    WithTableTotals AS (
        SELECT
            t.*,
            MAX(t.TableSeq) OVER (PARTITION BY t.PRAN, t.T) AS TotalTables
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
            n.*,
            CAST(n.OBDate AS date) AS OBDateOnly,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme)), N''), N'') AS SchemeKey,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme1)), N''), N'') AS SchemeKey1,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme2)), N''), N'') AS SchemeKey2,
            ABS(ISNULL(n.Units, 0)) + ABS(ISNULL(n.Units1, 0)) + ABS(ISNULL(n.Units2, 0))
                + ABS(ISNULL(n.Amount, 0)) + ABS(ISNULL(n.Amount1, 0)) + ABS(ISNULL(n.Amount2, 0))
                + ABS(ISNULL(n.NAV, 0)) + ABS(ISNULL(n.NAV1, 0)) + ABS(ISNULL(n.NAV2, 0))
                + ABS(ISNULL(n.DeductionUnits, 0)) AS RowMagnitude
        FROM FilteredBalance AS n
    ),
    DedupeMarks AS (
        SELECT
            d.*,
            COUNT(*) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS DupCount,
            MAX(CASE WHEN d.RowMagnitude > 0 THEN 1 ELSE 0 END) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS HasNonZeroTwin
        FROM DedupePrep AS d
    )
    SELECT
        NId,
        SId,
        CAST(TableSeq AS decimal(10, 0)) AS S,
        Id,
        PRAN,
        T,
        T_STR,
        CAST(CAST(PRAN AS varchar(20)) + T_STR + CAST(TableSeq AS varchar(10)) AS varchar(40)) AS TId,
        CAST(CASE WHEN RowSchemeCount > 0 THEN RowSchemeCount ELSE 1 END AS int) AS ST,
        OBDate,
        OBHeading,
        Scheme,
        Amount,
        NAV,
        Units,
        Scheme1,
        Amount1,
        NAV1,
        Units1,
        Scheme2,
        Amount2,
        NAV2,
        Units2,
        CAST(NULL AS varchar(50)) AS Scheme3,
        CAST(NULL AS decimal(18, 4)) AS Amount3,
        CAST(NULL AS decimal(18, 4)) AS NAV3,
        CAST(NULL AS decimal(18, 4)) AS Units3,
        DeductionUnits
    FROM DedupeMarks
    WHERE
        (
            (@StartRow IS NULL OR @EndRow IS NULL)
            OR (RowNo BETWEEN @StartRow AND @EndRow)
        )
        AND NOT (
            SourceOrder IN (1, 3)
            AND RowMagnitude = 0
            AND DupCount > 1
            AND HasNonZeroTwin = 1
        )
    ORDER BY
        Id,
        T,
        NId;
END;
GO

/* ===================== NON-SUBSCRIBER ===================== */
ALTER PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT 1 AS SourceOrder, u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE, 'Opening Balance(Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_1, u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_2, u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_3, u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)) AS WITHDRAWAL_DEDUCTION_UNITS, u.ImportId, u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran) AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        UNION ALL
        SELECT 2, t.PRAN, UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))), t.TRANS_DATE, t.PARTICULARS,
            t.SCHEME_NAME_1, t.SCHEME_AMOUNT_1, t.SCHEME_NAV_1, t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2, t.SCHEME_AMOUNT_2, t.SCHEME_NAV_2, t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3, t.SCHEME_AMOUNT_3, t.SCHEME_NAV_3, t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS, t.ImportId, t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran) AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
        UNION ALL
        SELECT 3, s.PRAN, UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))), s.STATEMENT_DATE, 'Closing Balance',
            s.SCHEME_NAME_1, s.SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2, s.SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3, s.SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)), s.ImportId, s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran) AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT b.*, u.[Subscriber Correspondence PIN Code] AS PIN, gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u ON u.ImportId = b.ImportId AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi ON gsi.ImportId = b.ImportId AND gsi.PRAN = b.PRAN AND gsi.Category = N'NON_SUBSCRIBER'
    ),
    NumberedData AS (
        SELECT ROW_NUMBER() OVER (ORDER BY PRAN, TRANS_DATE, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END, SourceOrder, Id) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId,
            Id AS SrcRowId,
            PRAN AS Id, PRAN AS PRAN, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T, DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate, PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme, SCHEME_AMOUNT_1 AS Amount, SCHEME_NAV_1 AS NAV, SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1, SCHEME_AMOUNT_2 AS Amount1, SCHEME_NAV_2 AS NAV1, SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2, SCHEME_AMOUNT_3 AS Amount2, SCHEME_NAV_3 AS NAV2, SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits, SourceOrder, RowNo
        FROM EnrichedData
    ),
    WithActive AS (
        SELECT n.*,
            CASE
                WHEN n.Units2 IS NOT NULL OR n.Amount2 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN n.Units1 IS NOT NULL OR n.Amount1 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN n.Units IS NOT NULL OR n.Amount IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                ELSE NULL
            END AS ActiveSchemeName
        FROM NumberedData n
    ),
    WithSuffix AS (
        SELECT w.*,
            CASE
                WHEN w.SourceOrder IN (1, 3) THEN
                    CASE
                        WHEN (NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%STATE%')
                         AND NOT (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%') THEN 2
                        WHEN (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%') THEN 1
                        WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                        WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                        ELSE 3
                    END
                WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                ELSE 3
            END AS GovSuffix
        FROM WithActive w
    ),
    WithSchemeSt AS (
        SELECT s.*,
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
        FROM WithSuffix s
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
            w.PRAN,
            w.T,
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
            k.PRAN,
            k.T,
            k.TableGroupKey,
            DENSE_RANK() OVER (
                PARTITION BY k.PRAN, k.T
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
        GROUP BY k.PRAN, k.T, k.TableGroupKey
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
            ON m.PRAN = p.PRAN
           AND m.T = p.T
           AND m.TableGroupKey = p.TableGroupKey
        LEFT JOIN (
            SELECT PRAN, T, MAX(TableSeq) AS MaxTableSeq
            FROM PfmTableMap
            GROUP BY PRAN, T
        ) AS mLast
            ON mLast.PRAN = p.PRAN
           AND mLast.T = p.T
    ),
    WithTableTotals AS (
        SELECT t.*,
            MAX(t.TableSeq) OVER (PARTITION BY t.PRAN, t.T) AS TotalTables
        FROM WithTableSeq t
    ),
    FilteredBalance AS (
        SELECT w.*
        FROM WithTableTotals w
        WHERE
            w.TotalTables <= 1
            OR (w.TableSeq = 1 AND w.SourceOrder <> 3)
            OR (w.TableSeq = w.TotalTables AND w.TotalTables > 1 AND w.SourceOrder <> 1)
            OR (w.TableSeq > 1 AND w.TableSeq < w.TotalTables AND w.SourceOrder = 2)
    ),
    DedupePrep AS (
        SELECT n.*,
            CAST(n.OBDate AS date) AS OBDateOnly,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme)), N''), N'') AS SchemeKey,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme1)), N''), N'') AS SchemeKey1,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme2)), N''), N'') AS SchemeKey2,
            ABS(ISNULL(n.Units, 0)) + ABS(ISNULL(n.Units1, 0)) + ABS(ISNULL(n.Units2, 0))
                + ABS(ISNULL(n.Amount, 0)) + ABS(ISNULL(n.Amount1, 0)) + ABS(ISNULL(n.Amount2, 0))
                + ABS(ISNULL(n.NAV, 0)) + ABS(ISNULL(n.NAV1, 0)) + ABS(ISNULL(n.NAV2, 0))
                + ABS(ISNULL(n.DeductionUnits, 0)) AS RowMagnitude
        FROM FilteredBalance n
    ),
    DedupeMarks AS (
        SELECT d.*,
            COUNT(*) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS DupCount,
            MAX(CASE WHEN d.RowMagnitude > 0 THEN 1 ELSE 0 END) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS HasNonZeroTwin
        FROM DedupePrep d
    )
    SELECT NId, SId, CAST(TableSeq AS decimal(10, 0)) AS S, Id, PRAN, T, T_STR,
        CAST(CAST(PRAN AS varchar(20)) + T_STR + CAST(TableSeq AS varchar(10)) AS varchar(40)) AS TId,
        CAST(CASE WHEN RowSchemeCount > 0 THEN RowSchemeCount ELSE 1 END AS int) AS ST,
        OBDate, OBHeading,
        Scheme, Amount, NAV, Units, Scheme1, Amount1, NAV1, Units1, Scheme2, Amount2, NAV2, Units2,
        CAST(NULL AS varchar(50)) AS Scheme3, CAST(NULL AS decimal(18, 4)) AS Amount3, CAST(NULL AS decimal(18, 4)) AS NAV3, CAST(NULL AS decimal(18, 4)) AS Units3,
        DeductionUnits
    FROM DedupeMarks
    WHERE ((@StartRow IS NULL OR @EndRow IS NULL) OR (RowNo BETWEEN @StartRow AND @EndRow))
      AND NOT (SourceOrder IN (1, 3) AND RowMagnitude = 0 AND DupCount > 1 AND HasNonZeroTwin = 1)
    ORDER BY Id, T, NId;
END;
GO

/* ===================== SCHEME ===================== */
ALTER PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT 1 AS SourceOrder, u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE, 'Opening Balance(Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_1, u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_2, u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_3, u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)) AS WITHDRAWAL_DEDUCTION_UNITS, u.ImportId, u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran) AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        UNION ALL
        SELECT 2, t.PRAN, UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))), t.TRANS_DATE, t.PARTICULARS,
            t.SCHEME_NAME_1, t.SCHEME_AMOUNT_1, t.SCHEME_NAV_1, t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2, t.SCHEME_AMOUNT_2, t.SCHEME_NAV_2, t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3, t.SCHEME_AMOUNT_3, t.SCHEME_NAV_3, t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS, t.ImportId, t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran) AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
        UNION ALL
        SELECT 3, s.PRAN, UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))), s.STATEMENT_DATE, 'Closing Balance',
            s.SCHEME_NAME_1, CAST(NULL AS decimal(22,2)), CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2, CAST(NULL AS decimal(22,2)), CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3, CAST(NULL AS decimal(22,2)), CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)), s.ImportId, s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran) AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT b.*, u.[Subscriber Correspondence PIN Code] AS PIN, gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2SchemeUniverse u ON u.ImportId = b.ImportId AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi ON gsi.ImportId = b.ImportId AND gsi.PRAN = b.PRAN AND gsi.Category = N'SCHEME'
    ),
    NumberedData AS (
        SELECT ROW_NUMBER() OVER (ORDER BY PRAN, TRANS_DATE, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END, SourceOrder, Id) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId,
            Id AS SrcRowId,
            PRAN AS Id, PRAN AS PRAN, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T, DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate, PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme, SCHEME_AMOUNT_1 AS Amount, SCHEME_NAV_1 AS NAV, SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1, SCHEME_AMOUNT_2 AS Amount1, SCHEME_NAV_2 AS NAV1, SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2, SCHEME_AMOUNT_3 AS Amount2, SCHEME_NAV_3 AS NAV2, SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits, SourceOrder, RowNo
        FROM EnrichedData
    ),
    WithActive AS (
        SELECT n.*,
            CASE
                WHEN n.Units2 IS NOT NULL OR n.Amount2 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN n.Units1 IS NOT NULL OR n.Amount1 IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN n.Units IS NOT NULL OR n.Amount IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme2)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme1)), N'')
                WHEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'') IS NOT NULL THEN NULLIF(LTRIM(RTRIM(n.Scheme)), N'')
                ELSE NULL
            END AS ActiveSchemeName
        FROM NumberedData n
    ),
    WithSuffix AS (
        SELECT w.*,
            CASE
                WHEN w.SourceOrder IN (1, 3) THEN
                    CASE
                        WHEN (NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%STATE%'
                           OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%STATE%')
                         AND NOT (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%') THEN 2
                        WHEN (
                                NULLIF(LTRIM(RTRIM(w.Scheme)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme1)), N'') LIKE N'%CENTRAL%'
                             OR NULLIF(LTRIM(RTRIM(w.Scheme2)), N'') LIKE N'%CENTRAL%') THEN 1
                        WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                        WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                        ELSE 3
                    END
                WHEN w.ActiveSchemeName LIKE N'%STATE%' THEN 2
                WHEN w.ActiveSchemeName LIKE N'%CENTRAL%' THEN 1
                ELSE 3
            END AS GovSuffix
        FROM WithActive w
    ),
    WithSchemeSt AS (
        SELECT s.*,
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
        FROM WithSuffix s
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
            w.PRAN,
            w.T,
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
            k.PRAN,
            k.T,
            k.TableGroupKey,
            DENSE_RANK() OVER (
                PARTITION BY k.PRAN, k.T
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
        GROUP BY k.PRAN, k.T, k.TableGroupKey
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
            ON m.PRAN = p.PRAN
           AND m.T = p.T
           AND m.TableGroupKey = p.TableGroupKey
        LEFT JOIN (
            SELECT PRAN, T, MAX(TableSeq) AS MaxTableSeq
            FROM PfmTableMap
            GROUP BY PRAN, T
        ) AS mLast
            ON mLast.PRAN = p.PRAN
           AND mLast.T = p.T
    ),
    WithTableTotals AS (
        SELECT t.*,
            MAX(t.TableSeq) OVER (PARTITION BY t.PRAN, t.T) AS TotalTables
        FROM WithTableSeq t
    ),
    FilteredBalance AS (
        SELECT w.*
        FROM WithTableTotals w
        WHERE
            w.TotalTables <= 1
            OR (w.TableSeq = 1 AND w.SourceOrder <> 3)
            OR (w.TableSeq = w.TotalTables AND w.TotalTables > 1 AND w.SourceOrder <> 1)
            OR (w.TableSeq > 1 AND w.TableSeq < w.TotalTables AND w.SourceOrder = 2)
    ),
    DedupePrep AS (
        SELECT n.*,
            CAST(n.OBDate AS date) AS OBDateOnly,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme)), N''), N'') AS SchemeKey,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme1)), N''), N'') AS SchemeKey1,
            ISNULL(NULLIF(LTRIM(RTRIM(n.Scheme2)), N''), N'') AS SchemeKey2,
            ABS(ISNULL(n.Units, 0)) + ABS(ISNULL(n.Units1, 0)) + ABS(ISNULL(n.Units2, 0))
                + ABS(ISNULL(n.Amount, 0)) + ABS(ISNULL(n.Amount1, 0)) + ABS(ISNULL(n.Amount2, 0))
                + ABS(ISNULL(n.NAV, 0)) + ABS(ISNULL(n.NAV1, 0)) + ABS(ISNULL(n.NAV2, 0))
                + ABS(ISNULL(n.DeductionUnits, 0)) AS RowMagnitude
        FROM FilteredBalance n
    ),
    DedupeMarks AS (
        SELECT d.*,
            COUNT(*) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS DupCount,
            MAX(CASE WHEN d.RowMagnitude > 0 THEN 1 ELSE 0 END) OVER (
                PARTITION BY d.PRAN, d.T, d.TableSeq, d.SourceOrder, d.OBDateOnly, d.SchemeKey, d.SchemeKey1, d.SchemeKey2
            ) AS HasNonZeroTwin
        FROM DedupePrep d
    )
    SELECT NId, SId, CAST(TableSeq AS decimal(10, 0)) AS S, Id, PRAN, T, T_STR,
        CAST(CAST(PRAN AS varchar(20)) + T_STR + CAST(TableSeq AS varchar(10)) AS varchar(40)) AS TId,
        CAST(CASE WHEN RowSchemeCount > 0 THEN RowSchemeCount ELSE 1 END AS int) AS ST,
        OBDate, OBHeading,
        Scheme, Amount, NAV, Units, Scheme1, Amount1, NAV1, Units1, Scheme2, Amount2, NAV2, Units2,
        CAST(NULL AS varchar(50)) AS Scheme3, CAST(NULL AS decimal(18, 4)) AS Amount3, CAST(NULL AS decimal(18, 4)) AS NAV3, CAST(NULL AS decimal(18, 4)) AS Units3,
        DeductionUnits
    FROM DedupeMarks
    WHERE ((@StartRow IS NULL OR @EndRow IS NULL) OR (RowNo BETWEEN @StartRow AND @EndRow))
      AND NOT (SourceOrder IN (1, 3) AND RowMagnitude = 0 AND DupCount > 1 AND HasNonZeroTwin = 1)
    ORDER BY Id, T, NId;
END;
GO
