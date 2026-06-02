using System;
using System.Data;

namespace NSDL_Protean_DNF.ReportData
{
    using SystemDataSet = global::System.Data.DataSet;

    public static class StateTier2SubscribersReportDataSetBuilder
    {
        public static SystemDataSet CreateStructure()
        {
            var ds = new SystemDataSet("Tier2Subscriber");

            AddReportQuery(ds);
            AddStatementDate(ds);
            AddSchemeTable(ds, "FirstScheme");
            AddSchemeTable(ds, "SecondScheme");
            AddSchemeTable(ds, "ThirdScheme");
            AddSchemeTable(ds, "ForthScheme");
            AddContributionQuery(ds);
            AddAcctManagement(ds);
            AddTransactionQuery(ds);
            AddNomineeQuery(ds);
            AddSummaryQuery(ds);
            AddSchemeLayout(ds);

            return ds;
        }

        private static void AddReportQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("ReportQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "RW", typeof(string));
            AddColumn(table, "ImagePath", typeof(string));
            AddColumn(table, "PRANPATH", typeof(string));
            AddColumn(table, "ROW", typeof(long));
            AddColumn(table, "ImportId", typeof(long));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "Id", typeof(long));
            AddColumn(table, "ACTIVE", typeof(string));
            AddColumn(table, "ACTIVE1", typeof(string));
            AddColumn(table, "T2TSS", typeof(string));
            AddColumn(table, "PRANDATE", typeof(DateTime));
            AddColumn(table, "SCHEMESETUP", typeof(string));
            AddColumn(table, "NAME", typeof(string));
            AddColumn(table, "NAME1", typeof(string));
            AddColumn(table, "NAME2", typeof(string));
            AddColumn(table, "Address", typeof(string));
            AddColumn(table, "DDO_REG_NO", typeof(string));
            AddColumn(table, "DDONAME", typeof(string));
            AddColumn(table, "PAO_REG_NO", typeof(decimal));
            AddColumn(table, "PAONAME", typeof(string));
            AddColumn(table, "F23", typeof(string));
            AddColumn(table, "F24", typeof(string));
            AddColumn(table, "F25", typeof(string));
            AddColumn(table, "F26", typeof(string));
            AddColumn(table, "F27", typeof(string));
            AddColumn(table, "F28", typeof(string));
            AddColumn(table, "F29", typeof(string));
            AddColumn(table, "MOBILE", typeof(decimal));
            AddColumn(table, "EMAIL", typeof(string));
            AddColumn(table, "DOB", typeof(DateTime));
            AddColumn(table, "T1VAS", typeof(string));
            AddColumn(table, "T2VAS", typeof(string));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "T_STR", typeof(string));
        }

        private static void AddStatementDate(SystemDataSet ds)
        {
            var table = ds.Tables.Add("StatementDate");

            AddColumn(table, "Sid", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "FYStart", typeof(DateTime));
            AddColumn(table, "FYEnd", typeof(DateTime));
            AddColumn(table, "SDate", typeof(DateTime));
            AddColumn(table, "GDate", typeof(DateTime));
        }

        private static void AddSchemeTable(SystemDataSet ds, string tableName)
        {
            var table = ds.Tables.Add(tableName);

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "Id", typeof(long));
            AddColumn(table, "INVDate", typeof(DateTime));
            AddColumn(table, "Scheme", typeof(string));
            AddColumn(table, "TotalContribution", typeof(decimal));
            AddColumn(table, "TotalUnits", typeof(decimal));
            AddColumn(table, "NAV", typeof(decimal));
            AddColumn(table, "INVDate2", typeof(DateTime));
            AddColumn(table, "HoldingValue", typeof(decimal));
            AddColumn(table, "Interest", typeof(decimal));
            AddColumn(table, "T", typeof(int));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "ALLOCATION", typeof(decimal));
            AddColumn(table, "CT", typeof(int));
            AddColumn(table, "ROW", typeof(long));
        }

        private static void AddContributionQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("ContributionQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "REDEMDate", typeof(DateTime));
            AddColumn(table, "REDEMHeading", typeof(string));
            AddColumn(table, "Employee", typeof(decimal));
            AddColumn(table, "Employer", typeof(decimal));
            AddColumn(table, "Total", typeof(decimal));
            AddColumn(table, "Bank", typeof(string));
            AddColumn(table, "T", typeof(int));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddAcctManagement(SystemDataSet ds)
        {
            var table = ds.Tables.Add("AcctManagement");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "ChangeDate", typeof(DateTime));
            AddColumn(table, "ChangeHeading", typeof(string));
            AddColumn(table, "T", typeof(int));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddTransactionQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("TransactionQuery");

            AddColumn(table, "S", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "Id", typeof(long));
            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "OBDate", typeof(DateTime));
            AddColumn(table, "OBHeading", typeof(string));
            AddColumn(table, "Scheme", typeof(string));
            AddColumn(table, "Amount", typeof(decimal));
            AddColumn(table, "NAV", typeof(decimal));
            AddColumn(table, "Units", typeof(decimal));
            AddColumn(table, "Scheme1", typeof(string));
            AddColumn(table, "Amount1", typeof(decimal));
            AddColumn(table, "NAV1", typeof(decimal));
            AddColumn(table, "Units1", typeof(decimal));
            AddColumn(table, "Scheme2", typeof(string));
            AddColumn(table, "Amount2", typeof(decimal));
            AddColumn(table, "NAV2", typeof(decimal));
            AddColumn(table, "Units2", typeof(decimal));
            AddColumn(table, "Scheme3", typeof(string));
            AddColumn(table, "Amount3", typeof(decimal));
            AddColumn(table, "NAV3", typeof(decimal));
            AddColumn(table, "Units3", typeof(decimal));
            AddColumn(table, "DeductionUnits", typeof(decimal));
            AddColumn(table, "TId", typeof(string));
            AddColumn(table, "ST", typeof(int));
        }

        private static void AddNomineeQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("NomineeQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "R", typeof(int));
            AddColumn(table, "Id", typeof(long));
            AddColumn(table, "Nominee", typeof(string));
            AddColumn(table, "Share", typeof(decimal));
            AddColumn(table, "T", typeof(int));
            AddColumn(table, "T_STR", typeof(string));
        }

        private static void AddSchemeLayout(SystemDataSet ds)
        {
            var table = ds.Tables.Add("SchemeLayout");

            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
            AddColumn(table, "Scheme1", typeof(string));
            AddColumn(table, "Scheme2", typeof(string));
            AddColumn(table, "Scheme3", typeof(string));
            AddColumn(table, "Contribution1", typeof(decimal));
            AddColumn(table, "Contribution2", typeof(decimal));
            AddColumn(table, "Contribution3", typeof(decimal));
            AddColumn(table, "Units1", typeof(decimal));
            AddColumn(table, "Units2", typeof(decimal));
            AddColumn(table, "Units3", typeof(decimal));
            AddColumn(table, "NAV1", typeof(decimal));
            AddColumn(table, "NAV2", typeof(decimal));
            AddColumn(table, "NAV3", typeof(decimal));
            AddColumn(table, "CT", typeof(int));
            AddColumn(table, "SECTION_TYPE", typeof(int));
        }

        private static void AddSummaryQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("SummaryQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "SId_STR", typeof(string));
            AddColumn(table, "Id", typeof(long));
            AddColumn(table, "T", typeof(int));
            AddColumn(table, "T_STR", typeof(string));
            AddColumn(table, "INVDate", typeof(DateTime));
            AddColumn(table, "HoldingValue", typeof(decimal));
            AddColumn(table, "TotalContribution", typeof(decimal));
            AddColumn(table, "Interest", typeof(decimal));
            // Matches SP_SUMMARY_QUERYT2 (decimal) and Crystal SummaryQuery.XIRR field type.
            AddColumn(table, "XIRR", typeof(decimal));
        }

        private static void AddColumn(DataTable table, string columnName, Type dataType)
        {
            if (!table.Columns.Contains(columnName))
                table.Columns.Add(columnName, dataType);
        }
    }
}
