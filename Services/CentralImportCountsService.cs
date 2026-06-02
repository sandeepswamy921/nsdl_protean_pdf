using System;

namespace NSDL_Protean_DNF.Services
{
    /// <summary>
    /// Central import count lookup used by the Impression report page.
    ///
    /// Some deployments store Central and State universe counts in the same database objects.
    /// Until a distinct set of Central-specific procedures/views is available, we delegate to
    /// <see cref="StateImportCountsService"/> to keep the UI functional and the project building.
    /// </summary>
    internal sealed class CentralImportCountsService
    {
        private readonly StateImportCountsService _inner = new StateImportCountsService();

        public StateImportCountsService.Counts GetCounts(long importId)
        {
            return _inner.GetCounts(importId);
        }
    }
}

