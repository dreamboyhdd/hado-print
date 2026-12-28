using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace HadoPrint
{
    public class MainForm : Form
    {
        private readonly ConfigStore _store;
        private readonly AppConfig _config;
        private readonly PrintEngine _engine;
        private readonly LanServer _server;
        private readonly LanClient _client;

        // Palette
        private static readonly Color BgCanvas = Color.FromArgb(244, 246, 250);
        private static readonly Color CardBg = Color.White;
        private static readonly Color BorderCol = Color.FromArgb(222, 228, 238);
        private static readonly Color HeaderBg = Color.FromArgb(23, 32, 51);
        private static readonly Color PrimaryBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessGreen = Color.FromArgb(16, 150, 96);
        private static readonly Color WarnAmber = Color.FromArgb(217, 119, 6);
        private static readonly Color DangerRed = Color.FromArgb(220, 38, 38);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        // Fonts
        private readonly Font _fontMain = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        private readonly Font _fontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font _fontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        private readonly Font _fontTitle = new Font("Segoe UI", 13.5f, FontStyle.Bold);

        // Header controls
        private Label _lblModePill;
        private Label _lblStatusBadge;
        private Label _lblQueueBadge;
        private ComboBox _cboPrinter;
        private Button _btnRefreshHeader;

        // Main tabs
        private TabControl _tabs;
        private System.Windows.Forms.Timer _pollTimer;
        private bool _isRefreshing;
        private bool _allowExit;
        private NotifyIcon _trayIcon;
        private Label _lblFooterStatus;

        // Tab 1: Print File
        private string _selectedFilePath = "";
        private byte[] _selectedFileBytes;
        private Label _lblDropFileInfo;
        private ComboBox _cboPreset;
        private NumericUpDown _numCustomW;
        private NumericUpDown _numCustomH;
        private CheckBox _chkRoll;
        private NumericUpDown _numCopies;
        private ComboBox _cboRotate;
        private CheckBox _chkLandscape;
        private CheckBox _chkFit;
        private NumericUpDown _numMargin;
        private NumericUpDown _numPageFrom;
        private NumericUpDown _numPageTo;
        private CheckBox _chkMono;
        private CheckBox _chkDither;
        private TrackBar _trkThreshold;
        private Label _lblThresholdVal;
        private CheckBox _chkAutoCut;
        private CheckBox _chkEscPosRaster;
        private PictureBox _picPreview;
        private Label _lblPreviewInfo;
        private Button _btnPrevPage;
        private Button _btnNextPage;
        private List<Bitmap> _previewRawPages = new List<Bitmap>();
        private int _previewPageIdx;
        private Button _btnPrintFile;

        // Tab 2: Quick Text
        private TextBox _txtDocName;
        private TextBox _txtHeader;
        private TextBox _txtBody;
        private TextBox _txtFooter;
        private NumericUpDown _numTextFont;
        private CheckBox _chkTextBold;
        private ComboBox _cboTextAlign;
        private NumericUpDown _numTextCopies;
        private CheckBox _chkTextAutoCut;
        private PictureBox _picTextPreview;
        private System.Windows.Forms.Timer _textPreviewTimer;

        // Tab 3: Queue
        private DataGridView _dgvQueue;
        private List<PrintJobDto> _currentQueue = new List<PrintJobDto>();
        private Label _lblQueueSummary;

        // Tab 4: History
        private DataGridView _dgvHistory;
        private TextBox _txtHistorySearch;
        private List<PrintJobDto> _fullHistory = new List<PrintJobDto>();
        private List<PrintJobDto> _filteredHistory = new List<PrintJobDto>();
        private Label _lblHistorySummary;

        // Tab 5: Settings & Ctrl+P
        private RadioButton _radServerMode;
        private RadioButton _radClientMode;
        private Panel _pnlServerBox;
        private Panel _pnlClientBox;
        private Label _lblServerLanInfo;
        private TextBox _txtServerPin;
        private NumericUpDown _numHttpPort;
        private NumericUpDown _numRawPort;
        private CheckBox _chkEnableRaw;
        private CheckBox _chkAutoStart;
        private CheckBox _chkCloseToTray;
        private TextBox _txtShareName;
        private TextBox _txtServerLog;

        private TextBox _txtClientHost;
        private NumericUpDown _numClientPort;
        private TextBox _txtClientPin;
        private ListBox _lstDiscovered;
        private TextBox _txtPcShareName;
        private TextBox _txtPcNewPrinter;
        private ComboBox _cboPcDriver;
        private Label _lblLaptopDriverInfo;
        private CheckBox _chkWatchFolder;
        private TextBox _txtWatchFolder;
        private System.Windows.Forms.Timer _watchTimer;
        private bool _watchBusy;
        private string _lastLaptopDriver = "";
        private List<DiscoveryResponseDto> _discoveredServers = new List<DiscoveryResponseDto>();

        // Auto-Update UI
        private Panel _pnlUpdateBanner;
        private Label _lblUpdateBannerText;
        private Button _btnApplyUpdateNow;
        private Label _lblUpdateStatus;
        private CheckBox _chkAutoUpdate;
        private Button _btnCheckUpdate;
        private System.Windows.Forms.Timer _updateCheckTimer;
        private bool _updateBusy;
        private bool _restartForUpdate;
        private UpdateCheckResult _pendingUpdateInfo;

        private readonly List<PaperPreset> _presets = PaperPreset.GetDefaults();
        private bool _updatingPrinterCombo;
        private readonly string _initialFile;

        public MainForm(ConfigStore store, AppConfig config, string initialFile)
        {
            _store = store;
            _config = config;
            _initialFile = initialFile;

            _engine = new PrintEngine(_store, _config);
            _server = new LanServer(_config, _engine);
            _client = new LanClient(_config);

            _engine.StateChanged += delegate { SafeBeginInvoke(new Action(RefreshAllAsync)); };
            _server.LogMessage += delegate(string m) { AppendServerLog(m); };

            bool isFirstRun = !File.Exists(_store.ConfigPath);
            if (isFirstRun && !_config.StartMinimized)
            {
                DialogResult dr = MessageBox.Show(
                    "Đây là lần đầu mở Hado Print trên máy tính này.\r\n\r\n" +
                    "• Bấm YES nếu máy này là LAPTOP (đang cắm dây USB với máy in nhiệt) → chế độ MÁY CHỦ.\r\n" +
                    "• Bấm NO nếu máy này là PC (dùng dây mạng LAN để điều khiển Laptop & in) → chế độ MÁY TRẠM.\r\n\r\n" +
                    "(Bạn có thể đổi lại bất cứ lúc nào trong tab 'Kết nối LAN & Ctrl+P'.)",
                    "Chọn vai trò máy tính - Hado Print",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                _config.Mode = (dr == DialogResult.Yes) ? (int)AppMode.Server : (int)AppMode.Client;
                _store.SaveConfig(_config);
            }

            InitWindow();
            BuildUpdateBanner();
            BuildHeader();
            BuildFooter();
            BuildTabs();
            _tabs.BringToFront();
            InitTray();
            LoadConfigToUi();
            ApplyModeRuntime();

            if (isFirstRun && _config.Mode == (int)AppMode.Client)
            {
                _tabs.SelectedIndex = 4; // Open Kết nối LAN & Ctrl+P right away on PC
            }

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 2200;
            _pollTimer.Tick += delegate { RefreshAllAsync(); };
            _pollTimer.Start();

            _textPreviewTimer = new System.Windows.Forms.Timer();
            _textPreviewTimer.Interval = 350;
            _textPreviewTimer.Tick += delegate
            {
                _textPreviewTimer.Stop();
                UpdateTextPreview();
            };

            _watchTimer = new System.Windows.Forms.Timer();
            _watchTimer.Interval = 1400;
            _watchTimer.Tick += delegate { ScanWatchFolderAsync(); };
            _watchTimer.Start();

            // Check GitHub Releases shortly after startup, then every 6 hours
            _updateCheckTimer = new System.Windows.Forms.Timer();
            _updateCheckTimer.Interval = 3000;
            _updateCheckTimer.Tick += delegate
            {
                _updateCheckTimer.Interval = 6 * 60 * 60 * 1000; // 6 hours
                if (_config.AutoCheckUpdate) CheckForUpdatesAsync(false);
            };
            _updateCheckTimer.Start();

            if (AutoUpdater.HasStagedUpdate())
            {
                ShowUpdateReadyBanner("Đã có bản cập nhật tải sẵn! Đóng & mở lại Hado Print (hoặc bấm nút bên phải) để dùng ngay.");
            }

            if (!string.IsNullOrEmpty(_initialFile) && File.Exists(_initialFile))
            {
                LoadSelectedFile(_initialFile);
            }

            RefreshAllAsync();
        }

        private void InitWindow()
        {
            Text = "Hado Print - Điều khiển máy in nhiệt qua LAN (Laptop ↔ PC)";
            Size = new Size(1080, 740);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgCanvas;
            Font = _fontMain;
            ForeColor = TextDark;
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) Icon = exeIcon;
            }
            catch { }

            Load += delegate
            {
                if (_config.StartMinimized && _config.Mode == (int)AppMode.Server)
                {
                    WindowState = FormWindowState.Minimized;
                    Hide();
                    if (_trayIcon != null)
                        _trayIcon.ShowBalloonTip(2500, "Hado Print đang chạy ngầm", "Sẵn sàng nhận lệnh in từ PC qua mạng LAN.", ToolTipIcon.Info);
                }
            };

            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!_allowExit && _config.CloseToTray && _config.Mode == (int)AppMode.Server && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                    if (_trayIcon != null)
                        _trayIcon.ShowBalloonTip(2000, "Hado Print vẫn hoạt động", "Ứng dụng đang chạy ẩn để nhận lệnh in từ PC. Chuột phải icon ở khay để thoát.", ToolTipIcon.Info);
                    return;
                }
                ShutdownServices();
                if (AutoUpdater.HasStagedUpdate())
                {
                    string relaunchArgs = (_restartForUpdate && _config.StartMinimized && _config.Mode == (int)AppMode.Server) ? "--tray" : "";
                    AutoUpdater.ApplyStagedUpdateAndOptionallyRelaunch(_restartForUpdate, relaunchArgs);
                }
            };
        }

        private void BuildUpdateBanner()
        {
            _pnlUpdateBanner = new Panel();
            _pnlUpdateBanner.Dock = DockStyle.Top;
            _pnlUpdateBanner.Height = 40;
            _pnlUpdateBanner.BackColor = Color.FromArgb(209, 250, 229);
            _pnlUpdateBanner.Padding = new Padding(14, 6, 14, 6);
            _pnlUpdateBanner.Visible = false;

            _lblUpdateBannerText = new Label();
            _lblUpdateBannerText.UseMnemonic = false;
            _lblUpdateBannerText.Font = _fontBold;
            _lblUpdateBannerText.ForeColor = Color.FromArgb(6, 95, 70);
            _lblUpdateBannerText.AutoSize = false;
            _lblUpdateBannerText.Dock = DockStyle.Fill;
            _lblUpdateBannerText.TextAlign = ContentAlignment.MiddleLeft;

            Button btnDismiss = MakeFlatButton("×", Color.Transparent, Color.FromArgb(6, 95, 70), 30, 26);
            btnDismiss.Dock = DockStyle.Right;
            btnDismiss.Click += delegate { _pnlUpdateBanner.Visible = false; };

            _btnApplyUpdateNow = MakeFlatButton("Cập nhật & khởi động lại ngay", SuccessGreen, Color.White, 228, 28);
            _btnApplyUpdateNow.Dock = DockStyle.Right;
            _btnApplyUpdateNow.Click += delegate
            {
                _restartForUpdate = true;
                _allowExit = true;
                Close();
            };

            _pnlUpdateBanner.Controls.Add(_lblUpdateBannerText);
            _pnlUpdateBanner.Controls.Add(_btnApplyUpdateNow);
            _pnlUpdateBanner.Controls.Add(btnDismiss);
            Controls.Add(_pnlUpdateBanner);
        }

        private void ShowUpdateReadyBanner(string text)
        {
            _lblUpdateBannerText.Text = text;
            _btnApplyUpdateNow.Visible = AutoUpdater.HasStagedUpdate();
            _pnlUpdateBanner.Visible = true;
        }

        private void InitTray()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "Hado Print - Máy chủ in LAN";
            try { _trayIcon.Icon = Icon != null ? Icon : SystemIcons.Application; }
            catch { _trayIcon.Icon = SystemIcons.Application; }
            _trayIcon.Visible = true;

            ContextMenu menu = new ContextMenu();
            menu.MenuItems.Add("Mở Hado Print", delegate { RestoreWindow(); });
            menu.MenuItems.Add("In thử kết nối", delegate { TriggerTestPrint(); });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Thoát hoàn toàn", delegate
            {
                _allowExit = true;
                Close();
            });
            _trayIcon.ContextMenu = menu;
            _trayIcon.DoubleClick += delegate { RestoreWindow(); };
        }

        private void RestoreWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 62;
            header.BackColor = HeaderBg;
            header.Padding = new Padding(16, 10, 16, 10);

            Label title = new Label();
            title.Text = "Hado Print";
            title.Font = _fontTitle;
            title.ForeColor = Color.White;
            title.AutoSize = true;
            title.Location = new Point(16, 10);
            header.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "Máy in nhiệt hóa đơn & tem nhãn qua LAN";
            sub.UseMnemonic = false;
            sub.Font = _fontSmall;
            sub.ForeColor = Color.FromArgb(148, 163, 184);
            sub.AutoSize = true;
            sub.Location = new Point(18, 36);
            header.Controls.Add(sub);

            _lblModePill = new Label();
            _lblModePill.Text = "MÁY CHỦ (LAPTOP)";
            _lblModePill.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            _lblModePill.ForeColor = Color.White;
            _lblModePill.BackColor = PrimaryBlue;
            _lblModePill.AutoSize = true;
            _lblModePill.Padding = new Padding(8, 3, 8, 3);
            _lblModePill.Location = new Point(140, 13);
            _lblModePill.Cursor = Cursors.Hand;
            _lblModePill.Click += delegate { if (_tabs != null && _tabs.TabPages.Count >= 5) _tabs.SelectedIndex = 4; };
            header.Controls.Add(_lblModePill);

            // Right side controls anchored
            TableLayoutPanel rightBox = new TableLayoutPanel();
            rightBox.Dock = DockStyle.Right;
            rightBox.AutoSize = true;
            rightBox.ColumnCount = 4;
            rightBox.RowCount = 1;
            rightBox.Padding = new Padding(0, 6, 0, 0);
            rightBox.BackColor = Color.Transparent;

            _lblStatusBadge = new Label();
            _lblStatusBadge.Text = "● Đang kiểm tra...";
            _lblStatusBadge.Font = _fontBold;
            _lblStatusBadge.ForeColor = Color.White;
            _lblStatusBadge.BackColor = WarnAmber;
            _lblStatusBadge.AutoSize = true;
            _lblStatusBadge.Padding = new Padding(10, 6, 10, 6);
            _lblStatusBadge.Margin = new Padding(6, 2, 6, 2);

            _lblQueueBadge = new Label();
            _lblQueueBadge.Text = "Hàng đợi: 0";
            _lblQueueBadge.Font = _fontSmall;
            _lblQueueBadge.ForeColor = Color.FromArgb(226, 232, 240);
            _lblQueueBadge.BackColor = Color.FromArgb(51, 65, 85);
            _lblQueueBadge.AutoSize = true;
            _lblQueueBadge.Padding = new Padding(9, 7, 9, 7);
            _lblQueueBadge.Margin = new Padding(4, 2, 8, 2);

            _cboPrinter = new ComboBox();
            _cboPrinter.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboPrinter.Width = 210;
            _cboPrinter.Font = _fontMain;
            _cboPrinter.Margin = new Padding(4, 4, 4, 2);
            _cboPrinter.SelectedIndexChanged += OnPrinterSelectionChanged;

            _btnRefreshHeader = MakeFlatButton("Làm mới", Color.FromArgb(51, 65, 85), Color.White, 88, 30);
            _btnRefreshHeader.AutoSize = true;
            _btnRefreshHeader.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _btnRefreshHeader.Padding = new Padding(10, 4, 10, 4);
            _btnRefreshHeader.Margin = new Padding(4, 2, 0, 2);
            _btnRefreshHeader.Click += delegate { RefreshAllAsync(); };

            rightBox.Controls.Add(_lblStatusBadge, 0, 0);
            rightBox.Controls.Add(_lblQueueBadge, 1, 0);
            rightBox.Controls.Add(_cboPrinter, 2, 0);
            rightBox.Controls.Add(_btnRefreshHeader, 3, 0);
            header.Controls.Add(rightBox);

            Controls.Add(header);
        }

        private void BuildFooter()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 28;
            footer.BackColor = Color.FromArgb(236, 240, 246);
            footer.Padding = new Padding(12, 5, 12, 4);

            _lblFooterStatus = new Label();
            _lblFooterStatus.Dock = DockStyle.Fill;
            _lblFooterStatus.Font = _fontSmall;
            _lblFooterStatus.ForeColor = TextMuted;
            _lblFooterStatus.Text = "Sẵn sàng.";
            footer.Controls.Add(_lblFooterStatus);

            Controls.Add(footer);
        }

        private void BuildTabs()
        {
            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            _tabs.Padding = new Point(14, 6);

            TabPage tabFile = new TabPage("  In tệp (PDF / Ảnh)  ");
            tabFile.BackColor = BgCanvas;
            BuildPrintFileTab(tabFile);

            TabPage tabText = new TabPage("  In nhanh văn bản  ");
            tabText.BackColor = BgCanvas;
            BuildQuickTextTab(tabText);

            TabPage tabQueue = new TabPage("  Hàng đợi in  ");
            tabQueue.BackColor = BgCanvas;
            BuildQueueTab(tabQueue);

            TabPage tabHistory = new TabPage("  Lịch sử in  ");
            tabHistory.BackColor = BgCanvas;
            BuildHistoryTab(tabHistory);

            TabPage tabSettings = new TabPage("  Kết nối LAN & Ctrl+P  ");
            tabSettings.BackColor = BgCanvas;
            BuildSettingsTab(tabSettings);

            _tabs.TabPages.Add(tabFile);
            _tabs.TabPages.Add(tabText);
            _tabs.TabPages.Add(tabQueue);
            _tabs.TabPages.Add(tabHistory);
            _tabs.TabPages.Add(tabSettings);

            Controls.Add(_tabs);
        }

        private void BuildPrintFileTab(TabPage page)
        {
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.Padding = new Padding(12);
            grid.ColumnCount = 2;
            grid.RowCount = 1;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));

            // Left card (Controls)
            Panel leftCard = CreateCard();
            leftCard.Width = 530;
            leftCard.Dock = DockStyle.Fill;
            leftCard.AutoScroll = true;
            leftCard.Margin = new Padding(0, 0, 8, 0);
            leftCard.Padding = new Padding(14);

            int y = 12;

            // Drop zone
            Panel dropZone = new Panel();
            dropZone.Location = new Point(14, y);
            dropZone.Size = new Size(494, 88);
            dropZone.BackColor = Color.FromArgb(239, 246, 255);
            dropZone.BorderStyle = BorderStyle.FixedSingle;
            dropZone.AllowDrop = true;
            dropZone.DragEnter += OnFileDragEnter;
            dropZone.DragDrop += OnFileDragDrop;

            Label dropTitle = new Label();
            dropTitle.Text = "Kéo thả tệp PDF, Ảnh (PNG/JPG/BMP), TXT hoặc PRN vào đây";
            dropTitle.UseMnemonic = false;
            dropTitle.Font = _fontBold;
            dropTitle.ForeColor = PrimaryBlue;
            dropTitle.AutoSize = false;
            dropTitle.TextAlign = ContentAlignment.MiddleCenter;
            dropTitle.Dock = DockStyle.Top;
            dropTitle.Height = 36;
            dropTitle.AllowDrop = true;
            dropTitle.DragEnter += OnFileDragEnter;
            dropTitle.DragDrop += OnFileDragDrop;
            dropZone.Controls.Add(dropTitle);

            Button btnBrowse = MakeFlatButton("Chọn tệp từ máy...", PrimaryBlue, Color.White, 160, 34);
            btnBrowse.Location = new Point((dropZone.ClientSize.Width - btnBrowse.Width) / 2, 42);
            btnBrowse.Click += OnBrowseFileClick;
            dropZone.Controls.Add(btnBrowse);
            dropZone.Resize += delegate
            {
                btnBrowse.Left = Math.Max(10, (dropZone.ClientSize.Width - btnBrowse.Width) / 2);
            };

            leftCard.Controls.Add(dropZone);
            y += 96;

            _lblDropFileInfo = new Label();
            _lblDropFileInfo.Text = "Chưa chọn tệp nào.";
            _lblDropFileInfo.UseMnemonic = false;
            _lblDropFileInfo.Font = _fontSmall;
            _lblDropFileInfo.ForeColor = TextMuted;
            _lblDropFileInfo.Location = new Point(14, y);
            _lblDropFileInfo.Size = new Size(494, 22);
            leftCard.Controls.Add(_lblDropFileInfo);
            y += 28;

            // Paper preset
            AddSectionLabel(leftCard, "Khổ giấy / Tem nhãn", 14, y);
            y += 22;

            _cboPreset = new ComboBox();
            _cboPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboPreset.Location = new Point(14, y);
            _cboPreset.Size = new Size(494, 28);
            foreach (PaperPreset p in _presets) _cboPreset.Items.Add(p);
            _cboPreset.SelectedIndexChanged += OnPresetChanged;
            leftCard.Controls.Add(_cboPreset);

            leftCard.Resize += delegate
            {
                int w = Math.Max(300, leftCard.ClientSize.Width - 28);
                dropZone.Width = w;
                _lblDropFileInfo.Width = w;
                _cboPreset.Width = w;
            };
            y += 34;

            Label lblW = new Label() { Text = "Rộng (mm):", AutoSize = true, Location = new Point(14, y + 4) };
            _numCustomW = new NumericUpDown() { Location = new Point(92, y), Width = 70, Minimum = 20, Maximum = 300, Value = 80, DecimalPlaces = 0 };
            _numCustomW.ValueChanged += delegate { UpdatePreviewDisplay(); };

            Label lblH = new Label() { Text = "Dài (mm):", AutoSize = true, Location = new Point(176, y + 4) };
            _numCustomH = new NumericUpDown() { Location = new Point(242, y), Width = 70, Minimum = 0, Maximum = 500, Value = 0, DecimalPlaces = 0 };
            _numCustomH.ValueChanged += delegate { UpdatePreviewDisplay(); };

            _chkRoll = new CheckBox() { Text = "Giấy cuộn liên tục", AutoSize = true, Location = new Point(324, y + 3), Checked = true };
            _chkRoll.CheckedChanged += delegate { _numCustomH.Enabled = !_chkRoll.Checked; UpdatePreviewDisplay(); };

            leftCard.Controls.AddRange(new Control[] { lblW, _numCustomW, lblH, _numCustomH, _chkRoll });
            y += 36;

            // Copies, Rotate, Margin
            AddSectionLabel(leftCard, "Bố cục & Trang in", 14, y);
            y += 24;

            Label lblCopies = new Label() { Text = "Số bản:", AutoSize = true, Location = new Point(14, y + 4) };
            _numCopies = new NumericUpDown() { Location = new Point(68, y), Width = 60, Minimum = 1, Maximum = 99, Value = 1 };

            Label lblRot = new Label() { Text = "Xoay:", AutoSize = true, Location = new Point(144, y + 4) };
            _cboRotate = new ComboBox() { Location = new Point(186, y), Width = 78, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboRotate.Items.AddRange(new object[] { "0°", "90°", "180°", "270°" });
            _cboRotate.SelectedIndex = 0;
            _cboRotate.SelectedIndexChanged += delegate { UpdatePreviewDisplay(); };

            Label lblMargin = new Label() { Text = "Lề (mm):", AutoSize = true, Location = new Point(280, y + 4) };
            _numMargin = new NumericUpDown() { Location = new Point(342, y), Width = 54, Minimum = 0, Maximum = 25, Value = 1 };

            leftCard.Controls.AddRange(new Control[] { lblCopies, _numCopies, lblRot, _cboRotate, lblMargin, _numMargin });
            y += 32;

            _chkFit = new CheckBox() { Text = "Vừa khít khổ giấy (Fit)", AutoSize = true, Location = new Point(14, y), Checked = true };
            _chkLandscape = new CheckBox() { Text = "In ngang (Landscape)", AutoSize = true, Location = new Point(195, y) };
            leftCard.Controls.AddRange(new Control[] { _chkFit, _chkLandscape });
            y += 28;

            Label lblFrom = new Label() { Text = "PDF từ trang:", AutoSize = true, Location = new Point(14, y + 4) };
            _numPageFrom = new NumericUpDown() { Location = new Point(102, y), Width = 58, Minimum = 0, Maximum = 999, Value = 0 };
            Label lblTo = new Label() { Text = "đến:", AutoSize = true, Location = new Point(168, y + 4) };
            _numPageTo = new NumericUpDown() { Location = new Point(204, y), Width = 58, Minimum = 0, Maximum = 999, Value = 0 };
            Label lblAllHint = new Label() { Text = "(0 = in tất cả)", Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Location = new Point(272, y + 5) };
            leftCard.Controls.AddRange(new Control[] { lblFrom, _numPageFrom, lblTo, _numPageTo, lblAllHint });
            y += 34;

            // Thermal optimization
            AddSectionLabel(leftCard, "Tối ưu in nhiệt (đen trắng sắc nét)", 14, y);
            y += 24;

            _chkMono = new CheckBox() { Text = "Chuyển đen trắng", AutoSize = true, Location = new Point(14, y) };
            _chkMono.CheckedChanged += delegate { _chkDither.Enabled = _chkMono.Checked; _trkThreshold.Enabled = _chkMono.Checked; UpdatePreviewDisplay(); };
            _chkDither = new CheckBox() { Text = "Khử răng cưa (Dither ảnh)", AutoSize = true, Location = new Point(162, y), Enabled = false };
            _chkDither.CheckedChanged += delegate { UpdatePreviewDisplay(); };
            leftCard.Controls.AddRange(new Control[] { _chkMono, _chkDither });
            y += 26;

            Label lblThr = new Label() { Text = "Độ đậm:", AutoSize = true, Location = new Point(14, y + 4) };
            _trkThreshold = new TrackBar() { Location = new Point(78, y), Width = 220, Minimum = 40, Maximum = 220, Value = 150, TickFrequency = 20, Enabled = false };
            _lblThresholdVal = new Label() { Text = "150", AutoSize = true, Location = new Point(304, y + 4), ForeColor = TextMuted };
            _trkThreshold.Scroll += delegate { _lblThresholdVal.Text = _trkThreshold.Value.ToString(); UpdatePreviewDisplay(); };
            leftCard.Controls.AddRange(new Control[] { lblThr, _trkThreshold, _lblThresholdVal });
            y += 42;

            _chkEscPosRaster = new CheckBox() { Text = "In trực tiếp ESC/POS Raster (sửa lỗi in giấy trắng 58/80mm)", AutoSize = true, Location = new Point(14, y), Checked = false };
            _chkEscPosRaster.CheckedChanged += delegate { _config.UseEscPosRaster = _chkEscPosRaster.Checked; _store.SaveConfig(_config); };
            leftCard.Controls.Add(_chkEscPosRaster);
            y += 24;

            _chkAutoCut = new CheckBox() { Text = "Gửi thêm lệnh cắt ESC/POS rời (bỏ tích nếu bị cắt 2 lần)", AutoSize = true, Location = new Point(14, y), Checked = false };
            _chkAutoCut.CheckedChanged += delegate { _config.AutoCutAfterPrint = _chkAutoCut.Checked; if (_chkTextAutoCut != null) _chkTextAutoCut.Checked = _chkAutoCut.Checked; _store.SaveConfig(_config); };
            leftCard.Controls.Add(_chkAutoCut);
            y += 30;

            // Buttons
            _btnPrintFile = MakeFlatButton("IN NGAY", SuccessGreen, Color.White, 190, 42);
            _btnPrintFile.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _btnPrintFile.Location = new Point(14, y);
            _btnPrintFile.Click += OnPrintFileClick;

            Button btnTest = MakeFlatButton("In thử kết nối", PrimaryBlue, Color.White, 145, 42);
            btnTest.Location = new Point(216, y);
            btnTest.Click += delegate { TriggerTestPrint(); };

            leftCard.Controls.Add(_btnPrintFile);
            leftCard.Controls.Add(btnTest);

            // Right card (Preview)
            Panel rightCard = CreateCard();
            rightCard.Dock = DockStyle.Fill;
            rightCard.Margin = new Padding(8, 0, 0, 0);
            rightCard.Padding = new Padding(12);

            Panel prevHeader = new Panel() { Dock = DockStyle.Top, Height = 34 };
            Label lblPrevTitle = new Label() { Text = "Xem trước bản in", Font = _fontBold, AutoSize = true, Location = new Point(0, 6) };
            _lblPreviewInfo = new Label() { Text = "", Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Location = new Point(130, 8) };
            _btnNextPage = MakeFlatButton("Sau ›", Color.FromArgb(226, 232, 240), TextDark, 64, 26);
            _btnNextPage.Dock = DockStyle.Right;
            _btnNextPage.Enabled = false;
            _btnNextPage.Click += delegate { ChangePreviewPage(1); };
            _btnPrevPage = MakeFlatButton("‹ Trước", Color.FromArgb(226, 232, 240), TextDark, 68, 26);
            _btnPrevPage.Dock = DockStyle.Right;
            _btnPrevPage.Enabled = false;
            _btnPrevPage.Click += delegate { ChangePreviewPage(-1); };

            prevHeader.Controls.Add(lblPrevTitle);
            prevHeader.Controls.Add(_lblPreviewInfo);
            prevHeader.Controls.Add(_btnPrevPage);
            prevHeader.Controls.Add(_btnNextPage);

            _picPreview = new PictureBox();
            _picPreview.Dock = DockStyle.Fill;
            _picPreview.BackColor = Color.FromArgb(241, 245, 249);
            _picPreview.SizeMode = PictureBoxSizeMode.Zoom;
            _picPreview.BorderStyle = BorderStyle.FixedSingle;

            rightCard.Controls.Add(_picPreview);
            rightCard.Controls.Add(prevHeader);

            grid.Controls.Add(leftCard, 0, 0);
            grid.Controls.Add(rightCard, 1, 0);
            page.Controls.Add(grid);
        }

        private void BuildQuickTextTab(TabPage page)
        {
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.Padding = new Padding(12);
            grid.ColumnCount = 2;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));

            Panel leftCard = CreateCard();
            leftCard.Width = 540;
            leftCard.Dock = DockStyle.Fill;
            leftCard.Margin = new Padding(0, 0, 8, 0);
            leftCard.Padding = new Padding(14);

            int y = 12;
            AddSectionLabel(leftCard, "Tên phiếu (lưu trong hàng đợi / lịch sử)", 14, y); y += 22;
            _txtDocName = new TextBox() { Location = new Point(14, y), Size = new Size(504, 26), Text = "Hóa đơn nhanh" };
            leftCard.Controls.Add(_txtDocName); y += 34;

            AddSectionLabel(leftCard, "Tiêu đề trên cùng (Header - in đậm ở giữa)", 14, y); y += 22;
            _txtHeader = new TextBox() { Location = new Point(14, y), Size = new Size(504, 26), Text = "CỬA HÀNG ABC" };
            _txtHeader.TextChanged += delegate { ScheduleTextPreview(); };
            leftCard.Controls.Add(_txtHeader); y += 34;

            AddSectionLabel(leftCard, "Nội dung cần in (hỗ trợ đầy đủ tiếng Việt)", 14, y); y += 22;
            _txtBody = new TextBox();
            _txtBody.Multiline = true;
            _txtBody.ScrollBars = ScrollBars.Vertical;
            _txtBody.AcceptsReturn = true;
            _txtBody.Location = new Point(14, y);
            _txtBody.Size = new Size(504, 220);
            _txtBody.Font = new Font("Consolas", 10f);
            _txtBody.Text = "Ngày: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "\r\n----------------------------\r\n1. Cà phê sữa    x2   50.000đ\r\n2. Bánh mì ốp la x1   25.000đ\r\n----------------------------\r\nTỔNG CỘNG:            75.000đ";
            _txtBody.TextChanged += delegate { ScheduleTextPreview(); };
            leftCard.Controls.Add(_txtBody);

            Panel bottomControls = new Panel();
            bottomControls.Dock = DockStyle.Bottom;
            bottomControls.Height = 148;
            bottomControls.Padding = new Padding(0, 6, 0, 0);

            Label lf = new Label() { Text = "Chân trang (Footer):", UseMnemonic = false, Font = _fontBold, AutoSize = true, Location = new Point(0, 6) };
            _txtFooter = new TextBox() { Location = new Point(0, 28), Size = new Size(504, 26), Text = "Cảm ơn quý khách & hẹn gặp lại!" };
            _txtFooter.TextChanged += delegate { ScheduleTextPreview(); };

            leftCard.Resize += delegate
            {
                int w = Math.Max(280, leftCard.ClientSize.Width - 28);
                _txtDocName.Width = w;
                _txtHeader.Width = w;
                _txtBody.Width = w;
                _txtBody.Height = Math.Max(80, bottomControls.Top - _txtBody.Top - 8);
                _txtFooter.Width = Math.Max(260, bottomControls.ClientSize.Width);
            };

            Label lSize = new Label() { Text = "Cỡ chữ:", AutoSize = true, Location = new Point(0, 68) };
            _numTextFont = new NumericUpDown() { Location = new Point(58, 64), Width = 58, Minimum = 6, Maximum = 36, Value = 10 };
            _numTextFont.ValueChanged += delegate { ScheduleTextPreview(); };

            _chkTextBold = new CheckBox() { Text = "In đậm", AutoSize = true, Location = new Point(128, 66) };
            _chkTextBold.CheckedChanged += delegate { ScheduleTextPreview(); };

            Label lAlign = new Label() { Text = "Căn lề:", AutoSize = true, Location = new Point(206, 68) };
            _cboTextAlign = new ComboBox() { Location = new Point(256, 64), Width = 86, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboTextAlign.Items.AddRange(new object[] { "Trái", "Giữa", "Phải" });
            _cboTextAlign.SelectedIndex = 0;
            _cboTextAlign.SelectedIndexChanged += delegate { ScheduleTextPreview(); };

            Label lCopy = new Label() { Text = "Số bản:", AutoSize = true, Location = new Point(358, 68) };
            _numTextCopies = new NumericUpDown() { Location = new Point(414, 64), Width = 54, Minimum = 1, Maximum = 99, Value = 1 };

            _chkTextAutoCut = new CheckBox() { Text = "Gửi thêm lệnh cắt rời (ESC/POS)", AutoSize = true, Location = new Point(210, 108) };

            Button btnPrintText = MakeFlatButton("IN VĂN BẢN", SuccessGreen, Color.White, 190, 40);
            btnPrintText.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            btnPrintText.Location = new Point(0, 100);
            btnPrintText.Click += OnPrintTextClick;

            bottomControls.Controls.AddRange(new Control[] { lf, _txtFooter, lSize, _numTextFont, _chkTextBold, lAlign, _cboTextAlign, lCopy, _numTextCopies, btnPrintText, _chkTextAutoCut });
            leftCard.Controls.Add(bottomControls);

            // Right preview
            Panel rightCard = CreateCard();
            rightCard.Dock = DockStyle.Fill;
            rightCard.Margin = new Padding(8, 0, 0, 0);
            rightCard.Padding = new Padding(12);

            Label prevLbl = new Label() { Text = "Xem trước phiếu nhiệt (theo khổ giấy đang chọn ở tab In tệp)", Font = _fontBold, Dock = DockStyle.Top, Height = 30 };
            _picTextPreview = new PictureBox() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(241, 245, 249), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
            rightCard.Controls.Add(_picTextPreview);
            rightCard.Controls.Add(prevLbl);

            grid.Controls.Add(leftCard, 0, 0);
            grid.Controls.Add(rightCard, 1, 0);
            page.Controls.Add(grid);
        }

        private void BuildQueueTab(TabPage page)
        {
            Panel wrapper = CreateCard();
            wrapper.Dock = DockStyle.Fill;
            wrapper.Margin = new Padding(12);
            wrapper.Padding = new Padding(12);

            Panel bar = new Panel() { Dock = DockStyle.Top, Height = 46 };
            _lblQueueSummary = new Label() { Text = "Đang tải hàng đợi...", Font = _fontBold, AutoSize = true, Location = new Point(2, 12) };

            FlowLayoutPanel actions = new FlowLayoutPanel() { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 4, 0, 0) };
            Button btnCancel = MakeFlatButton("Hủy lệnh đã chọn", DangerRed, Color.White, 138, 34);
            btnCancel.Click += OnCancelSelectedJob;
            Button btnPause = MakeFlatButton("Tạm dừng", WarnAmber, Color.White, 92, 34);
            btnPause.Click += delegate { TogglePrinterPause(true); };
            Button btnResume = MakeFlatButton("Tiếp tục", SuccessGreen, Color.White, 86, 34);
            btnResume.Click += delegate { TogglePrinterPause(false); };
            Button btnPurge = MakeFlatButton("Xóa Spooler", Color.FromArgb(71, 85, 105), Color.White, 104, 34);
            btnPurge.Click += OnPurgePrinter;
            Button btnReload = MakeFlatButton("Làm mới", PrimaryBlue, Color.White, 82, 34);
            btnReload.Click += delegate { RefreshAllAsync(); };

            actions.Controls.AddRange(new Control[] { btnCancel, btnPause, btnResume, btnPurge, btnReload });
            bar.Controls.Add(_lblQueueSummary);
            bar.Controls.Add(actions);

            _dgvQueue = CreateStyledGrid();
            _dgvQueue.Columns.Add("Status", "Trạng thái");
            _dgvQueue.Columns.Add("Doc", "Tài liệu");
            _dgvQueue.Columns.Add("Source", "Nguồn");
            _dgvQueue.Columns.Add("Client", "Máy gửi");
            _dgvQueue.Columns.Add("Printer", "Máy in");
            _dgvQueue.Columns.Add("Pages", "Trang / Bản");
            _dgvQueue.Columns.Add("Created", "Thời gian");
            _dgvQueue.Columns.Add("Msg", "Ghi chú");
            _dgvQueue.Columns["Status"].Width = 100;
            _dgvQueue.Columns["Doc"].Width = 220;
            _dgvQueue.Columns["Source"].Width = 125;
            _dgvQueue.Columns["Client"].Width = 120;
            _dgvQueue.Columns["Printer"].Width = 140;
            _dgvQueue.Columns["Pages"].Width = 90;
            _dgvQueue.Columns["Created"].Width = 135;
            _dgvQueue.Columns["Msg"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Label note = new Label();
            note.Dock = DockStyle.Bottom;
            note.Height = 26;
            note.Font = _fontSmall;
            note.ForeColor = TextMuted;
            note.Text = "Mẹo: Mọi lệnh in bằng Hado Print VÀ cả lệnh Ctrl+P gửi qua Windows Spooler / TCP 9100 đều hiển thị tại đây.";

            wrapper.Controls.Add(_dgvQueue);
            wrapper.Controls.Add(bar);
            wrapper.Controls.Add(note);

            Panel pad = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(12) };
            pad.Controls.Add(wrapper);
            page.Controls.Add(pad);
        }

        private void BuildHistoryTab(TabPage page)
        {
            Panel wrapper = CreateCard();
            wrapper.Dock = DockStyle.Fill;
            wrapper.Padding = new Padding(12);

            Panel bar = new Panel() { Dock = DockStyle.Top, Height = 46 };
            _lblHistorySummary = new Label() { Text = "Lịch sử in (0)", Font = _fontBold, AutoSize = true, Location = new Point(2, 12) };

            _txtHistorySearch = new TextBox() { Location = new Point(150, 9), Width = 240, Font = _fontMain };
            _txtHistorySearch.TextChanged += delegate { ApplyHistoryFilter(); };

            Label lblSearchHint = new Label() { Text = "Tìm:", Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Location = new Point(120, 14) };

            FlowLayoutPanel actions = new FlowLayoutPanel() { Dock = DockStyle.Right, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
            Button btnReprint = MakeFlatButton("In lại mục chọn", SuccessGreen, Color.White, 122, 34);
            btnReprint.Click += OnReprintSelected;
            Button btnClear = MakeFlatButton("Xóa lịch sử", DangerRed, Color.White, 98, 34);
            btnClear.Click += OnClearHistory;
            Button btnReload = MakeFlatButton("Làm mới", PrimaryBlue, Color.White, 82, 34);
            btnReload.Click += delegate { RefreshAllAsync(); };
            actions.Controls.AddRange(new Control[] { btnReprint, btnClear, btnReload });

            bar.Controls.Add(_lblHistorySummary);
            bar.Controls.Add(lblSearchHint);
            bar.Controls.Add(_txtHistorySearch);
            bar.Controls.Add(actions);

            _dgvHistory = CreateStyledGrid();
            _dgvHistory.Columns.Add("Status", "Trạng thái");
            _dgvHistory.Columns.Add("Doc", "Tài liệu");
            _dgvHistory.Columns.Add("Source", "Nguồn");
            _dgvHistory.Columns.Add("Client", "Máy gửi");
            _dgvHistory.Columns.Add("Copies", "Bản");
            _dgvHistory.Columns.Add("Size", "Dung lượng");
            _dgvHistory.Columns.Add("Created", "Tạo lúc");
            _dgvHistory.Columns.Add("Done", "Hoàn tất");
            _dgvHistory.Columns.Add("Msg", "Ghi chú");
            _dgvHistory.Columns["Status"].Width = 100;
            _dgvHistory.Columns["Doc"].Width = 210;
            _dgvHistory.Columns["Source"].Width = 115;
            _dgvHistory.Columns["Client"].Width = 110;
            _dgvHistory.Columns["Copies"].Width = 52;
            _dgvHistory.Columns["Size"].Width = 84;
            _dgvHistory.Columns["Created"].Width = 132;
            _dgvHistory.Columns["Done"].Width = 132;
            _dgvHistory.Columns["Msg"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            wrapper.Controls.Add(_dgvHistory);
            wrapper.Controls.Add(bar);

            Panel pad = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(12) };
            pad.Controls.Add(wrapper);
            page.Controls.Add(pad);
        }

        private void BuildSettingsTab(TabPage page)
        {
            Panel scroll = new Panel() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };

            // Auto-update card (visible for BOTH Laptop Server and PC Client) - DPI-safe layout
            Panel updateCard = CreateCard();
            updateCard.Location = new Point(12, 12);
            updateCard.Size = new Size(990, 62);
            updateCard.Padding = new Padding(12, 8, 12, 8);

            FlowLayoutPanel updateRight = new FlowLayoutPanel();
            updateRight.Dock = DockStyle.Right;
            updateRight.AutoSize = true;
            updateRight.FlowDirection = FlowDirection.LeftToRight;
            updateRight.WrapContents = false;
            updateRight.Padding = new Padding(8, 6, 0, 0);
            updateRight.BackColor = Color.Transparent;

            _chkAutoUpdate = new CheckBox()
            {
                Text = "Tự động cập nhật",
                UseMnemonic = false,
                AutoSize = true,
                Margin = new Padding(0, 7, 12, 0),
                Checked = true
            };
            _chkAutoUpdate.CheckedChanged += delegate
            {
                _config.AutoCheckUpdate = _chkAutoUpdate.Checked;
                _config.AutoDownloadUpdate = _chkAutoUpdate.Checked;
                _store.SaveConfig(_config);
            };
            _btnCheckUpdate = MakeFlatButton("Kiểm tra cập nhật", PrimaryBlue, Color.White, 148, 32);
            _btnCheckUpdate.AutoSize = true;
            _btnCheckUpdate.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _btnCheckUpdate.Padding = new Padding(12, 5, 12, 5);
            _btnCheckUpdate.Margin = new Padding(0, 0, 8, 0);
            _btnCheckUpdate.Click += delegate { CheckForUpdatesAsync(true); };

            Button btnOpenReleases = MakeFlatButton("Trang Release", Color.FromArgb(226, 232, 240), TextDark, 122, 32);
            btnOpenReleases.AutoSize = true;
            btnOpenReleases.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnOpenReleases.Padding = new Padding(12, 5, 12, 5);
            btnOpenReleases.Margin = new Padding(0, 0, 0, 0);
            btnOpenReleases.Click += delegate
            {
                string repo = string.IsNullOrEmpty(_config.GitHubRepo) ? AutoUpdater.DefaultRepo : _config.GitHubRepo;
                try { System.Diagnostics.Process.Start("https://github.com/" + repo + "/releases"); } catch { }
            };
            updateRight.Controls.AddRange(new Control[] { _chkAutoUpdate, _btnCheckUpdate, btnOpenReleases });

            Panel updateLeft = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0), BackColor = Color.Transparent };
            Label lblVer = new Label()
            {
                Text = "Hado Print v" + AutoUpdater.GetCurrentVersion() + "  •  GitHub Auto-Update",
                UseMnemonic = false,
                Font = _fontBold,
                ForeColor = TextDark,
                Dock = DockStyle.Top,
                Height = 22
            };
            _lblUpdateStatus = new Label()
            {
                Text = "Tự động kiểm tra & tải bản mới từ GitHub (không giới hạn API 403).",
                UseMnemonic = false,
                Font = _fontSmall,
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                AutoEllipsis = true
            };
            updateLeft.Controls.Add(_lblUpdateStatus);
            updateLeft.Controls.Add(lblVer);

            updateCard.Controls.Add(updateLeft);
            updateCard.Controls.Add(updateRight);
            scroll.Controls.Add(updateCard);

            // Mode card
            Panel modeCard = CreateCard();
            modeCard.Location = new Point(12, 84);
            modeCard.Size = new Size(990, 82);
            modeCard.Padding = new Padding(14);

            Label lm = new Label() { Text = "Chọn vai trò của máy tính đang chạy phần mềm này:", UseMnemonic = false, Font = _fontBold, Location = new Point(14, 10), AutoSize = true };
            _radServerMode = new RadioButton() { Text = "MÁY CHỦ — Cài trên LAPTOP (đang cắm dây USB với máy in nhiệt)", UseMnemonic = false, Font = _fontMain, Location = new Point(16, 40), AutoSize = true };
            _radClientMode = new RadioButton() { Text = "MÁY TRẠM — Cài trên PC (dùng dây mạng LAN để điều khiển Laptop & in)", UseMnemonic = false, Font = _fontMain, Location = new Point(475, 40), AutoSize = true };
            _radServerMode.CheckedChanged += OnModeRadioChanged;
            modeCard.Controls.AddRange(new Control[] { lm, _radServerMode, _radClientMode });
            scroll.Controls.Add(modeCard);

            // Server config box
            _pnlServerBox = CreateCard();
            _pnlServerBox.Location = new Point(12, 178);
            _pnlServerBox.Size = new Size(990, 440);
            _pnlServerBox.Padding = new Padding(14);

            int sy = 12;
            AddSectionLabel(_pnlServerBox, "Thông tin Máy chủ trên Laptop", 14, sy); sy += 24;
            _lblServerLanInfo = new Label();
            _lblServerLanInfo.Location = new Point(14, sy);
            _lblServerLanInfo.Size = new Size(760, 26);
            _lblServerLanInfo.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _lblServerLanInfo.ForeColor = PrimaryBlue;
            _pnlServerBox.Controls.Add(_lblServerLanInfo);

            Button btnCopyIp = MakeFlatButton("Copy IP", Color.FromArgb(226, 232, 240), TextDark, 84, 28);
            btnCopyIp.Location = new Point(790, sy - 2);
            btnCopyIp.Click += delegate
            {
                Clipboard.SetText(SystemSetup.GetPrimaryLanIp());
                SetFooter("Đã sao chép địa chỉ IP: " + SystemSetup.GetPrimaryLanIp());
            };
            _pnlServerBox.Controls.Add(btnCopyIp);
            sy += 34;

            Label lh = new Label() { Text = "Cổng HTTP LAN:", AutoSize = true, Location = new Point(14, sy + 4) };
            _numHttpPort = new NumericUpDown() { Location = new Point(124, sy), Width = 78, Minimum = 1024, Maximum = 65535, Value = 9105 };
            Label lr = new Label() { Text = "Cổng RAW TCP:", AutoSize = true, Location = new Point(222, sy + 4) };
            _numRawPort = new NumericUpDown() { Location = new Point(328, sy), Width = 78, Minimum = 1024, Maximum = 65535, Value = 9100 };
            _chkEnableRaw = new CheckBox() { Text = "Bật cổng RAW TCP (POS / Ctrl+P)", AutoSize = true, Location = new Point(422, sy + 3), Checked = true };
            Label lp = new Label() { Text = "Mã PIN (tùy chọn):", AutoSize = true, Location = new Point(662, sy + 4) };
            _txtServerPin = new TextBox() { Location = new Point(782, sy), Width = 120 };
            _pnlServerBox.Controls.AddRange(new Control[] { lh, _numHttpPort, lr, _numRawPort, _chkEnableRaw, lp, _txtServerPin });
            sy += 36;

            _chkAutoStart = new CheckBox() { Text = "Tự khởi động cùng Windows (ẩn dưới khay hệ thống)", AutoSize = true, Location = new Point(14, sy) };
            _chkCloseToTray = new CheckBox() { Text = "Thu nhỏ xuống khay khi bấm dấu X (giữ kết nối in liên tục)", AutoSize = true, Location = new Point(380, sy), Checked = true };
            _pnlServerBox.Controls.AddRange(new Control[] { _chkAutoStart, _chkCloseToTray });
            sy += 34;

            Button btnSaveServer = MakeFlatButton("Lưu cài đặt & Khởi động lại Máy chủ", PrimaryBlue, Color.White, 270, 36);
            btnSaveServer.Location = new Point(14, sy);
            btnSaveServer.Click += OnSaveServerSettings;
            _pnlServerBox.Controls.Add(btnSaveServer);
            sy += 50;

            AddSectionLabel(_pnlServerBox, "Cấu hình 1 lần để PC in bằng lệnh Ctrl+P gốc (Windows Sharing & Firewall)", 14, sy); sy += 24;
            Label lsh = new Label() { Text = "Tên chia sẻ máy in:", AutoSize = true, Location = new Point(14, sy + 5) };
            _txtShareName = new TextBox() { Location = new Point(142, sy + 2), Width = 180, Text = "MayInNhiet" };
            Button btnSetupFw = MakeFlatButton("Mở Firewall & Chia sẻ máy in (Admin)", SuccessGreen, Color.White, 270, 34);
            btnSetupFw.Location = new Point(338, sy - 2);
            btnSetupFw.Click += OnSetupLaptopFirewallShare;
            _pnlServerBox.Controls.AddRange(new Control[] { lsh, _txtShareName, btnSetupFw });
            sy += 46;

            AddSectionLabel(_pnlServerBox, "Nhật ký hoạt động Máy chủ", 14, sy); sy += 22;
            _txtServerLog = new TextBox();
            _txtServerLog.Multiline = true;
            _txtServerLog.ReadOnly = true;
            _txtServerLog.ScrollBars = ScrollBars.Vertical;
            _txtServerLog.Font = new Font("Consolas", 8.8f);
            _txtServerLog.Location = new Point(14, sy);
            _txtServerLog.Size = new Size(968, 128);
            _txtServerLog.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _pnlServerBox.Controls.Add(_txtServerLog);
            scroll.Controls.Add(_pnlServerBox);

            // Client config box
            _pnlClientBox = CreateCard();
            _pnlClientBox.Location = new Point(12, 178);
            _pnlClientBox.Size = new Size(990, 520);
            _pnlClientBox.Padding = new Padding(14);

            scroll.Resize += delegate
            {
                int w = Math.Max(920, scroll.ClientSize.Width - 28);
                updateCard.Width = w;
                modeCard.Width = w;
                _pnlServerBox.Width = w;
                _pnlClientBox.Width = w;
                if (_txtServerLog != null) _txtServerLog.Width = w - 28;
                if (_lstDiscovered != null) _lstDiscovered.Width = w - 28;
            };

            int cy = 12;
            AddSectionLabel(_pnlClientBox, "Kết nối tới Laptop cắm máy in (qua mạng LAN)", 14, cy); cy += 26;
            Label lch = new Label() { Text = "IP Laptop:", AutoSize = true, Location = new Point(14, cy + 4) };
            _txtClientHost = new TextBox() { Location = new Point(88, cy), Width = 190 };
            Label lcp = new Label() { Text = "Cổng:", AutoSize = true, Location = new Point(294, cy + 4) };
            _numClientPort = new NumericUpDown() { Location = new Point(338, cy), Width = 78, Minimum = 1024, Maximum = 65535, Value = 9105 };
            Label lpin = new Label() { Text = "Mã PIN:", AutoSize = true, Location = new Point(432, cy + 4) };
            _txtClientPin = new TextBox() { Location = new Point(488, cy), Width = 120 };
            Button btnSaveClient = MakeFlatButton("Lưu & Kết nối", PrimaryBlue, Color.White, 130, 32);
            btnSaveClient.Location = new Point(626, cy - 3);
            btnSaveClient.Click += OnSaveClientSettings;
            Button btnDiscover = MakeFlatButton("Tìm Laptop tự động", SuccessGreen, Color.White, 155, 32);
            btnDiscover.Location = new Point(768, cy - 3);
            btnDiscover.Click += OnDiscoverServers;
            _pnlClientBox.Controls.AddRange(new Control[] { lch, _txtClientHost, lcp, _numClientPort, lpin, _txtClientPin, btnSaveClient, btnDiscover });
            cy += 42;

            Label ld = new Label() { Text = "Laptop tìm thấy trong mạng LAN (bấm đúp để chọn):", UseMnemonic = false, Font = _fontSmall, ForeColor = TextMuted, Location = new Point(14, cy), AutoSize = true };
            cy += 20;
            _lstDiscovered = new ListBox() { Location = new Point(14, cy), Size = new Size(956, 72), Font = _fontMain };
            _lstDiscovered.DoubleClick += delegate
            {
                if (_lstDiscovered.SelectedIndex >= 0 && _lstDiscovered.SelectedIndex < _discoveredServers.Count)
                {
                    DiscoveryResponseDto d = _discoveredServers[_lstDiscovered.SelectedIndex];
                    _txtClientHost.Text = d.Ip;
                    _numClientPort.Value = d.HttpPort;
                    OnSaveClientSettings(this, EventArgs.Empty);
                }
            };
            _pnlClientBox.Controls.AddRange(new Control[] { ld, _lstDiscovered });
            cy += 86;

            AddSectionLabel(_pnlClientBox, "Cài đặt in trực tiếp bằng lệnh Ctrl+P trên PC (đúng định dạng & tự cắt giấy)", 14, cy); cy += 26;

            // Method 1: Watch folder PDF (BEST, zero driver mismatch, exact format & auto-cut!)
            Label lcWatch = new Label() { Text = "Cách 1 (Khuyên dùng - KHÔNG cần driver Xprinter trên PC): Ctrl+P -> Microsoft Print to PDF -> lưu vào thư mục tự động in", UseMnemonic = false, Font = _fontBold, ForeColor = SuccessGreen, Location = new Point(14, cy), AutoSize = true };
            cy += 24;
            _chkWatchFolder = new CheckBox() { Text = "Bật tự động in:", AutoSize = true, Location = new Point(14, cy + 4) };
            _chkWatchFolder.CheckedChanged += OnWatchFolderSettingChanged;
            _txtWatchFolder = new TextBox() { Location = new Point(144, cy + 2), Width = 492, ReadOnly = false };
            Button btnPickWatch = MakeFlatButton("Chọn thư mục...", Color.FromArgb(226, 232, 240), TextDark, 126, 30);
            btnPickWatch.Location = new Point(648, cy - 1);
            btnPickWatch.Click += OnPickWatchFolder;
            Button btnOpenWatch = MakeFlatButton("Mở thư mục", PrimaryBlue, Color.White, 114, 30);
            btnOpenWatch.Location = new Point(784, cy - 1);
            btnOpenWatch.Click += OnOpenWatchFolder;
            _pnlClientBox.Controls.AddRange(new Control[] { lcWatch, _chkWatchFolder, _txtWatchFolder, btnPickWatch, btnOpenWatch });
            cy += 44;

            // Method 2: Windows Printer Sharing
            Label lc1 = new Label() { Text = "Cách 2 — Kết nối máy in chia sẻ Windows từ Laptop (SMB):", UseMnemonic = false, Font = _fontBold, Location = new Point(14, cy), AutoSize = true };
            cy += 24;
            Label lps = new Label() { Text = "Tên chia sẻ trên Laptop:", AutoSize = true, Location = new Point(14, cy + 5) };
            _txtPcShareName = new TextBox() { Location = new Point(172, cy + 2), Width = 170, Text = "MayInNhiet" };
            Button btnConnShare = MakeFlatButton("Kết nối máy in chia sẻ (Ctrl+P)", SuccessGreen, Color.White, 236, 32);
            btnConnShare.Location = new Point(358, cy - 1);
            btnConnShare.Click += OnConnectWindowsShare;
            _pnlClientBox.Controls.AddRange(new Control[] { lc1, lps, _txtPcShareName, btnConnShare });
            cy += 46;

            // Method 3: RAW TCP 9100 with REAL driver matching
            Label lc2 = new Label() { Text = "Cách 3 — Tạo máy in cổng RAW TCP 9100 (PHẢI chọn đúng driver hãng giống Laptop):", UseMnemonic = false, Font = _fontBold, Location = new Point(14, cy), AutoSize = true };
            cy += 22;
            _lblLaptopDriverInfo = new Label() { Text = "Driver đang dùng trên Laptop: (chưa kết nối)", UseMnemonic = false, Font = _fontSmall, ForeColor = PrimaryBlue, Location = new Point(14, cy), AutoSize = true };
            cy += 22;
            Label lnp = new Label() { Text = "Tên máy in mới:", AutoSize = true, Location = new Point(14, cy + 5) };
            _txtPcNewPrinter = new TextBox() { Location = new Point(124, cy + 2), Width = 160, Text = "MayInNhiet_LAN" };
            Label ldr = new Label() { Text = "Driver trên PC:", AutoSize = true, Location = new Point(296, cy + 5) };
            _cboPcDriver = new ComboBox() { Location = new Point(396, cy + 2), Width = 240, DropDownStyle = ComboBoxStyle.DropDown };
            Button btnReloadDrv = MakeFlatButton("Tải lại", Color.FromArgb(226, 232, 240), TextDark, 68, 30);
            btnReloadDrv.Location = new Point(644, cy - 1);
            btnReloadDrv.Click += delegate { RefreshPcDriverList(); };
            Button btnAddTcp = MakeFlatButton("Tạo máy in TCP 9100", PrimaryBlue, Color.White, 176, 32);
            btnAddTcp.Location = new Point(722, cy - 2);
            btnAddTcp.Click += OnInstallRawTcpPrinter;
            _pnlClientBox.Controls.AddRange(new Control[] { lc2, _lblLaptopDriverInfo, lnp, _txtPcNewPrinter, ldr, _cboPcDriver, btnReloadDrv, btnAddTcp });
            cy += 40;

            Label lTip = new Label();
            lTip.UseMnemonic = false;
            lTip.Location = new Point(14, cy);
            lTip.Size = new Size(920, 44);
            lTip.Font = _fontSmall;
            lTip.ForeColor = DangerRed;
            lTip.Text = "Lưu ý quan trọng: KHÔNG chọn 'Generic / Text Only' nếu muốn in PDF/hình ảnh/hóa đơn có định dạng! Driver đó chỉ xuất ra 1 dòng chữ thô không format và không tự cắt giấy. Hãy dùng Cách 1 (Microsoft Print to PDF + thư mục tự động in) hoặc cài đúng driver giống Laptop rồi chọn ở Cách 3.";
            _pnlClientBox.Controls.Add(lTip);

            scroll.Controls.Add(_pnlClientBox);
            page.Controls.Add(scroll);
        }

        private void LoadConfigToUi()
        {
            _numHttpPort.Value = Math.Max(1024, Math.Min(65535, _config.HttpPort));
            _numRawPort.Value = Math.Max(1024, Math.Min(65535, _config.RawTcpPort));
            _chkEnableRaw.Checked = _config.EnableRawTcpServer;
            _txtServerPin.Text = _config.AuthPin ?? "";
            _chkAutoStart.Checked = SystemSetup.IsAutoStartEnabled();
            _chkCloseToTray.Checked = _config.CloseToTray;

            _txtClientHost.Text = string.IsNullOrEmpty(_config.ServerHost) ? "" : _config.ServerHost;
            _numClientPort.Value = Math.Max(1024, Math.Min(65535, _config.HttpPort));
            _txtClientPin.Text = _config.AuthPin ?? "";

            _chkMono.Checked = _config.DefaultConvertMono;
            _chkDither.Checked = _config.DefaultDithering;
            _chkDither.Enabled = _chkMono.Checked;
            _trkThreshold.Value = Math.Max(40, Math.Min(220, _config.DefaultThreshold));
            _trkThreshold.Enabled = _chkMono.Checked;
            _lblThresholdVal.Text = _trkThreshold.Value.ToString();
            _chkFit.Checked = _config.DefaultFitToPage;
            _numMargin.Value = Math.Max(0, Math.Min(25, _config.DefaultMarginMm));
            _chkAutoCut.Checked = _config.AutoCutAfterPrint;
            _chkTextAutoCut.Checked = _config.AutoCutAfterPrint;
            if (_chkEscPosRaster != null) _chkEscPosRaster.Checked = _config.UseEscPosRaster;

            if (string.IsNullOrEmpty(_config.WatchFolderPath))
                _config.WatchFolderPath = SystemSetup.GetDefaultWatchFolder();
            _txtWatchFolder.Text = _config.WatchFolderPath;
            _chkWatchFolder.Checked = _config.EnableWatchFolder;
            if (_chkAutoUpdate != null) _chkAutoUpdate.Checked = _config.AutoCheckUpdate;
            RefreshPcDriverList();

            // Preset
            int idx = 0;
            for (int i = 0; i < _presets.Count; i++)
            {
                if (_presets[i].Id == _config.LastPaperPresetId) { idx = i; break; }
            }
            _cboPreset.SelectedIndex = idx;

            if (_config.Mode == (int)AppMode.Client) _radClientMode.Checked = true;
            else _radServerMode.Checked = true;

            UpdateModeVisibility();
            UpdateServerInfoText();
            UpdateTextPreview();
        }

        private void ApplyModeRuntime()
        {
            if (_config.Mode == (int)AppMode.Server)
            {
                if (string.IsNullOrEmpty(_config.SelectedPrinter))
                {
                    List<PrinterInfoDto> printers = WinSpoolHelper.ListPrinters();
                    // Prefer a guessed thermal printer if found
                    foreach (PrinterInfoDto p in printers)
                    {
                        if (p.IsThermalGuess) { _config.SelectedPrinter = p.Name; break; }
                    }
                    if (string.IsNullOrEmpty(_config.SelectedPrinter))
                        _config.SelectedPrinter = WinSpoolHelper.GetDefaultPrinterName();
                    _store.SaveConfig(_config);
                }

                _engine.Start();
                _server.Start();
                _lblModePill.Text = "MÁY CHỦ (LAPTOP)";
                _lblModePill.BackColor = PrimaryBlue;
                _trayIcon.Text = "Hado Print - Máy chủ (" + SystemSetup.GetPrimaryLanIp() + ":" + _config.HttpPort + ")";
                UpdateServerInfoText();
            }
            else
            {
                _server.Stop();
                _engine.Stop();
                _lblModePill.Text = "MÁY TRẠM (PC)";
                _lblModePill.BackColor = Color.FromArgb(124, 58, 237);
                _trayIcon.Text = "Hado Print - Máy trạm PC";
            }
        }

        private void ShutdownServices()
        {
            try { if (_pollTimer != null) _pollTimer.Stop(); } catch { }
            try { if (_watchTimer != null) _watchTimer.Stop(); } catch { }
            try { if (_updateCheckTimer != null) _updateCheckTimer.Stop(); } catch { }
            try { if (_server != null) _server.Stop(); } catch { }
            try { if (_engine != null) _engine.Stop(); } catch { }
            try { if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); } } catch { }
            DisposePreviewPages();
        }

        private void CheckForUpdatesAsync(bool manual)
        {
            if (_updateBusy) return;
            _updateBusy = true;

            if (manual && _btnCheckUpdate != null)
            {
                _btnCheckUpdate.Enabled = false;
                _lblUpdateStatus.Text = "Đang kiểm tra bản mới trên GitHub...";
                _lblUpdateStatus.ForeColor = PrimaryBlue;
            }

            string repo = string.IsNullOrEmpty(_config.GitHubRepo) ? AutoUpdater.DefaultRepo : _config.GitHubRepo;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    UpdateCheckResult res = AutoUpdater.CheckForUpdate(repo);
                    if (!res.Success)
                    {
                        SafeBeginInvoke(new Action(delegate
                        {
                            if (_lblUpdateStatus != null && manual)
                            {
                                _lblUpdateStatus.Text = res.ErrorMessage;
                                _lblUpdateStatus.ForeColor = DangerRed;
                            }
                            if (manual) SetFooter(res.ErrorMessage);
                        }));
                        return;
                    }

                    if (!res.UpdateAvailable)
                    {
                        SafeBeginInvoke(new Action(delegate
                        {
                            string okText = string.IsNullOrEmpty(res.ErrorMessage)
                                ? ("Đang dùng bản mới nhất (v" + res.CurrentVersion + ").")
                                : res.ErrorMessage;
                            if (_lblUpdateStatus != null)
                            {
                                _lblUpdateStatus.Text = okText;
                                _lblUpdateStatus.ForeColor = SuccessGreen;
                            }
                            if (manual) SetFooter(okText);
                        }));
                        return;
                    }

                    _pendingUpdateInfo = res;

                    if (_config.AutoDownloadUpdate || manual)
                    {
                        SafeBeginInvoke(new Action(delegate
                        {
                            if (_lblUpdateStatus != null)
                            {
                                _lblUpdateStatus.Text = "Tìm thấy v" + res.LatestVersion + " — đang tự động tải xuống...";
                                _lblUpdateStatus.ForeColor = PrimaryBlue;
                            }
                            SetFooter("Đang tải bản cập nhật Hado Print v" + res.LatestVersion + "...");
                        }));

                        string dlErr;
                        bool dlOk = AutoUpdater.DownloadUpdate(res, delegate(int pct)
                        {
                            SafeBeginInvoke(new Action(delegate
                            {
                                if (_lblUpdateStatus != null)
                                    _lblUpdateStatus.Text = string.Format("Đang tải Hado Print v{0}... {1}%", res.LatestVersion, pct);
                            }));
                        }, out dlErr);

                        SafeBeginInvoke(new Action(delegate
                        {
                            if (dlOk)
                            {
                                string msg = string.Format("Đã tải sẵn Hado Print v{0}! Đóng & mở lại (hoặc bấm Cập nhật ngay) để dùng bản mới.", res.LatestVersion);
                                if (_lblUpdateStatus != null)
                                {
                                    _lblUpdateStatus.Text = msg;
                                    _lblUpdateStatus.ForeColor = SuccessGreen;
                                }
                                ShowUpdateReadyBanner("Đã tải sẵn Hado Print v" + res.LatestVersion + " — đóng & mở lại để tự cập nhật, hoặc bấm nút bên phải!");
                                if (_trayIcon != null)
                                    _trayIcon.ShowBalloonTip(4000, "Hado Print có bản cập nhật mới", "Đã tải sẵn v" + res.LatestVersion + ". Đóng & mở lại phần mềm để cập nhật!", ToolTipIcon.Info);
                                SetFooter(msg);
                            }
                            else
                            {
                                if (_lblUpdateStatus != null)
                                {
                                    _lblUpdateStatus.Text = dlErr;
                                    _lblUpdateStatus.ForeColor = DangerRed;
                                }
                                SetFooter(dlErr);
                            }
                        }));
                    }
                    else
                    {
                        SafeBeginInvoke(new Action(delegate
                        {
                            ShowUpdateReadyBanner("Có bản mới Hado Print v" + res.LatestVersion + " (bấm Kiểm tra cập nhật để tải).");
                        }));
                    }
                }
                finally
                {
                    _updateBusy = false;
                    SafeBeginInvoke(new Action(delegate
                    {
                        if (_btnCheckUpdate != null) _btnCheckUpdate.Enabled = true;
                    }));
                }
            });
        }

        private void UpdateModeVisibility()
        {
            bool isServer = _radServerMode.Checked;
            _pnlServerBox.Visible = isServer;
            _pnlClientBox.Visible = !isServer;
        }

        private void UpdateServerInfoText()
        {
            string ip = SystemSetup.GetPrimaryLanIp();
            string status = _server.HttpRunning ? "Đang chạy" : "Chưa bật";
            string raw = _server.RawRunning ? ("RAW " + _config.RawTcpPort + " ON") : "RAW OFF";
            _lblServerLanInfo.Text = string.Format("IP Laptop: {0}   |   HTTP: {1} ({2})   |   {3}", ip, _config.HttpPort, status, raw);
        }

        private void OnModeRadioChanged(object sender, EventArgs e)
        {
            UpdateModeVisibility();
            int newMode = _radServerMode.Checked ? (int)AppMode.Server : (int)AppMode.Client;
            if (newMode != _config.Mode)
            {
                _config.Mode = newMode;
                _store.SaveConfig(_config);
                ApplyModeRuntime();
                RefreshAllAsync();
            }
        }

        private void OnSaveServerSettings(object sender, EventArgs e)
        {
            _config.Mode = (int)AppMode.Server;
            _config.HttpPort = (int)_numHttpPort.Value;
            _config.RawTcpPort = (int)_numRawPort.Value;
            _config.EnableRawTcpServer = _chkEnableRaw.Checked;
            _config.AuthPin = _txtServerPin.Text.Trim();
            _config.CloseToTray = _chkCloseToTray.Checked;
            _store.SaveConfig(_config);

            string autoMsg;
            SystemSetup.SetAutoStart(_chkAutoStart.Checked, out autoMsg);

            _server.Start();
            UpdateServerInfoText();
            SetFooter("Đã lưu cài đặt máy chủ. " + autoMsg);
            RefreshAllAsync();
        }

        private void OnSetupLaptopFirewallShare(object sender, EventArgs e)
        {
            string share = _txtShareName.Text.Trim();
            if (string.IsNullOrEmpty(share)) share = "MayInNhiet";
            string msg;
            SystemSetup.SetupLaptopFirewallAndShare(_config.SelectedPrinter, share, _config.HttpPort, _config.RawTcpPort, _config.DiscoveryPort, out msg);
            SetFooter(msg);
            AppendServerLog("Thiết lập Firewall & Chia sẻ: " + msg);
            RefreshAllAsync();
        }

        private void OnSaveClientSettings(object sender, EventArgs e)
        {
            _config.Mode = (int)AppMode.Client;
            _config.ServerHost = _txtClientHost.Text.Trim();
            _config.HttpPort = (int)_numClientPort.Value;
            _config.AuthPin = _txtClientPin.Text.Trim();
            _store.SaveConfig(_config);
            SetFooter("Đang kết nối tới " + _config.ServerHost + ":" + _config.HttpPort + "...");
            RefreshAllAsync();
        }

        private void OnDiscoverServers(object sender, EventArgs e)
        {
            SetFooter("Đang quét mạng LAN tìm Laptop chạy Hado Print...");
            _lstDiscovered.Items.Clear();
            _lstDiscovered.Items.Add("Đang tìm kiếm trong mạng LAN...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<DiscoveryResponseDto> found = LanClient.DiscoverServers(_config.DiscoveryPort, 1800);
                SafeBeginInvoke(new Action(delegate
                {
                    _discoveredServers = found;
                    _lstDiscovered.Items.Clear();
                    if (found.Count == 0)
                    {
                        _lstDiscovered.Items.Add("Không tìm thấy Laptop nào. Hãy đảm bảo Hado Print đang mở ở chế độ Máy chủ trên Laptop và đã mở Firewall.");
                        SetFooter("Không tìm thấy máy chủ Hado Print trong LAN.");
                    }
                    else
                    {
                        foreach (DiscoveryResponseDto d in found)
                        {
                            string line = string.Format("{0}  —  IP: {1}:{2}  |  Máy in: {3} ({4}){5}",
                                d.HostName, d.Ip, d.HttpPort, d.PrinterName, d.PrinterStatus, d.AuthRequired ? " [PIN]" : "");
                            _lstDiscovered.Items.Add(line);
                        }
                        if (string.IsNullOrEmpty(_txtClientHost.Text.Trim()))
                        {
                            _txtClientHost.Text = found[0].Ip;
                            _numClientPort.Value = found[0].HttpPort;
                        }
                        SetFooter("Đã tìm thấy " + found.Count + " máy chủ Hado Print.");
                    }
                }));
            });
        }

        private void OnConnectWindowsShare(object sender, EventArgs e)
        {
            string host = _txtClientHost.Text.Trim();
            if (string.IsNullOrEmpty(host))
            {
                MessageBox.Show("Hãy nhập IP Laptop hoặc bấm 'Tìm Laptop tự động' trước.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string msg;
            SystemSetup.ConnectSharedPrinterOnPc(host, _txtPcShareName.Text.Trim(), out msg);
            SetFooter(msg);
        }

        private void OnInstallRawTcpPrinter(object sender, EventArgs e)
        {
            string host = _txtClientHost.Text.Trim();
            if (string.IsNullOrEmpty(host))
            {
                MessageBox.Show("Hãy nhập IP Laptop hoặc bấm 'Tìm Laptop tự động' trước.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string driver = (_cboPcDriver.Text ?? "").Trim();
            if (string.IsNullOrEmpty(driver))
            {
                MessageBox.Show("Hãy chọn driver máy in trên PC (nên trùng với driver trên Laptop: '" + _lastLaptopDriver + "').", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (driver.IndexOf("Generic / Text Only", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DialogResult dr = MessageBox.Show(
                    "CẢNH BÁO: Driver 'Generic / Text Only' sẽ LÀM MẤT toàn bộ định dạng, hình ảnh, font chữ, mã vạch và KHÔNG gửi lệnh cắt giấy khi bấm Ctrl+P!\r\n\r\n" +
                    "Để in ĐÚNG trang in & tự cắt giấy giống Laptop:\r\n" +
                    "• Tốt nhất: Dùng 'Cách 1 (Thư mục tự động in + Microsoft Print to PDF)' ngay phía trên.\r\n" +
                    "• Hoặc cài đúng driver '" + (string.IsNullOrEmpty(_lastLaptopDriver) ? "Xprinter/Rongta" : _lastLaptopDriver) + "' trên PC rồi chọn lại ở đây.\r\n\r\n" +
                    "Bạn có chắc chắn vẫn muốn tạo với 'Generic / Text Only' không?",
                    "Cảnh báo driver Generic / Text Only",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }
            string msg;
            SystemSetup.InstallRawTcp9100PrinterOnPc(host, _config.RawTcpPort, _txtPcNewPrinter.Text.Trim(), driver, out msg);
            SetFooter(msg);
        }

        private void RefreshPcDriverList()
        {
            if (_cboPcDriver == null) return;
            string current = _cboPcDriver.Text;
            List<string> drivers = SystemSetup.GetInstalledPrinterDrivers();
            _cboPcDriver.Items.Clear();
            foreach (string d in drivers) _cboPcDriver.Items.Add(d);

            if (!string.IsNullOrEmpty(_lastLaptopDriver))
            {
                foreach (string d in drivers)
                {
                    if (string.Equals(d, _lastLaptopDriver, StringComparison.OrdinalIgnoreCase))
                    {
                        _cboPcDriver.SelectedItem = d;
                        return;
                    }
                }
            }
            if (!string.IsNullOrEmpty(current)) _cboPcDriver.Text = current;
            else if (drivers.Count > 0) _cboPcDriver.SelectedIndex = 0;
        }

        private void OnWatchFolderSettingChanged(object sender, EventArgs e)
        {
            _config.EnableWatchFolder = _chkWatchFolder.Checked;
            _config.WatchFolderPath = _txtWatchFolder.Text.Trim();
            if (_config.EnableWatchFolder && !string.IsNullOrEmpty(_config.WatchFolderPath))
            {
                try { Directory.CreateDirectory(_config.WatchFolderPath); } catch { }
                SetFooter("Đã bật thư mục tự động in: " + _config.WatchFolderPath);
            }
            _store.SaveConfig(_config);
        }

        private void OnPickWatchFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                fbd.Description = "Chọn thư mục để Hado Print tự động in PDF/Ảnh khi lưu từ Ctrl+P";
                if (Directory.Exists(_txtWatchFolder.Text)) fbd.SelectedPath = _txtWatchFolder.Text;
                if (fbd.ShowDialog(this) == DialogResult.OK)
                {
                    _txtWatchFolder.Text = fbd.SelectedPath;
                    _config.WatchFolderPath = fbd.SelectedPath;
                    _store.SaveConfig(_config);
                }
            }
        }

        private void OnOpenWatchFolder(object sender, EventArgs e)
        {
            string dir = _txtWatchFolder.Text.Trim();
            if (string.IsNullOrEmpty(dir)) dir = SystemSetup.GetDefaultWatchFolder();
            try
            {
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không mở được thư mục: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ScanWatchFolderAsync()
        {
            if (_watchBusy || _config.Mode != (int)AppMode.Client || !_config.EnableWatchFolder) return;
            string dir = _config.WatchFolderPath;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

            _watchBusy = true;
            PrintOptions opts = CollectPrintOptions(false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string[] files = Directory.GetFiles(dir);
                    string doneDir = Path.Combine(dir, "DaGui");
                    foreach (string f in files)
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext != ".pdf" && ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp")
                            continue;
                        if (!IsFileReadyToRead(f)) continue;

                        byte[] data = File.ReadAllBytes(f);
                        if (data.Length == 0) continue;

                        string fileName = Path.GetFileName(f);
                        string msg;
                        _client.PrintFile(fileName, ext, data, opts, out msg);

                        Directory.CreateDirectory(doneDir);
                        string target = Path.Combine(doneDir, DateTime.Now.ToString("yyyyMMdd_HHmmss_") + fileName);
                        File.Move(f, target);

                        SafeBeginInvoke(new Action(delegate
                        {
                            SetFooter("Tự động in (Watch Folder): đã gửi '" + fileName + "' tới Laptop.");
                            RefreshAllAsync();
                        }));
                    }
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { SetFooter("Lỗi Watch Folder: " + ex.Message); }));
                }
                finally
                {
                    _watchBusy = false;
                }
            });
        }

        private static bool IsFileReadyToRead(string path)
        {
            try
            {
                using (FileStream fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    return fs.Length > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private void OnPresetChanged(object sender, EventArgs e)
        {
            PaperPreset p = _cboPreset.SelectedItem as PaperPreset;
            if (p == null) return;
            _config.LastPaperPresetId = p.Id;

            if (p.Id == "custom")
            {
                _numCustomW.Enabled = true;
                _chkRoll.Enabled = true;
                _numCustomH.Enabled = !_chkRoll.Checked;
            }
            else
            {
                _numCustomW.Value = (decimal)Math.Max(20, Math.Min(300, p.WidthMm));
                _chkRoll.Checked = p.IsContinuousRoll;
                _numCustomH.Value = (decimal)Math.Max(0, Math.Min(500, p.HeightMm));
                _numCustomH.Enabled = !p.IsContinuousRoll;
            }
            UpdatePreviewDisplay();
            ScheduleTextPreview();
        }

        private void OnFileDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        }

        private void OnFileDragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0)
            {
                LoadSelectedFile(files[0]);
            }
        }

        private void OnBrowseFileClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Chọn tệp để in";
                ofd.Filter = "Tệp in được|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.txt;*.prn;*.bin|PDF (*.pdf)|*.pdf|Hình ảnh|*.png;*.jpg;*.jpeg;*.bmp|Văn bản (*.txt)|*.txt|Tất cả (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    LoadSelectedFile(ofd.FileName);
                }
            }
        }

        private void LoadSelectedFile(string path)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length > 50 * 1024 * 1024)
                {
                    MessageBox.Show("Tệp vượt quá giới hạn 50 MB.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _selectedFilePath = path;
                _selectedFileBytes = bytes;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                _lblDropFileInfo.Text = string.Format("Đã chọn: {0} ({1})", Path.GetFileName(path), FormatBytes(bytes.Length));
                _lblDropFileInfo.ForeColor = TextDark;

                DisposePreviewPages();
                _previewPageIdx = 0;

                if (PdfAndImageRenderer.IsPdfExtension(ext))
                {
                    _lblPreviewInfo.Text = "Đang render PDF...";
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            List<Bitmap> rendered = PdfAndImageRenderer.RenderPdfPages(path, 700, 0, 0, CancellationToken.None);
                            SafeBeginInvoke(new Action(delegate
                            {
                                DisposePreviewPages();
                                _previewRawPages = rendered;
                                _previewPageIdx = 0;
                                UpdatePreviewDisplay();
                            }));
                        }
                        catch (Exception ex)
                        {
                            SafeBeginInvoke(new Action(delegate
                            {
                                _lblPreviewInfo.Text = "Không xem trước được PDF: " + ex.Message;
                            }));
                        }
                    });
                }
                else if (PdfAndImageRenderer.IsImageExtension(ext))
                {
                    _previewRawPages.Add(PdfAndImageRenderer.LoadImageSafe(path));
                    UpdatePreviewDisplay();
                }
                else if (PdfAndImageRenderer.IsTextExtension(ext))
                {
                    string text = System.Text.Encoding.UTF8.GetString(bytes);
                    _previewRawPages.Add(PdfAndImageRenderer.RenderTextToBitmap(text, CollectPrintOptions(true)));
                    UpdatePreviewDisplay();
                }
                else
                {
                    _picPreview.Image = null;
                    _lblPreviewInfo.Text = "Tệp RAW (" + ext + ") — gửi trực tiếp tới máy in.";
                    _btnPrevPage.Enabled = false;
                    _btnNextPage.Enabled = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không đọc được tệp: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ChangePreviewPage(int delta)
        {
            if (_previewRawPages.Count == 0) return;
            int next = _previewPageIdx + delta;
            if (next < 0) next = 0;
            if (next >= _previewRawPages.Count) next = _previewRawPages.Count - 1;
            _previewPageIdx = next;
            UpdatePreviewDisplay();
        }

        private void UpdatePreviewDisplay()
        {
            if (_previewRawPages.Count == 0)
            {
                _btnPrevPage.Enabled = false;
                _btnNextPage.Enabled = false;
                return;
            }
            if (_previewPageIdx >= _previewRawPages.Count) _previewPageIdx = 0;

            int rot = _cboRotate.SelectedIndex * 90;
            Bitmap raw = _previewRawPages[_previewPageIdx];
            Bitmap processed = PdfAndImageRenderer.ApplyRotateAndThermalFilter(
                raw, rot, _chkMono.Checked, _chkDither.Checked, _trkThreshold.Value);

            Image old = _picPreview.Image;
            _picPreview.Image = processed;
            if (old != null) old.Dispose();

            _lblPreviewInfo.Text = string.Format("Trang {0}/{1}  ({2}mm)", _previewPageIdx + 1, _previewRawPages.Count, (int)_numCustomW.Value);
            _btnPrevPage.Enabled = _previewPageIdx > 0;
            _btnNextPage.Enabled = _previewPageIdx < _previewRawPages.Count - 1;
        }

        private void DisposePreviewPages()
        {
            Image old = _picPreview != null ? _picPreview.Image : null;
            if (_picPreview != null) _picPreview.Image = null;
            if (old != null) old.Dispose();
            foreach (Bitmap b in _previewRawPages)
            {
                try { b.Dispose(); } catch { }
            }
            _previewRawPages.Clear();
        }

        private void ScheduleTextPreview()
        {
            if (_textPreviewTimer == null) return;
            _textPreviewTimer.Stop();
            _textPreviewTimer.Start();
        }

        private void UpdateTextPreview()
        {
            if (_picTextPreview == null) return;
            try
            {
                PrintOptions opts = CollectPrintOptions(true);
                opts.Dpi = 150; // lightweight for live UI preview
                Bitmap bmp = PdfAndImageRenderer.RenderTextToBitmap(_txtBody.Text, opts);
                Image old = _picTextPreview.Image;
                _picTextPreview.Image = bmp;
                if (old != null) old.Dispose();
            }
            catch { }
        }

        private PrintOptions CollectPrintOptions(bool forText)
        {
            PrintOptions o = new PrintOptions();
            o.PrinterName = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
            o.PaperWidthMm = (double)_numCustomW.Value;
            o.IsContinuousRoll = forText ? true : _chkRoll.Checked;
            o.PaperHeightMm = o.IsContinuousRoll ? 0 : (double)_numCustomH.Value;
            o.Copies = forText ? (int)_numTextCopies.Value : (int)_numCopies.Value;
            o.Landscape = forText ? false : _chkLandscape.Checked;
            o.RotateDegrees = forText ? 0 : (_cboRotate.SelectedIndex * 90);
            o.FitToPage = _chkFit.Checked;
            o.MarginMm = (int)_numMargin.Value;
            o.Dpi = _config.DefaultDpi >= 150 ? _config.DefaultDpi : 203;
            o.ConvertToMono = forText ? false : _chkMono.Checked;
            o.UseDithering = _chkDither.Checked;
            o.Threshold = _trkThreshold.Value;
            o.PageFrom = (int)_numPageFrom.Value;
            o.PageTo = (int)_numPageTo.Value;
            o.AutoCut = forText ? _chkTextAutoCut.Checked : _chkAutoCut.Checked;
            o.UseEscPosRaster = (_chkEscPosRaster != null) ? _chkEscPosRaster.Checked : _config.UseEscPosRaster;

            o.TextFontSize = (float)_numTextFont.Value;
            o.TextBold = _chkTextBold.Checked;
            if (_cboTextAlign.SelectedIndex == 1) o.TextAlign = "center";
            else if (_cboTextAlign.SelectedIndex == 2) o.TextAlign = "right";
            else o.TextAlign = "left";
            o.HeaderText = _txtHeader.Text;
            o.FooterText = _txtFooter.Text;
            return o;
        }

        private void PersistPrintDefaults()
        {
            _config.DefaultConvertMono = _chkMono.Checked;
            _config.DefaultDithering = _chkDither.Checked;
            _config.DefaultThreshold = _trkThreshold.Value;
            _config.DefaultFitToPage = _chkFit.Checked;
            _config.DefaultMarginMm = (int)_numMargin.Value;
            _config.AutoCutAfterPrint = _chkAutoCut.Checked;
            if (_chkEscPosRaster != null) _config.UseEscPosRaster = _chkEscPosRaster.Checked;
            _store.SaveConfig(_config);
        }

        private void OnPrintFileClick(object sender, EventArgs e)
        {
            if (_selectedFileBytes == null || _selectedFileBytes.Length == 0 || string.IsNullOrEmpty(_selectedFilePath))
            {
                MessageBox.Show("Vui lòng chọn một tệp để in trước.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            PersistPrintDefaults();
            PrintOptions opts = CollectPrintOptions(false);
            string fileName = Path.GetFileName(_selectedFilePath);
            string ext = Path.GetExtension(_selectedFilePath);
            byte[] data = _selectedFileBytes;

            _btnPrintFile.Enabled = false;
            SetFooter("Đang gửi lệnh in '" + fileName + "'...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                    {
                        _engine.EnqueueFileJob(fileName, ext, data, opts, "Laptop App", Environment.MachineName);
                        msg = "Đã thêm '" + fileName + "' vào hàng đợi in.";
                    }
                    else
                    {
                        _client.PrintFile(fileName, ext, data, opts, out msg);
                    }
                    SafeBeginInvoke(new Action(delegate
                    {
                        _btnPrintFile.Enabled = true;
                        SetFooter(msg);
                        RefreshAllAsync();
                    }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        _btnPrintFile.Enabled = true;
                        SetFooter("Lỗi in: " + ex.Message);
                        MessageBox.Show("Không gửi được lệnh in: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
        }

        private void OnPrintTextClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_txtBody.Text) && string.IsNullOrEmpty(_txtHeader.Text))
            {
                MessageBox.Show("Vui lòng nhập nội dung cần in.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            PersistPrintDefaults();
            PrintOptions opts = CollectPrintOptions(true);
            string docName = string.IsNullOrEmpty(_txtDocName.Text.Trim()) ? "In nhanh văn bản" : _txtDocName.Text.Trim();
            string text = _txtBody.Text;

            SetFooter("Đang gửi lệnh in văn bản...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                    {
                        _engine.EnqueueTextJob(docName, text, opts, "Laptop App", Environment.MachineName);
                        msg = "Đã thêm phiếu '" + docName + "' vào hàng đợi in.";
                    }
                    else
                    {
                        _client.PrintText(docName, text, opts, out msg);
                    }
                    SafeBeginInvoke(new Action(delegate
                    {
                        SetFooter(msg);
                        RefreshAllAsync();
                    }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        MessageBox.Show("Không gửi được lệnh in: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
        }

        private void TriggerTestPrint()
        {
            PrintOptions opts = CollectPrintOptions(true);
            opts.HeaderText = "HADO PRINT - IN THỬ";
            opts.FooterText = "Máy in nhiệt hoạt động tốt!";
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                    {
                        string sample = "Chế độ: MÁY CHỦ (LAPTOP)\r\nIP LAN: " + SystemSetup.GetPrimaryLanIp() + "\r\nMáy in: " + _config.SelectedPrinter + "\r\nGiờ: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "\r\n----------------------------\r\nTiếng Việt: ĂÂĐÊÔƠƯ áàảãạ";
                        _engine.EnqueueTextJob("Phiếu in thử", sample, opts, "Laptop App", Environment.MachineName);
                        msg = "Đã gửi phiếu in thử tới máy in.";
                    }
                    else
                    {
                        _client.TestPrint(opts, out msg);
                    }
                    SafeBeginInvoke(new Action(delegate { SetFooter(msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        MessageBox.Show("In thử thất bại: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
        }

        private void OnPrinterSelectionChanged(object sender, EventArgs e)
        {
            if (_updatingPrinterCombo || _cboPrinter.SelectedItem == null) return;
            string name = _cboPrinter.SelectedItem.ToString();
            if (string.IsNullOrEmpty(name)) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_config.Mode == (int)AppMode.Server)
                    {
                        _config.SelectedPrinter = name;
                        _store.SaveConfig(_config);
                    }
                    else
                    {
                        string msg;
                        _client.SelectPrinter(name, out msg);
                    }
                    SafeBeginInvoke(new Action(RefreshAllAsync));
                }
                catch { }
            });
        }

        private void OnCancelSelectedJob(object sender, EventArgs e)
        {
            if (_dgvQueue.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn một lệnh in trong hàng đợi để hủy.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int idx = _dgvQueue.SelectedRows[0].Index;
            if (idx < 0 || idx >= _currentQueue.Count) return;
            PrintJobDto job = _currentQueue[idx];

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                        _engine.CancelJob(job.Id, job.PrinterName, job.SpoolerJobId, out msg);
                    else
                        _client.CancelJob(job.Id, job.PrinterName, job.SpoolerJobId, out msg);

                    SafeBeginInvoke(new Action(delegate { SetFooter(msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { MessageBox.Show(ex.Message, "Không hủy được lệnh", MessageBoxButtons.OK, MessageBoxIcon.Warning); }));
                }
            });
        }

        private void TogglePrinterPause(bool pause)
        {
            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                        WinSpoolHelper.PausePrinter(printer, pause, out msg);
                    else
                        _client.PausePrinter(printer, pause, out msg);
                    SafeBeginInvoke(new Action(delegate { SetFooter(string.IsNullOrEmpty(msg) ? (pause ? "Đã tạm dừng máy in." : "Đã tiếp tục máy in.") : msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { MessageBox.Show(ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning); }));
                }
            });
        }

        private void OnPurgePrinter(object sender, EventArgs e)
        {
            if (MessageBox.Show("Bạn muốn xóa toàn bộ lệnh in đang kẹt trong hàng đợi Windows của máy in này?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                        WinSpoolHelper.PurgePrinter(printer, out msg);
                    else
                        _client.PurgePrinter(printer, out msg);
                    SafeBeginInvoke(new Action(delegate { SetFooter(string.IsNullOrEmpty(msg) ? "Đã gửi lệnh xóa hàng đợi." : msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { MessageBox.Show(ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning); }));
                }
            });
        }

        private void OnReprintSelected(object sender, EventArgs e)
        {
            if (_dgvHistory.SelectedRows.Count == 0) return;
            int idx = _dgvHistory.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filteredHistory.Count) return;
            PrintJobDto job = _filteredHistory[idx];

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                        _engine.ReprintJob(job.Id, out msg);
                    else
                        _client.ReprintJob(job.Id, out msg);
                    SafeBeginInvoke(new Action(delegate { SetFooter(msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { MessageBox.Show(ex.Message, "Không in lại được", MessageBoxButtons.OK, MessageBoxIcon.Warning); }));
                }
            });
        }

        private void OnClearHistory(object sender, EventArgs e)
        {
            if (MessageBox.Show("Xóa toàn bộ lịch sử in?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg = "Đã xóa lịch sử in.";
                    if (_config.Mode == (int)AppMode.Server) _engine.ClearHistory();
                    else _client.ClearHistory(out msg);
                    SafeBeginInvoke(new Action(delegate { SetFooter(msg); RefreshAllAsync(); }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate { MessageBox.Show(ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning); }));
                }
            });
        }

        private void RefreshAllAsync()
        {
            if (_isRefreshing || IsDisposed) return;
            _isRefreshing = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    List<PrinterInfoDto> printers;
                    string selected;
                    PrinterInfoDto selInfo;
                    List<PrintJobDto> queue;
                    List<PrintJobDto> history;

                    if (_config.Mode == (int)AppMode.Server)
                    {
                        printers = WinSpoolHelper.ListPrinters();
                        selected = _config.SelectedPrinter;
                        selInfo = WinSpoolHelper.GetPrinterInfo(selected);
                        queue = _engine.GetQueue(selected);
                        history = _engine.GetHistory();
                    }
                    else
                    {
                        ServerStatusDto st = _client.GetStatus();
                        printers = st.Printers ?? new List<PrinterInfoDto>();
                        selected = st.SelectedPrinter ?? "";
                        selInfo = st.SelectedPrinterInfo;
                        queue = _client.GetQueue() ?? new List<PrintJobDto>();
                        history = _client.GetHistory() ?? new List<PrintJobDto>();
                    }

                    SafeBeginInvoke(new Action(delegate
                    {
                        UpdateHeaderUi(printers, selected, selInfo, queue.Count, true, "");
                        UpdateQueueGrid(queue);
                        _fullHistory = history;
                        ApplyHistoryFilter();
                    }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        UpdateHeaderUi(new List<PrinterInfoDto>(), "", null, 0, false, ex.Message);
                    }));
                }
                finally
                {
                    _isRefreshing = false;
                }
            });
        }

        private void UpdateHeaderUi(List<PrinterInfoDto> printers, string selected, PrinterInfoDto selInfo, int qCount, bool connected, string err)
        {
            if (!connected)
            {
                _lblStatusBadge.Text = "● Mất kết nối Laptop";
                _lblStatusBadge.BackColor = DangerRed;
                _lblQueueBadge.Text = "Hàng đợi: -";
                SetFooter("Chưa kết nối được Laptop: " + err);
                return;
            }

            if (selInfo == null)
            {
                _lblStatusBadge.Text = "● Chưa chọn máy in";
                _lblStatusBadge.BackColor = WarnAmber;
            }
            else
            {
                _lblStatusBadge.Text = "● " + selInfo.StatusText;
                if (selInfo.StatusLevel == "ok") _lblStatusBadge.BackColor = SuccessGreen;
                else if (selInfo.StatusLevel == "busy") _lblStatusBadge.BackColor = PrimaryBlue;
                else if (selInfo.StatusLevel == "warn") _lblStatusBadge.BackColor = WarnAmber;
                else _lblStatusBadge.BackColor = DangerRed;
            }

            _lblQueueBadge.Text = "Hàng đợi: " + qCount;

            // Update printer dropdown only if list changed
            bool changed = _cboPrinter.Items.Count != printers.Count;
            if (!changed)
            {
                for (int i = 0; i < printers.Count; i++)
                {
                    if (!string.Equals(_cboPrinter.Items[i].ToString(), printers[i].Name, StringComparison.Ordinal))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            _updatingPrinterCombo = true;
            try
            {
                if (changed)
                {
                    _cboPrinter.Items.Clear();
                    foreach (PrinterInfoDto p in printers) _cboPrinter.Items.Add(p.Name);
                }
                if (!string.IsNullOrEmpty(selected) && _cboPrinter.Items.Contains(selected))
                {
                    _cboPrinter.SelectedItem = selected;
                }
                else if (_cboPrinter.Items.Count > 0 && _cboPrinter.SelectedIndex < 0)
                {
                    _cboPrinter.SelectedIndex = 0;
                }
            }
            finally
            {
                _updatingPrinterCombo = false;
            }

            if (_config.Mode == (int)AppMode.Server)
                UpdateServerInfoText();
            else if (_lblLaptopDriverInfo != null && selInfo != null)
            {
                string drv = selInfo.DriverName ?? "";
                if (!string.IsNullOrEmpty(drv))
                {
                    bool changedDrv = !string.Equals(_lastLaptopDriver, drv, StringComparison.OrdinalIgnoreCase);
                    _lastLaptopDriver = drv;
                    bool hasMatch = false;
                    foreach (object item in _cboPcDriver.Items)
                    {
                        if (string.Equals(item.ToString(), drv, StringComparison.OrdinalIgnoreCase)) { hasMatch = true; break; }
                    }
                    if (hasMatch)
                    {
                        _lblLaptopDriverInfo.Text = "Driver trên Laptop: " + drv + "  (✓ PC đã có sẵn driver này!)";
                        _lblLaptopDriverInfo.ForeColor = SuccessGreen;
                    }
                    else
                    {
                        _lblLaptopDriverInfo.Text = "Driver trên Laptop: " + drv + "  (⚠ PC CHƯA cài driver này — nên dùng Cách 1 hoặc cài driver này trên PC)";
                        _lblLaptopDriverInfo.ForeColor = DangerRed;
                    }
                    if (changedDrv) RefreshPcDriverList();
                }
            }
        }

        private void UpdateQueueGrid(List<PrintJobDto> queue)
        {
            string prevId = "";
            if (_dgvQueue.SelectedRows.Count > 0 && _dgvQueue.SelectedRows[0].Index < _currentQueue.Count)
                prevId = _currentQueue[_dgvQueue.SelectedRows[0].Index].Id;

            _currentQueue = queue;
            _dgvQueue.Rows.Clear();
            int restoreIdx = -1;
            for (int i = 0; i < queue.Count; i++)
            {
                PrintJobDto j = queue[i];
                int rIdx = _dgvQueue.Rows.Add(
                    TranslateStatus(j.Status),
                    j.DocumentName,
                    j.Source,
                    j.ClientName,
                    j.PrinterName,
                    j.Pages + " / " + j.Copies,
                    j.CreatedAt,
                    j.StatusMessage);
                ColorStatusRow(_dgvQueue.Rows[rIdx], j.Status);
                if (j.Id == prevId) restoreIdx = rIdx;
            }
            if (restoreIdx >= 0 && restoreIdx < _dgvQueue.Rows.Count)
                _dgvQueue.Rows[restoreIdx].Selected = true;

            _lblQueueSummary.Text = "Hàng đợi hiện tại: " + queue.Count + " lệnh in";
        }

        private void ApplyHistoryFilter()
        {
            string q = (_txtHistorySearch.Text ?? "").Trim().ToLowerInvariant();
            _filteredHistory.Clear();
            foreach (PrintJobDto j in _fullHistory)
            {
                if (string.IsNullOrEmpty(q) ||
                    (j.DocumentName ?? "").ToLowerInvariant().Contains(q) ||
                    (j.Source ?? "").ToLowerInvariant().Contains(q) ||
                    (j.ClientName ?? "").ToLowerInvariant().Contains(q) ||
                    TranslateStatus(j.Status).ToLowerInvariant().Contains(q))
                {
                    _filteredHistory.Add(j);
                }
            }

            _dgvHistory.Rows.Clear();
            foreach (PrintJobDto j in _filteredHistory)
            {
                int rIdx = _dgvHistory.Rows.Add(
                    TranslateStatus(j.Status),
                    j.DocumentName,
                    j.Source,
                    j.ClientName,
                    j.Copies,
                    FormatBytes(j.FileSizeBytes),
                    j.CreatedAt,
                    j.CompletedAt,
                    j.StatusMessage);
                ColorStatusRow(_dgvHistory.Rows[rIdx], j.Status);
            }
            _lblHistorySummary.Text = "Lịch sử in (" + _filteredHistory.Count + ")";
        }

        private static string TranslateStatus(string st)
        {
            switch (st)
            {
                case "Queued": return "Đang chờ";
                case "Printing": return "Đang in";
                case "Completed": return "Hoàn tất";
                case "Cancelled": return "Đã hủy";
                case "Failed": return "Lỗi";
                default: return st ?? "";
            }
        }

        private static void ColorStatusRow(DataGridViewRow row, string st)
        {
            DataGridViewCell cell = row.Cells[0];
            cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            switch (st)
            {
                case "Completed": cell.Style.ForeColor = SuccessGreen; break;
                case "Printing": cell.Style.ForeColor = PrimaryBlue; break;
                case "Queued": cell.Style.ForeColor = WarnAmber; break;
                case "Cancelled": cell.Style.ForeColor = TextMuted; break;
                case "Failed": cell.Style.ForeColor = DangerRed; break;
            }
        }

        private void AppendServerLog(string msg)
        {
            SafeBeginInvoke(new Action(delegate
            {
                if (_txtServerLog == null || _txtServerLog.IsDisposed) return;
                string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n";
                if (_txtServerLog.TextLength > 12000) _txtServerLog.Clear();
                _txtServerLog.AppendText(line);
            }));
        }

        private void SetFooter(string msg)
        {
            if (_lblFooterStatus != null && !_lblFooterStatus.IsDisposed)
                _lblFooterStatus.Text = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg;
        }

        private void SafeBeginInvoke(Action action)
        {
            try
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(action);
            }
            catch { }
        }

        private static string FormatBytes(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024 * 1024) return (b / 1024.0).ToString("0.0") + " KB";
            return (b / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }

        private static Panel CreateCard()
        {
            Panel p = new Panel();
            p.BackColor = CardBg;
            p.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderCol, 1f))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                }
            };
            return p;
        }

        private Label AddSectionLabel(Control parent, string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.UseMnemonic = false;
            l.Font = _fontBold;
            l.ForeColor = TextDark;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            parent.Controls.Add(l);
            return l;
        }

        private Button MakeFlatButton(string text, Color bg, Color fg, int width, int height)
        {
            Button b = new Button();
            b.Text = text;
            b.UseMnemonic = false;
            b.Width = width;
            b.Height = height;
            b.BackColor = bg;
            b.ForeColor = fg;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = _fontBold;
            b.Cursor = Cursors.Hand;
            return b;
        }

        private static DataGridView CreateStyledGrid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.FixedSingle;
            g.GridColor = Color.FromArgb(226, 232, 240);
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeight = 32;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            g.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            g.DefaultCellStyle.SelectionForeColor = TextDark;
            g.RowTemplate.Height = 28;
            return g;
        }
    }
}
