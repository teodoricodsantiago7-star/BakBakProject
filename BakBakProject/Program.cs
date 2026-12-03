namespace BakBakProject
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            // anything unexpected: say so in plain words, write it to the error log, keep the till running
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ErrorLog.Report(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null) ErrorLog.Write(ex);
            };

            StoreInfo.Load();
            IdleGuard.Start(StoreInfo.AutoLogoutMinutes);   // log out after 10 minutes without mouse or keyboard use
            
            // closed without logging out? sign the same person straight back in
            Form first;
            if (SavedSession.TryResume())
            {
                if (Session.Role == UserRole.Admin) { DataTools.AutoBackup(); first = new AdminDashboard(); }
                else first = new StaffChickens();
            }
            else
                first = new Login();
            Application.Run(Nav.CreateContext(first));
        }
    }
}
