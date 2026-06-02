using System;
using System.Data;

namespace NSDL_Protean_DNF.ReportData
{
    using SystemDataSet = global::System.Data.DataSet;

    public static class StateTier1SubscribersReportDataSetBuilder
    {
        public static SystemDataSet CreateStructure()
        {
            var ds = new SystemDataSet("Tier1Subscriber");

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

            return ds;
        }

        private static void AddReportQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("ReportQuery");

            AddColumn(table, "SID", typeof(string));
            AddColumn(table, "RW", typeof(string));
            AddColumn(table, "ImagePath", typeof(string));
            AddColumn(table, "PRANPATH", typeof(string));
            AddColumn(table, "ROW", typeof(long));
            AddColumn(table, "ImportId", typeof(long));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "ID", typeof(decimal));
            AddColumn(table, "ACTIVE", typeof(string));
            AddColumn(table, "ACTIVE1", typeof(string));
            AddColumn(table, "T2TSS", typeof(string));
            AddColumn(table, "PRANDATE", typeof(DateTime));
            AddColumn(table, "SCHEMESETUP", typeof(string));
            AddColumn(table, "NAME", typeof(string));
            AddColumn(table, "NAME1", typeof(string));
            AddColumn(table, "NAME2", typeof(string));
            AddColumn(table, "ADDRESS", typeof(string));
            AddColumn(table, "ADDRESS1", typeof(string));
            AddColumn(table, "ADDRESS2", typeof(string));
            AddColumn(table, "F12", typeof(string));
            AddColumn(table, "F14", typeof(string));
            AddColumn(table, "AREA", typeof(string));
            AddColumn(table, "PINCODE", typeof(string));
            AddColumn(table, "STATE", typeof(string));
            AddColumn(table, "COUNTRY", typeof(string));
            AddColumn(table, "DDO_REG_NO", typeof(string));
            AddColumn(table, "DDONAME", typeof(string));
            AddColumn(table, "PAO_REG_NO", typeof(string));
            AddColumn(table, "PAONAME", typeof(string));
            AddColumn(table, "F23", typeof(string));
            AddColumn(table, "F24", typeof(string));
            AddColumn(table, "F25", typeof(string));
            AddColumn(table, "F26", typeof(string));
            AddColumn(table, "F27", typeof(string));
            AddColumn(table, "F28", typeof(string));
            AddColumn(table, "F29", typeof(string));
            AddColumn(table, "MOBILE", typeof(string));
            AddColumn(table, "EMAIL", typeof(string));
            AddColumn(table, "DOB", typeof(DateTime));
            AddColumn(table, "T1VAS", typeof(string));
            AddColumn(table, "T2VAS", typeof(string));
            AddColumn(table, "T", typeof(string));
        }

        private static void AddStatementDate(SystemDataSet ds)
        {
            var table = ds.Tables.Add("StatementDate");

            AddColumn(table, "FYStart", typeof(DateTime));
            AddColumn(table, "FYEnd", typeof(DateTime));
            AddColumn(table, "SDate", typeof(DateTime));
            AddColumn(table, "GDate", typeof(DateTime));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddSchemeTable(SystemDataSet ds, string tableName)
        {
            var table = ds.Tables.Add(tableName);

            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "INVDate", typeof(DateTime));
            AddColumn(table, "Scheme", typeof(string));
            AddColumn(table, "TotalContribution", typeof(decimal));
            AddColumn(table, "TotalUnits", typeof(decimal));
            AddColumn(table, "NAV", typeof(decimal));
            AddColumn(table, "INVDate2", typeof(DateTime));
            AddColumn(table, "HoldingValue", typeof(decimal));
            AddColumn(table, "Interest", typeof(decimal));
            AddColumn(table, "Allocation", typeof(decimal));
            AddColumn(table, "CT", typeof(int));
            AddColumn(table, "ROW", typeof(int));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "ImportId", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddContributionQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("ContributionQuery");

            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "REDEMDate", typeof(DateTime));
            AddColumn(table, "REDEMHeading", typeof(string));
            AddColumn(table, "Employee", typeof(decimal));
            AddColumn(table, "Employer", typeof(decimal));
            AddColumn(table, "Total", typeof(decimal));
            AddColumn(table, "Bank", typeof(string));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddAcctManagement(SystemDataSet ds)
        {
            var table = ds.Tables.Add("AcctManagement");

            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "ChangeDate", typeof(DateTime));
            AddColumn(table, "ChangeHeading", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddTransactionQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("TransactionQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "S", typeof(decimal));
            AddColumn(table, "Id", typeof(decimal));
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
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "TId", typeof(string));
            AddColumn(table, "ST", typeof(int));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddNomineeQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("NomineeQuery");

            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "Nominee", typeof(string));
            AddColumn(table, "Share", typeof(decimal));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddSummaryQuery(SystemDataSet ds)
        {
            var table = ds.Tables.Add("SummaryQuery");

            AddColumn(table, "SId", typeof(string));
            AddColumn(table, "Id", typeof(decimal));
            AddColumn(table, "T", typeof(string));
            AddColumn(table, "INVDate", typeof(DateTime));
            AddColumn(table, "HoldingValue", typeof(decimal));
            AddColumn(table, "TotalContribution", typeof(decimal));
            AddColumn(table, "Interest", typeof(decimal));
            AddColumn(table, "XIRR", typeof(string));
            AddColumn(table, "PRAN", typeof(long));
            AddColumn(table, "DATA_TIER", typeof(string));
        }

        private static void AddColumn(DataTable table, string columnName, System.Type dataType)
        {
            if (!table.Columns.Contains(columnName))
                table.Columns.Add(columnName, dataType);
        }
    }
}
