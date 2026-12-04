namespace BakBakProject
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ErrorLog.Report(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null) ErrorLog.Write(ex);
            };

            StoreInfo.Load();
            IdleGuard.Start(StoreInfo.AutoLogoutMinutes);

            Form first;
            if (SavedSession.TryResume())
            {
                if (Session.Role == UserRole.Admin) { DataTools.AutoBackup(); first = new AdminDashboard(); }
                else first = new StaffChickens();
            }
            else
                first = new Login();
            if (!(first is Login)) first.WindowState = FormWindowState.Maximized;
            Application.Run(Nav.CreateContext(first));
        }
    }
}
