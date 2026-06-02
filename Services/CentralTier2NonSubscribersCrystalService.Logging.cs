using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Data;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    public partial class CentralTier2NonSubscribersCrystalService
    {
        private static string DescribeParameters(SqlCommand command)
        {
            if (command?.Parameters == null || command.Parameters.Count == 0)
                return "(none)";

            return string.Join(
                ", ",
                command.Parameters
                    .Cast<SqlParameter>()
                    .Select(parameter =>
                    {
                        var value = parameter.Value == null || parameter.Value == DBNull.Value
                            ? "NULL"
                            : parameter.Value.ToString();
                        return $"{parameter.ParameterName}={value}";
                    }));
        }

        private static void LogInfo(string message)
        {
            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private static void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }
    }
}
