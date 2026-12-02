// Xbox Game Trainer, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor: a window of the launcher that lists the game's save slots on this PC, shows each character's
// money (pocket and home stash) and sets it, and takes the whole JSON of a save out to a file and back in, for any
// other change by hand. A copy of the slot goes to the backups folder before anything is written.
//
// The game's save keys are not part of this program: the player downloads the file they are published in (with a
// click, checked against Save Garage's fingerprint) or loads a copy they have. Nothing of the game is in here.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace XboxGameTrainer
{
    /// A save slot on disk: the newest version folder of one SARC slot (it holds 0, the save, and 1, its header).
    sealed class SaveSlot
    {
        public string Dir, Name, Root;
        public DateTime When;
        public string Title;
        public override string ToString()
        {
            return Name + "   " + When.ToString("yyyy-MM-dd HH:mm") + "   " + (Title ?? "") + "   (" + Root + ")";
        }

        /// The folders saves may be in: the engine's own default, what VICTORY_DATA_DIR and Julia's Launcher point at,
        /// and any folder the player chose.
        public static List<string> Roots()
        {
            var r = new List<string>();
            var env = Environment.GetEnvironmentVariable("VICTORY_DATA_DIR");
            if (!string.IsNullOrEmpty(env)) r.Add(env);
            r.Add(Path.Combine(App.VictoryHome, "data"));
            try
            {
                var ini = Path.Combine(App.VictoryHome, "launcher.ini");
                if (File.Exists(ini))
                    foreach (var line in File.ReadAllLines(ini))
                        if (line.StartsWith("data=") && line.Length > 5) r.Add(line.Substring(5));
            }
            catch (Exception) { }
            var mine = App.Get("save_dirs");
            if (!string.IsNullOrEmpty(mine)) r.AddRange(mine.Split('|').Where(s => s.Length > 0));
            return r.Where(Directory.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<SaveSlot> Find(IEnumerable<string> roots)
        {
            var found = new List<SaveSlot>();
            foreach (var root in roots)
            {
                IEnumerable<string> slots;
                try { slots = Directory.EnumerateDirectories(root, "SARC*", SearchOption.AllDirectories).ToList(); }
                catch (Exception) { continue; }
                foreach (var slot in slots)
                {
                    try
                    {
                        // The newest version folder (v1, v2, ... v16) with both files in it.
                        var best = Directory.GetDirectories(slot, "v*")
                            .Select(d => new { d, n = Num(Path.GetFileName(d).Substring(1)) })
                            .Where(x => x.n >= 0 && File.Exists(Path.Combine(x.d, "0")) && File.Exists(Path.Combine(x.d, "1")))
                            .OrderByDescending(x => x.n).FirstOrDefault();
                        if (best == null) continue;
                        var s = new SaveSlot { Dir = best.d, Root = root, Name = Path.GetFileName(slot).Split('~')[0] };
                        s.When = File.GetLastWriteTime(Path.Combine(best.d, "0"));
                        try
                        {
                            var head = new byte[0x170];
                            using (var f = File.OpenRead(Path.Combine(best.d, "0"))) f.Read(head, 0, head.Length);
                            s.Title = SaveCodec.Title(head);
                            var t = SaveCodec.Time(head);
                            if (t.Year > 2000) s.When = t.ToLocalTime();
                        }
                        catch (Exception) { }
                        found.Add(s);
                    }
                    catch (Exception) { }
                }
            }
            return found.OrderByDescending(s => s.When).ToList();
        }

        static int Num(string s) { int n; return int.TryParse(s, out n) ? n : -1; }
    }

    sealed class SaveEditorForm : Form
    {
        static string KeyFile { get { return Path.Combine(App.Home, "save-keys.txt"); } }
        static string Backups { get { return Path.Combine(App.Home, "save-backups"); } }

        SaveKeys keys;
        SaveSlot slot;
        byte[] raw, jsav;
        List<MoneyLine> money = new List<MoneyLine>();
        readonly List<NumericUpDown> fields = new List<NumericUpDown>();

        readonly Label keyState, slotState, note;
        readonly ListBox slots;
        readonly Panel moneyPanel;
        readonly FlatButton getKeys, loadKeys, addFolder, refresh, write, export, import, openBackups;

        public SaveEditorForm()
        {
            Text = App.L("Save editor", "Editor de saves") + " - Xbox Game Trainer " + App.Version + " - by edupode";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(720, 640);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            Controls.Add(new Label { Text = App.L("SAVE EDITOR", "EDITOR DE SAVES"), Font = Theme.Ui(18f, FontStyle.Bold), ForeColor = Theme.GreenLight, AutoSize = true, Location = new Point(24, 14) });
            Controls.Add(new Label
            {
                Text = App.L("Close the game first. A copy of the save is kept before every change.", "Fecha o jogo primeiro. Antes de cada mudanca fica uma copia do save."),
                Font = Theme.Ui(9.5f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(27, 50)
            });

            // 1. The keys.
            keyState = new Label { Font = Theme.Ui(9.5f), ForeColor = Theme.Text, AutoSize = false, Width = 672, Height = 36, Location = new Point(24, 80) };
            getKeys = new FlatButton(App.L("Download the key file", "Descarregar o ficheiro das chaves"), true) { Location = new Point(24, 118), Width = 260 };
            loadKeys = new FlatButton(App.L("Load a key file...", "Carregar um ficheiro de chaves..."), false) { Location = new Point(294, 118), Width = 220 };
            getKeys.Click += (s, e) => DownloadKeys();
            loadKeys.Click += (s, e) => PickKeys();
            Controls.AddRange(new Control[] { keyState, getKeys, loadKeys });

            // 2. The slots.
            slots = new ListBox { Location = new Point(24, 170), Width = 672, Height = 124, BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(9.5f), IntegralHeight = false };
            slots.SelectedIndexChanged += (s, e) => Open(slots.SelectedItem as SaveSlot);
            refresh = new FlatButton(App.L("Look again", "Procurar outra vez"), false) { Location = new Point(24, 300), Width = 180 };
            addFolder = new FlatButton(App.L("Saves in another folder...", "Saves noutra pasta..."), false) { Location = new Point(214, 300), Width = 220 };
            refresh.Click += (s, e) => ListSlots();
            addFolder.Click += (s, e) => PickFolder();
            slotState = new Label { Font = Theme.Ui(9f), ForeColor = Theme.Muted, AutoSize = false, Width = 672, Height = 20, Location = new Point(24, 346) };
            Controls.AddRange(new Control[] { slots, refresh, addFolder, slotState });

            // 3. The money.
            moneyPanel = new Panel { Location = new Point(24, 370), Width = 672, Height = 136, BackColor = Theme.Card };
            Controls.Add(moneyPanel);
            note = new Label
            {
                Text = App.L("Over $20,000 a character: start the game with the trainer on, or the game cuts it back when the save loads.",
                             "Mais de $20.000 por personagem: abre o jogo com o trainer ligado, senao o jogo corta-o ao carregar o save."),
                Font = Theme.Ui(9f), ForeColor = Theme.Amber, AutoSize = false, Width = 672, Height = 20, Location = new Point(24, 512)
            };
            Controls.Add(note);

            // 4. What to do with it.
            write = new FlatButton(App.L("Save the changes", "Gravar as mudancas"), true) { Location = new Point(24, 540), Width = 200 };
            export = new FlatButton(App.L("Export JSON...", "Exportar JSON..."), false) { Location = new Point(234, 540), Width = 150 };
            import = new FlatButton(App.L("Import JSON...", "Importar JSON..."), false) { Location = new Point(394, 540), Width = 150 };
            openBackups = new FlatButton(App.L("Backups", "Copias"), false) { Location = new Point(554, 540), Width = 142 };
            write.Click += (s, e) => WriteMoney();
            export.Click += (s, e) => ExportJson();
            import.Click += (s, e) => ImportJson();
            openBackups.Click += (s, e) => { Directory.CreateDirectory(Backups); Launch(Backups); };
            Controls.AddRange(new Control[] { write, export, import, openBackups });

            var credit = new LinkLabel
            {
                Text = App.L("Save format as found by Save Garage (NotHGM) and alfizari. ", "Formato dos saves como o Save Garage (NotHGM) e o alfizari o descobriram. ") + App.Credits,
                Font = Theme.Ui(8f), LinkColor = Theme.GreenLight, ActiveLinkColor = Theme.Text, ForeColor = Theme.Muted, AutoSize = false, Width = 672, Height = 34, Location = new Point(24, 594)
            };
            credit.LinkArea = new LinkArea(credit.Text.Length - App.Page.Length, App.Page.Length);
            credit.LinkClicked += (s, e) => Launch(App.Page);
            Controls.Add(credit);

            Shown += (s, e) => { LoadKeys(); ListSlots(); };
        }

        static void Launch(string what) { try { System.Diagnostics.Process.Start(what); } catch (Exception) { } }

        void Say(string text, bool bad) { slotState.Text = text; slotState.ForeColor = bad ? Theme.Red : Theme.Muted; }

        // ---- keys ----

        void LoadKeys()
        {
            try { if (File.Exists(KeyFile)) keys = SaveKeys.Parse(File.ReadAllText(KeyFile)); } catch (Exception) { }
            ShowKeys();
        }

        void ShowKeys()
        {
            keyState.ForeColor = keys != null ? Theme.GreenLight : Theme.Amber;
            keyState.Text = keys != null
                ? App.L("Save keys: ready.", "Chaves dos saves: prontas.")
                : App.L("The save keys are not part of this program. Download the file they are published in (from alfizari's GTA-6-Save-decrypt on GitHub, checked before use) or load one you have.",
                        "As chaves dos saves nao vem com este programa. Descarrega o ficheiro onde estao publicadas (do GTA-6-Save-decrypt do alfizari no GitHub, verificado antes de usar) ou carrega um que tenhas.");
            getKeys.Visible = loadKeys.Visible = keys == null;
            if (slot != null && jsav == null && keys != null) Open(slot);
        }

        void UseKeys(string text, string from)
        {
            var k = SaveKeys.Parse(text);
            if (k == null)
            {
                MessageBox.Show(this, App.L("That file does not have the game's save keys in it.", "Esse ficheiro nao tem as chaves dos saves do jogo.") + "\r\n" + from, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            keys = k;
            try { Directory.CreateDirectory(App.Home); File.WriteAllText(KeyFile, k.ToText()); } catch (Exception) { }
            ShowKeys();
        }

        void DownloadKeys()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                string text;
                using (var w = new WebClient())
                {
                    w.Headers[HttpRequestHeader.UserAgent] = "XboxGameTrainer/" + App.Version;
                    text = w.DownloadString(SaveKeys.SourceUrl);
                }
                // Only read as text: four lines of values are taken out of it, nothing in it runs.
                UseKeys(text, SaveKeys.SourceUrl);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, App.L("Could not download it: ", "Nao deu para descarregar: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }

        void PickKeys()
        {
            using (var d = new OpenFileDialog { Title = App.L("A file with the save keys", "Um ficheiro com as chaves dos saves"), Filter = "gta6_save_tool.py, save-keys.txt|*.py;*.txt|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { UseKeys(File.ReadAllText(d.FileName), d.FileName); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        // ---- slots ----

        void ListSlots()
        {
            slots.Items.Clear();
            var roots = SaveSlot.Roots();
            foreach (var s in SaveSlot.Find(roots)) slots.Items.Add(s);
            Say(slots.Items.Count == 0
                ? App.L("No saves found in: ", "Nenhum save em: ") + (roots.Count == 0 ? App.L("(no game folders yet)", "(ainda sem pastas do jogo)") : string.Join("; ", roots))
                : slots.Items.Count + App.L(" saves. Pick one.", " saves. Escolhe um."), slots.Items.Count == 0);
            raw = jsav = null; slot = null;
            ShowMoney();
        }

        void PickFolder()
        {
            using (var d = new FolderBrowserDialog { Description = App.L("The game's data folder (the one with the saves in it)", "A pasta de dados do jogo (a que tem os saves)") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var mine = (App.Get("save_dirs") ?? "").Split('|').Where(s => s.Length > 0).ToList();
                if (!mine.Contains(d.SelectedPath, StringComparer.OrdinalIgnoreCase)) mine.Add(d.SelectedPath);
                App.Set("save_dirs", string.Join("|", mine));
                ListSlots();
            }
        }

        void Open(SaveSlot s)
        {
            slot = s; raw = jsav = null; money = new List<MoneyLine>();
            if (s == null) { ShowMoney(); return; }
            try
            {
                raw = File.ReadAllBytes(Path.Combine(s.Dir, "0"));
                if (keys == null) { Say(App.L("Get the save keys first (above).", "Primeiro as chaves dos saves (em cima)."), true); ShowMoney(); return; }
                jsav = SaveCodec.Decode(raw, keys);
                money = SaveMoney.Read(jsav);
                Say(s.Dir, false);
            }
            catch (Exception ex) { jsav = null; Say(App.L("Could not read this save: ", "Nao deu para ler este save: ") + ex.Message, true); }
            ShowMoney();
        }

        void ShowMoney()
        {
            moneyPanel.Controls.Clear();
            fields.Clear();
            bool open = jsav != null;
            write.Enabled = export.Enabled = import.Enabled = open;
            if (!open)
            {
                moneyPanel.Controls.Add(new Label { Text = App.L("Pick a save to see its money.", "Escolhe um save para ver o dinheiro."), Font = Theme.Ui(9.5f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(14, 14) });
                return;
            }
            int y = 12;
            foreach (var m in money)
            {
                var what = SaveMoney.Who[m.Inventory] + " - " + (m.Kind == "pocket" ? App.L("cash in the pocket", "dinheiro no bolso") : App.L("stash at home", "guardado em casa"));
                moneyPanel.Controls.Add(new Label { Text = what, Font = Theme.Ui(10f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = false, Width = 300, Height = 24, Location = new Point(14, y + 4) });
                var f = new NumericUpDown
                {
                    Minimum = 0, Maximum = 999999999, Value = Math.Min(999999999, Math.Max(0, m.Value)), ThousandsSeparator = true,
                    Width = 180, Location = new Point(320, y), Font = Theme.Ui(10f), Tag = m, Enabled = m.Rows > 0,
                };
                fields.Add(f);
                moneyPanel.Controls.Add(f);
                if (m.Rows == 0)
                    moneyPanel.Controls.Add(new Label { Text = App.L("none in this save yet", "ainda nao ha neste save"), Font = Theme.Ui(8.5f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(510, y + 6) });
                y += 30;
            }
            if (money.Count == 0)
                moneyPanel.Controls.Add(new Label { Text = App.L("No money found in this save. Export JSON to change it by hand.", "Nenhum dinheiro neste save. Exporta o JSON para mudar a mao."), Font = Theme.Ui(9.5f), ForeColor = Theme.Muted, AutoSize = true, Location = new Point(14, 14) });
        }

        // ---- writing ----

        bool GameRunning()
        {
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                string n;
                try { n = p.ProcessName; } catch (Exception) { continue; }
                if (n.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0) return true;
            }
            return false;
        }

        /// A copy of the slot's version folder (0, 1, manifest) in the backups folder; its path.
        string Backup()
        {
            var to = Path.Combine(Backups, slot.Name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(slot.Dir)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            File.WriteAllText(Path.Combine(to, "from.txt"), slot.Dir);
            return to;
        }

        /// The new save in the slot, its header made again; a copy of the old one first.
        bool Put(byte[] newJsav, string what)
        {
            if (GameRunning() && MessageBox.Show(this, App.L("The game is open. It may write over this save. Write anyway?", "O jogo esta aberto. Pode gravar por cima deste save. Gravar mesmo assim?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            try
            {
                var enc = SaveCodec.Encode(newJsav, raw, keys);
                var hdr = SaveCodec.SaveGameHeader(enc);
                var copy = Backup();
                var a = Path.Combine(slot.Dir, "0"); var b = Path.Combine(slot.Dir, "1");
                File.WriteAllBytes(a + ".new", enc);
                File.WriteAllBytes(b + ".new", hdr);
                File.Copy(a + ".new", a, true); File.Delete(a + ".new");
                File.Copy(b + ".new", b, true); File.Delete(b + ".new");
                raw = enc; jsav = newJsav; money = SaveMoney.Read(jsav);
                ShowMoney();
                Say(what + "  " + App.L("Copy of the old save: ", "Copia do save antigo: ") + copy, false);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, App.L("Nothing was written: ", "Nada foi gravado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void WriteMoney()
        {
            if (jsav == null) return;
            var j = jsav;
            var log = new List<string>();
            int changed = 0;
            try
            {
                foreach (var f in fields)
                {
                    var m = (MoneyLine)f.Tag;
                    var v = (long)f.Value;
                    if (v == m.Value || m.Rows == 0) continue;
                    j = SaveMoney.Set(j, m.Inventory, m.Kind, v, log);
                    changed++;
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (changed == 0) { Say(App.L("Nothing changed.", "Nada mudou."), false); return; }
            Put(j, App.L("Saved.", "Gravado."));
        }

        void ExportJson()
        {
            if (jsav == null) return;
            using (var d = new SaveFileDialog { FileName = slot.Name + ".json", Filter = "JSON|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, SaveMoney.ExportJson(jsav), new UTF8Encoding(false)); Say(App.L("Exported: ", "Exportado: ") + d.FileName, false); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void ImportJson()
        {
            if (jsav == null) return;
            using (var d = new OpenFileDialog { Filter = "JSON|*.json|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                byte[] j;
                try { j = SaveMoney.ImportJson(jsav, File.ReadAllText(d.FileName, Encoding.UTF8)); }
                catch (Exception ex) { MessageBox.Show(this, App.L("Not imported: ", "Nao importado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                Put(j, App.L("Imported.", "Importado."));
            }
        }
    }
}
