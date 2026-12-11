using Spiek.Devices;
using Spiek.UI;
using Spiek.UI.Update;
using Spiek.Utils;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

public class Program
{
    private static MainForm _dontDestroyPls;
    private static void KillProcessOnPort(int port)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "netstat.exe",
            Arguments = "-ano -p TCP",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };

        using var netstat = Process.Start(psi);
        if (netstat == null) return;

        string output = netstat.StandardOutput.ReadToEnd();
        netstat.WaitForExit();

        int currentPid = Environment.ProcessId;
        var pids = new HashSet<int>();

        foreach (string line in output.Split('\n'))
        {
            if (!line.Contains($":{port} ") || !line.Contains("LISTENING"))
                continue;

            Match match = Regex.Match(line.Trim(), @"(\d+)\s*$");
            if (match.Success && int.TryParse(match.Groups[1].Value, out int pid))
            {
                if (pid > 0 && pid != currentPid)
                    pids.Add(pid);
            }
        }

        foreach (int pid in pids)
        {
            try
            {
                using var target = Process.GetProcessById(pid);
                Console.WriteLine($"[Daf Brush] Killing existing process {target.ProcessName} (PID {pid}) on port {port}");
                target.Kill(entireProcessTree: true);
                target.WaitForExit(3000);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Daf Brush] Could not kill PID {pid}: {ex.Message}");
            }
        }
    }

    public static bool FirewallRuleExists(string ruleName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "netsh",
            Arguments = $"advfirewall firewall show rule name=\"{ruleName}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        process.WaitForExit();

        return process.ExitCode == 0;
    }

    // #TODO make sure to have permission to listen on UDP: netsh advfirewall firewall add rule name="Quest Spiek UDP Bridge" dir=in action=allow protocol=UDP localport=
    public static MetaQuestDiscover? questDiscover;
    public static MetaQuestDiscoverLegacy? QuestDiscoverLegacy;


    public static void DeviceLogs()
    {
        using Process process = Process.GetCurrentProcess();

        Console.WriteLine("========== DEVICE INFORMATION ==========");

        // General
        Console.WriteLine("\n--- General ---");
        Console.WriteLine($"Machine Name:       {Environment.MachineName}");
        Console.WriteLine($"Username:           {Environment.UserName}");
        Console.WriteLine($"User Domain:        {Environment.UserDomainName}");
        Console.WriteLine($"Current Time:       {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
        Console.WriteLine($"UTC Time:           {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}");
        Console.WriteLine($"Timezone:           {TimeZoneInfo.Local.DisplayName}");
        Console.WriteLine($"Culture:            {CultureInfo.CurrentCulture.Name}");

        // Operating System
        Console.WriteLine("\n--- Operating System ---");
        Console.WriteLine($"OS:                 {RuntimeInformation.OSDescription}");
        Console.WriteLine($"OS Architecture:    {RuntimeInformation.OSArchitecture}");
        Console.WriteLine($"64-bit OS:          {Environment.Is64BitOperatingSystem}");

        // Hardware
        Console.WriteLine("\n--- Hardware ---");
        Console.WriteLine($"CPU Cores:          {Environment.ProcessorCount}");
        Console.WriteLine($"Available RAM:      {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024 / 1024} MB");

        // .NET Runtime
        Console.WriteLine("\n--- Runtime ---");
        Console.WriteLine($".NET Version:       {Environment.Version}");
        Console.WriteLine($"Framework:          {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"Process Architecture: {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"64-bit Process:     {Environment.Is64BitProcess}");

        // Process Information
        Console.WriteLine("\n--- Process ---");
        Console.WriteLine($"Process ID:         {process.Id}");
        Console.WriteLine($"Process Name:       {process.ProcessName}");
        Console.WriteLine($"Start Time:         {process.StartTime:yyyy-MM-dd HH:mm:ss}");
        Console.WriteLine($"Thread ID:          {Thread.CurrentThread.ManagedThreadId}");
        Console.WriteLine($"Working Set:        {process.WorkingSet64 / 1024 / 1024} MB");
        Console.WriteLine($"Private Memory:     {process.PrivateMemorySize64 / 1024 / 1024} MB");
        Console.WriteLine($"Virtual Memory:     {process.VirtualMemorySize64 / 1024 / 1024} MB");
        Console.WriteLine($"CPU Time:           {process.TotalProcessorTime}");

        // Application
        Console.WriteLine("\n--- Application ---");
        Console.WriteLine($"App Path:           {Environment.ProcessPath}");
        Console.WriteLine($"Base Directory:     {AppContext.BaseDirectory}");
        Console.WriteLine($"Current Directory:  {Environment.CurrentDirectory}");
        Console.WriteLine($"Command Line:       {Environment.CommandLine}");

        // Garbage Collection
        Console.WriteLine("\n--- Memory / GC ---");
        Console.WriteLine($"GC Memory:          {GC.GetTotalMemory(false) / 1024 / 1024} MB");
        Console.WriteLine($"GC Gen 0:           {GC.CollectionCount(0)}");
        Console.WriteLine($"GC Gen 1:           {GC.CollectionCount(1)}");
        Console.WriteLine($"GC Gen 2:           {GC.CollectionCount(2)}");

        Console.WriteLine("\n=========================================");
    }

    [STAThread]
    public static void Main(string[] args)
    {


        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        Directory.CreateDirectory(logDir); // Safe to call even if the folder already exists

        string logFile = Path.Combine(
            logDir,
            $"log_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt"
        );

        var fileWriter = new StreamWriter(logFile, append: true)
        {
            AutoFlush = true
        };

        var originalOutput = Console.Out;

        var multiWriter = new MultiTextWriter(originalOutput, fileWriter);

        Console.SetOut(multiWriter);

        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
        {
            try
            {
                Exception ex = (Exception)args.ExceptionObject;
                string[] crashText = new string[]
                {
                    "Sorry, this one is on me.",
                    "Better fix this!",
                    "Task failed successfully.",
                    "I'm not saying it was aliens, but...",
                    "Everything is fine. Totally fine. *nervous sweating*",
                    "Houston, we have a problem.",
                    "Quick, act like nobody saw that!",
                    "It worked on my machine!",
                    "I need a coffee break after that one.",
                    "Something broke. Send help (and snacks).",
                    "Congratulations, you found a secret feature!",
                    "My bad. Let's pretend this never happened.",
                    "Hold on, let me just sweep this under the rug...",
                    "A wild exception appeared! It's super effective!",
                    "Look away, I'm hideous!"
                };

                Console.WriteLine("------ Spiek Crash Report -----");
                Console.WriteLine("// " + crashText[Random.Shared.Next(0, crashText.Length)]);
                Console.WriteLine($"[FATAL CRASH] {DateTime.Now}: {ex}");

                DeviceLogs();

                fileWriter?.Flush();
                fileWriter?.Dispose();

                // Use the full, properly formatted Windows path
                Process.Start(new ProcessStartInfo
                {
                    FileName = Path.GetFullPath(logFile),
                    UseShellExecute = true
                });

                Application.Exit();
            }
            catch (Exception crashEx)
            {
                // Fallback popup if something inside the crash handler itself fails
                MessageBox.Show($"Crash handler failed: {crashEx.Message}\nLog saved to: {logFile}");
            }
        };



        DeviceLogs();

        Console.WriteLine("[Spiek] Launching VR Dependencies and Tools...");
        string dafBrush = Path.Combine(AppContext.BaseDirectory, "resources", "programs", "daf-brush.py");
        if (File.Exists(dafBrush))
        {
            Console.WriteLine("[Daf Brush] Found! Starting...");
            KillProcessOnPort(7777);
            Thread thr = new Thread(() =>
            {
                try
                {
                    var start = new ProcessStartInfo
                    {
                        FileName = "python",
                        Arguments = $"\"{dafBrush}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };

                    using var process = new Process { StartInfo = start, EnableRaisingEvents = true };
                    process.OutputDataReceived += (_, args) =>
                    {
                        if (args.Data != null)
                            Console.WriteLine($"[Daf Brush Output] {args.Data}");
                    };
                    process.ErrorDataReceived += (_, args) =>
                    {
                        if (args.Data != null)
                            Console.WriteLine($"[Daf Brush Error] {args.Data}");
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                }
                catch (Exception e)
                {
                    Console.WriteLine($"[Daf Brush] could not be started because: {e}");
                }
            });
            thr.Name = "Daf Brush Server";
            thr.Start();
        }
        else
        {
            Console.WriteLine("[Daf Brush] Missing, Ignoring.");
        }

        Console.WriteLine("[Spiek] Welcome to Spiek!");

        ProcessOptimizer.DisableBackgroundThrottling();

        Console.WriteLine("[Spiek] Setting up UI settings.");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.SetDefaultFont(new Font("Segoe UI", 9f));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Length > 0 && args[0] == "--dummy")
        {
            Application.Run(new Form());

            return;
        }

        Console.WriteLine("[Spiek] Loading Font.");
        Theme.LoadFont();
        questDiscover = new MetaQuestDiscover();
        QuestDiscoverLegacy = new MetaQuestDiscoverLegacy();

        QuestDiscoverLegacy.QuestConnected += () =>
        {
            List<string>? serials = MetaQuestUtilities.GetMetaQuestUsbDevices();

            if (serials == null)
            {
                DialogManager.DIALOG_Error("ADB failed to get a list of USB serials. Is it installed?");
                return;
            }

            foreach (string serial in serials)
            {
                Console.WriteLine(
                $"[USB] Discovered a Meta Quest serial on USB!");

                MainForm.GetInstance().AddDevice(new MetaQuest(serial));
            }
        };

        Console.WriteLine("[Spiek] Starting Legacy Quest Discovery");
        QuestDiscoverLegacy.Start();

        questDiscover.OnMessage += (result) =>
        {
            Console.WriteLine($"[Network] {result}");

            string[] args = result.message.Split("_");

            if (args.Length < 4 ||
                args[0] != "QUEST" ||
                args[1] != "DebugPort")
                return;

            MetaQuest questVRDevice = new MetaQuest(args[2]);
            questVRDevice.SetInternetAddress(result.ip, int.Parse(args[3]));

            Console.WriteLine(
                $"[Network] Discovered a Meta Quest serial at {result.ip}");

            MainForm.GetInstance().AddDevice(questVRDevice);
        };

        Console.WriteLine("[Spiek] Starting Modern Quest Discovery");
        questDiscover.Start();

        try
        {
            Console.WriteLine("[Spiek] Creating Window");
            _dontDestroyPls = new MainForm();
            Console.WriteLine("[Spiek] Opening Window...");
            Application.Run(_dontDestroyPls.GetForm());
        }
        catch (Exception e)
        {
            Console.WriteLine($"[Spiek] Opening Window Error: {e}");
        }
    }
}
