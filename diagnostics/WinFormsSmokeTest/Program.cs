using System.Runtime.InteropServices;
using System.Text;

namespace WinFormsSmokeTest;

internal static class Program
{
    private static readonly string LogPath = Path.Combine(
        Path.GetTempPath(), "CGVideoCompressor-WinFormsSmokeTest.log");

    private static void Log(string message)
    {
        string line = $"[{DateTimeOffset.Now:O}] {message}";
        Console.WriteLine(line);
        try { File.AppendAllText(LogPath, line + Environment.NewLine, new UTF8Encoding(false)); }
        catch (Exception ex) { Console.WriteLine("Log write failed: " + ex.Message); }
    }

    [STAThread]
    private static int Main()
    {
        bool formWasShown = false;
        Log("MAIN_ENTER");
        Log($"OS: {RuntimeInformation.OSDescription}");
        Log($"Process: {(Environment.Is64BitProcess ? "x64" : "x86")}; 64-bit OS: {Environment.Is64BitOperatingSystem}");
        Log($"Runtime: {RuntimeInformation.FrameworkDescription}");
        Log($"Executable directory: {AppContext.BaseDirectory}");
        Log($"Diagnostic log: {LogPath}");

        try
        {
            Log("Before ApplicationConfiguration.Initialize");
            ApplicationConfiguration.Initialize();
            Log("After ApplicationConfiguration.Initialize");

            using var form = new Form
            {
                Text = ".NET 10 WinForms diagnostic",
                StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(620, 220),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = true,
                TopMost = true
            };

            var label = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12f),
                Text = ".NET 10 WinForms window displayed.\r\n\r\nThis diagnostic closes automatically after 20 seconds."
            };
            form.Controls.Add(label);

            form.Shown += (_, _) =>
            {
                formWasShown = true;
                Log("FORM_SHOWN event fired.");
                form.TopMost = false;
                form.Activate();
            };
            form.Activated += (_, _) => Log("FORM_ACTIVATED event fired.");
            form.FormClosed += (_, _) => Log("FORM_CLOSED event fired.");

            using var timer = new System.Windows.Forms.Timer { Interval = 20_000 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Log("20-second timer elapsed; closing diagnostic form.");
                form.Close();
            };
            timer.Start();

            Log("Before Application.Run");
            Application.Run(form);
            Log("After Application.Run");
            Log("FORM_WAS_SHOWN=" + formWasShown);
            Log("END");
            Console.WriteLine();
            Console.WriteLine("Diagnostic finished. Press Enter to close this console.");
            Console.ReadLine();
            return formWasShown ? 0 : 42;
        }
        catch (Exception ex)
        {
            Log("FATAL MANAGED EXCEPTION:");
            Log(ex.ToString());
            Console.WriteLine();
            Console.WriteLine("Diagnostic failed. Press Enter to close this console.");
            Console.ReadLine();
            return 1;
        }
    }
}
