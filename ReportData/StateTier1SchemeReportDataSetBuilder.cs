using System.Data;

namespace NSDL_Protean_DNF.ReportData
{
    using SystemDataSet = global::System.Data.DataSet;

    public static class StateTier1SchemeReportDataSetBuilder
    {
        public static SystemDataSet CreateStructure()
        {
            var ds = StateTier1SubscribersReportDataSetBuilder.CreateStructure();
            return ds;
        }
    }

    public static class StateTier1SchemesReportDataSetBuilder
    {
        public static SystemDataSet CreateStructure()
        {
            return StateTier1SchemeReportDataSetBuilder.CreateStructure();
        }
    }
}

