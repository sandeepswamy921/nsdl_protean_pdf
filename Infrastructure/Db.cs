using Microsoft.Data.SqlClient;
using System;
using System.Configuration;
using System.Threading;

namespace NSDL_Protean_DNF.Infrastructure
{
    public static class Db
    {
        private const int MinimumConnectTimeoutSeconds = 60;
        private const int MinimumConnectRetryCount = 3;
        private const int MinimumConnectRetryIntervalSeconds = 5;
        private const int OpenRetryAttempts = 3;

        public static string ConnectionString =>
            ConfigurationManager.ConnectionStrings["cn"].ConnectionString;

        public static string ProteanConnectionString =>
            ConfigurationManager.ConnectionStrings["ProteanDb"].ConnectionString;

        public static SqlConnection Open()
        {
            return OpenWithRetry(ConnectionString, "cn");
        }

        public static SqlConnection OpenProtean()
        {
            return OpenWithRetry(
                ProteanConnectionString,
                "ProteanDb");
        }

        private static SqlConnection OpenWithRetry(string rawConnectionString, string connectionName)
        {
            var builder = new SqlConnectionStringBuilder(rawConnectionString);
            builder.ConnectTimeout = Math.Max(MinimumConnectTimeoutSeconds, builder.ConnectTimeout);
            builder.ConnectRetryCount = Math.Max(MinimumConnectRetryCount, builder.ConnectRetryCount);
            builder.ConnectRetryInterval = Math.Max(MinimumConnectRetryIntervalSeconds, builder.ConnectRetryInterval);

            SqlException lastSqlException = null;
            InvalidOperationException lastInvalidOperationException = null;

            for (var attempt = 1; attempt <= OpenRetryAttempts; attempt++)
            {
                var cn = new SqlConnection(builder.ConnectionString);
                try
                {
                    cn.Open();
                    return cn;
                }
                catch (SqlException ex) when (IsTransientOpenFailure(ex))
                {
                    cn.Dispose();
                    lastSqlException = ex;
                    SqlConnection.ClearAllPools();
                }
                catch (InvalidOperationException ex)
                {
                    cn.Dispose();
                    lastInvalidOperationException = ex;
                }

                if (attempt < OpenRetryAttempts)
                    Thread.Sleep(attempt * 1000);
            }

            if (lastSqlException != null)
            {
                throw new InvalidOperationException(
                    $"Failed to open SQL connection '{connectionName}' after {OpenRetryAttempts} attempts. " +
                    "The SQL Server may be busy or temporarily unavailable.",
                    lastSqlException);
            }

            if (lastInvalidOperationException != null)
            {
                throw new InvalidOperationException(
                    $"Failed to open SQL connection '{connectionName}' after {OpenRetryAttempts} attempts.",
                    lastInvalidOperationException);
            }

            throw new InvalidOperationException($"Failed to open SQL connection '{connectionName}'.");
        }

        private static bool IsTransientOpenFailure(SqlException ex)
        {
            if (ex == null)
                return false;

            if (ex.Number == -2 || ex.Number == 53 || ex.Number == 4060 ||
                ex.Number == 10053 || ex.Number == 10054 || ex.Number == 10060 || ex.Number == 11001)
                return true;

            var message = ex.Message ?? string.Empty;
            return message.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("pre-login", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("handshake", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   message.IndexOf("transport-level", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
