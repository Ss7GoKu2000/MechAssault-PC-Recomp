using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class Launcher : Form
{
    private const string Repository = "Ss7GoKu2000/MechAssault-PC-Recomp";
    private const string ReleasePage = "https://github.com/" + Repository + "/releases";
    private const string ReleaseEndpoint = "repos/" + Repository + "/releases?per_page=30";
    private static readonly Color PanelColor = Color.FromArgb(28, 12, 13);
    private static readonly Color AccentColor = Color.FromArgb(231, 69, 52);
    private const string ArtResource = "MechAssault.LauncherArt.jpg";
    private readonly Image artwork;
    private readonly Icon appIcon;
    private readonly string install = AppDomain.CurrentDomain.BaseDirectory;
    private readonly string version;
    private readonly TextBox source = new TextBox();
    private readonly Label status = new Label();
    private readonly Button check;
    private readonly CheckBox terrainTrace = new CheckBox();

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 4 && args[0] == "--apply-update")
        {
            try { Installer.Apply(args); }
            catch (Exception error) { MessageBox.Show(error.Message, "MechAssault update", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            return;
        }
        Application.Run(new Launcher(args.FirstOrDefault()));
    }

    private Launcher(string selected)
    {
        version = ReadLocal("version.txt").Trim();
        Text = "MechAssault";
        appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon = appIcon;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ArtResource))
        using (var image = Image.FromStream(stream))
            artwork = new Bitmap(image);
        ClientSize = new Size(760, 686);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        DoubleBuffered = true;
        BackColor = Color.FromArgb(12, 6, 7);
        ForeColor = Color.WhiteSmoke;

        AddLabel("Game source", 28, 459, 704, 22, 11, FontStyle.Bold | FontStyle.Italic, ForeColor);

        source.SetBounds(32, 486, 696, 27);
        source.Text = selected ?? ReadLocal("last-game-source.txt");
        source.BackColor = Color.FromArgb(30, 26, 27);
        source.ForeColor = ForeColor;
        source.BorderStyle = BorderStyle.None;
        Controls.Add(source);

        AddButton("Choose XISO", 27, 521, 206, BrowseIso);
        AddButton("Choose Folder", 243, 521, 206, BrowseFolder);
        AcceptButton = AddButton("Play", 470, 516, 264, Play, true);

        check = AddButton("Check for Updates", 27, 566, 206, CheckUpdates);
        AddButton("GitHub Releases", 243, 566, 206, delegate { OpenReleases(); });
        terrainTrace.Text = "Terrain crash diagnostics";
        terrainTrace.BackColor = Color.Transparent;
        terrainTrace.SetBounds(481, 566, 250, 36);
        Controls.Add(terrainTrace);
        AddButton("Create Desktop Shortcut", 27, 611, 237, delegate { RunLauncherAction(CreateDesktopShortcut); });
        AddButton("Open Save Folder", 274, 611, 224, delegate { RunLauncherAction(() => OpenRuntimeFolder("hdd")); });
        AddButton("Open Logs Folder", 508, 611, 226, delegate { RunLauncherAction(() => OpenRuntimeFolder("logs")); });
        status.SetBounds(29, 653, 700, 25);
        status.BackColor = Color.Transparent;
        status.ForeColor = Color.Gainsboro;
        Controls.Add(status);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && artwork != null) artwork.Dispose();
        base.Dispose(disposing);
        if (disposing && appIcon != null) appIcon.Dispose();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (artwork == null) return;
        Graphics g = e.Graphics;
        GraphicsState state = g.Save();
        g.ScaleTransform(ClientSize.Width / 760f, ClientSize.Height / 686f);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawImage(artwork, new Rectangle(0, 0, 760, 455));

        // Draw the installed version over the concept's sample version.
        var badge = new Rectangle(303, 83, 305, 24);
        using (var fill = new SolidBrush(Color.FromArgb(19, 6, 7)))
        using (var line = new Pen(AccentColor))
        using (var type = new Font("Segoe UI", 12, FontStyle.Bold | FontStyle.Italic))
        using (var text = new SolidBrush(ForeColor))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.FillRectangle(fill, badge);
            g.DrawLine(line, badge.Left, badge.Bottom, badge.Right, badge.Bottom);
            g.DrawString("PC Recomp  /  Rev 1  /  " + version, type, text, badge, format);
        }

        var panel = new Rectangle(7, 440, 746, 240);
        using (var frame = CutCorners(panel, 16))
        using (var fill = new LinearGradientBrush(panel, PanelColor, BackColor, LinearGradientMode.Vertical))
        using (var glow = new Pen(Color.FromArgb(97, 27, 23), 6))
        using (var edge = new Pen(AccentColor, 1.6f))
        {
            g.FillPath(fill, frame);
            g.DrawPath(glow, frame);
            g.DrawPath(edge, frame);
            g.DrawRectangle(edge, 27, 482, 706, 25);
        }
        g.Restore(state);
    }

    private static GraphicsPath CutCorners(Rectangle bounds, int cut)
    {
        int left = bounds.Left, right = bounds.Right, top = bounds.Top, bottom = bounds.Bottom;
        var shape = new GraphicsPath();
        shape.AddPolygon(new[] {
            new Point(left + cut, top), new Point(right - cut, top), new Point(right, top + cut),
            new Point(right, bottom - cut), new Point(right - cut, bottom), new Point(left + cut, bottom),
            new Point(left, bottom - cut), new Point(left, top + cut)
        });
        return shape;
    }

    private void RunLauncherAction(Action action)
    {
        try { action(); }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenRuntimeFolder(string name)
    {
        string folder = Path.Combine(install, "game", name);
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void CreateDesktopShortcut()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!Directory.Exists(desktop))
            throw new DirectoryNotFoundException("Windows could not find your Desktop folder.");

        string shortcutPath = Path.Combine(desktop, "MechAssault.lnk");
        if (File.Exists(shortcutPath) &&
            MessageBox.Show(this, "Replace the existing MechAssault desktop shortcut?", Text,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        try
        {
            object shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod,
                                                           null, shell, new object[] { shortcutPath });
            try
            {
                Type shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut,
                                          new object[] { Application.ExecutablePath });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
                                          new object[] { install });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
        status.Text = "Desktop shortcut created.";
    }

    private string ReadLocal(string name)
    {
        string path = Path.Combine(install, name);
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    private void AddLabel(string text, int x, int y, int width, int height, float size, FontStyle style, Color color)
    {
        var label = new Label { Text = text, ForeColor = color, Font = new Font("Segoe UI", size, style),
                                BackColor = Color.Transparent };
        label.SetBounds(x, y, width, height);
        Controls.Add(label);
    }

    private Button AddButton(string text, int x, int y, int width, EventHandler action, bool primary = false)
    {
        var button = new LauncherButton(primary) { Text = text, ForeColor = ForeColor };
        button.SetBounds(x, y, width, primary ? 46 : 36);
        button.Click += action;
        Controls.Add(button);
        return button;
    }

    private sealed class LauncherButton : Button
    {
        private readonly bool primary;

        public LauncherButton(bool primary)
        {
            this.primary = primary;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            if (primary) Font = new Font("Segoe UI", 17, FontStyle.Bold | FontStyle.Italic);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool highlighted = Enabled && (Focused || ClientRectangle.Contains(PointToClient(MousePosition)));
            var face = Rectangle.Inflate(ClientRectangle, -3, -3);
            Color top = primary ? Color.FromArgb(162, 25, 17) : Color.FromArgb(58, 48, 50);
            Color bottom = primary ? Color.FromArgb(73, 9, 9) : Color.FromArgb(18, 13, 14);
            if (highlighted) top = ControlPaint.Light(top);
            using (var shape = CutCorners(face, Math.Max(4, Height / 5)))
            using (var gradient = new LinearGradientBrush(face, top, bottom, LinearGradientMode.Vertical))
            using (var glow = new Pen(Color.FromArgb(99, 29, 24), primary ? 5 : 3))
            using (var border = new Pen(highlighted ? Color.LightSalmon : primary ? AccentColor : Color.FromArgb(164, 80, 70)))
            {
                e.Graphics.FillPath(gradient, shape);
                e.Graphics.DrawPath(glow, shape);
                e.Graphics.DrawPath(border, shape);
            }
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(face, -8, -4), ForeColor, bottom);
            if (primary)
            {
                int center = Height / 2;
                int left = Width / 3 - 10;
                int radius = Height / 7;
                using (var glyph = new SolidBrush(ForeColor))
                    e.Graphics.FillPolygon(glyph, new[] {
                        new Point(left, center - radius), new Point(left + radius * 2, center),
                        new Point(left, center + radius)
                    });
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, face, Enabled ? ForeColor : Color.Silver,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    private void BrowseIso(object sender, EventArgs args)
    {
        using (var dialog = new OpenFileDialog { Filter = "Xbox disc images (*.iso)|*.iso" })
            if (dialog.ShowDialog(this) == DialogResult.OK) source.Text = dialog.FileName;
    }

    private void BrowseFolder(object sender, EventArgs args)
    {
        using (var dialog = new FolderBrowserDialog {
            Description = "Choose the folder containing default.xbe.", ShowNewFolderButton = false
        })
            if (dialog.ShowDialog(this) == DialogResult.OK) source.Text = dialog.SelectedPath;
    }

    private void Play(object sender, EventArgs args)
    {
        try
        {
            string path = source.Text.Trim().Trim('"');
            if (!File.Exists(Path.Combine(path, "default.xbe")) &&
                !(File.Exists(path) && String.Equals(Path.GetExtension(path), ".iso", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Choose a disc image or the folder containing default.xbe.");

            string runtime = Path.Combine(install, "game");
            var launch = new ProcessStartInfo(Path.Combine(runtime, "MechAssault.exe")) {
                WorkingDirectory = runtime, UseShellExecute = false
            };
            launch.EnvironmentVariables["MECHASSAULT_GAME_SOURCE"] = Path.GetFullPath(path);
            if (terrainTrace.Checked) launch.EnvironmentVariables["XBE_TERRAIN_TRACE"] = "1";
            File.WriteAllText(Path.Combine(install, "last-game-source.txt"), path);
            Process.Start(launch);
            Close();
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void CheckUpdates(object sender, EventArgs args)
    {
        check.Enabled = false;
        status.Text = "Checking GitHub releases...";
        try
        {
            string releases = await Task.Run((Func<string>)ReadReleases);
            var list = new JavaScriptSerializer().Deserialize<Release[]>(releases);
            var latest = list.Where(release => !release.draft)
                .Select(release => new {
                    Version = ParseVersion(release.tag_name),
                    Asset = (release.assets ?? new ReleaseAsset[0]).FirstOrDefault(asset => asset.name == Installer.AssetName)
                })
                .Where(item => item.Version != null && item.Asset != null)
                .OrderByDescending(item => item.Version).FirstOrDefault();
            Version installed = ParseVersion(version);
            if (latest == null) status.Text = "No Windows release ZIP is available.";
            else if (installed == null) status.Text = "Installed version unknown. Open GitHub releases.";
            else if (latest.Version <= installed) status.Text = "You're on the latest available build.";
            else if (MessageBox.Show(this, "Download and install v" + latest.Version +
                     "? The launcher will restart after the update.",
                     Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Enabled = false;
                status.Text = "Downloading and verifying v" + latest.Version + "...";
                string work = await Task.Run(() => Installer.Stage(install, latest.Asset.browser_download_url,
                    latest.Asset.digest, latest.Asset.size, latest.Version));
                Installer.Start(install, work);
                Close();
            }
            else status.Text = "Update available: v" + latest.Version;
        }
        catch (WebException error)
        {
            var response = error.Response as HttpWebResponse;
            status.Text = response != null && response.StatusCode == HttpStatusCode.NotFound
                ? "Private repo. Sign in with GitHub CLI or open GitHub releases."
                : "Couldn't reach GitHub. Try again or open GitHub releases.";
        }
        catch (Exception error)
        {
            status.Text = error.Message;
        }
        finally { if (!IsDisposed) { Enabled = true; check.Enabled = true; } }
    }

    private static Version ParseVersion(string tag)
    {
        Version result;
        return Version.TryParse((tag ?? "").TrimStart('v', 'V'), out result) ? result : null;
    }

    private sealed class Release
    {
        public string tag_name { get; set; }
        public bool draft { get; set; }
        public ReleaseAsset[] assets { get; set; }
    }

    private sealed class ReleaseAsset
    {
        public string name { get; set; }
        public string browser_download_url { get; set; }
        public string digest { get; set; }
        public long size { get; set; }
    }

    private static string ReadReleases()
    {
        // Use a tester's existing GitHub CLI session, if present, for private releases.
        try
        {
            var command = new ProcessStartInfo("gh.exe", "api " + ReleaseEndpoint) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            command.EnvironmentVariables["GH_PROMPT_DISABLED"] = "1";
            using (var cli = Process.Start(command))
            {
                var output = cli.StandardOutput.ReadToEndAsync();
                cli.BeginErrorReadLine();
                if (cli.WaitForExit(10000))
                {
                    if (cli.ExitCode == 0) return output.GetAwaiter().GetResult();
                }
                else cli.Kill();
            }
        }
        catch (System.ComponentModel.Win32Exception) { }

        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var request = WebRequest.CreateHttp("https://api.github.com/" + ReleaseEndpoint);
        request.UserAgent = "MechAssault-PC-Recomp";
        request.Accept = "application/vnd.github+json";
        request.Timeout = 10000;
        request.ReadWriteTimeout = 10000;
        using (var response = request.GetResponse())
        using (var reader = new StreamReader(response.GetResponseStream()))
            return reader.ReadToEnd();
    }

    private void OpenReleases()
    {
        try { Process.Start(new ProcessStartInfo(ReleasePage) { UseShellExecute = true }); }
        catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
