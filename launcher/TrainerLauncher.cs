// Xbox Game Trainer: the launcher. By edupode (https://github.com/edupode/Xbox-game-trainer).
// Licensed under the GNU GPL v3 or later with an attribution term (see LICENSE): keep the credits.
//
// Run it and it does everything, for any VIctory build:
//  - Julia's Launcher 0.3.57 and later (mod API 2): the cheats go in the mods folder beside its victory.exe and
//    the engine draws the F8 page;
//  - NV, NV-Next, Foxhound: they load every DLL of %LOCALAPPDATA%\victory\mods, so the cheats go there;
//  - any other build: while this program is open (or in the tray) it puts the cheats in the game when it starts.
//    Nothing of the build is changed; the DLL finds the game and draws the F8 page in a window of its own;
//  - builds with the F8 cheats already inside (felicienradio's, Julia's Launcher before 0.3.57) are left alone.
// When a game of another build closes, a log of it goes to edupode (on unless the player turns it off), to fix
// what breaks on PCs we do not have.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Xbox Game Trainer by edupode")]
[assembly: AssemblyDescription("Cheats for any VIctory build (F8). By edupode: github.com/edupode/Xbox-game-trainer")]
[assembly: AssemblyCompany("edupode")]
[assembly: AssemblyProduct("Xbox Game Trainer")]
[assembly: AssemblyCopyright("edupode. GPL-3.0-or-later with attribution. github.com/edupode/Xbox-game-trainer")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace XboxGameTrainer
{
    static class App
    {
        public const string Version = "1.3.0";
        public const string Repo = "edupode/Xbox-game-trainer";
        public const string Page = "https://github.com/edupode/Xbox-game-trainer";
        public const string Discord = "https://discord.gg/gtaport";
        public const string JuliasLauncher = "https://github.com/edupode/cold-project-vi/releases/latest";
        // Part of the program, shown on every screen: keep it (LICENSE, section 7(b)).
        public const string Credits = "Xbox Game Trainer by edupode - https://github.com/edupode/Xbox-game-trainer";
        public const string DllName = "victory_cheats.dll";
        // What an engine with mod API 2 carries in its program (Julia's Launcher 0.3.57 and later).
        public const string ApiMarker = "VICTORY_MOD_API=2";
        // What an engine with the F8 cheats built in carries (its mod loader's entry name).
        public const string BuiltInMarker = "victory_mod_init";
        // Where the logs of games go (the same private report box as Julia's Launcher's).
        public const string ReportEndpoint = "https://vi-hardware.edupodept.workers.dev/v1/report";

        public static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
        public static string L(string en, string pt) { return Pt ? pt : en; }

        public static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string Home { get { return Path.Combine(Local, "XboxGameTrainer"); } }
        // The folder NV, NV-Next and Foxhound load DLLs from (VICTORY_HOME moves it).
        public static string VictoryHome
        {
            get
            {
                var h = Environment.GetEnvironmentVariable("VICTORY_HOME");
                return string.IsNullOrEmpty(h) ? Path.Combine(Local, "victory") : h;
            }
        }
        public static string SharedMods { get { return Path.Combine(VictoryHome, "mods"); } }
        static string Ini { get { return Path.Combine(Home, "settings.ini"); } }

        public static string Get(string key)
        {
            try
            {
                if (!File.Exists(Ini)) return null;
                foreach (var line in File.ReadAllLines(Ini))
                {
                    int i = line.IndexOf('=');
                    if (i > 0 && line.Substring(0, i) == key) return line.Substring(i + 1);
                }
            }
            catch (Exception) { }
            return null;
        }

        public static void Set(string key, string value)
        {
            try
            {
                Directory.CreateDirectory(Home);
                var lines = File.Exists(Ini) ? File.ReadAllLines(Ini).Where(l => !l.StartsWith(key + "=")).ToList() : new List<string>();
                lines.Add(key + "=" + value);
                File.WriteAllLines(Ini, lines);
            }
            catch (Exception) { }
        }

        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2 for GitHub
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    static class Theme
    {
        public static Color Back = Color.FromArgb(18, 20, 28);
        public static Color Card = Color.FromArgb(28, 31, 43);
        public static Color Line = Color.FromArgb(48, 52, 70);
        public static Color Text = Color.FromArgb(232, 234, 242);
        public static Color Muted = Color.FromArgb(150, 156, 178);
        public static Color Green = Color.FromArgb(16, 124, 16);       // the Xbox green
        public static Color GreenLight = Color.FromArgb(92, 214, 92);
        public static Color Discord = Color.FromArgb(88, 101, 242);
        public static Color Amber = Color.FromArgb(240, 180, 60);
        public static Color Red = Color.FromArgb(232, 92, 92);
        public static Font Ui(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size, style); }
    }

    // One step of what the launcher does, drawn as a line with a state dot.
    class StepView : Control
    {
        public string Title = "", Detail = "";
        public int State; // 0 waiting, 1 working, 2 done, 3 attention, 4 failed
        public StepView() { DoubleBuffered = true; Height = 58; BackColor = Theme.Card; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Card);
            var dot = State == 2 ? Theme.GreenLight : State == 3 ? Theme.Amber : State == 4 ? Theme.Red : State == 1 ? Theme.Text : Theme.Line;
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, 16, 20, 16, 16);
            if (State == 2) using (var p = new Pen(Theme.Card, 2.2f)) g.DrawLines(p, new[] { new PointF(20, 28), new PointF(23, 31), new PointF(28, 24) });
            TextRenderer.DrawText(g, Title, Theme.Ui(10.5f, FontStyle.Bold), new Point(44, 9), Theme.Text);
            TextRenderer.DrawText(g, Detail, Theme.Ui(9f), new Rectangle(44, 31, Width - 56, 22), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    class FlatButton : Button
    {
        public FlatButton(string text, bool main)
        {
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = main ? 0 : 1;
            FlatAppearance.BorderColor = Theme.Line;
            BackColor = main ? Theme.Green : Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.Ui(10f, main ? FontStyle.Bold : FontStyle.Regular);
            Height = 40;
            Cursor = Cursors.Hand;
        }
    }

    // What a victory.exe is, read from its bytes.
    enum Build { Unknown, ModsFolder, BuiltIn, Other }

    static class Builds
    {
        static readonly Dictionary<string, Build> seen = new Dictionary<string, Build>(StringComparer.OrdinalIgnoreCase);

        public static Build Of(string exe)
        {
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return Build.Unknown;
            string key;
            try { var fi = new FileInfo(exe); key = exe + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; }
            catch (Exception) { return Build.Unknown; }
            lock (seen)
            {
                Build b;
                if (seen.TryGetValue(key, out b)) return b;
            }
            var kind = Build.Unknown;
            try
            {
                var bytes = File.ReadAllBytes(exe);
                kind = IndexOf(bytes, Encoding.ASCII.GetBytes(App.ApiMarker)) >= 0 ? Build.ModsFolder
                     : IndexOf(bytes, Encoding.ASCII.GetBytes(App.BuiltInMarker)) >= 0 ? Build.BuiltIn
                     : Build.Other;
            }
            catch (Exception) { }
            lock (seen) seen[key] = kind;
            return kind;
        }

        public static string Name(Build b)
        {
            switch (b)
            {
                case Build.ModsFolder: return App.L("Julia's Launcher 0.3.57 or later: the engine shows the cheats", "Julia's Launcher 0.3.57 ou mais recente: o motor mostra os cheats");
                case Build.BuiltIn: return App.L("this build already has F8 cheats inside: nothing to add", "esta build ja tem cheats F8 la dentro: nada a acrescentar");
                case Build.Other: return App.L("another VIctory build: the cheats go in when the game starts", "outra build VIctory: os cheats entram quando o jogo abre");
                default: return App.L("not read", "nao lido");
            }
        }

        static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                if (hay[i] != needle[0]) continue;
                int k = 1;
                while (k < needle.Length && hay[i + k] == needle[k]) k++;
                if (k == needle.Length) return i;
            }
            return -1;
        }
    }

    // Puts the DLL in a running game: LoadLibraryW on a thread of the game's (the same way the game loads any DLL).
    static class Inject
    {
        const uint Access = 0x0002 | 0x0400 | 0x0008 | 0x0010 | 0x0020; // create thread, query, VM operation/read/write
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr at, UIntPtr size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualFreeEx(IntPtr p, IntPtr at, UIntPtr size, uint type);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr p, IntPtr at, byte[] data, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateRemoteThread(IntPtr p, IntPtr attr, UIntPtr stack, IntPtr start, IntPtr arg, uint flags, out uint id);
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeThread(IntPtr h, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);

        // Whether the game already has the cheats (loaded by its engine, or put there before).
        public static bool Has(Process p)
        {
            try
            {
                p.Refresh();
                foreach (ProcessModule m in p.Modules)
                    if (string.Equals(m.ModuleName, App.DllName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // Null when it went in, else why not.
        public static string Into(Process p, string dll)
        {
            if (IntPtr.Size != 8) return "this program runs as 32-bit";
            var h = OpenProcess(Access, false, p.Id);
            if (h == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
            IntPtr mem = IntPtr.Zero;
            try
            {
                var path = Encoding.Unicode.GetBytes(dll + "\0");
                mem = VirtualAllocEx(h, IntPtr.Zero, (UIntPtr)(uint)path.Length, 0x3000, 0x04);
                if (mem == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                UIntPtr written;
                if (!WriteProcessMemory(h, mem, path, (UIntPtr)(uint)path.Length, out written)) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                // kernel32 is at the same place in every process of a session.
                var load = GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW");
                uint id;
                var t = CreateRemoteThread(h, IntPtr.Zero, UIntPtr.Zero, load, mem, 0, out id);
                if (t == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                WaitForSingleObject(t, 15000);
                uint code;
                GetExitCodeThread(t, out code);
                CloseHandle(t);
                return code == 0 ? "the game did not load the DLL" : null;
            }
            finally
            {
                if (mem != IntPtr.Zero) VirtualFreeEx(h, mem, UIntPtr.Zero, 0x8000);
                CloseHandle(h);
            }
        }
    }

    // A game seen running: for the log sent when it closes.
    class Session
    {
        public Process Proc;
        public int Pid;
        public string Exe;
        public Build Kind;
        public DateTime Start;
        public bool Injected, Tried;
        public string Note = "";
    }

    class MainForm : Form
    {
        readonly StepView engine = new StepView(), kind = new StepView(), install = new StepView(), update = new StepView(), game = new StepView();
        readonly FlatButton go, pick, remove, discord;
        readonly CheckBox logsBox;
        readonly NotifyIcon tray;
        readonly Dictionary<int, Session> sessions = new Dictionary<int, Session>();
        string engineExe, launcherExe;
        bool quitting, trayTold;
        volatile bool watching;

        public MainForm()
        {
            Text = "Xbox Game Trainer " + App.Version + " - by edupode";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 650);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var title = new Label { Text = "XBOX GAME TRAINER", Font = Theme.Ui(20f, FontStyle.Bold), ForeColor = Theme.GreenLight, AutoSize = true, Location = new Point(24, 14) };
            var by = new Label { Text = "by edupode", Font = Theme.Ui(11f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(300, 26) };
            var sub = new Label { Text = App.L("Cheats for any VIctory build. Press F8 in the game.", "Cheats para qualquer build VIctory. Carrega F8 no jogo."), Font = Theme.Ui(10f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(27, 54) };
            Controls.Add(title);
            Controls.Add(by);
            Controls.Add(sub);

            int y = 88;
            foreach (var s in new[] { engine, kind, install, update, game })
            {
                s.Location = new Point(24, y);
                s.Width = 572;
                Controls.Add(s);
                y += 64;
            }
            engine.Title = App.L("Find your game build", "Encontrar a tua build do jogo");
            kind.Title = App.L("See which build it is", "Ver que build e");
            install.Title = App.L("Install the cheats", "Instalar os cheats");
            update.Title = App.L("Look for a newer trainer", "Procurar um trainer mais novo");
            game.Title = App.L("Put the cheats in the game", "Meter os cheats no jogo");

            go = new FlatButton(App.L("Start the game", "Abrir o jogo"), true) { Location = new Point(24, y + 6), Width = 200 };
            pick = new FlatButton(App.L("Choose victory.exe...", "Escolher o victory.exe..."), false) { Location = new Point(234, y + 6), Width = 200 };
            remove = new FlatButton(App.L("Uninstall", "Desinstalar"), false) { Location = new Point(444, y + 6), Width = 152 };
            go.Click += (s, e) => StartGame();
            pick.Click += (s, e) => PickEngine();
            remove.Click += (s, e) => Uninstall();
            Controls.AddRange(new Control[] { go, pick, remove });
            y += 58;

            logsBox = new CheckBox
            {
                Text = App.L("Send a log of each game to edupode (to fix what breaks; your user name is taken out)", "Enviar uma log de cada jogo ao edupode (para arrumar o que falha; sem o teu nome de utilizador)"),
                Font = Theme.Ui(9f), ForeColor = Theme.Text, AutoSize = false, Width = 572, Height = 22, Location = new Point(24, y),
                Checked = App.Get("share_logs") != "0",
            };
            logsBox.CheckedChanged += (s, e) => App.Set("share_logs", logsBox.Checked ? "1" : "0");
            Controls.Add(logsBox);
            y += 32;

            discord = new FlatButton(App.L("Join the Discord", "Entra no Discord"), true) { Location = new Point(24, y), Width = 200, BackColor = Theme.Discord };
            discord.Click += (s, e) => Open(App.Discord);
            var discordLink = new LinkLabel { Text = "discord.gg/gtaport", Font = Theme.Ui(9.5f), LinkColor = Theme.Text, ActiveLinkColor = Theme.GreenLight, AutoSize = true, Location = new Point(234, y + 11) };
            discordLink.LinkClicked += (s, e) => Open(App.Discord);
            Controls.Add(discord);
            Controls.Add(discordLink);
            var saves = new FlatButton(App.L("Save editor", "Editor de saves"), false) { Location = new Point(396, y), Width = 200 };
            saves.Click += (s, e) => { using (var f = new SaveEditorForm()) f.ShowDialog(this); };
            Controls.Add(saves);
            y += 52;

            // The credits: part of the program, on its main window, always.
            var credit = new Label
            {
                Text = App.L("Made by edupode. Using this work? Credit edupode and link the repository: ", "Feito por edupode. Vais usar este trabalho? Da os creditos ao edupode e poe o link do repositorio: ") + App.Credits,
                Font = Theme.Ui(8.5f), ForeColor = Theme.Muted, AutoSize = false, Width = 572, Height = 34, Location = new Point(24, y)
            };
            var link = new LinkLabel { Text = App.Page, Font = Theme.Ui(8.5f), LinkColor = Theme.GreenLight, ActiveLinkColor = Theme.Text, AutoSize = true, Location = new Point(24, y + 36) };
            link.LinkClicked += (s, e) => Open(App.Page);
            Controls.Add(credit);
            Controls.Add(link);

            tray = new NotifyIcon { Icon = Icon, Text = "Xbox Game Trainer by edupode", Visible = false };
            var menu = new ContextMenu();
            menu.MenuItems.Add(App.L("Open", "Abrir"), (s, e) => ShowAgain());
            menu.MenuItems.Add("Discord", (s, e) => Open(App.Discord));
            menu.MenuItems.Add(App.L("Quit", "Sair"), (s, e) => { quitting = true; Close(); });
            tray.ContextMenu = menu;
            tray.DoubleClick += (s, e) => ShowAgain();

            // Closing the window keeps the trainer watching for the game, in the tray.
            FormClosing += (s, e) =>
            {
                if (quitting || !watching || e.CloseReason != CloseReason.UserClosing) { tray.Visible = false; return; }
                e.Cancel = true;
                Hide();
                tray.Visible = true;
                if (!trayTold)
                {
                    trayTold = true;
                    tray.ShowBalloonTip(5000, "Xbox Game Trainer", App.L("Still here: the cheats go in when the game starts. Right-click to quit.", "Continuo aqui: os cheats entram quando o jogo abrir. Clique direito para sair."), ToolTipIcon.Info);
                }
            };

            Shown += (s, e) => { AskLogs(); new Thread(RunAll) { IsBackground = true }.Start(); };
        }

        void ShowAgain() { Show(); WindowState = FormWindowState.Normal; Activate(); tray.Visible = false; }

        void Ui(Action a) { try { BeginInvoke(a); } catch (Exception) { } }

        void Step(StepView v, int state, string detail)
        {
            Ui(() => { v.State = state; v.Detail = detail; v.Invalidate(); });
        }

        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { } }

        // Once: the logs are on, what is sent and why; the player can turn them off.
        void AskLogs()
        {
            if (App.Get("share_logs_seen") == "1") return;
            App.Set("share_logs_seen", "1");
            var text = string.Join("\r\n", App.Pt ? new[] {
                "Quando um jogo fecha, o Xbox Game Trainer envia ao edupode uma log dessa sessao.",
                "",
                "Ajuda a ver porque o jogo fica lento, falha ou fecha, em PCs e builds que nao temos.",
                "",
                "E enviado: a placa grafica, o processador, a RAM, o Windows, que build jogaste, quanto tempo",
                "correu e como acabou, e o fim das logs do jogo e do trainer. O teu nome de utilizador e tirado",
                "de todos os caminhos. Nunca: os teus ficheiros, os teus saves, o teu IP.",
                "",
                "Queres manter as logs ligadas? (Podes mudar quando quiseres na janela do trainer.)",
            } : new[] {
                "When a game closes, Xbox Game Trainer sends edupode a log of that game.",
                "",
                "It shows why the game slows down, breaks or closes, on PCs and builds we do not have.",
                "",
                "Sent: the graphics card, processor, RAM, Windows, which build you played, how long it ran and",
                "how it ended, and the end of the game's and the trainer's logs. Your user name is taken out of",
                "every path. Never: your files, your saves, your IP address.",
                "",
                "Keep the logs on? (You can change it any time in the trainer's window.)",
            });
            var on = MessageBox.Show(this, text, App.L("Game logs", "Logs do jogo"), MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes;
            App.Set("share_logs", on ? "1" : "0");
            logsBox.Checked = on;
        }

        // Everything, in order, as soon as the window shows; then the watch for the game.
        void RunAll()
        {
            FindEngine();
            var b = ReadKind();
            Install(b);
            CheckUpdate();
            FindLauncher();
            if (!watching)
            {
                watching = true;
                new Thread(Watch) { IsBackground = true }.Start();
            }
        }

        void FindEngine()
        {
            Step(engine, 1, App.L("Looking...", "A procurar..."));
            var candidates = new List<string>();
            var saved = App.Get("engine");
            if (!string.IsNullOrEmpty(saved)) candidates.Add(saved);
            foreach (var p in VictoryProcesses())
            {
                try { candidates.Add(p.MainModule.FileName); } catch (Exception) { }
            }
            candidates.Add(Path.Combine(App.VictoryHome, "app", "victory.exe"));
            engineExe = candidates.FirstOrDefault(File.Exists);
            if (engineExe == null)
                Step(engine, 3, App.L("None picked: any build you start is found while this is open. Or choose victory.exe.", "Nenhuma escolhida: qualquer build que abras e encontrada enquanto isto esta aberto. Ou escolhe o victory.exe."));
            else
                Step(engine, 2, engineExe);
        }

        Build ReadKind()
        {
            if (engineExe == null) { Step(kind, 3, App.L("Read when the game starts.", "Lida quando o jogo abrir.")); return Build.Unknown; }
            Step(kind, 1, App.L("Reading the build...", "A ler a build..."));
            var b = Builds.Of(engineExe);
            Step(kind, b == Build.Unknown ? 3 : 2, Builds.Name(b));
            return b;
        }

        static byte[] Dll()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(App.DllName))
            {
                if (s == null) throw new IOException("the cheats DLL is missing from this program");
                var dll = new byte[s.Length];
                int at = 0;
                while (at < dll.Length) { int n = s.Read(dll, at, dll.Length - at); if (n <= 0) break; at += n; }
                return dll;
            }
        }

        // The DLL in a folder; false when it is in use (a game is running with it) and differs.
        static bool Put(string dir, byte[] dll)
        {
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, App.DllName);
            if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(dll)) return true;
            try { File.WriteAllBytes(target, dll); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        string InjectedDll { get { return Path.Combine(App.SharedMods, App.DllName); } }

        void Install(Build b)
        {
            Step(install, 1, App.L("Copying...", "A copiar..."));
            try
            {
                var dll = Dll();
                var places = new List<string>();
                // NV, NV-Next and Foxhound load it from here; for other builds it is put in the game from here.
                if (!Put(App.SharedMods, dll)) { Step(install, 3, App.L("Close the game first, then open this again.", "Fecha o jogo primeiro e abre isto outra vez.")); return; }
                places.Add(App.SharedMods);
                if (b == Build.ModsFolder)
                {
                    var mods = Path.Combine(Path.GetDirectoryName(engineExe), "mods");
                    if (!Put(mods, dll)) { Step(install, 3, App.L("Close the game first, then open this again.", "Fecha o jogo primeiro e abre isto outra vez.")); return; }
                    places.Add(mods);
                }
                App.Set("installed", string.Join(";", places.ToArray()));
                Step(install, 2, (b == Build.BuiltIn ? App.L("Ready for other builds; this one has its own. ", "Pronto para outras builds; esta tem os seus. ") : App.L("Installed in ", "Instalado em ")) + string.Join(" + ", places.ToArray()));
            }
            catch (Exception ex) { Step(install, 4, ex.Message); }
        }

        void CheckUpdate()
        {
            Step(update, 1, App.L("Asking GitHub...", "A perguntar ao GitHub..."));
            try
            {
                using (var w = new WebClient())
                {
                    w.Headers.Add("User-Agent", "XboxGameTrainer");
                    var json = w.DownloadString("https://api.github.com/repos/" + App.Repo + "/releases/latest");
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)");
                    if (m.Success && new Version(m.Groups[1].Value) > new Version(App.Version))
                    {
                        Step(update, 3, App.L("Version ", "Versao ") + m.Groups[1].Value + App.L(" is out: click to download.", " ja saiu: clica para descarregar."));
                        Ui(() => update.Click += (s, e) => Open(App.Page + "/releases/latest"));
                        return;
                    }
                }
                Step(update, 2, App.L("You have the latest (", "Tens a mais recente (") + App.Version + ").");
            }
            catch (Exception)
            {
                Step(update, 2, App.L("Could not ask GitHub; this one is ", "Nao deu para perguntar ao GitHub; esta e a ") + App.Version + ".");
            }
        }

        // Julia's Launcher: where it was last seen, or the usual places (to start it with the button).
        void FindLauncher()
        {
            var places = new List<string>();
            var saved = App.Get("launcher");
            if (!string.IsNullOrEmpty(saved)) places.Add(saved);
            foreach (var p in Process.GetProcesses())
            {
                try { if (p.ProcessName.StartsWith("Julia", StringComparison.OrdinalIgnoreCase)) places.Add(p.MainModule.FileName); } catch (Exception) { }
            }
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var dir in new[] { Path.Combine(user, "Desktop"), Path.Combine(user, "Downloads"), Path.Combine(user, "OneDrive", "Desktop"), Path.GetDirectoryName(Application.ExecutablePath) })
            {
                try { places.AddRange(Directory.GetFiles(dir, "Julia*Launcher*.exe", SearchOption.TopDirectoryOnly)); } catch (Exception) { }
            }
            launcherExe = places.FirstOrDefault(File.Exists);
            if (launcherExe != null) App.Set("launcher", launcherExe);
        }

        // The button: Julia's Launcher when the build is its own, else the build's victory.exe.
        void StartGame()
        {
            var b = Builds.Of(engineExe);
            string exe = (b == Build.ModsFolder || engineExe == null) && launcherExe != null ? launcherExe : engineExe;
            if (exe == null) { PickEngine(); return; }
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); }
            catch (Exception ex) { Step(game, 4, ex.Message); }
        }

        static IEnumerable<Process> VictoryProcesses()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                string name;
                try { name = p.ProcessName; } catch (Exception) { continue; }
                if (p.Id != me && name.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 && name.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0)
                    yield return p;
            }
        }

        // While open: every build that starts gets the cheats (unless it has them), and each game's log is sent when it closes.
        void Watch()
        {
            Step(game, 1, App.L("Waiting for the game: start your build as usual.", "A espera do jogo: abre a tua build como sempre."));
            while (watching)
            {
                try { Tick(); } catch (Exception) { }
                Thread.Sleep(400);
            }
        }

        void Tick()
        {
            foreach (var p in VictoryProcesses())
            {
                Session s;
                if (!sessions.TryGetValue(p.Id, out s))
                {
                    s = new Session { Proc = p, Pid = p.Id, Start = DateTime.Now };
                    try { s.Start = p.StartTime; } catch (Exception) { }
                    try { s.Exe = p.MainModule.FileName; } catch (Exception) { }
                    try { if (p.Handle == IntPtr.Zero) s.Note = "no handle"; } catch (Exception) { } // opened now, for its exit code
                    s.Kind = Builds.Of(s.Exe);
                    sessions[p.Id] = s;
                }
                if (s.Tried || s.Kind == Build.BuiltIn || s.Kind == Build.ModsFolder) { s.Tried = true; continue; }
                // A moment for the process to set itself up (and for NV-like builds to load their mods folder).
                if ((DateTime.Now - s.Start).TotalSeconds < 2) continue;
                s.Tried = true;
                if (Inject.Has(p)) { s.Note = "loaded by the build"; Step(game, 2, App.L("In the game (its build loaded them): press F8.", "No jogo (a build carregou-os): carrega F8.")); continue; }
                var why = Inject.Into(p, InjectedDll);
                s.Injected = why == null;
                s.Note = why == null ? "put in by the launcher" : "not put in: " + why;
                Step(game, why == null ? 2 : 4, why == null
                    ? App.L("In the game: press F8 (it finds the game in a few seconds).", "No jogo: carrega F8 (encontra o jogo em poucos segundos).")
                    : App.L("Could not put the cheats in: ", "Nao deu para meter os cheats: ") + why);
            }
            foreach (var s in sessions.Values.ToList())
            {
                bool gone;
                try { gone = s.Proc.HasExited; } catch (Exception) { gone = true; }
                if (!gone) continue;
                sessions.Remove(s.Pid);
                int code = -1;
                try { code = s.Proc.ExitCode; } catch (Exception) { }
                Step(game, 1, App.L("Waiting for the game: start your build as usual.", "A espera do jogo: abre a tua build como sempre."));
                if (s.Kind != Build.ModsFolder && s.Kind != Build.BuiltIn && App.Get("share_logs") != "0" && (DateTime.Now - s.Start).TotalSeconds > 20)
                    SendLog(s, code);
            }
        }

        // --- The log of a game ---------------------------------------------------------------------------

        static string Scrub(string text)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var t = (text ?? "").Replace(home, "%USERPROFILE%");
            t = t.Replace(Environment.UserName + "\\", "<user>\\");
            return Regex.Replace(t, @"(?i)([\\/]Users[\\/])[^\\/\r\n""']+", "$1<user>");
        }

        static string Tail(string file, int bytes)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Length > bytes) f.Seek(-bytes, SeekOrigin.End);
                    return new StreamReader(f).ReadToEnd();
                }
            }
            catch (Exception) { return ""; }
        }

        static string Wmi(string query, string field)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                    foreach (ManagementObject o in s.Get())
                    {
                        var v = o[field];
                        if (v != null && v.ToString().Trim().Length > 0) return v.ToString().Trim();
                    }
            }
            catch (Exception) { }
            return "";
        }

        // The PC's ID, the same as Julia's Launcher's (VI-XXXX-XXXX, from parts that never leave the PC).
        static string PcId()
        {
            var parts = Wmi("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID") + "|" + Wmi("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber") + "|" + Wmi("SELECT ProcessorId FROM Win32_Processor", "ProcessorId");
            const string digits = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(parts + "|cold-project-vi"));
            ulong v = 0;
            for (int i = 0; i < 5; i++) v = v << 8 | hash[i];
            var sb = new StringBuilder("VI-");
            for (int i = 7; i >= 0; i--)
            {
                sb.Append(digits[(int)(v >> (i * 5) & 31)]);
                if (i == 4) sb.Append('-');
            }
            return sb.ToString();
        }

        // The game's logs written while it ran: the trainer's, the engine's (VICTORY_HOME\logs, beside the exe)
        // and crash notes; the newest few.
        static List<string> LogsOf(Session s)
        {
            var since = s.Start.AddSeconds(-30);
            var found = new List<string>();
            Action<string, string> look = (dir, pattern) =>
            {
                try
                {
                    if (!Directory.Exists(dir)) return;
                    found.AddRange(Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly).Where(f => File.GetLastWriteTime(f) >= since));
                }
                catch (Exception) { }
            };
            look(Path.Combine(App.Home, "logs"), "trainer-*-" + s.Pid + ".log");
            look(Path.Combine(App.VictoryHome, "logs"), "*.log");
            if (!string.IsNullOrEmpty(s.Exe))
            {
                var dir = Path.GetDirectoryName(s.Exe);
                look(dir, "*.log");
                look(Path.Combine(dir, "logs"), "*.log");
            }
            // Crash notes (crashes.log) a level or two under VICTORY_HOME.
            try
            {
                foreach (var d1 in Directory.GetDirectories(App.VictoryHome))
                {
                    look(d1, "crashes.log");
                    foreach (var d2 in Directory.GetDirectories(d1)) look(d2, "crashes.log");
                }
            }
            catch (Exception) { }
            return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(File.GetLastWriteTime).Take(5).ToList();
        }

        static string Summary(Session s, int code, List<string> logs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Xbox Game Trainer game log");
            sb.AppendLine(App.Credits);
            sb.AppendLine("Kind: session (another build)");
            sb.AppendLine("Trainer: v" + App.Version + "   Cheats: " + s.Note);
            long size = 0;
            string sha = "";
            try
            {
                size = new FileInfo(s.Exe).Length;
                using (var f = File.OpenRead(s.Exe)) using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Substring(0, 16).ToLowerInvariant();
            }
            catch (Exception) { }
            sb.AppendLine("Build: " + (s.Exe ?? "?") + "   " + size + " bytes   sha256 " + sha + "   " + s.Kind);
            sb.AppendLine("GPU: " + Wmi("SELECT Name FROM Win32_VideoController", "Name") + " (driver " + Wmi("SELECT DriverVersion FROM Win32_VideoController", "DriverVersion") + ")");
            long ram = 0;
            long.TryParse(Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory"), out ram);
            sb.AppendLine("CPU: " + Wmi("SELECT Name FROM Win32_Processor", "Name") + "   RAM: " + Math.Round(ram / 1073741824.0) + " GB   Logical cores: " + Environment.ProcessorCount);
            sb.AppendLine("Windows: " + Wmi("SELECT Caption FROM Win32_OperatingSystem", "Caption") + " " + Wmi("SELECT BuildNumber FROM Win32_OperatingSystem", "BuildNumber"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Played: {0:0.0} min   Ended: {1}", (DateTime.Now - s.Start).TotalMinutes, code == 0 ? "normally (code 0)" : "code " + code + " (0x" + code.ToString("X8") + ")"));
            sb.AppendLine("Logs: " + string.Join(", ", logs.Select(Path.GetFileName).ToArray()));
            return Scrub(sb.ToString());
        }

        void SendLog(Session s, int code)
        {
            new Thread(() =>
            {
                try
                {
                    Thread.Sleep(3000); // the game's last lines
                    var logs = LogsOf(s);
                    var summary = Summary(s, code, logs);
                    foreach (var tail in new[] { 256 * 1024, 96 * 1024, 32 * 1024 })
                    {
                        byte[] data;
                        using (var mem = new MemoryStream())
                        {
                            using (var z = new ZipArchive(mem, ZipArchiveMode.Create, true))
                            {
                                Put(z, "summary.txt", Encoding.UTF8.GetBytes(summary));
                                int k = 0;
                                foreach (var l in logs) Put(z, (++k) + "-" + Path.GetFileName(l), Encoding.UTF8.GetBytes(Scrub(Tail(l, tail))));
                            }
                            data = mem.ToArray();
                        }
                        if (data.Length > 1000 * 1024) continue;
                        var req = (HttpWebRequest)WebRequest.Create(App.ReportEndpoint);
                        req.Method = "POST";
                        req.ContentType = "application/zip";
                        req.UserAgent = "Xbox-Game-Trainer";
                        req.Timeout = 60000;
                        req.Headers["X-VI-Id"] = PcId();
                        req.Headers["X-VI-Kind"] = "session";
                        req.ContentLength = data.Length;
                        using (var st = req.GetRequestStream()) st.Write(data, 0, data.Length);
                        using (var r = (HttpWebResponse)req.GetResponse()) { }
                        Step(game, 1, App.L("Game log sent to edupode. Thank you! Waiting for the game.", "Log do jogo enviada ao edupode. Obrigado! A espera do jogo."));
                        return;
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        static void Put(ZipArchive z, string name, byte[] bytes)
        {
            var e = z.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = e.Open()) s.Write(bytes, 0, bytes.Length);
        }

        void PickEngine()
        {
            using (var d = new OpenFileDialog { Filter = "victory*.exe|victory*.exe|*.exe|*.exe", Title = App.L("Choose your build's victory.exe", "Escolhe o victory.exe da tua build") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                App.Set("engine", d.FileName);
            }
            foreach (var s in new[] { engine, kind, install, update }) { s.State = 0; s.Detail = ""; s.Invalidate(); }
            new Thread(RunAll) { IsBackground = true }.Start();
        }

        void Uninstall()
        {
            var places = (App.Get("installed") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            places.Add(App.SharedMods);
            string error = null;
            foreach (var dir in places.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { var f = Path.Combine(dir, App.DllName); if (File.Exists(f)) File.Delete(f); }
                catch (Exception ex) { error = ex.Message; }
            }
            App.Set("installed", "");
            Step(install, error == null ? 3 : 4, error ?? App.L("Uninstalled: F8 does nothing until you install it again (open this program).", "Desinstalado: o F8 nao faz nada ate voltares a instalar (abre este programa)."));
            watching = false;
            Step(game, 3, App.L("Not watching for the game.", "Ja nao espera pelo jogo."));
        }
    }
}
