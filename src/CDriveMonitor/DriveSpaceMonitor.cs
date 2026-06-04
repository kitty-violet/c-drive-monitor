using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DriveSpaceMonitor
{
    public class ScanRow
    {
        public string Section;
        public string PathText;
        public long Bytes;
        public int Files;
        public DateTime LastWrite;
    }

    public class CleanupTarget
    {
        public string Name;
        public string PathText;
        public string Reason;
        public long Bytes;
        public int Files;
    }

    public class Snapshot
    {
        public DateTime Time;
        public long Total;
        public long Free;
        public long Used;
        public List<ScanRow> Rows = new List<ScanRow>();
    }

    public struct SizeResult
    {
        public long Bytes;
        public int Files;
    }

    public class MainForm : Form
    {
        private readonly string appFolder = AppDomain.CurrentDomain.BaseDirectory;
        private readonly string userRoot = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        private readonly string latestPath;
        private readonly string snapshotsPath;
        private readonly string cleanupLogPath;

        private readonly Label headerLabel = new Label();
        private readonly Label statusLabel = new Label();
        private readonly Panel contentPanel = new Panel();

        private readonly Panel cleanupPage = new Panel();
        private readonly Panel overviewPage = new Panel();
        private readonly Panel growthPage = new Panel();
        private readonly Panel historyPage = new Panel();
        private readonly Panel notesPage = new Panel();

        private readonly ListView cleanupList = new ListView();
        private readonly ListView overviewList = new ListView();
        private readonly ListView growthList = new ListView();
        private readonly ListView historyList = new ListView();

        private readonly Button estimateButton = new Button();
        private readonly Button cleanButton = new Button();
        private readonly Button scanButton = new Button();

        private List<CleanupTarget> cleanupTargets = new List<CleanupTarget>();

        public MainForm()
        {
            latestPath = Path.Combine(appFolder, "latest.tsv");
            snapshotsPath = Path.Combine(appFolder, "daily-snapshots.tsv");
            cleanupLogPath = Path.Combine(appFolder, "cleanup-log.txt");

            Text = "C Drive Monitor v3 - Stable UI";
            Width = 1180;
            Height = 760;
            MinimumSize = new Size(880, 560);
            StartPosition = FormStartPosition.CenterScreen;

            var split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.FixedPanel = FixedPanel.Panel1;
            split.SplitterWidth = 1;
            split.Panel1MinSize = 165;
            split.SplitterDistance = 180;
            Controls.Add(split);

            var nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.AutoScroll = true;
            nav.Padding = new Padding(10);
            nav.BackColor = Color.FromArgb(244, 246, 248);
            split.Panel1.Controls.Add(nav);

            var brand = new Label();
            brand.Text = "C Drive Monitor";
            brand.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            brand.Width = 145;
            brand.Height = 38;
            brand.TextAlign = ContentAlignment.MiddleLeft;
            nav.Controls.Add(brand);

            AddNavButton(nav, "Cleanup", () => ShowPage(cleanupPage, "Cleanup"));
            AddNavButton(nav, "Overview", () => ShowPage(overviewPage, "Overview"));
            AddNavButton(nav, "Daily Growth", () => ShowPage(growthPage, "Daily Growth"));
            AddNavButton(nav, "History", () => ShowPage(historyPage, "History"));
            AddNavButton(nav, "Notes", () => ShowPage(notesPage, "Notes"));
            AddNavButton(nav, "Open Folder", () => Process.Start("explorer.exe", appFolder));

            var right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.RowCount = 3;
            right.ColumnCount = 1;
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            split.Panel2.Controls.Add(right);

            headerLabel.Dock = DockStyle.Fill;
            headerLabel.Font = new Font("Segoe UI", 13, FontStyle.Bold);
            headerLabel.TextAlign = ContentAlignment.MiddleLeft;
            headerLabel.Padding = new Padding(12, 0, 0, 0);
            right.Controls.Add(headerLabel, 0, 0);

            contentPanel.Dock = DockStyle.Fill;
            contentPanel.Padding = new Padding(12);
            right.Controls.Add(contentPanel, 0, 1);

            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Color.FromArgb(80, 80, 80);
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Padding = new Padding(12, 0, 0, 0);
            statusLabel.Text = "Ready.";
            right.Controls.Add(statusLabel, 0, 2);

            BuildCleanupPage();
            BuildOverviewPage();
            BuildGrowthPage();
            BuildHistoryPage();
            BuildNotesPage();

            contentPanel.Controls.Add(cleanupPage);
            contentPanel.Controls.Add(overviewPage);
            contentPanel.Controls.Add(growthPage);
            contentPanel.Controls.Add(historyPage);
            contentPanel.Controls.Add(notesPage);

            Shown += async (s, e) =>
            {
                try
                {
                    LoadAllViews();
                    ShowPage(cleanupPage, "Cleanup");
                    await EstimateCleanup();
                }
                catch (Exception ex)
                {
                    LogStartupError(ex);
                    statusLabel.Text = "Startup load failed: " + ex.Message;
                }
            };
        }

        private void AddNavButton(FlowLayoutPanel nav, string text, Action action)
        {
            var button = new Button();
            button.Text = text;
            button.Width = 145;
            button.Height = 42;
            button.Margin = new Padding(0, 4, 0, 4);
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Click += (s, e) => action();
            nav.Controls.Add(button);
        }

        private void ShowPage(Panel page, string title)
        {
            cleanupPage.Visible = false;
            overviewPage.Visible = false;
            growthPage.Visible = false;
            historyPage.Visible = false;
            notesPage.Visible = false;
            page.Visible = true;
            page.BringToFront();
            headerLabel.Text = title;
            statusLabel.Text = title == "Cleanup"
                ? "Cleanup page is active. Nothing is deleted until you select items and confirm."
                : "Viewing " + title + ".";
        }

        private void BuildCleanupPage()
        {
            cleanupPage.Dock = DockStyle.Fill;
            cleanupPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 2;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.FlowDirection = FlowDirection.LeftToRight;
            top.WrapContents = false;
            top.Padding = new Padding(0, 8, 0, 0);

            estimateButton.Text = "Estimate";
            estimateButton.Width = 110;
            estimateButton.Height = 34;
            estimateButton.Click += async (s, e) => await EstimateCleanup();
            top.Controls.Add(estimateButton);

            cleanButton.Text = "Clean selected";
            cleanButton.Width = 135;
            cleanButton.Height = 34;
            cleanButton.Enabled = false;
            cleanButton.Click += async (s, e) => await CleanSelected();
            top.Controls.Add(cleanButton);

            var hint = new Label();
            hint.Text = "Only low-risk caches are listed. WPS/QQ/Autodesk/JetBrains/system files are not cleaned here.";
            hint.AutoSize = false;
            hint.Width = 470;
            hint.Height = 34;
            hint.AutoEllipsis = true;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            top.Controls.Add(hint);

            SetupCleanupList();
            cleanupList.Dock = DockStyle.Fill;
            layout.Controls.Add(top, 0, 0);
            layout.Controls.Add(cleanupList, 0, 1);
            cleanupPage.Controls.Add(layout);
        }

        private void BuildOverviewPage()
        {
            overviewPage.Dock = DockStyle.Fill;
            overviewPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 2;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            SetupList(overviewList, new[] { "Size GB", "Files", "Last write", "Section", "Path" }, new[] { 90, 80, 150, 130, 760 });
            overviewList.Dock = DockStyle.Fill;

            var top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.Padding = new Padding(0, 8, 0, 0);
            scanButton.Text = "Scan now";
            scanButton.Width = 110;
            scanButton.Height = 34;
            scanButton.Click += async (s, e) => await ScanAndRefresh();
            top.Controls.Add(scanButton);

            layout.Controls.Add(top, 0, 0);
            layout.Controls.Add(overviewList, 0, 1);
            overviewPage.Controls.Add(layout);
        }

        private void BuildGrowthPage()
        {
            growthPage.Dock = DockStyle.Fill;
            growthPage.Visible = false;
            SetupList(growthList, new[] { "Delta GB", "Now GB", "Previous GB", "Path" }, new[] { 95, 95, 110, 900 });
            growthList.Dock = DockStyle.Fill;
            growthPage.Controls.Add(growthList);
        }

        private void BuildHistoryPage()
        {
            historyPage.Dock = DockStyle.Fill;
            historyPage.Visible = false;
            SetupList(historyList, new[] { "Time", "Free GB", "Used GB", "Total GB" }, new[] { 180, 100, 100, 100 });
            historyList.Dock = DockStyle.Fill;
            historyPage.Controls.Add(historyList);
        }

        private void BuildNotesPage()
        {
            notesPage.Dock = DockStyle.Fill;
            notesPage.Visible = false;
            var box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Font = new Font("Consolas", 10);
            box.Dock = DockStyle.Fill;
            box.Text =
                "This is a conservative C-drive helper.\r\n\r\n" +
                "Cleanup tab:\r\n" +
                "- Estimate low-risk cache folders.\r\n" +
                "- Select targets manually.\r\n" +
                "- Clean selected only after a confirmation dialog.\r\n\r\n" +
                "Never cleaned by this app:\r\n" +
                "- Windows, Program Files, system files.\r\n" +
                "- WPSDrive, Kingsoft/WPS app data, QQ/Tencent data.\r\n" +
                "- Autodesk, JetBrains, MathWorks.\r\n\r\n" +
                "Daily Growth:\r\n" +
                "- Compares the newest scan with the previous scan.\r\n" +
                "- Run Scan now once per day to see what grew.";
            notesPage.Controls.Add(box);
        }

        private void SetupList(ListView list, string[] names, int[] widths)
        {
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.HideSelection = false;
            list.Font = new Font("Segoe UI", 9);
            list.Columns.Clear();
            for (int i = 0; i < names.Length; i++)
            {
                var align = names[i].Contains("GB") || names[i] == "Files" ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                list.Columns.Add(names[i], widths[i], align);
            }
        }

        private void SetupCleanupList()
        {
            cleanupList.View = View.Details;
            cleanupList.FullRowSelect = true;
            cleanupList.GridLines = true;
            cleanupList.HideSelection = false;
            cleanupList.CheckBoxes = true;
            cleanupList.Font = new Font("Segoe UI", 9);
            cleanupList.Columns.Clear();
            cleanupList.Columns.Add("Clean", 55);
            cleanupList.Columns.Add("Size GB", 90, HorizontalAlignment.Right);
            cleanupList.Columns.Add("Files", 80, HorizontalAlignment.Right);
            cleanupList.Columns.Add("Name", 180);
            cleanupList.Columns.Add("Reason", 220);
            cleanupList.Columns.Add("Path", 680);
        }

        private void LoadAllViews()
        {
            LoadLatest();
            LoadGrowth();
            LoadHistory();
        }

        private async Task ScanAndRefresh()
        {
            scanButton.Enabled = false;
            statusLabel.Text = "Scanning watched locations...";
            try
            {
                var snapshot = await Task.Run(() => BuildSnapshot());
                SaveSnapshot(snapshot);
                RenderOverview(snapshot.Rows);
                LoadGrowth();
                LoadHistory();
                statusLabel.Text = "Scan finished at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ".";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Scan failed: " + ex.Message;
            }
            finally
            {
                scanButton.Enabled = true;
            }
        }

        private Snapshot BuildSnapshot()
        {
            var drive = new DriveInfo("C");
            var snapshot = new Snapshot();
            snapshot.Time = DateTime.Now;
            snapshot.Total = drive.TotalSize;
            snapshot.Free = drive.AvailableFreeSpace;
            snapshot.Used = drive.TotalSize - drive.AvailableFreeSpace;

            foreach (var watch in AllWatchPaths())
            {
                if (!File.Exists(watch.PathText) && !Directory.Exists(watch.PathText)) continue;
                var row = MeasurePath(watch.PathText);
                row.Section = watch.Section;
                snapshot.Rows.Add(row);
            }
            snapshot.Rows = snapshot.Rows.OrderByDescending(r => r.Bytes).ToList();
            return snapshot;
        }

        private List<WatchPath> AllWatchPaths()
        {
            var list = new List<WatchPath>();
            Action<string, string> add = (section, path) => list.Add(new WatchPath { Section = section, PathText = path });

            add("Major candidate", Path.Combine(userRoot, "WPSDrive"));
            add("Major candidate", Path.Combine(userRoot, @"AppData\Roaming\kingsoft"));
            add("Major candidate", @"C:\Autodesk\WI");
            add("Major candidate", Path.Combine(userRoot, @"AppData\Local\JetBrains"));
            add("Major candidate", Path.Combine(userRoot, @"AppData\Local\MathWorks"));
            add("Major candidate", @"C:\ProgramData\Package Cache");
            add("Chat cache", Path.Combine(userRoot, @"AppData\Roaming\Tencent"));
            add("Chat cache", Path.Combine(userRoot, @"AppData\Roaming\QQ"));
            add("Chat cache", Path.Combine(userRoot, @"AppData\Roaming\QQEX"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\Cache"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\Code Cache"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\GPUCache"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\Cache"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\Code Cache"));
            add("Browser cache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\GPUCache"));
            add("Dev cache", Path.Combine(userRoot, @".cache\codex-runtimes"));
            add("Dev cache", Path.Combine(userRoot, @".cache\selenium"));
            add("Dev cache", Path.Combine(userRoot, @"AppData\Local\pip\Cache"));
            add("Dev cache", Path.Combine(userRoot, @"AppData\Local\npm-cache"));
            add("Dev cache", Path.Combine(userRoot, @"AppData\Roaming\Code\CachedExtensionVSIXs"));
            add("Dev cache", Path.Combine(userRoot, @".codex\logs_2.sqlite"));
            add("Temp", Path.Combine(userRoot, @"AppData\Local\Temp"));
            return list;
        }

        private List<CleanupTarget> LowRiskCleanupTargets()
        {
            var list = new List<CleanupTarget>();
            Action<string, string, string> add = (name, path, reason) => list.Add(new CleanupTarget { Name = name, PathText = path, Reason = reason });
            add("User Temp", Path.Combine(userRoot, @"AppData\Local\Temp"), "Temporary files");
            add("Chrome Cache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\Cache"), "Browser cache");
            add("Chrome Code Cache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\Code Cache"), "Browser code cache");
            add("Chrome GPUCache", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data\Default\GPUCache"), "Browser GPU cache");
            add("Edge Cache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\Cache"), "Browser cache");
            add("Edge Code Cache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\Code Cache"), "Browser code cache");
            add("Edge GPUCache", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data\Default\GPUCache"), "Browser GPU cache");
            add("pip Cache", Path.Combine(userRoot, @"AppData\Local\pip\Cache"), "Package cache");
            add("npm Cache", Path.Combine(userRoot, @"AppData\Local\npm-cache"), "Package cache");
            add("VS Code VSIX cache", Path.Combine(userRoot, @"AppData\Roaming\Code\CachedExtensionVSIXs"), "Extension installer cache");
            return list;
        }

        private async Task EstimateCleanup()
        {
            estimateButton.Enabled = false;
            cleanButton.Enabled = false;
            statusLabel.Text = "Estimating cleanup targets...";
            try
            {
                cleanupTargets = await Task.Run(() =>
                {
                    var items = LowRiskCleanupTargets();
                    foreach (var item in items)
                    {
                        if (Directory.Exists(item.PathText) || File.Exists(item.PathText))
                        {
                            var row = MeasurePath(item.PathText);
                            item.Bytes = row.Bytes;
                            item.Files = row.Files;
                        }
                    }
                    return items.OrderByDescending(x => x.Bytes).ToList();
                });
                RenderCleanup();
                cleanButton.Enabled = cleanupTargets.Any(x => x.Bytes > 0);
                statusLabel.Text = "Estimate finished. Select items, then click Clean selected.";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Estimate failed: " + ex.Message;
            }
            finally
            {
                estimateButton.Enabled = true;
            }
        }

        private void RenderCleanup()
        {
            cleanupList.BeginUpdate();
            cleanupList.Items.Clear();
            foreach (var item in cleanupTargets)
            {
                var row = new ListViewItem("");
                row.SubItems.Add(ToGb(item.Bytes));
                row.SubItems.Add(item.Files.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(item.Name);
                row.SubItems.Add(item.Reason);
                row.SubItems.Add(item.PathText);
                cleanupList.Items.Add(row);
            }
            cleanupList.EndUpdate();
        }

        private async Task CleanSelected()
        {
            var selected = cleanupList.CheckedItems.Cast<ListViewItem>()
                .Select(x => cleanupTargets.FirstOrDefault(t => string.Equals(t.PathText, x.SubItems[5].Text, StringComparison.OrdinalIgnoreCase)))
                .Where(x => x != null && x.Bytes > 0)
                .ToList();
            if (!selected.Any())
            {
                MessageBox.Show("No cleanup targets selected.", "Cleanup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var total = selected.Sum(x => x.Bytes);
            var text = "Clean selected low-risk caches?\r\n\r\n" +
                       string.Join("\r\n", selected.Select(x => "- " + x.Name + " (" + ToGb(x.Bytes) + " GB)")) +
                       "\r\n\r\nEstimated: " + ToGb(total) + " GB";
            if (MessageBox.Show(text, "Confirm cleanup", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            cleanButton.Enabled = false;
            statusLabel.Text = "Cleaning selected caches...";
            await Task.Run(() => CleanTargets(selected));
            statusLabel.Text = "Cleanup finished. Estimating again...";
            await EstimateCleanup();
            await ScanAndRefresh();
            ShowPage(cleanupPage, "Cleanup");
        }

        private void CleanTargets(List<CleanupTarget> selected)
        {
            using (var writer = new StreamWriter(Path.Combine(appFolder, "cleanup-log.txt"), true, Encoding.UTF8))
            {
                writer.WriteLine("=== Cleanup " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
                foreach (var target in selected)
                {
                    writer.WriteLine("Target: " + target.PathText);
                    if (!IsAllowedCleanupPath(target.PathText))
                    {
                        writer.WriteLine("Skipped: not allowed");
                        continue;
                    }
                    DeleteContents(target.PathText, writer);
                }
            }
        }

        private bool IsAllowedCleanupPath(string path)
        {
            var full = Path.GetFullPath(path).TrimEnd('\\');
            return LowRiskCleanupTargets().Any(t => string.Equals(Path.GetFullPath(t.PathText).TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase));
        }

        private void DeleteContents(string path, StreamWriter writer)
        {
            if (File.Exists(path))
            {
                TryDeleteFile(path, writer);
                return;
            }
            if (!Directory.Exists(path)) return;

            foreach (var file in SafeFiles(path)) TryDeleteFile(file, writer);
            foreach (var dir in SafeDirectories(path).OrderByDescending(d => d.Length))
            {
                try
                {
                    if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir, false);
                }
                catch { }
            }
        }

        private void TryDeleteFile(string file, StreamWriter writer)
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
                writer.WriteLine("Deleted: " + file);
            }
            catch (Exception ex)
            {
                writer.WriteLine("Failed: " + file + " | " + ex.Message);
            }
        }

        private IEnumerable<string> SafeFiles(string root)
        {
            var stack = new Stack<string>();
            if (Directory.Exists(root)) stack.Push(root);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                string[] files = new string[0];
                string[] dirs = new string[0];
                try { files = Directory.GetFiles(current); } catch { }
                foreach (var file in files) yield return file;
                try { dirs = Directory.GetDirectories(current); } catch { }
                foreach (var dir in dirs) if (!IsReparse(dir)) stack.Push(dir);
            }
        }

        private IEnumerable<string> SafeDirectories(string root)
        {
            var stack = new Stack<string>();
            if (Directory.Exists(root)) stack.Push(root);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                string[] dirs = new string[0];
                try { dirs = Directory.GetDirectories(current); } catch { }
                foreach (var dir in dirs)
                {
                    if (IsReparse(dir)) continue;
                    yield return dir;
                    stack.Push(dir);
                }
            }
        }

        private void LoadLatest()
        {
            if (!File.Exists(latestPath)) return;
            RenderOverview(ReadLatestRows());
        }

        private List<ScanRow> ReadLatestRows()
        {
            var rows = new List<ScanRow>();
            foreach (var line in File.ReadAllLines(latestPath, Encoding.UTF8).Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length < 5) continue;
                rows.Add(new ScanRow
                {
                    Section = parts[0],
                    PathText = parts[1],
                    Bytes = GbToBytes(parts[2]),
                    Files = ParseInt(parts[3]),
                    LastWrite = ParseDate(parts[4])
                });
            }
            return rows.OrderByDescending(x => x.Bytes).ToList();
        }

        private void RenderOverview(List<ScanRow> rows)
        {
            overviewList.BeginUpdate();
            overviewList.Items.Clear();
            foreach (var row in rows)
            {
                var item = new ListViewItem(ToGb(row.Bytes));
                item.SubItems.Add(row.Files.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(row.LastWrite == DateTime.MinValue ? "" : row.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"));
                item.SubItems.Add(row.Section);
                item.SubItems.Add(row.PathText);
                overviewList.Items.Add(item);
            }
            overviewList.EndUpdate();
        }

        private void LoadGrowth()
        {
            var snaps = ReadSnapshots();
            growthList.BeginUpdate();
            growthList.Items.Clear();
            if (snaps.Count < 2)
            {
                var item = new ListViewItem("0.000");
                item.SubItems.Add("0.000");
                item.SubItems.Add("0.000");
                item.SubItems.Add("Need at least two scans.");
                growthList.Items.Add(item);
                growthList.EndUpdate();
                return;
            }

            var latest = snaps[snaps.Count - 1];
            var prev = snaps[snaps.Count - 2];
            var prevMap = prev.Rows.GroupBy(x => x.PathText).ToDictionary(g => g.Key, g => g.First().Bytes, StringComparer.OrdinalIgnoreCase);
            foreach (var row in latest.Rows)
            {
                long oldBytes;
                prevMap.TryGetValue(row.PathText, out oldBytes);
                var delta = row.Bytes - oldBytes;
                if (Math.Abs(delta) < 5L * 1024L * 1024L) continue;
                var item = new ListViewItem(ToGb(delta));
                item.SubItems.Add(ToGb(row.Bytes));
                item.SubItems.Add(ToGb(oldBytes));
                item.SubItems.Add(row.PathText);
                if (delta > 0) item.ForeColor = Color.FromArgb(160, 50, 30);
                growthList.Items.Add(item);
            }
            growthList.EndUpdate();
        }

        private void LoadHistory()
        {
            var snaps = ReadSnapshots();
            historyList.BeginUpdate();
            historyList.Items.Clear();
            foreach (var snap in snaps.OrderByDescending(x => x.Time).Take(100))
            {
                var item = new ListViewItem(snap.Time.ToString("yyyy-MM-dd HH:mm:ss"));
                item.SubItems.Add(ToGb(snap.Free));
                item.SubItems.Add(ToGb(snap.Used));
                item.SubItems.Add(ToGb(snap.Total));
                historyList.Items.Add(item);
            }
            historyList.EndUpdate();
        }

        private List<Snapshot> ReadSnapshots()
        {
            var result = new List<Snapshot>();
            if (!File.Exists(snapshotsPath)) return result;
            var map = new Dictionary<string, Snapshot>();
            foreach (var line in File.ReadAllLines(snapshotsPath, Encoding.UTF8).Skip(1))
            {
                var p = line.Split('\t');
                if (p.Length < 10) continue;
                Snapshot snap;
                if (!map.TryGetValue(p[0], out snap))
                {
                    snap = new Snapshot
                    {
                        Time = ParseDate(p[1]),
                        Free = GbToBytes(p[2]),
                        Used = GbToBytes(p[3]),
                        Total = GbToBytes(p[4])
                    };
                    map[p[0]] = snap;
                }
                snap.Rows.Add(new ScanRow
                {
                    Section = p[5],
                    PathText = p[6],
                    Bytes = GbToBytes(p[7]),
                    Files = ParseInt(p[8]),
                    LastWrite = ParseDate(p[9])
                });
            }
            return map.Values.OrderBy(x => x.Time).ToList();
        }

        private void SaveSnapshot(Snapshot snapshot)
        {
            using (var writer = new StreamWriter(latestPath, false, Encoding.UTF8))
            {
                writer.WriteLine("section\tpath\tsize_gb\tfiles\tlast_write");
                foreach (var row in snapshot.Rows)
                {
                    writer.WriteLine(string.Join("\t", row.Section, row.PathText, ToGb(row.Bytes), row.Files.ToString(CultureInfo.InvariantCulture), row.LastWrite.ToString("yyyy-MM-dd HH:mm:ss")));
                }
            }

            var exists = File.Exists(snapshotsPath);
            using (var writer = new StreamWriter(snapshotsPath, true, Encoding.UTF8))
            {
                if (!exists)
                {
                    writer.WriteLine("scan_id\ttime\tfree_gb\tused_gb\ttotal_gb\tsection\tpath\tsize_gb\tfiles\tlast_write");
                }
                var id = snapshot.Time.ToString("yyyyMMddHHmmss");
                foreach (var row in snapshot.Rows)
                {
                    writer.WriteLine(string.Join("\t", id, snapshot.Time.ToString("yyyy-MM-dd HH:mm:ss"), ToGb(snapshot.Free), ToGb(snapshot.Used), ToGb(snapshot.Total), row.Section, row.PathText, ToGb(row.Bytes), row.Files.ToString(CultureInfo.InvariantCulture), row.LastWrite.ToString("yyyy-MM-dd HH:mm:ss")));
                }
            }
        }

        private ScanRow MeasurePath(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    var info = new FileInfo(path);
                    return new ScanRow { PathText = path, Bytes = info.Length, Files = 1, LastWrite = info.LastWriteTime };
                }
                catch { return new ScanRow { PathText = path, Bytes = 0, Files = 0, LastWrite = DateTime.MinValue }; }
            }
            var size = MeasureDirectory(path);
            return new ScanRow { PathText = path, Bytes = size.Bytes, Files = size.Files, LastWrite = SafeLastWrite(path) };
        }

        private SizeResult MeasureDirectory(string root)
        {
            var result = new SizeResult();
            if (!Directory.Exists(root)) return result;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                string[] files = new string[0];
                string[] dirs = new string[0];
                try { files = Directory.GetFiles(current); } catch { }
                foreach (var file in files)
                {
                    try
                    {
                        result.Bytes += new FileInfo(file).Length;
                        result.Files++;
                    }
                    catch { }
                }
                try { dirs = Directory.GetDirectories(current); } catch { }
                foreach (var dir in dirs) if (!IsReparse(dir)) stack.Push(dir);
            }
            return result;
        }

        private bool IsReparse(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint; }
            catch { return true; }
        }

        private DateTime SafeLastWrite(string path)
        {
            try
            {
                if (File.Exists(path)) return File.GetLastWriteTime(path);
                if (Directory.Exists(path)) return Directory.GetLastWriteTime(path);
            }
            catch { }
            return DateTime.MinValue;
        }

        private string ToGb(long bytes)
        {
            return Math.Round(bytes / 1024.0 / 1024.0 / 1024.0, 3).ToString("0.000", CultureInfo.InvariantCulture);
        }

        private long GbToBytes(string text)
        {
            double value;
            if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value)) return 0;
            return (long)(value * 1024.0 * 1024.0 * 1024.0);
        }

        private int ParseInt(string text)
        {
            int value;
            return int.TryParse(text, out value) ? value : 0;
        }

        private DateTime ParseDate(string text)
        {
            DateTime value;
            return DateTime.TryParse(text, out value) ? value : DateTime.MinValue;
        }

        [STAThread]
        public static void Main()
        {
            Application.ThreadException += (s, e) => LogStartupError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => LogStartupError(e.ExceptionObject as Exception);
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                LogStartupError(ex);
                MessageBox.Show("C Drive Monitor failed to start.\r\n\r\n" + ex.Message, "C Drive Monitor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void LogStartupError(Exception ex)
        {
            if (ex == null) return;
            try
            {
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-log.txt");
                File.AppendAllText(path, "=== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===\r\n" + ex + "\r\n\r\n", Encoding.UTF8);
            }
            catch { }
        }
    }

    public class WatchPath
    {
        public string Section;
        public string PathText;
    }
}
