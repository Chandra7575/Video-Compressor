using System.Text;

namespace WinFormsSmokeTest;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        string logPath = Path.Combine(AppContext.BaseDirectory, "WinFormsSmokeTest.log");
        void Log(string message)
        {
            string line = $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}";
            try { File.AppendAllText(logPath, line, new UTF8Encoding(false)); }
            catch { }
        }

        try
        {
            Log("Main entered.");
            Log($"OS: {Environment.OSVersion}; 64-bit OS: {Environment.Is64BitOperatingSystem}; 64-bit process: {Environment.Is64BitProcess}");
            Log($"Framework: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
            Log($"Base directory: {AppContext.BaseDirectory}");
            Log("Calling ApplicationConfiguration.Initialize().");
            ApplicationConfiguration.Initialize();
            Log("ApplicationConfiguration.Initialize() succeeded.");

            using var form = new Form
            {
                Text = ".NET 10 WinForms runtime smoke test",
                StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(560, 180),
                MinimizeBox = false,
                MaximizeBox = false
            };
            form.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12f),
                Text = ".NET 10 WinForms started successfully.\r\nClose this window to finish the test."
            });

            Log("Form constructed. Entering Application.Run().");
            Application.Run(form);
            Log("Application.Run() returned normally.");
            return 0;
        }
        catch (Exception ex)
        {
            Log("Managed exception: " + ex);
            try
            {
                MessageBox.Show(ex.ToString(), "WinForms smoke test failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
            return 1;
        }
    }
}
