using Microsoft.Data.SqlClient;
using System;
using System.Threading;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Best-effort retries for transient SQL Server failures during high-volume report loads.
    /// </summary>
    internal static class SqlTransientRetry
    {
        private static bool IsTransient(SqlException ex)
        {
            if (ex == null)
                return false;

            foreach (SqlError err in ex.Errors)
            {
                if (IsTransientErrorNumber(err.Number))
                    return true;
            }

            return false;
        }

        private static bool IsTransientErrorNumber(int number)
        {
            switch (number)
            {
                case -2: // timeout
                case 4060: // cannot open database
                case 40197: // service busy
                case 40501: // service busy
                case 49918:
                case 49919:
                case 49920:
                case 1205: // deadlock
                case 64: // connection failure
                case 233: // connection initialization
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Runs <paramref name="action"/> at least once. Retries only on transient <see cref="SqlException"/>.
        /// <paramref name="maxTransientRetries"/> is the number of retries after the first attempt (e.g. 2 means up to 3 attempts).
        /// </summary>
        public static void Execute(Action action, int maxTransientRetries)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            var retries = Math.Max(0, maxTransientRetries);
            var maxTotalAttempts = retries + 1;

            for (var attempt = 0; attempt < maxTotalAttempts; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (SqlException ex) when (IsTransient(ex) && attempt + 1 < maxTotalAttempts)
                {
                    Thread.Sleep(50 * (attempt + 1));
                }
            }
        }
    }
}
