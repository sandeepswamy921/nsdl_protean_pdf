/*
  Tier-2 Crystal: canonical T1/T2 tier keys + XIRR

  Problem:
    ReportQuery uses T_STR = 'T1' / 'T2'.
    INVESTMENT_DETAILS_BLOCK1 / vw_State_SchemeSummary_Normalized may use
    'Tier 2', '2', 'TIER II', etc. in TIER_TYPE / DATA_TIER.
    Crystal links ReportQuery.SId_STR|T_STR = SummaryQuery|FirstScheme → Tier-2 page blank.

  Fix in app (rebuild required):
    Tier2CrystalTierCanonicalizer.CanonicalizeDataSet
    Tier2InvestmentDataEnricher.EnsureSummaryRowsForReportQuery

  Fix in SQL (deploy on Protean DB):
    Normalize tier in SP_SUMMARY_QUERYT2* and SP_*_SCHEMET2* SELECT lists:

    CASE
      WHEN UPPER(REPLACE(LTRIM(RTRIM(s.DATA_TIER)), ' ', '')) IN ('T1','1','TIER1','TIERI') THEN 'T1'
      WHEN UPPER(REPLACE(LTRIM(RTRIM(s.DATA_TIER)), ' ', '')) IN ('T2','2','TIER2','TIERII') THEN 'T2'
      ELSE UPPER(LTRIM(RTRIM(s.DATA_TIER)))
    END AS T_STR

    Use the same expression for SId / SId_STR CONCAT(..., <canonical tier>).

  XIRR:
    SP_SUMMARY_QUERYT2* already joins TOTAL_INV_DTLS_BLOCK2 on PRAN + TIER_TYPE.
    Ensure RETURN_ON_INVESTMENT_XIRR is populated in staging for both tiers.

  Verify:
    EXEC SP_SUMMARY_QUERYT2_NON @ImportId=..., @Pran=...
    -- Expect two rows: T_STR = T1 and T2 with amounts for active tiers
    EXEC SP_FIRST_SCHEMET2_NON @ImportId=..., @Pran=...
    -- Expect T2 rows with TOTAL_UNITS, VALUE_AT_NAV when holdings exist
*/
PRINT 'Deploy tier canonicalization from script.sql (SP_SUMMARY_QUERYT2* / SP_*_SCHEMET2*). Rebuild app for C# canonicalizer.';
GO
