using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.ReportData
{
    using DataSet = global::System.Data.DataSet;

    public static class ApyReportDataSetBuilder
    {
        public static DataSet CreateStructure()
        {
            var ds = new DataSet();

            ds.Tables.Add("ReportQuery");
            ds.Tables.Add("MainQuery");
            ds.Tables.Add("NomineeQuery");
            ds.Tables.Add("InvDetailsQuery");
            ds.Tables.Add("SubscriberQuery");
            ds.Tables.Add("SummaryQuery");
            ds.Tables.Add("StatementDate");

            return ds;
        }
    }
}