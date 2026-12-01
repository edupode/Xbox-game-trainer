// Xbox Game Trainer: the launcher. By edupode (https://github.com/edupode/Xbox-game-trainer).
// Licensed under the GNU GPL v3 or later with an attribution term (see LICENSE): keep the credits.
//
// Run it and it does everything: finds the VIctory engine (Julia's Launcher's, or one you pick), checks that
// it can load trainers (mod API 2), puts the trainer (victory_cheats.dll, inside this program) in the engine's
// mods folder, looks for a newer trainer on GitHub, and starts Julia's Launcher. In the game, F8 opens it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Xbox Game Trainer")]
[assembly: AssemblyDescription("Cheats for the VIctory engine (F8). By edupode.")]
[assembly: AssemblyCompany("edupode")]
[assembly: AssemblyProduct("Xbox Game Trainer")]
[assembly: AssemblyCopyright("edupode. GPL-3.0-or-later with attribution. github.com/edupode/Xbox-game-trainer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace XboxGameTrainer
{
    static class App
    {
        public const string Version = "1.0.0";
        public const string Repo = "edupode/Xbox-game-trainer";
        public const string Page = "https://github.com/edupode/Xbox-game-trainer";
        public const string JuliasLauncher = "https://github.com/edupode/cold-project-vi/releases/latest";
        public const string DllName = "victory_cheats.dll";
        // What an engine that can load the trainer carries in its program (crates/victory-gpu/src/cheats.rs).
        public const string ApiMarker = "VICTORY_MOD_API=2";

        public static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
        public static string L(string en, string pt) { return Pt ? pt : en; }

        public static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XboxGameTrainer"); } }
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

    class MainForm : Form
    {
        readonly StepView engine = new StepView(), api = new StepView(), install = new StepView(), update = new StepView(), start = new StepView();
        readonly FlatButton go, pick, remove;
        readonly Label credit;
        string engineExe, launcherExe;

        public MainForm()
        {
            Text = "Xbox Game Trainer " + App.Version + " — by edupode";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 560);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var title = new Label { Text = "XBOX GAME TRAINER", Font = Theme.Ui(20f, FontStyle.Bold), ForeColor = Theme.GreenLight, AutoSize = true, Location = new Point(24, 18) };
            var sub = new Label { Text = App.L("Cheats for the VIctory engine. Press F8 in the game.", "Cheats para o motor VIctory. Carrega F8 no jogo."), Font = Theme.Ui(10f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(27, 58) };
            Controls.Add(title);
            Controls.Add(sub);

            int y = 92;
            foreach (var s in new[] { engine, api, install, update, start })
            {
                s.Location = new Point(24, y);
                s.Width = 572;
                Controls.Add(s);
                y += 64;
            }
            engine.Title = App.L("Find the game engine", "Encontrar o motor do jogo");
            api.Title = App.L("Check it can load the trainer", "Ver se aceita o trainer");
            install.Title = App.L("Install the trainer", "Instalar o trainer");
            update.Title = App.L("Look for a newer trainer", "Procurar um trainer mais novo");
            start.Title = App.L("Start Julia's Launcher", "Abrir o Julia's Launcher");

            go = new FlatButton(App.L("Start the game", "Abrir o jogo"), true) { Location = new Point(24, y + 8), Width = 220 };
            pick = new FlatButton(App.L("Choose victory.exe...", "Escolher o victory.exe..."), false) { Location = new Point(254, y + 8), Width = 190 };
            remove = new FlatButton(App.L("Uninstall", "Desinstalar"), false) { Location = new Point(454, y + 8), Width = 142 };
            go.Click += (s, e) => StartLauncher(true);
            pick.Click += (s, e) => PickEngine();
            remove.Click += (s, e) => Uninstall();
            Controls.AddRange(new Control[] { go, pick, remove });

            credit = new Label
            {
                Text = App.L("Made by edupode. Using this work? Credit edupode and link the repository.", "Feito por edupode. Vais usar este trabalho? Dá os créditos a edupode e põe o link do repositório."),
                Font = Theme.Ui(8.5f), ForeColor = Theme.Muted, AutoSize = false, Width = 572, Height = 34, Location = new Point(24, y + 60)
            };
            var link = new LinkLabel { Text = App.Page, Font = Theme.Ui(8.5f), LinkColor = Theme.GreenLight, ActiveLinkColor = Theme.Text, AutoSize = true, Location = new Point(24, y + 94) };
            link.LinkClicked += (s, e) => Open(App.Page);
            Controls.Add(credit);
            Controls.Add(link);

            Shown += (s, e) => new Thread(RunAll) { IsBackground = true }.Start();
        }

        void Ui(Action a) { try { BeginInvoke(a); } catch (Exception) { } }

        void Step(StepView v, int state, string detail)
        {
            Ui(() => { v.State = state; v.Detail = detail; v.Invalidate(); });
        }

        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { } }

        // Everything, in order, as soon as the window shows.
        void RunAll()
        {
            if (!FindEngine()) return;
            if (!CheckApi()) return;
            if (!Install()) return;
            CheckUpdate();
            FindLauncher(true);
        }

        bool FindEngine()
        {
            Step(engine, 1, App.L("Looking...", "A procurar..."));
            var candidates = new List<string>();
            var saved = App.Get("engine");
            if (!string.IsNullOrEmpty(saved)) candidates.Add(saved);
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory", "app", "victory.exe"));
            engineExe = candidates.FirstOrDefault(File.Exists);
            if (engineExe == null)
            {
                Step(engine, 3, App.L("Not found. Install Julia's Launcher and play once, or choose victory.exe.", "Nao encontrado. Instala o Julia's Launcher e joga uma vez, ou escolhe o victory.exe."));
                return false;
            }
            Step(engine, 2, engineExe);
            return true;
        }

        bool CheckApi()
        {
            Step(api, 1, App.L("Reading the engine...", "A ler o motor..."));
            bool ok = false;
            try
            {
                var marker = Encoding.ASCII.GetBytes(App.ApiMarker);
                var bytes = File.ReadAllBytes(engineExe);
                ok = IndexOf(bytes, marker) >= 0;
            }
            catch (Exception) { }
            if (!ok)
            {
                Step(api, 3, App.L("This engine is too old: update Julia's Launcher to 0.3.58 or later.", "Este motor e antigo: atualiza o Julia's Launcher para a 0.3.58 ou mais recente."));
                Ui(() => { go.Text = App.L("Get Julia's Launcher", "Obter o Julia's Launcher"); go.Click += (s, e) => Open(App.JuliasLauncher); });
                return false;
            }
            Step(api, 2, App.L("Mod API 2: the trainer can load.", "Mod API 2: o trainer pode carregar."));
            return true;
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

        string ModsDir { get { return Path.Combine(Path.GetDirectoryName(engineExe), "mods"); } }

        bool Install()
        {
            Step(install, 1, App.L("Copying...", "A copiar..."));
            try
            {
                Directory.CreateDirectory(ModsDir);
                var target = Path.Combine(ModsDir, App.DllName);
                byte[] dll;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(App.DllName))
                {
                    if (s == null) throw new IOException("the trainer is missing from this program");
                    dll = new byte[s.Length];
                    s.Read(dll, 0, dll.Length);
                }
                if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(dll))
                {
                    Step(install, 2, App.L("Already installed in ", "Ja instalado em ") + ModsDir);
                    return true;
                }
                if (Process.GetProcessesByName("victory").Length > 0)
                {
                    Step(install, 3, App.L("Close the game first, then open this again.", "Fecha o jogo primeiro e abre isto outra vez."));
                    return false;
                }
                File.WriteAllBytes(target, dll);
                App.Set("installed", target);
                Step(install, 2, App.L("Installed in ", "Instalado em ") + ModsDir);
                return true;
            }
            catch (Exception ex)
            {
                Step(install, 4, ex.Message);
                return false;
            }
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
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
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

        // Julia's Launcher: where it was last seen, or the usual places.
        bool FindLauncher(bool startIt)
        {
            Step(start, 1, App.L("Looking for Julia's Launcher...", "A procurar o Julia's Launcher..."));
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
            if (launcherExe == null)
            {
                Step(start, 3, App.L("Open Julia's Launcher yourself and press PLAY. In the game, F8.", "Abre o Julia's Launcher e carrega JOGAR. No jogo, F8."));
                return false;
            }
            App.Set("launcher", launcherExe);
            if (!startIt) return true;
            if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(launcherExe)).Length > 0)
            {
                Step(start, 2, App.L("Julia's Launcher is open: press PLAY. In the game, F8.", "O Julia's Launcher esta aberto: carrega JOGAR. No jogo, F8."));
                return true;
            }
            return StartLauncher(false);
        }

        bool StartLauncher(bool fromButton)
        {
            if (launcherExe == null && !FindLauncher(false))
            {
                if (fromButton) Open(App.JuliasLauncher);
                return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo(launcherExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(launcherExe) });
                Step(start, 2, App.L("Started: press PLAY. In the game, F8 opens the trainer.", "Aberto: carrega JOGAR. No jogo, F8 abre o trainer."));
                return true;
            }
            catch (Exception ex)
            {
                Step(start, 4, ex.Message);
                return false;
            }
        }

        void PickEngine()
        {
            using (var d = new OpenFileDialog { Filter = "victory.exe|victory.exe|*.exe|*.exe", Title = App.L("Choose the engine (victory.exe)", "Escolhe o motor (victory.exe)") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                App.Set("engine", d.FileName);
            }
            foreach (var s in new[] { engine, api, install, update, start }) { s.State = 0; s.Detail = ""; s.Invalidate(); }
            new Thread(RunAll) { IsBackground = true }.Start();
        }

        void Uninstall()
        {
            if (engineExe == null) return;
            var target = Path.Combine(ModsDir, App.DllName);
            try
            {
                if (File.Exists(target)) File.Delete(target);
                Step(install, 3, App.L("Uninstalled: F8 does nothing until you install it again.", "Desinstalado: o F8 nao faz nada ate voltares a instalar."));
            }
            catch (Exception ex) { Step(install, 4, ex.Message); }
        }
    }
}
