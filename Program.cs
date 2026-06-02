using System;
using NSDL_Protean_DNF.Infrastructure;

namespace NSDL_Protean_DNF
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                var app = new App();
                app.InitializeComponent();
                app.Run();
            }
            catch (Exception ex)
            {
                try
                {
                    EmergencyLog.WriteFaultSnapshot("Application failed to start or shut down", "Main() caught before UI.", ex);
                }
                catch
                {
                }
                CrashMessageBox.ShowException("Application failed to start or shut down", ex);
            }
        }
    }
}
