namespace NSDL_Protean_DNF.Services
{
    using SystemDataSet = global::System.Data.DataSet;

    public partial class StateTier2SubscribersCrystalService
    {
        private static void FinalizeCrystalLinkKeys(SystemDataSet ds) =>
            Tier2CrystalReportLinkHarmonizer.Finalize(ds);
    }
}
