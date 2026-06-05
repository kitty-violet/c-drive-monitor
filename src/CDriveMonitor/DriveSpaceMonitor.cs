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

        private readonly Panel dashboardPage = new Panel();
        private readonly Panel cleanupPage = new Panel();
        private readonly Panel overviewPage = new Panel();
        private readonly Panel growthPage = new Panel();
        private readonly Panel historyPage = new Panel();
        private readonly Panel notesPage = new Panel();

        private readonly ListView dashboardList = new ListView();
        private readonly ListView cleanupList = new ListView();
        private readonly ListView overviewList = new ListView();
        private readonly ListView growthList = new ListView();
        private readonly ListView historyList = new ListView();

        private readonly Label dashboardDriveLabel = new Label();
        private readonly Label dashboardCleanupLabel = new Label();
        private readonly Label dashboardGrowthLabel = new Label();
        private readonly Label cleanupSummaryLabel = new Label();
        private readonly Label overviewSummaryLabel = new Label();
        private readonly Label growthSummaryLabel = new Label();
        private readonly Label historySummaryLabel = new Label();

        private readonly Button estimateButton = new Button();
        private readonly Button cleanButton = new Button();
        private readonly Button scanButton = new Button();
        private readonly Button selectNonZeroButton = new Button();
        private readonly Button clearSelectionButton = new Button();
        private readonly Button openSelectedButton = new Button();
        private readonly Button viewCleanupLogButton = new Button();

        private List<CleanupTarget> cleanupTargets = new List<CleanupTarget>();
        private Snapshot latestSnapshot;
        private bool updatingCleanupChecks;

        public MainForm()
        {
            latestPath = Path.Combine(appFolder, "latest.tsv");
            snapshotsPath = Path.Combine(appFolder, "daily-snapshots.tsv");
            cleanupLogPath = Path.Combine(appFolder, "cleanup-log.txt");

            Text = "C Drive Monitor";
            Width = 1180;
            Height = 760;
            MinimumSize = new Size(980, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9);
            BackColor = Color.FromArgb(246, 248, 251);

            var split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.FixedPanel = FixedPanel.Panel1;
            split.SplitterWidth = 1;
            split.Panel1MinSize = 190;
            split.SplitterDistance = 205;
            Controls.Add(split);

            var nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.AutoScroll = true;
            nav.Padding = new Padding(12, 14, 12, 12);
            nav.BackColor = Color.FromArgb(36, 43, 54);
            split.Panel1.Controls.Add(nav);

            var brand = new Label();
            brand.Text = "C Drive Monitor";
            brand.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            brand.ForeColor = Color.White;
            brand.Width = 170;
            brand.Height = 48;
            brand.TextAlign = ContentAlignment.MiddleLeft;
            nav.Controls.Add(brand);

            AddNavButton(nav, "Dashboard", () => ShowPage(dashboardPage, "Dashboard"));
            AddNavButton(nav, "Cleanup", () => ShowPage(cleanupPage, "Cleanup"));
            AddNavButton(nav, "Overview", () => ShowPage(overviewPage, "Overview"));
            AddNavButton(nav, "Daily Growth", () => ShowPage(growthPage, "Daily Growth"));
            AddNavButton(nav, "History", () => ShowPage(historyPage, "History"));
            AddNavButton(nav, "Notes", () => ShowPage(notesPage, "Notes"));
            AddNavButton(nav, "Open Data Folder", () => OpenAppFolder());

            var right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.RowCount = 3;
            right.ColumnCount = 1;
            right.BackColor = Color.FromArgb(246, 248, 251);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            split.Panel2.Controls.Add(right);

            headerLabel.Dock = DockStyle.Fill;
            headerLabel.Font = new Font("Segoe UI", 13, FontStyle.Bold);
            headerLabel.ForeColor = Color.FromArgb(28, 34, 44);
            headerLabel.BackColor = Color.White;
            headerLabel.TextAlign = ContentAlignment.MiddleLeft;
            headerLabel.Padding = new Padding(18, 0, 0, 0);
            right.Controls.Add(headerLabel, 0, 0);

            contentPanel.Dock = DockStyle.Fill;
            contentPanel.Padding = new Padding(14);
            contentPanel.BackColor = Color.FromArgb(246, 248, 251);
            right.Controls.Add(contentPanel, 0, 1);

            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Color.FromArgb(80, 80, 80);
            statusLabel.BackColor = Color.White;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Padding = new Padding(18, 0, 0, 0);
            statusLabel.Text = "Ready.";
            right.Controls.Add(statusLabel, 0, 2);

            BuildDashboardPage();
            BuildCleanupPage();
            BuildOverviewPage();
            BuildGrowthPage();
            BuildHistoryPage();
            BuildNotesPage();

            contentPanel.Controls.Add(dashboardPage);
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
                    ShowPage(dashboardPage, "Dashboard");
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
            button.Width = 170;
            button.Height = 42;
            button.Margin = new Padding(0, 4, 0, 4);
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(10, 0, 0, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(47, 56, 70);
            button.ForeColor = Color.White;
            button.Cursor = Cursors.Hand;
            button.Click += (s, e) => action();
            nav.Controls.Add(button);
        }

        private void ShowPage(Panel page, string title)
        {
            dashboardPage.Visible = false;
            cleanupPage.Visible = false;
            overviewPage.Visible = false;
            growthPage.Visible = false;
            historyPage.Visible = false;
            notesPage.Visible = false;
            page.Visible = true;
            page.BringToFront();
            headerLabel.Text = title;
            if (title == "Dashboard")
            {
                statusLabel.Text = "Dashboard shows current C: space, cleanup estimate, latest scan, and daily trend.";
                UpdateDashboard();
            }
            else if (title == "Cleanup")
            {
                statusLabel.Text = "Cleanup is manual only. Select low-risk caches and confirm before anything is deleted.";
            }
            else
            {
                statusLabel.Text = "Viewing " + title + ".";
            }
        }

        private void BuildDashboardPage()
        {
            dashboardPage.Dock = DockStyle.Fill;
            dashboardPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 3;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var cards = new TableLayoutPanel();
            cards.Dock = DockStyle.Fill;
            cards.ColumnCount = 3;
            cards.RowCount = 1;
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            cards.Controls.Add(CreateInfoPanel("C: drive", dashboardDriveLabel), 0, 0);
            cards.Controls.Add(CreateInfoPanel("Cleanup estimate", dashboardCleanupLabel), 1, 0);
            cards.Controls.Add(CreateInfoPanel("Daily trend", dashboardGrowthLabel), 2, 0);

            var actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.WrapContents = false;
            actions.Padding = new Padding(0, 6, 0, 0);

            var dashScanButton = CreateCommandButton("Scan now", 116);
            dashScanButton.Click += async (s, e) => await ScanAndRefresh();
            actions.Controls.Add(dashScanButton);

            var dashEstimateButton = CreateCommandButton("Estimate cleanup", 150);
            dashEstimateButton.Click += async (s, e) => await EstimateCleanup();
            actions.Controls.Add(dashEstimateButton);

            var openFolderButton = CreateCommandButton("Open data folder", 150);
            openFolderButton.Click += (s, e) => OpenAppFolder();
            actions.Controls.Add(openFolderButton);

            SetupList(dashboardList, new[] { "Size GB", "Files", "Last write", "Section", "Path" }, new[] { 92, 82, 155, 150, 700 });
            dashboardList.Dock = DockStyle.Fill;

            layout.Controls.Add(cards, 0, 0);
            layout.Controls.Add(actions, 0, 1);
            layout.Controls.Add(dashboardList, 0, 2);
            dashboardPage.Controls.Add(layout);
        }

        private Panel CreateInfoPanel(string title, Label valueLabel)
        {
            var panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.Margin = new Padding(0, 0, 10, 10);
            panel.Padding = new Padding(12);
            panel.BackColor = Color.White;
            panel.BorderStyle = BorderStyle.FixedSingle;

            var titleLabel = new Label();
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 24;
            titleLabel.Text = title;
            titleLabel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            titleLabel.ForeColor = Color.FromArgb(70, 80, 96);

            valueLabel.Dock = DockStyle.Fill;
            valueLabel.AutoSize = false;
            valueLabel.Font = new Font("Segoe UI", 10, FontStyle.Regular);
            valueLabel.ForeColor = Color.FromArgb(26, 32, 42);
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.AutoEllipsis = true;

            panel.Controls.Add(valueLabel);
            panel.Controls.Add(titleLabel);
            return panel;
        }

        private Button CreateCommandButton(string text, int width)
        {
            var button = new Button();
            StyleCommandButton(button, text, width);
            return button;
        }

        private void StyleCommandButton(Button button, string text, int width)
        {
            button.Text = text;
            button.Width = width;
            button.Height = 34;
            button.Margin = new Padding(0, 4, 8, 4);
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Color.White;
            button.ForeColor = Color.FromArgb(28, 34, 44);
            button.FlatAppearance.BorderColor = Color.FromArgb(206, 213, 224);
            button.Cursor = Cursors.Hand;
        }

        private void BuildCleanupPage()
        {
            cleanupPage.Dock = DockStyle.Fill;
            cleanupPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 2;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.FlowDirection = FlowDirection.LeftToRight;
            top.WrapContents = true;
            top.Padding = new Padding(0, 6, 0, 0);

            StyleCommandButton(estimateButton, "Estimate", 104);
            estimateButton.Click += async (s, e) => await EstimateCleanup();
            top.Controls.Add(estimateButton);

            StyleCommandButton(cleanButton, "Clean selected", 132);
            cleanButton.Enabled = false;
            cleanButton.Click += async (s, e) => await CleanSelected();
            top.Controls.Add(cleanButton);

            StyleCommandButton(selectNonZeroButton, "Select non-zero", 132);
            selectNonZeroButton.Click += (s, e) => SelectCleanupItems(true);
            top.Controls.Add(selectNonZeroButton);

            StyleCommandButton(clearSelectionButton, "Clear", 78);
            clearSelectionButton.Click += (s, e) => SelectCleanupItems(false);
            top.Controls.Add(clearSelectionButton);

            StyleCommandButton(openSelectedButton, "Open selected", 122);
            openSelectedButton.Click += (s, e) => OpenSelectedCleanupPath();
            top.Controls.Add(openSelectedButton);

            StyleCommandButton(viewCleanupLogButton, "View log", 92);
            viewCleanupLogButton.Click += (s, e) => OpenCleanupLog();
            top.Controls.Add(viewCleanupLogButton);

            cleanupSummaryLabel.AutoSize = false;
            cleanupSummaryLabel.Width = 760;
            cleanupSummaryLabel.Height = 34;
            cleanupSummaryLabel.AutoEllipsis = true;
            cleanupSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            cleanupSummaryLabel.ForeColor = Color.FromArgb(70, 80, 96);
            cleanupSummaryLabel.Text = "Only low-risk caches are listed. Major app data and system folders are view-only.";
            top.Controls.Add(cleanupSummaryLabel);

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
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            SetupList(overviewList, new[] { "Size GB", "Files", "Last write", "Section", "Path" }, new[] { 90, 80, 150, 130, 760 });
            overviewList.Dock = DockStyle.Fill;

            var top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.WrapContents = true;
            top.Padding = new Padding(0, 6, 0, 0);
            StyleCommandButton(scanButton, "Scan now", 110);
            scanButton.Click += async (s, e) => await ScanAndRefresh();
            top.Controls.Add(scanButton);

            var openFolderButton = CreateCommandButton("Open data folder", 150);
            openFolderButton.Click += (s, e) => OpenAppFolder();
            top.Controls.Add(openFolderButton);

            overviewSummaryLabel.AutoSize = false;
            overviewSummaryLabel.Width = 720;
            overviewSummaryLabel.Height = 34;
            overviewSummaryLabel.AutoEllipsis = true;
            overviewSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            overviewSummaryLabel.ForeColor = Color.FromArgb(70, 80, 96);
            top.Controls.Add(overviewSummaryLabel);

            layout.Controls.Add(top, 0, 0);
            layout.Controls.Add(overviewList, 0, 1);
            overviewPage.Controls.Add(layout);
        }

        private void BuildGrowthPage()
        {
            growthPage.Dock = DockStyle.Fill;
            growthPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 2;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            growthSummaryLabel.Dock = DockStyle.Fill;
            growthSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            growthSummaryLabel.ForeColor = Color.FromArgb(70, 80, 96);
            growthSummaryLabel.AutoEllipsis = true;
            growthSummaryLabel.Padding = new Padding(2, 8, 0, 0);

            SetupList(growthList, new[] { "Delta GB", "Now GB", "Previous GB", "Section", "Path" }, new[] { 95, 95, 110, 130, 740 });
            growthList.Dock = DockStyle.Fill;

            layout.Controls.Add(growthSummaryLabel, 0, 0);
            layout.Controls.Add(growthList, 0, 1);
            growthPage.Controls.Add(layout);
        }

        private void BuildHistoryPage()
        {
            historyPage.Dock = DockStyle.Fill;
            historyPage.Visible = false;

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 2;
            layout.ColumnCount = 1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            historySummaryLabel.Dock = DockStyle.Fill;
            historySummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            historySummaryLabel.ForeColor = Color.FromArgb(70, 80, 96);
            historySummaryLabel.AutoEllipsis = true;
            historySummaryLabel.Padding = new Padding(2, 8, 0, 0);

            SetupList(historyList, new[] { "Time", "Free GB", "Used GB", "Total GB", "Used %" }, new[] { 180, 100, 100, 100, 90 });
            historyList.Dock = DockStyle.Fill;

            layout.Controls.Add(historySummaryLabel, 0, 0);
            layout.Controls.Add(historyList, 0, 1);
            historyPage.Controls.Add(layout);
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

        private void AddWatchPath(List<WatchPath> list, string section, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (!File.Exists(path) && !Directory.Exists(path)) return;
            list.Add(new WatchPath { Section = section, PathText = path });
        }

        private void AddBrowserWatchPaths(List<WatchPath> list, string browserName, string userDataRoot)
        {
            foreach (var profile in BrowserProfiles(userDataRoot))
            {
                var label = browserName + " browser cache";
                AddWatchPath(list, label, Path.Combine(profile, "Cache"));
                AddWatchPath(list, label, Path.Combine(profile, "Code Cache"));
                AddWatchPath(list, label, Path.Combine(profile, "GPUCache"));
                AddWatchPath(list, label, Path.Combine(profile, @"Service Worker\CacheStorage"));
                AddWatchPath(list, label, Path.Combine(profile, @"Storage\ext"));
            }
        }

        private void AddCleanupTarget(List<CleanupTarget> list, string name, string path, string reason)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            list.Add(new CleanupTarget { Name = name, PathText = path, Reason = reason });
        }

        private void AddBrowserCleanupTargets(List<CleanupTarget> list, string browserName, string userDataRoot)
        {
            foreach (var profile in BrowserProfiles(userDataRoot))
            {
                var profileName = Path.GetFileName(profile);
                AddCleanupTarget(list, browserName + " " + profileName + " Cache", Path.Combine(profile, "Cache"), "Browser cache");
                AddCleanupTarget(list, browserName + " " + profileName + " Code Cache", Path.Combine(profile, "Code Cache"), "Browser code cache");
                AddCleanupTarget(list, browserName + " " + profileName + " GPUCache", Path.Combine(profile, "GPUCache"), "Browser GPU cache");
                AddCleanupTarget(list, browserName + " " + profileName + " Service Worker Cache", Path.Combine(profile, @"Service Worker\CacheStorage"), "Browser service-worker cache");
            }
        }

        private IEnumerable<string> BrowserProfiles(string userDataRoot)
        {
            if (!Directory.Exists(userDataRoot)) yield break;

            var defaultProfile = Path.Combine(userDataRoot, "Default");
            if (Directory.Exists(defaultProfile)) yield return defaultProfile;

            string[] dirs;
            try { dirs = Directory.GetDirectories(userDataRoot, "Profile *"); }
            catch { dirs = new string[0]; }

            foreach (var dir in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                if (!IsReparse(dir)) yield return dir;
            }
        }

        private void SetupList(ListView list, string[] names, int[] widths)
        {
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.HideSelection = false;
            list.Font = new Font("Segoe UI", 9);
            list.BackColor = Color.White;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Columns.Clear();
            for (int i = 0; i < names.Length; i++)
            {
                var align = names[i].Contains("GB") || names[i] == "Files" ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                list.Columns.Add(names[i], widths[i], align);
            }
            list.DoubleClick += (s, e) => OpenPathFromList(list);
        }

        private void SetupCleanupList()
        {
            cleanupList.View = View.Details;
            cleanupList.FullRowSelect = true;
            cleanupList.GridLines = true;
            cleanupList.HideSelection = false;
            cleanupList.CheckBoxes = true;
            cleanupList.Font = new Font("Segoe UI", 9);
            cleanupList.BackColor = Color.White;
            cleanupList.BorderStyle = BorderStyle.FixedSingle;
            cleanupList.Columns.Clear();
            cleanupList.Columns.Add("Clean", 55);
            cleanupList.Columns.Add("Size GB", 90, HorizontalAlignment.Right);
            cleanupList.Columns.Add("Files", 80, HorizontalAlignment.Right);
            cleanupList.Columns.Add("Name", 180);
            cleanupList.Columns.Add("Reason", 220);
            cleanupList.Columns.Add("Path", 680);
            cleanupList.ItemChecked += (s, e) =>
            {
                if (!updatingCleanupChecks) UpdateCleanupSelectionState();
            };
            cleanupList.DoubleClick += (s, e) => OpenSelectedCleanupPath();
        }

        private void LoadAllViews()
        {
            LoadLatest();
            LoadGrowth();
            LoadHistory();
            UpdateDashboard();
        }

        private async Task ScanAndRefresh()
        {
            if (!scanButton.Enabled) return;
            scanButton.Enabled = false;
            statusLabel.Text = "Scanning watched locations...";
            try
            {
                var snapshot = await Task.Run(() => BuildSnapshot(path => SetStatusFromWorker("Scanning " + path + "...")));
                SaveSnapshot(snapshot);
                latestSnapshot = snapshot;
                RenderOverview(snapshot.Rows);
                RenderDashboardList(snapshot.Rows);
                LoadGrowth();
                LoadHistory();
                UpdateDashboard();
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
            return BuildSnapshot(null);
        }

        private Snapshot BuildSnapshot(Action<string> progress)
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
                if (progress != null) progress(watch.Section + ": " + ShortPath(watch.PathText));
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
            AddWatchPath(list, "User files (view only)", Path.Combine(userRoot, "Desktop"));
            AddWatchPath(list, "User files (view only)", Path.Combine(userRoot, "Downloads"));
            AddWatchPath(list, "User files (view only)", Path.Combine(userRoot, "Documents"));
            AddWatchPath(list, "User files (view only)", Path.Combine(userRoot, "Pictures"));
            AddWatchPath(list, "User files (view only)", Path.Combine(userRoot, "Videos"));

            AddWatchPath(list, "Major app data (view only)", Path.Combine(userRoot, "WPSDrive"));
            AddWatchPath(list, "Major app data (view only)", Path.Combine(userRoot, @"AppData\Roaming\kingsoft"));
            AddWatchPath(list, "Major app data (view only)", @"C:\Autodesk\WI");
            AddWatchPath(list, "Major app data (view only)", Path.Combine(userRoot, @"AppData\Local\JetBrains"));
            AddWatchPath(list, "Major app data (view only)", Path.Combine(userRoot, @"AppData\Local\MathWorks"));
            AddWatchPath(list, "Installers (view only)", @"C:\ProgramData\Package Cache");
            AddWatchPath(list, "Chat data (view only)", Path.Combine(userRoot, @"AppData\Roaming\Tencent"));
            AddWatchPath(list, "Chat data (view only)", Path.Combine(userRoot, @"AppData\Roaming\QQ"));
            AddWatchPath(list, "Chat data (view only)", Path.Combine(userRoot, @"AppData\Roaming\QQEX"));

            AddBrowserWatchPaths(list, "Edge", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data"));
            AddBrowserWatchPaths(list, "Chrome", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data"));

            AddWatchPath(list, "Dev cache (view only)", Path.Combine(userRoot, @".cache\codex-runtimes"));
            AddWatchPath(list, "Dev cache (view only)", Path.Combine(userRoot, @".cache\selenium"));
            AddWatchPath(list, "Dev cache", Path.Combine(userRoot, @"AppData\Local\pip\Cache"));
            AddWatchPath(list, "Dev cache", Path.Combine(userRoot, @"AppData\Local\npm-cache"));
            AddWatchPath(list, "Dev cache", Path.Combine(userRoot, @"AppData\Roaming\Code\CachedExtensionVSIXs"));
            AddWatchPath(list, "Codex data (view only)", Path.Combine(userRoot, @".codex\logs_2.sqlite"));
            AddWatchPath(list, "Temp", Path.Combine(userRoot, @"AppData\Local\Temp"));
            return list.GroupBy(x => x.PathText, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        private List<CleanupTarget> LowRiskCleanupTargets()
        {
            var list = new List<CleanupTarget>();
            AddCleanupTarget(list, "User Temp", Path.Combine(userRoot, @"AppData\Local\Temp"), "Temporary files");
            AddBrowserCleanupTargets(list, "Chrome", Path.Combine(userRoot, @"AppData\Local\Google\Chrome\User Data"));
            AddBrowserCleanupTargets(list, "Edge", Path.Combine(userRoot, @"AppData\Local\Microsoft\Edge\User Data"));
            AddCleanupTarget(list, "pip Cache", Path.Combine(userRoot, @"AppData\Local\pip\Cache"), "Package cache");
            AddCleanupTarget(list, "npm Cache", Path.Combine(userRoot, @"AppData\Local\npm-cache"), "Package cache");
            AddCleanupTarget(list, "VS Code VSIX cache", Path.Combine(userRoot, @"AppData\Roaming\Code\CachedExtensionVSIXs"), "Extension installer cache");
            return list.GroupBy(x => x.PathText, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        private async Task EstimateCleanup()
        {
            if (!estimateButton.Enabled) return;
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
                        SetStatusFromWorker("Estimating " + item.Name + "...");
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
                row.Tag = item;
                row.SubItems.Add(ToGb(item.Bytes));
                row.SubItems.Add(item.Files.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(item.Name);
                row.SubItems.Add(item.Reason);
                row.SubItems.Add(item.PathText);
                if (item.Bytes <= 0) row.ForeColor = Color.FromArgb(125, 132, 145);
                cleanupList.Items.Add(row);
            }
            cleanupList.EndUpdate();
            UpdateCleanupSelectionState();
            UpdateDashboard();
        }

        private async Task CleanSelected()
        {
            var selected = cleanupList.CheckedItems.Cast<ListViewItem>()
                .Select(x => x.Tag as CleanupTarget)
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
            estimateButton.Enabled = false;
            statusLabel.Text = "Cleaning selected caches...";
            try
            {
                await Task.Run(() => CleanTargets(selected));
                statusLabel.Text = "Cleanup finished. Estimating again...";
                await EstimateCleanup();
                await ScanAndRefresh();
                ShowPage(cleanupPage, "Cleanup");
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Cleanup failed: " + ex.Message;
            }
            finally
            {
                estimateButton.Enabled = true;
                UpdateCleanupSelectionState();
            }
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
            if (!File.Exists(latestPath))
            {
                RenderOverview(new List<ScanRow>());
                RenderDashboardList(new List<ScanRow>());
                overviewSummaryLabel.Text = "No scan has been saved yet. Click Scan now to create the first snapshot.";
                return;
            }
            var rows = ReadLatestRows();
            RenderOverview(rows);
            RenderDashboardList(rows);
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
            if (rows.Count == 0)
            {
                AddPlaceholderRow(overviewList, "No scan yet. Click Scan now to measure watched C: locations.");
                overviewList.EndUpdate();
                return;
            }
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
            overviewSummaryLabel.Text = rows.Count.ToString(CultureInfo.InvariantCulture) +
                " watched locations. Largest: " + rows[0].Section + " - " + ToGb(rows[0].Bytes) + " GB.";
        }

        private void LoadGrowth()
        {
            var snaps = ReadSnapshots();
            growthList.BeginUpdate();
            growthList.Items.Clear();
            if (snaps.Count < 2)
            {
                growthSummaryLabel.Text = "Need at least two scans to compare daily growth.";
                AddPlaceholderRow(growthList, "Need at least two scans.");
                growthList.EndUpdate();
                return;
            }

            var latest = snaps[snaps.Count - 1];
            var prev = snaps[snaps.Count - 2];
            growthSummaryLabel.Text = "Free space " + ToSignedGb(latest.Free - prev.Free) +
                " GB, used space " + ToSignedGb(latest.Used - prev.Used) +
                " GB since " + prev.Time.ToString("yyyy-MM-dd HH:mm") + ".";

            var prevMap = prev.Rows.GroupBy(x => x.PathText).ToDictionary(g => g.Key, g => g.First().Bytes, StringComparer.OrdinalIgnoreCase);
            var added = 0;
            foreach (var row in latest.Rows)
            {
                long oldBytes;
                prevMap.TryGetValue(row.PathText, out oldBytes);
                var delta = row.Bytes - oldBytes;
                if (Math.Abs(delta) < 5L * 1024L * 1024L) continue;
                var item = new ListViewItem(ToGb(delta));
                item.SubItems.Add(ToGb(row.Bytes));
                item.SubItems.Add(ToGb(oldBytes));
                item.SubItems.Add(row.Section);
                item.SubItems.Add(row.PathText);
                if (delta > 0) item.ForeColor = Color.FromArgb(160, 50, 30);
                if (delta < 0) item.ForeColor = Color.FromArgb(35, 120, 75);
                growthList.Items.Add(item);
                added++;
            }
            if (added == 0)
            {
                AddPlaceholderRow(growthList, "No watched path changed by at least 5 MB.");
            }
            growthList.EndUpdate();
        }

        private void LoadHistory()
        {
            var snaps = ReadSnapshots();
            historyList.BeginUpdate();
            historyList.Items.Clear();
            if (snaps.Count == 0)
            {
                historySummaryLabel.Text = "No history yet. A scan creates a local snapshot next to this app.";
                AddPlaceholderRow(historyList, "No history yet.");
                historyList.EndUpdate();
                return;
            }
            var latest = snaps[snaps.Count - 1];
            var trend = snaps.Count >= 2
                ? " Free " + ToSignedGb(latest.Free - snaps[snaps.Count - 2].Free) + " GB since previous scan."
                : "";
            historySummaryLabel.Text = snaps.Count.ToString(CultureInfo.InvariantCulture) +
                " saved scans. Latest: " + latest.Time.ToString("yyyy-MM-dd HH:mm") + "." + trend;
            foreach (var snap in snaps.OrderByDescending(x => x.Time).Take(100))
            {
                var item = new ListViewItem(snap.Time.ToString("yyyy-MM-dd HH:mm:ss"));
                item.SubItems.Add(ToGb(snap.Free));
                item.SubItems.Add(ToGb(snap.Used));
                item.SubItems.Add(ToGb(snap.Total));
                item.SubItems.Add(ToPercent(snap.Used, snap.Total));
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

        private void RenderDashboardList(List<ScanRow> rows)
        {
            dashboardList.BeginUpdate();
            dashboardList.Items.Clear();
            if (rows.Count == 0)
            {
                AddPlaceholderRow(dashboardList, "No scan yet. Click Scan now to see the largest watched locations.");
                dashboardList.EndUpdate();
                return;
            }

            foreach (var row in rows.OrderByDescending(x => x.Bytes).Take(12))
            {
                var item = new ListViewItem(ToGb(row.Bytes));
                item.SubItems.Add(row.Files.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(row.LastWrite == DateTime.MinValue ? "" : row.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"));
                item.SubItems.Add(row.Section);
                item.SubItems.Add(row.PathText);
                dashboardList.Items.Add(item);
            }
            dashboardList.EndUpdate();
        }

        private void UpdateDashboard()
        {
            try
            {
                var drive = new DriveInfo("C");
                var used = drive.TotalSize - drive.AvailableFreeSpace;
                dashboardDriveLabel.Text =
                    "Used " + ToGb(used) + " / " + ToGb(drive.TotalSize) + " GB (" + ToPercent(used, drive.TotalSize) + ")\r\n" +
                    "Free " + ToGb(drive.AvailableFreeSpace) + " GB";
            }
            catch (Exception ex)
            {
                dashboardDriveLabel.Text = "Could not read C: drive.\r\n" + ex.Message;
            }

            if (cleanupTargets.Count == 0)
            {
                dashboardCleanupLabel.Text = "Not estimated yet.\r\nClick Estimate cleanup.";
            }
            else
            {
                var total = cleanupTargets.Sum(x => x.Bytes);
                var count = cleanupTargets.Count(x => x.Bytes > 0);
                dashboardCleanupLabel.Text =
                    count.ToString(CultureInfo.InvariantCulture) + " cleanable targets\r\n" +
                    "Estimated " + ToGb(total) + " GB";
            }

            var snaps = ReadSnapshots();
            if (snaps.Count < 2)
            {
                dashboardGrowthLabel.Text = "Need two scans.\r\nRun Scan now once today and again later.";
            }
            else
            {
                var latest = snaps[snaps.Count - 1];
                var prev = snaps[snaps.Count - 2];
                dashboardGrowthLabel.Text =
                    "Free " + ToSignedGb(latest.Free - prev.Free) + " GB\r\n" +
                    "Used " + ToSignedGb(latest.Used - prev.Used) + " GB";
            }

            var rows = latestSnapshot != null
                ? latestSnapshot.Rows
                : (File.Exists(latestPath) ? ReadLatestRows() : new List<ScanRow>());
            RenderDashboardList(rows);
        }

        private void AddPlaceholderRow(ListView list, string text)
        {
            var item = new ListViewItem(text);
            while (item.SubItems.Count < list.Columns.Count)
            {
                item.SubItems.Add("");
            }
            item.ForeColor = Color.FromArgb(125, 132, 145);
            list.Items.Add(item);
        }

        private void UpdateCleanupSelectionState()
        {
            var selected = cleanupList.CheckedItems.Cast<ListViewItem>()
                .Select(x => x.Tag as CleanupTarget)
                .Where(x => x != null && x.Bytes > 0)
                .ToList();
            var selectedBytes = selected.Sum(x => x.Bytes);
            var available = cleanupTargets.Where(x => x.Bytes > 0).ToList();
            var availableBytes = available.Sum(x => x.Bytes);

            cleanButton.Enabled = selected.Count > 0;
            openSelectedButton.Enabled = cleanupList.SelectedItems.Count > 0 || cleanupList.CheckedItems.Count > 0;
            selectNonZeroButton.Enabled = available.Count > 0;
            clearSelectionButton.Enabled = cleanupList.CheckedItems.Count > 0;

            if (cleanupTargets.Count == 0)
            {
                cleanupSummaryLabel.Text = "Click Estimate to inspect low-risk cache folders. Nothing is deleted automatically.";
            }
            else
            {
                cleanupSummaryLabel.Text =
                    available.Count.ToString(CultureInfo.InvariantCulture) + " non-empty targets, " +
                    ToGb(availableBytes) + " GB available. Selected " +
                    selected.Count.ToString(CultureInfo.InvariantCulture) + " target(s), " +
                    ToGb(selectedBytes) + " GB.";
            }
        }

        private void SelectCleanupItems(bool selectNonZero)
        {
            updatingCleanupChecks = true;
            try
            {
                foreach (ListViewItem item in cleanupList.Items)
                {
                    var target = item.Tag as CleanupTarget;
                    item.Checked = selectNonZero && target != null && target.Bytes > 0;
                }
            }
            finally
            {
                updatingCleanupChecks = false;
            }
            UpdateCleanupSelectionState();
        }

        private void OpenSelectedCleanupPath()
        {
            ListViewItem row = null;
            if (cleanupList.SelectedItems.Count > 0) row = cleanupList.SelectedItems[0];
            else if (cleanupList.CheckedItems.Count > 0) row = cleanupList.CheckedItems[0];
            if (row == null || row.SubItems.Count < 6)
            {
                MessageBox.Show("Select a cleanup row first.", "Open selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OpenPath(row.SubItems[5].Text);
        }

        private void OpenPathFromList(ListView list)
        {
            if (list.SelectedItems.Count == 0) return;
            var item = list.SelectedItems[0];
            var pathColumn = -1;
            for (int i = 0; i < list.Columns.Count; i++)
            {
                if (string.Equals(list.Columns[i].Text, "Path", StringComparison.OrdinalIgnoreCase))
                {
                    pathColumn = i;
                    break;
                }
            }
            if (pathColumn < 0 || item.SubItems.Count <= pathColumn) return;
            OpenPath(item.SubItems[pathColumn].Text);
        }

        private void OpenPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return;
            try
            {
                if (Directory.Exists(path))
                {
                    Process.Start("explorer.exe", "\"" + path + "\"");
                    return;
                }
                if (File.Exists(path))
                {
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                    return;
                }
                MessageBox.Show("Path was not found:\r\n" + path, "Open path", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Open path failed: " + ex.Message;
            }
        }

        private void OpenAppFolder()
        {
            OpenPath(appFolder);
        }

        private void OpenCleanupLog()
        {
            if (!File.Exists(cleanupLogPath))
            {
                MessageBox.Show("No cleanup log yet. Run a cleanup first.", "Cleanup log", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start("notepad.exe", cleanupLogPath);
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Open cleanup log failed: " + ex.Message;
            }
        }

        private void SetStatusFromWorker(string text)
        {
            try
            {
                if (!IsHandleCreated || IsDisposed) return;
                BeginInvoke((Action)(() => statusLabel.Text = text));
            }
            catch { }
        }

        private string ShortPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            if (path.StartsWith(userRoot, StringComparison.OrdinalIgnoreCase))
            {
                return "%USERPROFILE%" + path.Substring(userRoot.Length);
            }
            return path;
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

        private string ToSignedGb(long bytes)
        {
            if (bytes > 0) return "+" + ToGb(bytes);
            return ToGb(bytes);
        }

        private string ToPercent(long value, long total)
        {
            if (total <= 0) return "";
            return Math.Round(value * 100.0 / total, 1).ToString("0.0", CultureInfo.InvariantCulture) + "%";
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
