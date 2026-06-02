using Microsoft.Data.SqlClient;
using NSDL_Protean_DNF.Infrastructure;
using System;
using System.Data;
using System.Linq;

namespace NSDL_Protean_DNF.Services
{
    public partial class StateTier2SubscribersCrystalService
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
            if (IsHighVolumeBatchDiagnostic(message))
                return;

            LogHelper.LogInfoToFile(LogFileName, LogTag, message);
        }

        private static bool IsHighVolumeBatchDiagnostic(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;

            return message.StartsWith("Fill", StringComparison.Ordinal) ||
                   message.StartsWith("Resolved parameter snapshot", StringComparison.Ordinal) ||
                   message.StartsWith("ReportQuery sample", StringComparison.Ordinal) ||
                   message.StartsWith("StatementDate PRAN", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrImagePaths resolved", StringComparison.Ordinal) ||
                   message.StartsWith("QR code already exists", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrCodes started", StringComparison.Ordinal) ||
                   message.StartsWith("EnsureQrCodes skipped", StringComparison.Ordinal) ||
                   message.StartsWith("Generating QR code", StringComparison.Ordinal) ||
                   message.StartsWith("QR code saved", StringComparison.Ordinal) ||
                   message.StartsWith("Deduplicated AcctManagement", StringComparison.Ordinal) ||
                   message.StartsWith("Link-key harmonization updated", StringComparison.Ordinal) ||
                   message.StartsWith("ReportQuery link fields", StringComparison.Ordinal);
        }

        private static void LogWarning(string message)
        {
            LogHelper.LogWarningToFile(LogFileName, LogTag, message);
        }

        private static void LogVerbose(string message)
        {
            if (!EnableVerboseBatchDiagnostics)
                return;

            LogInfo(message);
        }
    }
}
