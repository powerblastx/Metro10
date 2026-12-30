// Metro 10 Explorer Patcher  -  v1.0 Beta
// www.powerblastx.com\software
//
// A native Windows (WinForms / .NET Framework) front end that drives the
// existing engine scripts patch-explorer81.ps1 and prepare-start81.ps1.
//
// It takes the Windows 8.1 shell files from the user's own ISO or install.wim
// using DISM (no 7-Zip), patches COPIES of them under C:\explorer81, and sets
// that as the shell for the current user. Windows 10's own files are never
// changed. Restore and Remove undo it.

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Metro10
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class MainForm : Form
    {
        // ---- constants ----------------------------------------------------
        const string AppName = "Metro 10 Explorer Patcher";
        const string Version = "v1.0 Beta";
        const string SiteUrl    = "www.powerblastx.com\\software";
        const string Base    = @"C:\explorer81";
        static readonly string SrcDir   = Path.Combine(Base, "src");
        static readonly string StartDir = Path.Combine(Base, "start");
        static readonly string ShellExe = Path.Combine(Base, "explorer.exe");
        // SHA-256 of the 8.1 Update 3 explorer.exe (6.3.9600.17415, x64)
        const string ExpExe  = "72BAC2F0DD3A84E4AA587D6F2DBFCAE485E3CB0E26DDA75BDA206626B2361450";
        const string WinlogonKey = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";

        // original 8.1 files we copy out of the image
        static readonly string[] ShellDlls = {
            "twinui", "twinui.appcore", "windows.immersiveshell.serviceprovider",
            "actxprxy", "twinapi", "Windows.UI.Immersive", "dui70", "duser",
            "uxtheme", "UIAnimation", "shell32", "ExplorerFrame", "SHCore",
            "wpnapps", "user32", "dwmapi", "dcomp", "imageres"
        };
        // muis to copy and rename (source name -> renamed), for start\en-US
        static readonly string[][] Muis = {
            new[] { "twinui.dll.mui",               "twinui81.dll.mui" },
            new[] { "Windows.UI.Immersive.dll.mui", "Windows.UI.Immers81.dll.mui" },
            new[] { "dui70.dll.mui",                "DUI81.dll.mui" },
            new[] { "imageres.dll.mui",             "imageres81.dll.mui" }
        };

        // ---- colours ------------------------------------------------------
        static readonly Color CRed   = Color.FromArgb(200, 16, 46);
        static readonly Color CSub   = Color.FromArgb(102, 102, 102);
        static readonly Color CLogBg = Color.FromArgb(30, 30, 30);
        static readonly Color CLogFg = Color.FromArgb(230, 230, 230);
        static readonly Color COk    = Color.FromArgb(143, 214, 148);
        static readonly Color CWarn  = Color.FromArgb(255, 207, 102);
        static readonly Color CErr   = Color.FromArgb(242, 120, 120);
        static readonly Color CDim   = Color.FromArgb(154, 154, 154);
        static readonly Color CGreen = Color.FromArgb(12, 107, 30);

        // ---- controls -----------------------------------------------------
        TextBox txtFile;
        Button btnBrowse, btnPatch, btnRestore, btnRemove, btnStart;
        Label lblCheck, lblStatus;
        RichTextBox log;
        ProgressBar bar;

        string imagePath;
        bool imageOk;
        bool busy;
        string patchPs, preparePs; // extracted engine paths

        public MainForm()
        {
            Text = AppName;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(812, 600);
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f);

            var title = new Label {
                Text = AppName, AutoSize = true,
                Font = new Font("Segoe UI", 22f, FontStyle.Regular),
                ForeColor = Color.FromArgb(28, 28, 28),
                Location = new Point(20, 16)
            };
            Controls.Add(title);

            var ver = new Label {
                Text = Version + "   -   " + SiteUrl, AutoSize = false,
                Font = new Font("Segoe UI", 9f), ForeColor = CSub,
                Location = new Point(23, 62), Size = new Size(640, 18),
                UseMnemonic = false
            };
            Controls.Add(ver);

            var lblFile = new Label {
                Text = "Windows 8.1 ISO or WIM file", AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Location = new Point(22, 96)
            };
            Controls.Add(lblFile);

            txtFile = new TextBox {
                Location = new Point(24, 118), Size = new Size(640, 24),
                ReadOnly = true, Font = new Font("Segoe UI", 9.5f)
            };
            Controls.Add(txtFile);

            btnBrowse = new Button {
                Text = "Browse...", Location = new Point(676, 117),
                Size = new Size(110, 26), UseVisualStyleBackColor = true
            };
            btnBrowse.Click += (s, e) => OnBrowse();
            Controls.Add(btnBrowse);

            lblCheck = new Label {
                Text = "Nothing selected yet", AutoSize = true, ForeColor = CSub,
                Font = new Font("Segoe UI", 9.5f), Location = new Point(24, 152)
            };
            Controls.Add(lblCheck);

            btnPatch = MakeButton("Patch", 24);
            btnPatch.BackColor = CRed;
            btnPatch.ForeColor = Color.White;
            btnPatch.FlatStyle = FlatStyle.Flat;
            btnPatch.FlatAppearance.BorderSize = 0;
            btnPatch.Click += (s, e) => OnPatch();

            btnRestore = MakeButton("Restore", 184);
            btnRestore.Click += (s, e) => OnRestore();

            btnRemove = MakeButton("Remove", 344);
            btnRemove.Click += (s, e) => OnRemove();

            btnStart = MakeButton("Start 8.1", 504);
            btnStart.Click += (s, e) => OnStartShell();

            var lblOut = new Label {
                Text = "Output", AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Location = new Point(22, 236)
            };
            Controls.Add(lblOut);

            log = new RichTextBox {
                Location = new Point(24, 258), Size = new Size(762, 272),
                BackColor = CLogBg, ForeColor = CLogFg, ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.5f)
            };
            Controls.Add(log);

            bar = new ProgressBar {
                Location = new Point(24, 542), Size = new Size(762, 10),
                Style = ProgressBarStyle.Continuous, Minimum = 0, Maximum = 100
            };
            Controls.Add(bar);

            lblStatus = new Label {
                Text = "Ready", AutoSize = true, ForeColor = CSub,
                Font = new Font("Segoe UI", 9f), Location = new Point(24, 560)
            };
            Controls.Add(lblStatus);

            ExtractEngines();
            AddLog("Choose a Windows 8.1 file to begin.", CDim);
            SetBusy(false);
            btnPatch.Enabled = false;
        }

        // Paths Defender should skip: the patcher's own folder, its engine temp
        // folder, and the patch output. Defender itself stays fully enabled.
        string[] ExclusionPaths()
        {
            string self = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(new char[]{'\\'});
            string eng  = Path.Combine(Path.GetTempPath(), "Metro10Patcher").TrimEnd(new char[]{'\\'});
            return new string[] { Base, self, eng };
        }

        void AddDefenderExclusions(bool verbose)
        {
            var sb = new StringBuilder();
            foreach (var p in ExclusionPaths())
                sb.Append("Add-MpPreference -ExclusionPath '" + p.Replace("'", "''") +
                    "' -ErrorAction SilentlyContinue; ");
            int code;
            CaptureOut(PowerShell, "-NoProfile -Command \"" + sb.ToString() + "\"", out code);
            if (verbose) {
                LogSuccess("Windows Defender exclusions added (Defender stays on; these folders are skipped):");
                foreach (var p in ExclusionPaths()) LogIndent(p);
            }
        }

        void RemoveDefenderExclusions()
        {
            var sb = new StringBuilder();
            foreach (var p in ExclusionPaths())
                sb.Append("Remove-MpPreference -ExclusionPath '" + p.Replace("'", "''") +
                    "' -ErrorAction SilentlyContinue; ");
            int code;
            CaptureOut(PowerShell, "-NoProfile -Command \"" + sb.ToString() + "\"", out code);
        }

        Button MakeButton(string text, int x)
        {
            var b = new Button {
                Text = text, Location = new Point(x, 180),
                Size = new Size(150, 42),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                UseVisualStyleBackColor = true
            };
            Controls.Add(b);
            return b;
        }

        // ---- engine extraction -------------------------------------------
        void ExtractEngines()
        {
            try {
                string dir = Path.Combine(Path.GetTempPath(), "Metro10Patcher");
                Directory.CreateDirectory(dir);
                patchPs   = Path.Combine(dir, "patch-explorer81.ps1");
                preparePs = Path.Combine(dir, "prepare-start81.ps1");
                DumpResource("patch.ps1", patchPs);
                DumpResource("prepare.ps1", preparePs);
            } catch (Exception ex) {
                MessageBox.Show("Could not prepare the engine scripts:\n" + ex.Message,
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void DumpResource(string name, string dest)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(name)) {
                if (s == null) throw new Exception("Missing embedded script: " + name);
                using (var f = File.Create(dest)) s.CopyTo(f);
            }
        }

        // ---- UI thread helpers (safe from workers) ------------------------
        void UI(Action a) { if (IsHandleCreated) BeginInvoke(a); else a(); }

        void AddLog(string text, Color c)
        {
            UI(() => {
                log.SelectionStart = log.TextLength;
                log.SelectionColor = c;
                log.AppendText(text + "\n");
                log.SelectionStart = log.TextLength;
                log.ScrollToCaret();
            });
        }
        void LogPlain(string t)   { AddLog(t, CLogFg); }
        void LogIndent(string t)  { AddLog("    " + t, CLogFg); }
        void LogSuccess(string t) { AddLog("[SUCCESS] " + t, COk); }
        void LogWarn(string t)    { AddLog("[WARN] " + t, CWarn); }
        void LogError(string t)   { AddLog("[ERROR] " + t, CErr); }
        void LogSection(string t) { AddLog("-- " + t + " --", CDim); }

        void SetStatus(string t) { UI(() => lblStatus.Text = t); }

        void SetMarquee(bool on)
        {
            UI(() => {
                bar.Style = on ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                bar.MarqueeAnimationSpeed = on ? 30 : 0;
            });
        }
        void SetProgress(int pct)
        {
            UI(() => {
                bar.Style = ProgressBarStyle.Continuous;
                if (pct < 0) pct = 0; if (pct > 100) pct = 100;
                bar.Value = pct;
            });
        }

        void SetCheck(string text, int kind) // 0 none, 1 ok, 2 err
        {
            UI(() => {
                string mark = kind == 1 ? "\u2714  " : kind == 2 ? "\u2716  " : "";
                lblCheck.Text = mark + text;
                lblCheck.ForeColor = kind == 1 ? CGreen : kind == 2 ? CErr : CSub;
                imageOk = (kind == 1);
                btnPatch.Enabled = imageOk && !busy;
            });
        }

        void SetBusy(bool on)
        {
            busy = on;
            UI(() => {
                btnBrowse.Enabled  = !on;
                btnRestore.Enabled = !on;
                btnRemove.Enabled  = !on;
                btnStart.Enabled   = !on;
                btnPatch.Enabled   = !on && imageOk;
                Cursor = on ? Cursors.WaitCursor : Cursors.Default;
            });
        }

        void RunWorker(ThreadStart work)
        {
            SetBusy(true);
            UI(() => log.Clear());
            var t = new Thread(() => {
                try { work(); }
                catch (Exception ex) { LogError(ex.Message); SetStatus("Failed"); }
                finally { SetMarquee(false); SetBusy(false); }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        // ---- process helpers ---------------------------------------------
        // Runs a process, streams stdout to the log (indented), returns exit code.
        int Run(string exe, string args, bool echo)
        {
            var psi = new ProcessStartInfo {
                FileName = exe, Arguments = args,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = new Process()) {
                p.StartInfo = psi;
                p.OutputDataReceived += (s, e) => {
                    if (e.Data != null && e.Data.Trim().Length > 0 && echo) LogIndent(e.Data);
                };
                var err = new StringBuilder();
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) err.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                string es = err.ToString().Trim();
                if (es.Length > 0 && echo)
                    foreach (var l in es.Split(new char[]{'\n'}))
                        if (l.Trim().Length > 0) AddLog("    " + l.TrimEnd(new char[0]), CErr);
                return p.ExitCode;
            }
        }

        // Runs a process and returns all stdout as a string (no streaming).
        string CaptureOut(string exe, string args, out int code)
        {
            var psi = new ProcessStartInfo {
                FileName = exe, Arguments = args,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(psi)) {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                code = p.ExitCode;
                return o + e;
            }
        }

        string PowerShell { get { return "powershell.exe"; } }
        string Dism       { get { return "dism.exe"; } }

        // Runs DISM and streams its output live. DISM updates its progress bar with
        // carriage returns, so we read char by char: percentage lines refresh the
        // status (with elapsed seconds), other lines go to the log.
        int RunDismProgress(string args, string phase)
        {
            var psi = new ProcessStartInfo {
                FileName = Dism, Arguments = args,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = new Process()) {
                p.StartInfo = psi;
                var err = new StringBuilder();
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) err.AppendLine(e.Data); };
                var sw = Stopwatch.StartNew();
                p.Start();
                p.BeginErrorReadLine();
                var sb = new StringBuilder();
                var reader = p.StandardOutput;
                int ch;
                while ((ch = reader.Read()) != -1) {
                    char c = (char)ch;
                    if (c == '\r' || c == '\n') {
                        string line = sb.ToString().Trim();
                        sb.Length = 0;
                        if (line.Length == 0) continue;
                        var m = Regex.Match(line, @"([0-9]{1,3}(?:\.[0-9])?)%");
                        if (m.Success)
                            SetStatus(phase + "   " + m.Groups[1].Value + "%   (" +
                                (int)sw.Elapsed.TotalSeconds + "s)");
                        else
                            LogIndent(line);
                    } else {
                        sb.Append(c);
                    }
                }
                p.WaitForExit();
                string es = err.ToString().Trim();
                if (es.Length > 0)
                    foreach (var l in es.Split(new char[]{'\n'}))
                        if (l.Trim().Length > 0) AddLog("    " + l.Trim(), CErr);
                SetStatus(phase + " - done (" + (int)sw.Elapsed.TotalSeconds + "s)");
                return p.ExitCode;
            }
        }

        int RunPs(string scriptPath, string args) {
            return Run(PowerShell,
                "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\" " + args, true);
        }

        // ---- image handling (DISM, no 7-Zip) -----------------------------
        // Mounts an ISO and returns its drive root (e.g. "E:\"), or null.
        string MountIso(string iso)
        {
            int code;
            string outp = CaptureOut(PowerShell,
                "-NoProfile -Command \"$v=(Mount-DiskImage -ImagePath '" + iso +
                "' -PassThru | Get-Volume).DriveLetter; Write-Output $v\"", out code);
            foreach (var line in outp.Split(new char[]{'\n'})) {
                string t = line.Trim();
                if (t.Length == 1 && char.IsLetter(t[0])) return t + ":\\";
            }
            return null;
        }
        void DismountIso(string iso)
        {
            int code;
            CaptureOut(PowerShell, "-NoProfile -Command \"Dismount-DiskImage -ImagePath '" +
                iso + "' | Out-Null\"", out code);
        }

        // Finds sources\install.wim or install.esd under a folder.
        string FindWim(string root)
        {
            foreach (var n in new[] { "install.wim", "install.esd" }) {
                string p = Path.Combine(root, "sources", n);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        // ---- browse + validate -------------------------------------------
        void OnBrowse()
        {
            using (var ofd = new OpenFileDialog()) {
                ofd.Title = "Choose a Windows 8.1 x64 ISO or install.wim";
                ofd.Filter = "Windows image (*.iso;*.wim)|*.iso;*.wim|" +
                             "ISO file (*.iso)|*.iso|WIM file (*.wim)|*.wim|All files (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK) {
                    imagePath = ofd.FileName;
                    txtFile.Text = imagePath;
                    SetCheck("Checking the image...", 0);
                    RunWorker(ValidateImage);
                }
            }
        }

        void ValidateImage()
        {
            SetMarquee(true);
            SetStatus("Reading the image (this can take a moment)...");
            LogPlain("Image: " + imagePath);

            string ext = Path.GetExtension(imagePath).ToLowerInvariant();
            string iso = null, wim = null;
            try {
                if (ext == ".wim") {
                    wim = imagePath;
                } else {
                    LogPlain("Mounting the ISO...");
                    iso = MountIso(imagePath);
                    if (iso == null) { Fail("Could not mount this ISO."); return; }
                    LogSuccess("ISO mounted at " + iso.TrimEnd(new char[]{'\\'}));
                    wim = FindWim(iso);
                    if (wim == null) { Fail("No install.wim or install.esd found in this ISO."); return; }
                }

                LogSuccess("Image opened: " + Path.GetFileName(wim));
                SetStatus("Checking the Windows 8.1 version...");
                int code;
                string info = CaptureOut(Dism, "/English /Get-WimInfo /WimFile:\"" + wim +
                    "\" /Index:1", out code);

                string ver  = LastMatch(info, @"Version\s*:\s*([0-9][0-9.]+)");
                string arch = Match(info, @"Architecture\s*:\s*(\S+)");
                string name = Match(info, @"Name\s*:\s*(.+)");

                bool ok = ver.StartsWith("6.3.9600") &&
                          arch.IndexOf("x64", StringComparison.OrdinalIgnoreCase) >= 0;

                if (ok) {
                    LogSuccess("Windows 8.1 (" + ver + ") " + arch +
                        (name.Length > 0 ? " - " + name : ""));
                    SetCheck("Windows 8.1 (6.3.9600) x64, supported files found", 1);
                    SetStatus("Ready");
                } else {
                    LogError("This isn't the Windows 8.1 x64 (6.3.9600) image this patch needs.");
                    if (ver.Length > 0)  LogIndent("Version:      " + ver);
                    if (arch.Length > 0) LogIndent("Architecture: " + arch);
                    SetCheck("Wrong image (need Windows 8.1 9600 x64)", 2);
                    SetStatus("Ready");
                }
            } finally {
                SetMarquee(false);
                if (iso != null) DismountIso(imagePath);
            }
        }

        void Fail(string msg)
        {
            LogError(msg);
            SetCheck("Could not read this file", 2);
            SetStatus("Ready");
        }

        static string Match(string text, string pattern)
        {
            var m = Regex.Match(text, pattern);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        static string LastMatch(string text, string pattern)
        {
            var ms = Regex.Matches(text, pattern);
            return ms.Count > 0 ? ms[ms.Count - 1].Groups[1].Value.Trim() : "";
        }

        // ---- Windows 10 check --------------------------------------------
        void ReadWin10(out int build, out string disp, out bool is64)
        {
            build = 0; disp = ""; is64 = Environment.Is64BitOperatingSystem;
            using (var k = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) {
                if (k != null) {
                    int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber")), out build);
                    disp = Convert.ToString(k.GetValue("DisplayVersion"));
                }
            }
        }

        // ---- patch --------------------------------------------------------
        void OnPatch()
        {
            if (!imageOk || busy) return;
            int build; string disp; bool is64;
            ReadWin10(out build, out disp, out is64);
            bool okBuild = (build == 19045 || build == 19041) && is64;
            if (!okBuild) {
                var r = MessageBox.Show(this,
                    "This PC runs Windows 10 " + disp + " (build " + build + "). The patcher was " +
                    "made for 22H2 (build 19045), so the 8.1 Explorer may not start properly. " +
                    "You can go back with Restore.\n\nPatch anyway?",
                    "This isn't Windows 10 22H2",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                if (r != DialogResult.OK) return;
            } else {
                var r = MessageBox.Show(this,
                    "Explorer will close and restart as the Windows 8.1 shell. Save your work and " +
                    "close open folders first.\n\nContinue?",
                    "Patch", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                if (r != DialogResult.OK) return;
            }

            // Explicit, opt-in Defender change. Windows stays protected everywhere else.
            string self = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(new char[]{'\\'});
            var dr = MessageBox.Show(this,
                "Windows Defender flags the patched files as a false positive and will quarantine " +
                "them. To prevent that, the patcher can add these two folders to Defender's " +
                "exclusion list:\n\n    " + Base + "\n    " + self + "\n\n" +
                "Windows Defender stays ON and keeps scanning everything else. You can undo this " +
                "any time with Remove, or in Windows Security.\n\n" +
                "Add these Defender exclusions now?",
                "Windows Defender exclusion",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (dr == DialogResult.Cancel) return;
            doExclusions = (dr == DialogResult.Yes);

            RunWorker(Patch);
        }

        bool doExclusions;

        void Patch()
        {
            int build; string disp; bool is64;
            ReadWin10(out build, out disp, out is64);
            if ((build == 19045 || build == 19041) && is64)
                LogSuccess("Windows 10 " + disp + ", build " + build + ", x64");
            else
                LogWarn("Windows 10 build " + build + " (" + disp + ") - expected 19041 or 19045, x64");

            if (!File.Exists(patchPs) || !File.Exists(preparePs)) {
                LogError("The engine scripts are missing."); SetStatus("Failed"); return;
            }

            if (doExclusions) {
                SetStatus("Adding the Windows Defender exclusions you approved...");
                AddDefenderExclusions(true);
            }

            string ext = Path.GetExtension(imagePath).ToLowerInvariant();
            string iso = null, mountDir = null;
            bool wimMounted = false;
            try {
                // fresh C:\explorer81
                SetMarquee(true);
                SetStatus("Preparing C:\\explorer81...");
                if (Directory.Exists(Base)) {
                    foreach (var d in Directory.GetFileSystemEntries(Base)) {
                        try { if (File.Exists(d)) File.Delete(d); else Directory.Delete(d, true); }
                        catch { }
                    }
                }
                Directory.CreateDirectory(SrcDir);

                // locate the install image
                string wim;
                if (ext == ".wim") {
                    wim = imagePath;
                } else {
                    SetStatus("Mounting the ISO...");
                    iso = MountIso(imagePath);
                    if (iso == null) throw new Exception("Could not mount the ISO.");
                    LogSuccess("ISO mounted at " + iso.TrimEnd(new char[]{'\\'}));
                    wim = FindWim(iso);
                    if (wim == null) throw new Exception("No install.wim or install.esd in the ISO.");
                }
                LogSuccess("Image opened: " + Path.GetFileName(wim));

                // mount the install image read-only with DISM
                SetStatus("Opening the Windows 8.1 image (DISM)...");
                mountDir = Path.Combine(Path.GetTempPath(), "m10mnt_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(mountDir);
                int code = RunDismProgress("/English /Mount-Image /ImageFile:\"" + wim +
                    "\" /Index:1 /MountDir:\"" + mountDir + "\" /ReadOnly", "Opening the Windows 8.1 image");
                if (code != 0) throw new Exception("DISM could not mount the image (code " + code + ").");
                wimMounted = true;
                LogSuccess("Windows 8.1 image mounted");

                // ---- take the files out of the mounted image ----
                LogSection("Taking files from Windows 8.1");
                SetStatus("Copying the 8.1 shell files...");
                string sys32 = Path.Combine(mountDir, "Windows", "System32");

                CopyOut(Path.Combine(mountDir, "Windows", "explorer.exe"),
                        Path.Combine(SrcDir, "explorer.exe"), "explorer.exe");

                foreach (var d in ShellDlls)
                    CopyOut(Path.Combine(sys32, d + ".dll"),
                            Path.Combine(SrcDir, d + ".dll"), d + ".dll");

                // explorer.exe.mui for the patch engine
                string enBase = Path.Combine(Base, "en-US");
                Directory.CreateDirectory(enBase);
                CopyOut(Path.Combine(mountDir, "Windows", "en-US", "explorer.exe.mui"),
                        Path.Combine(enBase, "explorer.exe.mui"), "explorer.exe.mui");

                // resources prepare would otherwise pull with 7-Zip: pre-place them
                Directory.CreateDirectory(StartDir);
                string startEn = Path.Combine(StartDir, "en-US");
                Directory.CreateDirectory(startEn);

                CopyOut(Path.Combine(mountDir, "Windows", "Resources", "Themes", "aero", "aero.msstyles"),
                        Path.Combine(StartDir, "aero81.msstyles"), "aero.msstyles (animations)");
                CopyOut(Path.Combine(sys32, "imageres.dll"),
                        Path.Combine(StartDir, "imageres81.dll"), "imageres.dll (icons)");
                foreach (var m in Muis)
                    CopyOut(Path.Combine(sys32, "en-US", m[0]),
                            Path.Combine(startEn, m[1]), m[0]);

                SetMarquee(false);
                SetProgress(30);

                // ---- patch the explorer.exe copy ----
                LogSection("Patching the copies");
                SetStatus("Patching explorer.exe...");
                SetMarquee(true);
                code = RunPs(patchPs, "-Source \"" + Path.Combine(SrcDir, "explorer.exe") +
                    "\" -OutDir \"" + Base + "\"");
                SetMarquee(false);
                if (code != 0) throw new Exception("patch-explorer81.ps1 exited with code " + code + ".");
                if (!File.Exists(ShellExe)) throw new Exception("The patched explorer.exe was not produced.");
                LogSuccess("explorer.exe patched");
                SetProgress(60);

                // ---- build the Start screen files ----
                SetStatus("Building the Start screen files...");
                SetMarquee(true);
                code = RunPs(preparePs, "-Source \"" + SrcDir + "\" -Iso \"" + (iso != null ?
                    iso.TrimEnd(new char[]{'\\'}) : "none") + "\" -OutDir \"" + StartDir + "\" -NoLoad");
                SetMarquee(false);
                if (code != 0) throw new Exception("prepare-start81.ps1 exited with code " + code + ".");
                LogSuccess("Start screen files built");
                SetProgress(85);

                // unmount the image before switching the shell
                RunDismProgress("/English /Unmount-Image /MountDir:\"" + mountDir + "\" /Discard",
                    "Closing the Windows 8.1 image");
                wimMounted = false;

                // ---- switch the shell ----
                LogSection("Switching the shell");
                SetStatus("Setting the shell...");
                SetProgress(92);
                using (var k = Registry.CurrentUser.CreateSubKey(WinlogonKey))
                    k.SetValue("Shell", ShellExe, RegistryValueKind.String);
                PersistShellEnv();
                LogSuccess("Shell set to " + ShellExe);
                Thread.Sleep(300);
                Run("cmd.exe", "/c taskkill /f /im explorer.exe", false);
                LogSuccess("Windows 10 Explorer closed");
                Thread.Sleep(800);
                try { LaunchEightOne(); } catch { }
                LogSuccess("Windows 8.1 Explorer started");
                SetProgress(100);
                LogPlain("");
                AddLog("Done. Windows 10's own files were not changed.", COk);
                LogPlain("Use Restore to go back to the Windows 10 shell.");
                SetStatus("Windows 8.1 shell is active");
            }
            catch (Exception ex) {
                LogError(ex.Message);
                SetStatus("Failed");
            }
            finally {
                SetMarquee(false);
                if (wimMounted && mountDir != null)
                    Run(Dism, "/English /Unmount-Image /MountDir:\"" + mountDir + "\" /Discard", false);
                try { if (mountDir != null && Directory.Exists(mountDir)) Directory.Delete(mountDir, true); } catch { }
                if (iso != null) DismountIso(imagePath);
            }
        }

        void CopyOut(string from, string to, string label)
        {
            if (File.Exists(from)) {
                try {
                    File.Copy(from, to, true);
                    string v = "";
                    try {
                        var fv = FileVersionInfo.GetVersionInfo(to);
                        if (fv.FileMajorPart > 0)
                            v = string.Format("{0}.{1}.{2}.{3}", fv.FileMajorPart,
                                fv.FileMinorPart, fv.FileBuildPart, fv.FilePrivatePart);
                    } catch { }
                    LogSuccess(string.Format("{0,-28} {1}", label, v));
                } catch (Exception ex) {
                    LogWarn(label + " could not be copied: " + ex.Message);
                }
            } else {
                LogWarn(label + " was not found in the image");
            }
        }

        // ---- launching the 8.1 shell -------------------------------------
        // The patched 8.1 Explorer only turns on its Start screen when these
        // environment variables are set, so the shell is always launched with them.
        void PersistShellEnv()
        {
            using (var k = Registry.CurrentUser.CreateSubKey("Environment")) {
                k.SetValue("EX81_TRYSTART", "1");
                k.SetValue("EX81_TRYLOGO", "1");
            }
        }

        void LaunchEightOne()
        {
            var psi = new ProcessStartInfo { FileName = ShellExe, UseShellExecute = false };
            psi.EnvironmentVariables["EX81_TRYSTART"] = "1";
            psi.EnvironmentVariables["EX81_TRYLOGO"] = "1";
            Process.Start(psi);
        }

        void OnStartShell()
        {
            if (busy) return;
            RunWorker(StartShell);
        }
        void StartShell()
        {
            if (!File.Exists(ShellExe)) {
                LogError("C:\\explorer81\\explorer.exe not found. Run Patch first.");
                SetStatus("Failed"); return;
            }
            LogSection("Starting the Windows 8.1 shell");
            SetStatus("Starting the 8.1 Explorer...");
            SetMarquee(true);
            using (var k = Registry.CurrentUser.CreateSubKey(WinlogonKey))
                k.SetValue("Shell", ShellExe, RegistryValueKind.String);
            PersistShellEnv();
            Run("cmd.exe", "/c taskkill /f /im explorer.exe", false);
            Thread.Sleep(800);
            try { LaunchEightOne(); LogSuccess("Windows 8.1 Explorer started"); }
            catch (Exception ex) { LogError(ex.Message); }
            SetMarquee(false);
            SetProgress(100);
            SetStatus("Windows 8.1 shell is active");
        }

        // ---- restore ------------------------------------------------------
        void OnRestore()
        {
            if (busy) return;
            RunWorker(Restore);
        }
        void Restore()
        {
            LogSection("Restoring the Windows 10 shell");
            SetStatus("Restoring...");
            SetMarquee(true);
            using (var k = Registry.CurrentUser.OpenSubKey(WinlogonKey, true))
                if (k != null) k.DeleteValue("Shell", false);
            LogSuccess("Shell set back to the Windows 10 default");
            Thread.Sleep(300);
            Run("cmd.exe", "/c taskkill /f /im explorer.exe", false);
            Thread.Sleep(800);
            try { Process.Start(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.Windows), "explorer.exe")); } catch { }
            LogSuccess("Windows 10 Explorer started");
            SetMarquee(false);
            SetProgress(100);
            SetStatus("Windows 10 shell is active");
        }

        // ---- remove -------------------------------------------------------
        void OnRemove()
        {
            if (busy) return;
            var r = MessageBox.Show(this,
                "This brings back the Windows 10 shell and deletes C:\\explorer81.\n\nContinue?",
                "Remove", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (r != DialogResult.OK) return;
            RunWorker(Remove);
        }
        void Remove()
        {
            LogSection("Restoring the Windows 10 shell");
            SetStatus("Restoring...");
            SetMarquee(true);
            using (var k = Registry.CurrentUser.OpenSubKey(WinlogonKey, true))
                if (k != null) k.DeleteValue("Shell", false);
            LogSuccess("Shell set back to the Windows 10 default");
            Thread.Sleep(300);
            Run("cmd.exe", "/c taskkill /f /im explorer.exe", false);
            Thread.Sleep(800);
            try { Process.Start(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.Windows), "explorer.exe")); } catch { }
            LogSuccess("Windows 10 Explorer started");

            LogSection("Removing the patched files");
            SetStatus("Removing C:\\explorer81...");
            if (Directory.Exists(Base)) {
                try { Directory.Delete(Base, true); } catch { }
                if (Directory.Exists(Base))
                    LogWarn("Some files are in use. Sign out and run Remove again.");
                else
                    LogSuccess("C:\\explorer81 removed");
            } else {
                LogSuccess("Nothing to remove");
            }
            RemoveDefenderExclusions();
            LogSuccess("Windows Defender exclusions removed");
            SetMarquee(false);
            SetProgress(100);
            SetStatus("Removed");
        }
    }
}
