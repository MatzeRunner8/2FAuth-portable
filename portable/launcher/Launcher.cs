// 2FAuth portabel (jb) - Startprogramm
// Startet den PHP-Webserver nur auf 127.0.0.1, legt beim ersten Start den Datenordner an
// und sitzt danach als Symbol im Infobereich. Beenden beendet auch den Server.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TwoFAuthPortable
{
    internal static class Program
    {
        public const string Version = "9.1.0+de.1";
        public const string Title = "2FAuth";

        // --ohne-browser: Server starten, aber keinen Browser öffnen (für Tests)
        public static bool NoBrowser;

        [STAThread]
        private static int Main(string[] args)
        {
            NoBrowser = Array.Exists(args, a => string.Equals(a, "--ohne-browser", StringComparison.OrdinalIgnoreCase));
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string mutexName = "Local\\2FAuthPortable_" + ShortHash(baseDir.ToLowerInvariant());

            bool createdNew;
            using (var mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Läuft schon: nur den Browser öffnen
                    var ini = IniFile.Load(Path.Combine(baseDir, "Daten", "2FAuth.ini"));
                    if (!NoBrowser) Launcher.OpenBrowser(Launcher.ReadPort(ini));
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var launcher = new Launcher(baseDir))
                {
                    if (!launcher.Start())
                    {
                        return 1;
                    }
                    Application.Run(launcher);
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        internal static string ShortHash(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }

    internal sealed class Launcher : ApplicationContext
    {
        private const int DefaultPort = 8079;

        private readonly string baseDir;
        private readonly string appDir;
        private readonly string phpDir;
        private readonly string phpExe;
        private readonly string dataDir;
        private readonly string logDir;
        private int port;
        private Process server;
        private IntPtr job = IntPtr.Zero;
        private NotifyIcon tray;
        private bool exiting;
        private readonly object logLock = new object();

        public Launcher(string baseDir)
        {
            this.baseDir = baseDir;
            appDir = Path.Combine(baseDir, "app");
            phpDir = Path.Combine(baseDir, "php");
            phpExe = Path.Combine(phpDir, "php.exe");
            dataDir = Path.Combine(baseDir, "Daten");
            logDir = Path.Combine(dataDir, "storage", "logs");
        }

        private string Url { get { return "http://localhost:" + port; } }

        public bool Start()
        {
            try
            {
                if (!File.Exists(phpExe) || !File.Exists(Path.Combine(appDir, "artisan")))
                {
                    Fail("Die Programmdateien sind unvollständig (Ordner \"php\" oder \"app\" fehlt).");
                    return false;
                }

                var ini = PrepareDataFolder();
                port = ReadPort(ini);

                if (!PortIsFree(port))
                {
                    Fail("Der Port " + port + " ist schon belegt.\n\nIn der Datei\n" +
                         Path.Combine(dataDir, "2FAuth.ini") + "\nkann ein anderer Port eingetragen werden.");
                    return false;
                }

                CreateTray();
                tray.Text = Program.Title + " startet …";

                job = JobObject.CreateKillOnClose();

                // Eine früher zwischengespeicherte Konfiguration enthält feste Pfade - immer frisch laden
                TryDelete(Path.Combine(appDir, "bootstrap", "cache", "config.php"));

                string output;
                if (RunArtisan(out output, "migrate", "--force", "--no-interaction") != 0)
                {
                    Fail("Die Datenbank konnte nicht vorbereitet werden.\n\n" + Tail(output));
                    return false;
                }

                if (!File.Exists(Path.Combine(dataDir, "storage", "oauth-private.key")))
                {
                    if (RunArtisan(out output, "passport:keys", "--no-interaction") != 0)
                    {
                        Fail("Die Schlüssel für die Anmeldung konnten nicht erzeugt werden.\n\n" + Tail(output));
                        return false;
                    }
                }

                StartServer();

                if (!WaitForServer(TimeSpan.FromSeconds(15)))
                {
                    Fail("Der 2FAuth-Server antwortet nicht.\n\nDetails stehen in\n" + Path.Combine(logDir, "server.log"));
                    return false;
                }

                tray.Text = Program.Title + " " + Program.Version + " – Port " + port;
                if (!Program.NoBrowser) OpenBrowser(port);
                return true;
            }
            catch (Exception ex)
            {
                Fail("Unerwarteter Fehler beim Start:\n\n" + ex.Message);
                return false;
            }
        }

        // ---------------------------------------------------------------- Datenordner

        private IniFile PrepareDataFolder()
        {
            string[] dirs =
            {
                dataDir,
                Path.Combine(dataDir, "storage", "app", "public", "icons"),
                Path.Combine(dataDir, "storage", "app", "logos"),
                Path.Combine(dataDir, "storage", "app", "temp"),
                Path.Combine(dataDir, "storage", "app", "iconPacks"),
                Path.Combine(dataDir, "storage", "framework", "cache", "data"),
                Path.Combine(dataDir, "storage", "framework", "sessions"),
                Path.Combine(dataDir, "storage", "framework", "views"),
                logDir,
            };
            foreach (string d in dirs) Directory.CreateDirectory(d);

            // Grundausstattung aus app\storage übernehmen (z. B. das Platzhalter-Icon noicon.svg),
            // vorhandene Dateien bleiben unangetastet
            CopyMissing(Path.Combine(appDir, "storage"), Path.Combine(dataDir, "storage"));

            string iniPath = Path.Combine(dataDir, "2FAuth.ini");
            if (!File.Exists(iniPath))
            {
                File.WriteAllText(iniPath,
                    "; 2FAuth portabel - Einstellungen des Startprogramms\r\n" +
                    "; Port, auf dem 2FAuth unter http://localhost:<Port> erreichbar ist.\r\n" +
                    "; Nach einer Änderung sind Passkeys (WebAuthn) an die neue Adresse neu zu binden.\r\n" +
                    "[2FAuth]\r\n" +
                    "Port=" + DefaultPort + "\r\n", new UTF8Encoding(false));
            }

            string envPath = Path.Combine(dataDir, ".env");
            if (!File.Exists(envPath))
            {
                File.WriteAllText(envPath, BuildEnv(), new UTF8Encoding(false));
            }

            string db = Path.Combine(dataDir, "database.sqlite");
            if (!File.Exists(db))
            {
                File.WriteAllBytes(db, new byte[0]);
            }

            return IniFile.Load(iniPath);
        }

        private static void CopyMissing(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                string name = Path.GetFileName(file);
                if (name.Equals(".gitignore", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(to, name);
                if (!File.Exists(target)) File.Copy(file, target);
            }
            foreach (string dir in Directory.GetDirectories(from))
            {
                CopyMissing(dir, Path.Combine(to, Path.GetFileName(dir)));
            }
        }

        private static string BuildEnv()
        {
            byte[] key = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);

            return
                "# 2FAuth portabel - Einstellungen der Anwendung\r\n" +
                "# Alle Möglichkeiten: https://docs.2fauth.app/getting-started/config/env-vars/\r\n" +
                "# APP_URL, die Datenbank und der Datenordner werden von 2FAuth.exe bei jedem Start gesetzt.\r\n" +
                "#\r\n" +
                "# APP_KEY ist der Schlüssel, mit dem die 2FA-Geheimnisse in der Datenbank verschlüsselt werden.\r\n" +
                "# Nie ändern oder löschen - ohne ihn sind die gespeicherten Konten verloren.\r\n" +
                "APP_NAME=2FAuth\r\n" +
                "APP_ENV=production\r\n" +
                "APP_KEY=base64:" + Convert.ToBase64String(key) + "\r\n" +
                "APP_DEBUG=false\r\n" +
                "APP_TIMEZONE=UTC\r\n" +
                "# Sprache, wenn der Browser keine unterstützte Sprache meldet\r\n" +
                "APP_FALLBACK_LOCALE=de\r\n" +
                "SITE_OWNER=\r\n" +
                "\r\n" +
                "LOG_CHANNEL=daily\r\n" +
                "LOG_LEVEL=notice\r\n" +
                "CACHE_STORE=file\r\n" +
                "SESSION_DRIVER=file\r\n" +
                "QUEUE_CONNECTION=sync\r\n" +
                "BROADCAST_DRIVER=log\r\n" +
                "MAIL_MAILER=log\r\n" +
                "\r\n" +
                "AUTHENTICATION_GUARD=web-guard\r\n" +
                "WEBAUTHN_NAME=2FAuth\r\n" +
                "WEBAUTHN_USER_VERIFICATION=preferred\r\n" +
                "TRUSTED_PROXIES=null\r\n" +
                "CONTENT_SECURITY_POLICY=true\r\n" +
                "\r\n" +
                "# Voreinstellungen für neue Benutzer (jeder kann sie in den Optionen ändern)\r\n" +
                "USERPREF_DEFAULT__LANG=de\r\n" +
                "USERPREF_DEFAULT__TIMEZONE=Europe/Berlin\r\n" +
                "USERPREF_DEFAULT__GET_OFFICIAL_ICONS=false\r\n";
        }

        internal static int ReadPort(IniFile ini)
        {
            int p;
            if (int.TryParse(ini.Get("Port", DefaultPort.ToString()), out p) && p > 1023 && p < 65536) return p;
            return DefaultPort;
        }

        // ---------------------------------------------------------------- PHP

        private void ApplyEnvironment(ProcessStartInfo psi)
        {
            var env = psi.EnvironmentVariables;
            env["PHPRC"] = phpDir;
            env.Remove("PHP_INI_SCAN_DIR");
            env["TWOFAUTH_DATA_DIR"] = dataDir;
            env["TWOFAUTH_PORTABLE"] = "true";
            env["TWOFAUTH_ALLOWED_HOSTS"] = "localhost:" + port + ",127.0.0.1:" + port;
            env["APP_URL"] = Url;
            env["DB_CONNECTION"] = "sqlite";
            env["DB_DATABASE"] = Path.Combine(dataDir, "database.sqlite");
        }

        private int RunArtisan(out string output, params string[] args)
        {
            var psi = new ProcessStartInfo(phpExe)
            {
                Arguments = Quote(Path.Combine(appDir, "artisan")) + " " + string.Join(" ", args),
                WorkingDirectory = appDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            ApplyEnvironment(psi);

            using (var p = Process.Start(psi))
            {
                JobObject.Assign(job, p);
                var err = p.StandardError.ReadToEndAsync();
                string stdout = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                output = stdout + err.Result;
                Log("start.log", "artisan " + string.Join(" ", args) + " -> " + p.ExitCode + "\r\n" + output.Trim());
                return p.ExitCode;
            }
        }

        private void StartServer()
        {
            var psi = new ProcessStartInfo(phpExe)
            {
                Arguments = "-S 127.0.0.1:" + port +
                            " -t " + Quote(Path.Combine(appDir, "public")) +
                            " " + Quote(Path.Combine(appDir, "portable", "router.php")),
                WorkingDirectory = appDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            ApplyEnvironment(psi);

            server = new Process { StartInfo = psi, EnableRaisingEvents = true };
            server.OutputDataReceived += OnServerOutput;
            server.ErrorDataReceived += OnServerOutput;
            server.Exited += OnServerExited;
            server.Start();
            JobObject.Assign(job, server);
            server.BeginOutputReadLine();
            server.BeginErrorReadLine();
        }

        private void OnServerOutput(object sender, DataReceivedEventArgs e)
        {
            // Zugriffszeilen ("Accepted", "[200]: GET /…") werden verworfen, nur PHP-Meldungen gespeichert
            if (e.Data != null && e.Data.IndexOf("PHP ", StringComparison.Ordinal) >= 0)
            {
                Log("server.log", e.Data);
            }
        }

        private void OnServerExited(object sender, EventArgs e)
        {
            if (exiting) return;
            if (tray != null && tray.ContextMenuStrip != null && tray.ContextMenuStrip.IsHandleCreated)
            {
                tray.ContextMenuStrip.BeginInvoke(new Action(() => ServerDied()));
            }
            else
            {
                ServerDied();
            }
        }

        private void ServerDied()
        {
            if (exiting) return;
            MessageBox.Show("Der 2FAuth-Server wurde unerwartet beendet.\n\nDetails stehen in\n" +
                            Path.Combine(logDir, "server.log"), Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            ExitThread();
        }

        private bool WaitForServer(TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < timeout)
            {
                if (server.HasExited) return false;
                try
                {
                    using (var client = new TcpClient())
                    {
                        var ar = client.BeginConnect(IPAddress.Loopback, port, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(300) && client.Connected)
                        {
                            client.EndConnect(ar);
                            return true;
                        }
                    }
                }
                catch (SocketException)
                {
                }
                Thread.Sleep(150);
            }
            return false;
        }

        private static bool PortIsFree(int p)
        {
            try
            {
                var l = new TcpListener(IPAddress.Loopback, p);
                l.Start();
                l.Stop();
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- Infobereich

        private void CreateTray()
        {
            var menu = new ContextMenuStrip();
            var open = new ToolStripMenuItem("2FAuth öffnen", null, (s, e) => OpenBrowser(port));
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripMenuItem("Datenordner öffnen", null, (s, e) => OpenFolder(dataDir)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Beenden", null, (s, e) => ExitThread()));
            // Handle jetzt anlegen, damit Ereignisse aus anderen Threads hierher wechseln können
            IntPtr unused = menu.Handle;

            Icon icon = null;
            try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            tray = new NotifyIcon
            {
                Icon = icon ?? SystemIcons.Application,
                ContextMenuStrip = menu,
                Visible = true,
                Text = Program.Title,
            };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenBrowser(port); };
        }

        internal static void OpenBrowser(int port)
        {
            try
            {
                Process.Start(new ProcessStartInfo("http://localhost:" + port + "/") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Der Browser konnte nicht geöffnet werden:\n" + ex.Message, Program.Title,
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void OpenFolder(string dir)
        {
            try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch { }
        }

        protected override void ExitThreadCore()
        {
            exiting = true;
            StopServer();
            if (tray != null) tray.Visible = false;
            base.ExitThreadCore();
        }

        private void StopServer()
        {
            try
            {
                if (server != null && !server.HasExited)
                {
                    server.Kill();
                    server.WaitForExit(3000);
                }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                exiting = true;
                StopServer();
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
                if (job != IntPtr.Zero) { JobObject.Close(job); job = IntPtr.Zero; }
            }
            base.Dispose(disposing);
        }

        // ---------------------------------------------------------------- Hilfen

        private void Fail(string message)
        {
            exiting = true;
            if (tray != null) tray.Visible = false;
            Log("start.log", "FEHLER: " + message);
            MessageBox.Show(message, Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void Log(string file, string text)
        {
            try
            {
                lock (logLock)
                {
                    Directory.CreateDirectory(logDir);
                    string path = Path.Combine(logDir, file);
                    var fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        TryDelete(path + ".1");
                        File.Move(path, path + ".1");
                    }
                    File.AppendAllText(path, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + text + "\r\n",
                                       new UTF8Encoding(false));
                }
            }
            catch { }
        }

        private static string Tail(string text)
        {
            text = (text ?? "").Trim();
            return text.Length > 600 ? "…" + text.Substring(text.Length - 600) : text;
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static string Quote(string s)
        {
            return "\"" + s + "\"";
        }
    }

    internal sealed class IniFile
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static IniFile Load(string path)
        {
            var ini = new IniFile();
            try
            {
                if (File.Exists(path))
                {
                    foreach (string raw in File.ReadAllLines(path))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0) ini.values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
            }
            catch { }
            return ini;
        }

        public string Get(string key, string fallback)
        {
            string v;
            return values.TryGetValue(key, out v) && v.Length > 0 ? v : fallback;
        }
    }

    // Job-Objekt: stirbt das Startprogramm, beendet Windows auch den PHP-Server
    internal static class JobObject
    {
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        public static IntPtr CreateKillOnClose()
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return IntPtr.Zero;
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref info,
                                    (uint)Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)));
            return job;
        }

        public static void Assign(IntPtr job, Process p)
        {
            if (job != IntPtr.Zero) AssignProcessToJobObject(job, p.Handle);
        }

        public static void Close(IntPtr job)
        {
            CloseHandle(job);
        }
    }
}
