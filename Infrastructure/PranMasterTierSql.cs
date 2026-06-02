namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>SQL fragments for tier-keyed PRAN_MASTER rows (T1/T2 profile per PRAN).</summary>
    internal static class PranMasterTierSql
    {
        public const string Tier1RowFilter = "AND pm.NORM_TIER_TYPE = N'T1'";
        public const string Tier2RowFilter = "AND pm.NORM_TIER_TYPE = N'T2'";
        public const string Tier1RowFilterUnaliased = "AND NORM_TIER_TYPE = N'T1'";
        public const string Tier2RowFilterUnaliased = "AND NORM_TIER_TYPE = N'T2'";
    }
}
