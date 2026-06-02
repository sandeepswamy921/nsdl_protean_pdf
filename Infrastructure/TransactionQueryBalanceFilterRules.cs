namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Documented rules for which TransactionQuery rows appear in each Crystal table (S / TId).
    /// Implemented in SQL (BalanceFilter WHERE on SourceOrder) and
    /// <see cref="StateTier1TransactionQueryCrystalHelper"/> for legacy C# remap.
    /// <para>SourceOrder: 1 = Opening Balance, 2 = transactions, 3 = Closing Balance.</para>
    /// <para>SchemeSetKey / GovSuffix choose TableSeq (which scheme set); this filter chooses row types per table.</para>
    /// </summary>
    internal static class TransactionQueryBalanceFilterRules
    {
        /// <summary>Single scheme set: opening, all transactions, and closing.</summary>
        public const string OneTable = "OB + transactions + CB";

        /// <summary>Two scheme sets: first table opening + txns; second table txns + closing (no opening on table 2).</summary>
        public const string TwoTables = "Table1: OB+txn; Table2: txn+CB";

        /// <summary>Three scheme sets: T1 OB+txn; T2 txn only; T3 txn+CB.</summary>
        public const string ThreeTables = "Table1: OB+txn; Table2: txn; Table3: txn+CB";

        /// <summary>
        /// Whether a row belongs in the given Crystal table index for the PRAN's total table count.
        /// </summary>
        public static bool IncludeRow(int tableIndex, int totalTables, bool isOpening, bool isClosing)
        {
            if (totalTables <= 1)
                return true;

            if (totalTables == 2)
            {
                if (tableIndex == 1)
                    return !isClosing;

                if (tableIndex == 2)
                    return !isOpening;
            }
            else
            {
                if (tableIndex == 1)
                    return !isClosing;

                if (tableIndex == totalTables)
                    return !isOpening;

                return !isOpening && !isClosing;
            }

            return true;
        }
    }
}
