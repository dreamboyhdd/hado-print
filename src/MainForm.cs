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

        // Modern SaaS Palette
        private static readonly Color BgCanvas = Color.FromArgb(241, 245, 249);
        private static readonly Color CardBg = Color.White;
        private static readonly Color BorderCol = Color.FromArgb(226, 232, 240);
        private static readonly Color HeaderBg = Color.FromArgb(15, 23, 42);
        private static readonly Color PrimaryBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessGreen = Color.FromArgb(5, 150, 105);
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

        // Tab 1: Pro Print File (Foxit-inspired)
        private string _selectedFilePath = "";
        private byte[] _selectedFileBytes;
        private Label _lblDropFileInfo;
        private ComboBox _cboPreset;
        private NumericUpDown _numCustomW;
        private NumericUpDown _numCustomH;
        private CheckBox _chkRoll;
        private NumericUpDown _numCopies;
        private CheckBox _chkCollate;
        private CheckBox _chkGrayscale;
        private ComboBox _cboRotate;
        private ComboBox _cboOrientation;
        private CheckBox _chkLandscape;
        private CheckBox _chkFit;
        private RadioButton _radRangeAll;
        private RadioButton _radRangeCurrent;
        private RadioButton _radRangeCustom;
        private TextBox _txtPageRangeSpec;
        private ComboBox _cboSubset;
        private CheckBox _chkReversePages;
        private RadioButton _radScaleNone;
        private RadioButton _radScaleFit;
        private RadioButton _radScaleReduce;
        private RadioButton _radScaleCustom;
        private NumericUpDown _numScalePct;
        private CheckBox _chkAutoRotate;
        private CheckBox _chkAutoCenter;
        private CheckBox _chkPaperByPdf;
        private NumericUpDown _numMargin;
        private NumericUpDown _numPageFrom;
        private NumericUpDown _numPageTo;
        private CheckBox _chkMono;
        private CheckBox _chkDither;
        private TrackBar _trkThreshold;
        private Label _lblThresholdVal;
        private CheckBox _chkAutoCut;
        private CheckBox _chkEscPosRaster;
        private NumericUpDown _numFeedLines;
        private PictureBox _picPreview;
        private Label _lblPreviewInfo;
        private Label _lblDocDim;
        private Label _lblPaperDim;
        private Label _lblZoomInfo;
        private Label _lblPrintSummary;
        private TrackBar _trkPreviewPage;
        private Button _btnPrevPage;
        private Button _btnNextPage;
        private List<Bitmap> _previewRawPages = new List<Bitmap>();
        private int _previewPageIdx;
        private Button _btnPrintFile;
        private bool _updatingPreviewSlider;

        // Tab 2: Quick HTML Template Designer
        private ComboBox _cboTemplate;
        private TextBox _txtHtmlEditor;
        private DataGridView _dgvTemplateVars;
        private WebBrowser _wbTemplatePreview;
        private NumericUpDown _numTplW;
        private NumericUpDown _numTplH;
        private CheckBox _chkTplRoll;
        private NumericUpDown _numTplCopies;
        private CheckBox _chkTplEscPos;
        private CheckBox _chkTplCut;
        private NumericUpDown _numTplFeedLines;
        private NumericUpDown _numTplThreshold;
        private Label _lblTplPrevTitle;
        private Panel _pnlTplPaperHost;
        private Panel _pnlTplPaperFrame;
        private Label _lblTplStatus;
        private Button _btnPrintTemplate;
        private List<HtmlTemplateItem> _templates = new List<HtmlTemplateItem>();
        private Dictionary<string, string> _templateVarValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool _updatingTemplateUi;
        private System.Windows.Forms.Timer _textPreviewTimer;
        private CheckBox _chkTextAutoCut;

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
        private bool _watchBusy;
        private string _lastLaptopDriver = "";
        private string _lastLaptopPaperName = "";
        private double _lastLaptopPaperW;
        private double _lastLaptopPaperH;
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

        // Custom Paper Profile Sync UI
        private ComboBox _cboPaperProfile;
        private TextBox _txtProfileName;
        private NumericUpDown _numProfileW;
        private NumericUpDown _numProfileH;
        private CheckBox _chkProfileRoll;
        private CheckBox _chkSaveToServer;
        private CheckBox _chkApplyLaptopPrinter;
        private CheckBox _chkSaveToClient;
        private CheckBox _chkApplyPcPrinter;
        private Label _lblProfileStatus;
        private bool _updatingProfileUi;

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
            _server.ConfigChanged += delegate
            {
                _store.SaveConfig(_config);
                SafeBeginInvoke(new Action(RefreshPaperProfileUi));
            };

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
                _tabs.SelectedIndex = 3; // Open Kết nối LAN & Ctrl+P right away on PC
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

            // Watch folder auto-print removed to keep Hado Print simple and safe.
            _config.EnableWatchFolder = false;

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

            RefreshAllAsync();
        }

        private void InitWindow()
        {
            Text = "Hado Print - Điều khiển máy in nhiệt qua LAN (Laptop ↔ PC)";
            Size = new Size(1240, 780);
            MinimumSize = new Size(1040, 640);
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
            _lblModePill.Click += delegate { if (_tabs != null && _tabs.TabPages.Count >= 4) _tabs.SelectedIndex = 3; };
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
            _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _tabs.SizeMode = TabSizeMode.Fixed;
            _tabs.ItemSize = new Size(205, 38);
            _tabs.Padding = new Point(14, 6);
            _tabs.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _tabs.TabPages.Count) return;
                bool selected = (e.Index == _tabs.SelectedIndex);
                Rectangle r = e.Bounds;
                using (SolidBrush bg = new SolidBrush(selected ? Color.White : BgCanvas))
                {
                    e.Graphics.FillRectangle(bg, r);
                }
                if (selected)
                {
                    using (SolidBrush bar = new SolidBrush(PrimaryBlue))
                    {
                        e.Graphics.FillRectangle(bar, r.Left + 8, r.Bottom - 3, r.Width - 16, 3);
                    }
                }
                string text = _tabs.TabPages[e.Index].Text.Trim();
                Font f = selected ? _fontBold : _fontMain;
                Color fg = selected ? PrimaryBlue : TextMuted;
                TextRenderer.DrawText(e.Graphics, text, f, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };

            TabPage tabText = new TabPage("  In nhanh Template (HTML)  ");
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

            _tabs.TabPages.Add(tabText);
            _tabs.TabPages.Add(tabQueue);
            _tabs.TabPages.Add(tabHistory);
            _tabs.TabPages.Add(tabSettings);

            Controls.Add(_tabs);
        }

        private void BuildPrintFileTab(TabPage page)
        {
            Panel root = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = BgCanvas };

            // Top Printer & File Bar (Foxit-inspired)
            Panel topBar = CreateCard();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 68;
            topBar.Padding = new Padding(12, 8, 12, 8);
            topBar.AllowDrop = true;
            topBar.DragEnter += OnFileDragEnter;
            topBar.DragDrop += OnFileDragDrop;

            FlowLayoutPanel fileRow = new FlowLayoutPanel()
            {
                Dock = DockStyle.Top,
                Height = 28,
                WrapContents = false,
                BackColor = Color.Transparent,
                AllowDrop = true
            };
            fileRow.DragEnter += OnFileDragEnter;
            fileRow.DragDrop += OnFileDragDrop;

            Button btnBrowse = MakeFlatButton("Chọn tệp PDF / Ảnh...", PrimaryBlue, Color.White, 154, 26);
            btnBrowse.AutoSize = true; btnBrowse.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnBrowse.Padding = new Padding(10, 2, 10, 2);
            btnBrowse.Margin = new Padding(0, 0, 10, 0);
            btnBrowse.Click += OnBrowseFileClick;

            _lblDropFileInfo = new Label()
            {
                Text = "Chưa chọn tệp nào — kéo thả PDF, PNG, JPG, BMP, TXT hoặc PRN vào đây.",
                UseMnemonic = false,
                Font = _fontSmall,
                ForeColor = TextMuted,
                AutoSize = true,
                Margin = new Padding(0, 6, 12, 0),
                AllowDrop = true
            };
            _lblDropFileInfo.DragEnter += OnFileDragEnter;
            _lblDropFileInfo.DragDrop += OnFileDragDrop;
            fileRow.Controls.AddRange(new Control[] { btnBrowse, _lblDropFileInfo });

            FlowLayoutPanel quickRow = new FlowLayoutPanel()
            {
                Dock = DockStyle.Bottom,
                Height = 26,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            Label lblCop = new Label() { Text = "Số bản:", AutoSize = true, Font = _fontBold, Margin = new Padding(0, 4, 4, 0) };
            _numCopies = new NumericUpDown() { Width = 54, Minimum = 1, Maximum = 99, Value = 1, Margin = new Padding(0, 1, 14, 0) };
            _numCopies.ValueChanged += delegate { UpdatePrintSummaryText(); };
            _chkCollate = new CheckBox() { Text = "Xếp bộ (Collate 1-2-3)", AutoSize = true, Checked = true, Margin = new Padding(0, 2, 14, 0) };
            _chkGrayscale = new CheckBox() { Text = "In thang xám (Grayscale)", AutoSize = true, Margin = new Padding(0, 2, 14, 0) };
            _chkGrayscale.CheckedChanged += delegate { UpdatePreviewDisplay(); };
            Button btnPrnProps = MakeFlatButton("Properties máy in...", Color.FromArgb(226, 232, 240), TextDark, 134, 24);
            btnPrnProps.AutoSize = true; btnPrnProps.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnPrnProps.Padding = new Padding(8, 1, 8, 1);
            btnPrnProps.Margin = new Padding(0, 0, 0, 0);
            btnPrnProps.Click += delegate
            {
                string pn = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
                string m;
                SystemSetup.OpenPrinterProperties(pn, out m);
                SetFooter(m);
            };
            quickRow.Controls.AddRange(new Control[] { lblCop, _numCopies, _chkCollate, _chkGrayscale, btnPrnProps });

            topBar.Controls.Add(quickRow);
            topBar.Controls.Add(fileRow);

            // Bottom Action Bar
            Panel bottomBar = new Panel() { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(0, 8, 0, 0) };
            _lblPrintSummary = new Label()
            {
                Text = "Sẵn sàng chọn tệp để in.",
                UseMnemonic = false,
                Font = _fontBold,
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            FlowLayoutPanel actionRight = new FlowLayoutPanel() { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            Button btnTest = MakeFlatButton("In thử kết nối", PrimaryBlue, Color.White, 136, 38);
            btnTest.AutoSize = true; btnTest.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnTest.Padding = new Padding(14, 6, 14, 6);
            btnTest.Margin = new Padding(0, 0, 10, 0);
            btnTest.Click += delegate { TriggerTestPrint(); };

            _btnPrintFile = MakeFlatButton("IN NGAY", SuccessGreen, Color.White, 160, 38);
            _btnPrintFile.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            _btnPrintFile.Margin = new Padding(0);
            _btnPrintFile.Click += OnPrintFileClick;

            actionRight.Controls.AddRange(new Control[] { btnTest, _btnPrintFile });
            bottomBar.Controls.Add(_lblPrintSummary);
            bottomBar.Controls.Add(actionRight);

            // Main 2-column area: Left = Foxit Preview, Right = 2x2 grouped options
            TableLayoutPanel mainGrid = new TableLayoutPanel()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 0)
            };
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));

            // LEFT: Realistic Preview Card
            GroupBox grpPrev = new GroupBox()
            {
                Text = "Xem trước bản in (Preview)",
                Dock = DockStyle.Fill,
                Font = _fontBold,
                ForeColor = TextDark,
                BackColor = CardBg,
                Padding = new Padding(10),
                Margin = new Padding(0, 0, 8, 0)
            };

            Panel metrics = new Panel() { Dock = DockStyle.Top, Height = 52, BackColor = Color.Transparent };
            _lblZoomInfo = new Label() { Text = "Zoom: -", Font = _fontSmall, ForeColor = TextMuted, Location = new Point(2, 0), AutoSize = true };
            _lblDocDim = new Label() { Text = "Tài liệu: -", Font = _fontSmall, ForeColor = TextMuted, Location = new Point(2, 17), AutoSize = true };
            _lblPaperDim = new Label() { Text = "Khổ giấy: 80 × tự động mm", Font = _fontSmall, ForeColor = PrimaryBlue, Location = new Point(2, 34), AutoSize = true };
            metrics.Controls.AddRange(new Control[] { _lblZoomInfo, _lblDocDim, _lblPaperDim });

            Panel navBar = new Panel() { Dock = DockStyle.Bottom, Height = 46 };
            _btnPrevPage = MakeFlatButton("‹", Color.FromArgb(226, 232, 240), TextDark, 32, 26);
            _btnPrevPage.Location = new Point(2, 4);
            _btnPrevPage.Enabled = false;
            _btnPrevPage.Click += delegate { ChangePreviewPage(-1); };

            _btnNextPage = MakeFlatButton("›", Color.FromArgb(226, 232, 240), TextDark, 32, 26);
            _btnNextPage.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnNextPage.Location = new Point(navBar.Width - 34, 4);
            _btnNextPage.Enabled = false;
            _btnNextPage.Click += delegate { ChangePreviewPage(1); };

            _trkPreviewPage = new TrackBar()
            {
                Location = new Point(38, 2),
                Width = Math.Max(80, navBar.Width - 76),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Minimum = 0,
                Maximum = 0,
                TickStyle = TickStyle.None,
                Enabled = false
            };
            _trkPreviewPage.Scroll += delegate
            {
                if (_updatingPreviewSlider) return;
                _previewPageIdx = _trkPreviewPage.Value;
                UpdatePreviewDisplay();
            };

            _lblPreviewInfo = new Label()
            {
                Text = "Trang 0 / 0",
                Font = _fontSmall,
                ForeColor = TextMuted,
                Dock = DockStyle.Bottom,
                Height = 18,
                TextAlign = ContentAlignment.MiddleCenter
            };
            navBar.Controls.AddRange(new Control[] { _btnPrevPage, _trkPreviewPage, _btnNextPage, _lblPreviewInfo });

            _picPreview = new PictureBox()
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(226, 232, 240),
                SizeMode = PictureBoxSizeMode.Zoom,
                BorderStyle = BorderStyle.FixedSingle,
                AllowDrop = true
            };
            _picPreview.DragEnter += OnFileDragEnter;
            _picPreview.DragDrop += OnFileDragDrop;
            _picPreview.Resize += delegate { UpdatePreviewDisplay(); };

            grpPrev.Controls.Add(_picPreview);
            grpPrev.Controls.Add(metrics);
            grpPrev.Controls.Add(navBar);

            // RIGHT: 2x2 Pro Option GroupBoxes
            TableLayoutPanel optGrid = new TableLayoutPanel()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0)
            };
            optGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            optGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            optGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 48f));
            optGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 52f));

            // Card A: Phạm vi in (Print Range)
            GroupBox grpRange = new GroupBox() { Text = "Phạm vi in (Print Range)", Dock = DockStyle.Fill, Font = _fontBold, ForeColor = TextDark, BackColor = CardBg, Margin = new Padding(0, 0, 6, 6), Padding = new Padding(10, 6, 10, 6) };
            _radRangeAll = new RadioButton() { Text = "Tất cả các trang", Font = _fontMain, Checked = true, AutoSize = true, Location = new Point(12, 24) };
            _radRangeCurrent = new RadioButton() { Text = "Trang hiện tại", Font = _fontMain, AutoSize = true, Location = new Point(12, 48) };
            _radRangeCustom = new RadioButton() { Text = "Chọn trang:", Font = _fontMain, AutoSize = true, Location = new Point(12, 74) };
            _txtPageRangeSpec = new TextBox() { Location = new Point(108, 72), Width = 140, Font = _fontMain, Enabled = false };
            Label lblSampleRange = new Label() { Text = "VD: 1, 3-5, 8", Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Location = new Point(108, 97) };
            Label lblSubset = new Label() { Text = "Tập con:", Font = _fontMain, AutoSize = true, Location = new Point(12, 124) };
            _cboSubset = new ComboBox() { Location = new Point(82, 120), Width = 166, DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontMain };
            _cboSubset.Items.AddRange(new object[] { "Tất cả trang", "Chỉ trang lẻ (Odd)", "Chỉ trang chẵn (Even)" });
            _cboSubset.SelectedIndex = 0;
            _chkReversePages = new CheckBox() { Text = "In ngược thứ tự (Reverse)", Font = _fontMain, AutoSize = true, Location = new Point(12, 152) };
            _radRangeAll.CheckedChanged += delegate { _txtPageRangeSpec.Enabled = _radRangeCustom.Checked; UpdatePrintSummaryText(); };
            _radRangeCurrent.CheckedChanged += delegate { _txtPageRangeSpec.Enabled = _radRangeCustom.Checked; UpdatePrintSummaryText(); };
            _radRangeCustom.CheckedChanged += delegate { _txtPageRangeSpec.Enabled = _radRangeCustom.Checked; UpdatePrintSummaryText(); };
            _txtPageRangeSpec.TextChanged += delegate { UpdatePrintSummaryText(); };
            _cboSubset.SelectedIndexChanged += delegate { UpdatePrintSummaryText(); };
            // Keep hidden legacy numeric refs safe
            _numPageFrom = new NumericUpDown() { Value = 0, Visible = false };
            _numPageTo = new NumericUpDown() { Value = 0, Visible = false };
            grpRange.Controls.AddRange(new Control[] { _radRangeAll, _radRangeCurrent, _radRangeCustom, _txtPageRangeSpec, lblSampleRange, lblSubset, _cboSubset, _chkReversePages, _numPageFrom, _numPageTo });

            // Card B: Khổ giấy & Hướng in (Paper & Orientation)
            GroupBox grpPaper = new GroupBox() { Text = "Khổ giấy && Hướng in", Dock = DockStyle.Fill, Font = _fontBold, ForeColor = TextDark, BackColor = CardBg, Margin = new Padding(6, 0, 0, 6), Padding = new Padding(10, 6, 10, 6) };
            Label lpPreset = new Label() { Text = "Khổ giấy:", Font = _fontMain, AutoSize = true, Location = new Point(12, 24) };
            _cboPreset = new ComboBox() { Location = new Point(12, 44), Width = 248, DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontMain };
            grpPaper.Resize += delegate { _cboPreset.Width = Math.Max(140, grpPaper.ClientSize.Width - 24); };
            foreach (PaperPreset p in _presets) _cboPreset.Items.Add(p);
            _cboPreset.SelectedIndexChanged += OnPresetChanged;

            Label lblW = new Label() { Text = "Rộng:", Font = _fontMain, AutoSize = true, Location = new Point(12, 79) };
            _numCustomW = new NumericUpDown() { Location = new Point(56, 76), Width = 58, Minimum = 20, Maximum = 350, Value = 74, Font = _fontMain };
            _numCustomW.ValueChanged += delegate { UpdatePreviewDisplay(); };
            Label lblH = new Label() { Text = "Dài:", Font = _fontMain, AutoSize = true, Location = new Point(122, 79) };
            _numCustomH = new NumericUpDown() { Location = new Point(154, 76), Width = 58, Minimum = 0, Maximum = 600, Value = 105, Font = _fontMain };
            _numCustomH.ValueChanged += delegate { UpdatePreviewDisplay(); };
            Label lmm = new Label() { Text = "mm", Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Location = new Point(216, 80) };

            _chkRoll = new CheckBox() { Text = "Giấy cuộn liên tục", Font = _fontMain, AutoSize = true, Location = new Point(12, 104) };
            _chkRoll.CheckedChanged += delegate { _numCustomH.Enabled = !_chkRoll.Checked; UpdatePreviewDisplay(); };

            Label lOri = new Label() { Text = "Hướng:", Font = _fontMain, AutoSize = true, Location = new Point(12, 134) };
            _cboOrientation = new ComboBox() { Location = new Point(66, 130), Width = 102, DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontMain };
            _cboOrientation.Items.AddRange(new object[] { "Tự động", "Dọc (Portrait)", "Ngang (Land.)" });
            _cboOrientation.SelectedIndex = 0;
            _cboOrientation.SelectedIndexChanged += delegate { if (_chkLandscape != null) _chkLandscape.Checked = (_cboOrientation.SelectedIndex == 2); UpdatePreviewDisplay(); };

            Label lblRot = new Label() { Text = "Xoay:", Font = _fontMain, AutoSize = true, Location = new Point(176, 134) };
            _cboRotate = new ComboBox() { Location = new Point(214, 130), Width = 56, DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontMain };
            _cboRotate.Items.AddRange(new object[] { "0°", "90°", "180°", "270°" });
            _cboRotate.SelectedIndex = 0;
            _cboRotate.SelectedIndexChanged += delegate { UpdatePreviewDisplay(); };

            _chkLandscape = new CheckBox() { Visible = false };
            grpPaper.Controls.AddRange(new Control[] { lpPreset, _cboPreset, lblW, _numCustomW, lblH, _numCustomH, lmm, _chkRoll, lOri, _cboOrientation, lblRot, _cboRotate, _chkLandscape });

            // Card C: Tỷ lệ & Bố cục (Print Handling / Scale)
            GroupBox grpScale = new GroupBox() { Text = "Xử lý && Tỷ lệ (Scale)", Dock = DockStyle.Fill, Font = _fontBold, ForeColor = TextDark, BackColor = CardBg, Margin = new Padding(0, 6, 6, 0), Padding = new Padding(10, 6, 10, 6) };
            _radScaleNone = new RadioButton() { Text = "Không co giãn (None / 100%)", Font = _fontMain, AutoSize = true, Location = new Point(12, 24) };
            _radScaleFit = new RadioButton() { Text = "Vừa khít lề giấy (Fit to paper)", Font = _fontMain, Checked = true, AutoSize = true, Location = new Point(12, 48) };
            _radScaleReduce = new RadioButton() { Text = "Thu nhỏ nếu quá khổ (Reduce)", Font = _fontMain, AutoSize = true, Location = new Point(12, 72) };
            _radScaleCustom = new RadioButton() { Text = "Tùy chỉnh (%):", Font = _fontMain, AutoSize = true, Location = new Point(12, 98) };
            _numScalePct = new NumericUpDown() { Location = new Point(126, 95), Width = 62, Minimum = 10, Maximum = 400, Value = 100, Font = _fontMain, Enabled = false };
            _radScaleNone.CheckedChanged += delegate { _numScalePct.Enabled = _radScaleCustom.Checked; if (_chkFit != null) _chkFit.Checked = _radScaleFit.Checked; UpdatePreviewDisplay(); };
            _radScaleFit.CheckedChanged += delegate { _numScalePct.Enabled = _radScaleCustom.Checked; if (_chkFit != null) _chkFit.Checked = _radScaleFit.Checked; UpdatePreviewDisplay(); };
            _radScaleReduce.CheckedChanged += delegate { _numScalePct.Enabled = _radScaleCustom.Checked; UpdatePreviewDisplay(); };
            _radScaleCustom.CheckedChanged += delegate { _numScalePct.Enabled = _radScaleCustom.Checked; UpdatePreviewDisplay(); };
            _numScalePct.ValueChanged += delegate { UpdatePreviewDisplay(); };

            _chkPaperByPdf = new CheckBox() { Text = "Tự chọn khổ giấy theo trang PDF", Font = _fontMain, AutoSize = true, Location = new Point(12, 126) };
            _chkAutoRotate = new CheckBox() { Text = "Tự xoay (Auto-Rotate)", Font = _fontMain, AutoSize = true, Location = new Point(12, 150) };
            _chkAutoRotate.CheckedChanged += delegate { UpdatePreviewDisplay(); };
            _chkAutoCenter = new CheckBox() { Text = "Căn giữa (Auto-Center)", Font = _fontMain, Checked = true, AutoSize = true, Location = new Point(12, 174) };
            _chkAutoCenter.CheckedChanged += delegate { UpdatePreviewDisplay(); };
            Label lblMargin = new Label() { Text = "Lề (mm):", Font = _fontMain, AutoSize = true, Location = new Point(12, 196) };
            _numMargin = new NumericUpDown() { Location = new Point(74, 193), Width = 54, Minimum = 0, Maximum = 25, Value = 1, Font = _fontMain };
            _numMargin.ValueChanged += delegate { UpdatePreviewDisplay(); };
            _chkFit = new CheckBox() { Checked = true, Visible = false };
            grpScale.Controls.AddRange(new Control[] { _radScaleNone, _radScaleFit, _radScaleReduce, _radScaleCustom, _numScalePct, _chkPaperByPdf, _chkAutoRotate, _chkAutoCenter, lblMargin, _numMargin, _chkFit });

            // Card D: Tối ưu in nhiệt (Thermal)
            GroupBox grpThermal = new GroupBox() { Text = "Tối ưu in nhiệt (Thermal)", Dock = DockStyle.Fill, Font = _fontBold, ForeColor = TextDark, BackColor = CardBg, Margin = new Padding(6, 6, 0, 0), Padding = new Padding(10, 6, 10, 6) };
            _chkMono = new CheckBox() { Text = "Chuyển đen trắng (B&&W sắc nét)", Font = _fontMain, AutoSize = true, Location = new Point(12, 24) };
            _chkMono.CheckedChanged += delegate { _chkDither.Enabled = _chkMono.Checked; _trkThreshold.Enabled = _chkMono.Checked; UpdatePreviewDisplay(); };
            _chkDither = new CheckBox() { Text = "Khử răng cưa (Dither ảnh)", Font = _fontMain, AutoSize = true, Location = new Point(12, 48), Enabled = false };
            _chkDither.CheckedChanged += delegate { UpdatePreviewDisplay(); };
            Label lblThr = new Label() { Text = "Độ đậm mực:", Font = _fontMain, AutoSize = true, Location = new Point(12, 74) };
            _lblThresholdVal = new Label() { Text = "150", Font = _fontBold, ForeColor = PrimaryBlue, AutoSize = true, Location = new Point(220, 74) };
            _trkThreshold = new TrackBar() { Location = new Point(12, 92), Width = 240, Minimum = 40, Maximum = 220, Value = 150, TickFrequency = 20, Enabled = false };
            _trkThreshold.Scroll += delegate { _lblThresholdVal.Text = _trkThreshold.Value.ToString(); UpdatePreviewDisplay(); };
            _chkEscPosRaster = new CheckBox() { Text = "ESC/POS Raster (chống lệch/giấy trắng)", Font = _fontMain, AutoSize = true, Location = new Point(12, 140), Checked = true };
            _chkEscPosRaster.CheckedChanged += delegate { _config.UseEscPosRaster = _chkEscPosRaster.Checked; _store.SaveConfig(_config); };
            _chkAutoCut = new CheckBox() { Text = "Gửi thêm cắt rời (bỏ tích nếu cắt 2 lần)", Font = _fontMain, AutoSize = true, Location = new Point(12, 164), Checked = false };
            _chkAutoCut.CheckedChanged += delegate { _config.AutoCutAfterPrint = _chkAutoCut.Checked; if (_chkTplCut != null) _chkTplCut.Checked = _chkAutoCut.Checked; _store.SaveConfig(_config); };
            Label lblFeed = new Label() { Text = "Đẩy giấy cuối (dòng):", Font = _fontMain, AutoSize = true, Location = new Point(12, 193) };
            _numFeedLines = new NumericUpDown() { Location = new Point(150, 190), Width = 54, Minimum = 0, Maximum = 8, Value = 0, Font = _fontMain };
            _numFeedLines.ValueChanged += delegate { _config.FeedLinesAfterPrint = (int)_numFeedLines.Value; if (_numTplFeedLines != null && _numTplFeedLines.Value != _numFeedLines.Value) _numTplFeedLines.Value = _numFeedLines.Value; _store.SaveConfig(_config); };
            grpThermal.Controls.AddRange(new Control[] { _chkMono, _chkDither, lblThr, _lblThresholdVal, _trkThreshold, _chkEscPosRaster, _chkAutoCut, lblFeed, _numFeedLines });

            optGrid.Controls.Add(grpRange, 0, 0);
            optGrid.Controls.Add(grpPaper, 1, 0);
            optGrid.Controls.Add(grpScale, 0, 1);
            optGrid.Controls.Add(grpThermal, 1, 1);

            mainGrid.Controls.Add(grpPrev, 0, 0);
            mainGrid.Controls.Add(optGrid, 1, 0);

            root.Controls.Add(mainGrid);
            root.Controls.Add(bottomBar);
            root.Controls.Add(topBar);
            page.Controls.Add(root);
        }

        private void BuildQuickTextTab(TabPage page)
        {
            Panel root = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = BgCanvas };

            // Top template toolbar
            Panel bar = CreateCard();
            bar.Dock = DockStyle.Top;
            bar.Height = 46;
            bar.Padding = new Padding(10, 8, 10, 8);

            FlowLayoutPanel tb = new FlowLayoutPanel() { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
            Label lblPick = new Label() { Text = "Mẫu HTML:", Font = _fontBold, AutoSize = true, Margin = new Padding(0, 6, 6, 0) };
            _cboTemplate = new ComboBox() { Width = 240, DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontMain, Margin = new Padding(0, 2, 10, 0) };
            _cboTemplate.SelectedIndexChanged += OnTemplateSelected;

            Button btnNewTpl = MakeFlatButton("Mẫu mới", Color.FromArgb(226, 232, 240), TextDark, 84, 28);
            btnNewTpl.AutoSize = true; btnNewTpl.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnNewTpl.Padding = new Padding(10, 3, 10, 3); btnNewTpl.Margin = new Padding(0, 0, 6, 0);
            btnNewTpl.Click += OnNewTemplateClick;

            Button btnSaveTpl = MakeFlatButton("Lưu mẫu", PrimaryBlue, Color.White, 84, 28);
            btnSaveTpl.AutoSize = true; btnSaveTpl.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSaveTpl.Padding = new Padding(10, 3, 10, 3); btnSaveTpl.Margin = new Padding(0, 0, 6, 0);
            btnSaveTpl.Click += OnSaveTemplateClick;

            Button btnDelTpl = MakeFlatButton("Xóa", DangerRed, Color.White, 58, 28);
            btnDelTpl.AutoSize = true; btnDelTpl.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnDelTpl.Padding = new Padding(10, 3, 10, 3); btnDelTpl.Margin = new Padding(0, 0, 6, 0);
            btnDelTpl.Click += OnDeleteTemplateClick;

            Button btnOpenTplDir = MakeFlatButton("Mở thư mục mẫu", Color.FromArgb(226, 232, 240), TextDark, 120, 28);
            btnOpenTplDir.AutoSize = true; btnOpenTplDir.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnOpenTplDir.Padding = new Padding(10, 3, 10, 3); btnOpenTplDir.Margin = new Padding(0, 0, 6, 0);
            btnOpenTplDir.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", HtmlTemplateEngine.GetTemplatesDir(_store)); } catch { }
            };

            Button btnResetTpls = MakeFlatButton("Khôi phục 10 mẫu chuẩn", Color.FromArgb(124, 58, 237), Color.White, 160, 28);
            btnResetTpls.AutoSize = true; btnResetTpls.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnResetTpls.Padding = new Padding(10, 3, 10, 3); btnResetTpls.Margin = new Padding(0, 0, 6, 0);
            btnResetTpls.Click += delegate
            {
                if (MessageBox.Show("Tạo / cập nhật bộ 10 mẫu in nhiệt thanh mảnh chuẩn (không bôi đen, nét 1px)?\r\n(Các mẫu tự tạo riêng của bạn vẫn được giữ nguyên.)", "Nạp 10 mẫu chuẩn", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                int count = HtmlTemplateEngine.WriteDefaultTemplates(_store, true);
                LoadTemplatesIntoUi();
                if (_cboTemplate.Items.Count > 0) _cboTemplate.SelectedIndex = 0;
                if (_lblTplStatus != null) { _lblTplStatus.Text = "Đã nạp " + count + " mẫu in nhiệt thanh mảnh (72mm)."; _lblTplStatus.ForeColor = SuccessGreen; }
            };

            tb.Controls.AddRange(new Control[] { lblPick, _cboTemplate, btnNewTpl, btnSaveTpl, btnDelTpl, btnOpenTplDir, btnResetTpls });
            bar.Controls.Add(tb);

            // Bottom print controls bar (streamlined single 'custom' paper size)
            Panel bottom = CreateCard();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 54;
            bottom.Padding = new Padding(12, 9, 12, 9);

            FlowLayoutPanel bp = new FlowLayoutPanel() { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
            Label lp = new Label() { Text = "Khổ:", Font = _fontBold, ForeColor = PrimaryBlue, AutoSize = true, Margin = new Padding(0, 8, 6, 0) };
            Label lw = new Label() { Text = "R:", AutoSize = true, Margin = new Padding(0, 8, 2, 0) };
            _numTplW = new NumericUpDown() { Width = 58, DecimalPlaces = 1, Minimum = 10, Maximum = 80, Value = 72, Margin = new Padding(0, 5, 8, 0) };
            _numTplW.ValueChanged += delegate { _config.CustomWidthMm = (double)_numTplW.Value; ScheduleTextPreview(); };
            Label lh = new Label() { Text = "D:", AutoSize = true, Margin = new Padding(0, 8, 2, 0) };
            _numTplH = new NumericUpDown() { Width = 58, DecimalPlaces = 1, Minimum = 0, Maximum = 1000, Value = 105, Enabled = false, Margin = new Padding(0, 5, 8, 0) };
            _numTplH.ValueChanged += delegate { if (!_chkTplRoll.Checked) _config.CustomHeightMm = (double)_numTplH.Value; ScheduleTextPreview(); };
            _chkTplRoll = new CheckBox() { Text = "Tự theo độ dài", Font = _fontBold, ForeColor = SuccessGreen, AutoSize = true, Checked = true, Margin = new Padding(0, 6, 10, 0) };
            _chkTplRoll.CheckedChanged += delegate
            {
                _numTplH.Enabled = !_chkTplRoll.Checked;
                _config.CustomHeightMm = _chkTplRoll.Checked ? 0 : (double)_numTplH.Value;
                _store.SaveConfig(_config);
                ScheduleTextPreview();
            };
            Label lc = new Label() { Text = "Bản:", AutoSize = true, Margin = new Padding(0, 8, 2, 0) };
            _numTplCopies = new NumericUpDown() { Width = 46, Minimum = 1, Maximum = 99, Value = 1, Margin = new Padding(0, 5, 10, 0) };
            _chkTplCut = new CheckBox() { Text = "Cắt giấy", Font = _fontBold, AutoSize = true, Checked = true, Margin = new Padding(0, 6, 10, 0) };
            _chkTplCut.CheckedChanged += delegate { _config.AutoCutAfterPrint = _chkTplCut.Checked; _store.SaveConfig(_config); };
            _chkTplEscPos = new CheckBox() { Text = "ESC/POS", AutoSize = true, Checked = false, Margin = new Padding(0, 6, 8, 0) };
            _chkTplEscPos.CheckedChanged += delegate { _config.UseEscPosRaster = _chkTplEscPos.Checked; _store.SaveConfig(_config); };
            Label lFeedTpl = new Label() { Text = "Đẩy:", AutoSize = true, Margin = new Padding(0, 8, 2, 0) };
            _numTplFeedLines = new NumericUpDown() { Width = 42, Minimum = 0, Maximum = 8, Value = 0, Margin = new Padding(0, 5, 8, 0) };
            _numTplFeedLines.ValueChanged += delegate { _config.FeedLinesAfterPrint = (int)_numTplFeedLines.Value; _store.SaveConfig(_config); };
            Label lThrTpl = new Label() { Text = "Đậm:", AutoSize = true, Margin = new Padding(0, 8, 2, 0) };
            _numTplThreshold = new NumericUpDown() { Width = 50, Minimum = 100, Maximum = 220, Increment = 5, Value = 155, Margin = new Padding(0, 5, 6, 0) };
            _numTplThreshold.ValueChanged += delegate { _config.DefaultThreshold = (int)_numTplThreshold.Value; _store.SaveConfig(_config); };
            _chkTextAutoCut = _chkTplCut;
            bp.Controls.AddRange(new Control[] { lp, lw, _numTplW, lh, _numTplH, _chkTplRoll, lc, _numTplCopies, _chkTplCut, _chkTplEscPos, lFeedTpl, _numTplFeedLines, lThrTpl, _numTplThreshold });

            _btnPrintTemplate = MakeFlatButton("IN TEMPLATE", SuccessGreen, Color.White, 146, 36);
            _btnPrintTemplate.Dock = DockStyle.Right;
            _btnPrintTemplate.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _btnPrintTemplate.Click += OnPrintTemplateClick;
            bottom.Controls.Add(bp);
            bottom.Controls.Add(_btnPrintTemplate);

            // Center 3-column workspace: [1. Nhập liệu] | [2. Thiết kế HTML] | [3. Preview]
            TableLayoutPanel mainGrid = new TableLayoutPanel()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 8)
            };
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));

            // COL 1: Inputs card
            Panel cardInputs = CreateCard();
            cardInputs.Dock = DockStyle.Fill;
            cardInputs.Margin = new Padding(0, 0, 8, 0);
            cardInputs.Padding = new Padding(1);

            Panel hdrInputs = new Panel() { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            hdrInputs.Paint += delegate(object s, PaintEventArgs ev) { using (Pen p = new Pen(BorderCol)) ev.Graphics.DrawLine(p, 0, hdrInputs.Height - 1, hdrInputs.Width, hdrInputs.Height - 1); };
            Label lInTitle = new Label() { Text = "1. Nhập liệu", Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Left, AutoSize = false, Width = 110, TextAlign = ContentAlignment.MiddleLeft };
            Label lInHint = new Label() { Text = "Gõ để cập nhật ngay", UseMnemonic = false, Font = _fontSmall, ForeColor = TextMuted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
            hdrInputs.Controls.Add(lInHint);
            hdrInputs.Controls.Add(lInTitle);

            _dgvTemplateVars = new DataGridView()
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ColumnHeadersHeight = 30,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 9.3f, FontStyle.Regular)
            };
            _dgvTemplateVars.RowTemplate.Height = 30;
            _dgvTemplateVars.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _dgvTemplateVars.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
            _dgvTemplateVars.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            _dgvTemplateVars.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _dgvTemplateVars.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            _dgvTemplateVars.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.6f, FontStyle.Bold);
            _dgvTemplateVars.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            _dgvTemplateVars.DefaultCellStyle.SelectionForeColor = TextDark;
            DataGridViewTextBoxColumn colKey = new DataGridViewTextBoxColumn() { HeaderText = "Trường", ReadOnly = true, Width = 142 };
            colKey.DefaultCellStyle.ForeColor = TextMuted;
            colKey.DefaultCellStyle.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            DataGridViewTextBoxColumn colVal = new DataGridViewTextBoxColumn() { HeaderText = "Giá trị" };
            colVal.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvTemplateVars.Columns.AddRange(new DataGridViewColumn[] { colKey, colVal });
            _dgvTemplateVars.CellValueChanged += delegate(object s, DataGridViewCellEventArgs ev)
            {
                if (_updatingTemplateUi || ev.RowIndex < 0 || ev.ColumnIndex != 1) return;
                DataGridViewCell keyCell = _dgvTemplateVars.Rows[ev.RowIndex].Cells[0];
                string k = (keyCell.Tag as string) ?? Convert.ToString(keyCell.Value);
                string v = Convert.ToString(_dgvTemplateVars.Rows[ev.RowIndex].Cells[1].Value);
                if (!string.IsNullOrEmpty(k)) _templateVarValues[k] = v ?? "";
                ScheduleTextPreview();
            };
            cardInputs.Controls.Add(_dgvTemplateVars);
            cardInputs.Controls.Add(hdrInputs);

            // COL 2: HTML/CSS Designer card
            Panel cardDesign = CreateCard();
            cardDesign.Dock = DockStyle.Fill;
            cardDesign.Margin = new Padding(0, 0, 8, 0);
            cardDesign.Padding = new Padding(1);

            Panel hdrDesign = new Panel() { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            hdrDesign.Paint += delegate(object s, PaintEventArgs ev) { using (Pen p = new Pen(BorderCol)) ev.Graphics.DrawLine(p, 0, hdrDesign.Height - 1, hdrDesign.Width, hdrDesign.Height - 1); };
            Label lDesTitle = new Label() { Text = "2. Thiết kế (HTML)", Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Left, AutoSize = false, Width = 150, TextAlign = ContentAlignment.MiddleLeft };
            Label lDesHint = new Label() { Text = "Dùng {{ten_bien}}", UseMnemonic = false, Font = _fontSmall, ForeColor = PrimaryBlue, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
            hdrDesign.Controls.Add(lDesHint);
            hdrDesign.Controls.Add(lDesTitle);

            Panel editorPad = new Panel() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42), Padding = new Padding(10, 8, 4, 8) };
            _txtHtmlEditor = new TextBox()
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                AcceptsTab = true,
                AcceptsReturn = true,
                Font = new Font("Consolas", 9.4f),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240),
                BorderStyle = BorderStyle.None
            };
            _txtHtmlEditor.TextChanged += delegate { if (!_updatingTemplateUi) ScheduleTextPreview(); };
            editorPad.Controls.Add(_txtHtmlEditor);
            cardDesign.Controls.Add(editorPad);
            cardDesign.Controls.Add(hdrDesign);

            // COL 3: Live Paper Preview card
            Panel cardPreview = CreateCard();
            cardPreview.Dock = DockStyle.Fill;
            cardPreview.Margin = new Padding(0);
            cardPreview.Padding = new Padding(1);

            Panel hdrPrev = new Panel() { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            hdrPrev.Paint += delegate(object s, PaintEventArgs ev) { using (Pen p = new Pen(BorderCol)) ev.Graphics.DrawLine(p, 0, hdrPrev.Height - 1, hdrPrev.Width, hdrPrev.Height - 1); };
            _lblTplPrevTitle = new Label() { Text = "3. Preview — 72 mm × Tự cắt", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            hdrPrev.Controls.Add(_lblTplPrevTitle);

            _lblTplStatus = new Label() { Text = "Sẵn sàng.", UseMnemonic = false, Font = _fontSmall, ForeColor = TextMuted, Dock = DockStyle.Bottom, Height = 24, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(10, 4, 10, 0) };

            _pnlTplPaperHost = new Panel()
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(226, 232, 240),
                AutoScroll = true,
                Padding = new Padding(14)
            };
            _pnlTplPaperFrame = new Panel()
            {
                BackColor = Color.FromArgb(148, 163, 184),
                Padding = new Padding(1),
                Size = new Size(274, 398)
            };
            _wbTemplatePreview = new WebBrowser()
            {
                Dock = DockStyle.Fill,
                ScriptErrorsSuppressed = true,
                AllowWebBrowserDrop = false,
                IsWebBrowserContextMenuEnabled = false,
                ScrollBarsEnabled = false
            };
            _wbTemplatePreview.DocumentCompleted += delegate { LayoutTemplatePaperPreview(); };
            _pnlTplPaperFrame.Controls.Add(_wbTemplatePreview);
            _pnlTplPaperHost.Controls.Add(_pnlTplPaperFrame);
            _pnlTplPaperHost.Resize += delegate { LayoutTemplatePaperPreview(); };
            _pnlTplPaperHost.Paint += delegate(object s, PaintEventArgs ev)
            {
                if (_pnlTplPaperFrame == null) return;
                Rectangle r = _pnlTplPaperFrame.Bounds;
                using (SolidBrush sh = new SolidBrush(Color.FromArgb(38, 15, 23, 42)))
                {
                    ev.Graphics.FillRectangle(sh, r.Left + 4, r.Top + 4, r.Width, r.Height);
                }
            };

            cardPreview.Controls.Add(_pnlTplPaperHost);
            cardPreview.Controls.Add(_lblTplStatus);
            cardPreview.Controls.Add(hdrPrev);

            mainGrid.Controls.Add(cardInputs, 0, 0);
            mainGrid.Controls.Add(cardDesign, 1, 0);
            mainGrid.Controls.Add(cardPreview, 2, 0);

            root.Controls.Add(mainGrid);
            root.Controls.Add(bottom);
            root.Controls.Add(bar);
            page.Controls.Add(root);

            InitDefaultTemplateVars();
            LoadTemplatesIntoUi();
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

            FlowLayoutPanel actions = new FlowLayoutPanel()
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0),
                BackColor = Color.Transparent
            };
            Button btnReprint = MakeFlatButton("In lại mục chọn", SuccessGreen, Color.White, 122, 34);
            btnReprint.AutoSize = true; btnReprint.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnReprint.Padding = new Padding(10, 5, 10, 5); btnReprint.Margin = new Padding(0, 0, 6, 0);
            btnReprint.Click += OnReprintSelected;
            Button btnClear = MakeFlatButton("Xóa lịch sử", DangerRed, Color.White, 98, 34);
            btnClear.AutoSize = true; btnClear.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnClear.Padding = new Padding(10, 5, 10, 5); btnClear.Margin = new Padding(0, 0, 6, 0);
            btnClear.Click += OnClearHistory;
            Button btnReload = MakeFlatButton("Làm mới", PrimaryBlue, Color.White, 82, 34);
            btnReload.AutoSize = true; btnReload.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnReload.Padding = new Padding(10, 5, 10, 5); btnReload.Margin = new Padding(0);
            btnReload.Click += delegate { RefreshAllAsync(); };
            actions.Controls.AddRange(new Control[] { btnReprint, btnClear, btnReload });

            bar.Controls.Add(_lblHistorySummary);
            bar.Controls.Add(lblSearchHint);
            bar.Controls.Add(_txtHistorySearch);
            bar.Controls.Add(actions);

            _dgvHistory = CreateStyledGrid();
            _dgvHistory.ShowCellToolTips = true;
            _dgvHistory.Columns.Add("Status", "Trạng thái");
            _dgvHistory.Columns.Add("Doc", "Tài liệu");
            _dgvHistory.Columns.Add("Source", "Nguồn");
            _dgvHistory.Columns.Add("Client", "Máy gửi");
            _dgvHistory.Columns.Add("Copies", "Bản");
            _dgvHistory.Columns.Add("Size", "Dung lượng");
            _dgvHistory.Columns.Add("Created", "Tạo lúc");
            _dgvHistory.Columns.Add("Done", "Hoàn tất");
            _dgvHistory.Columns.Add("Msg", "Ghi chú");
            _dgvHistory.Columns["Status"].Width = 112;
            _dgvHistory.Columns["Doc"].Width = 185;
            _dgvHistory.Columns["Source"].Width = 118;
            _dgvHistory.Columns["Client"].Width = 110;
            _dgvHistory.Columns["Copies"].Width = 58;
            _dgvHistory.Columns["Size"].Width = 108;
            _dgvHistory.Columns["Created"].Width = 138;
            _dgvHistory.Columns["Done"].Width = 138;
            _dgvHistory.Columns["Msg"].MinimumWidth = 160;
            _dgvHistory.Columns["Msg"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvHistory.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs ev)
            {
                if (ev.RowIndex < 0 || ev.RowIndex >= _filteredHistory.Count) return;
                PrintJobDto j = _filteredHistory[ev.RowIndex];
                string detail = string.Format(
                    "Tài liệu: {0}\r\nTrạng thái: {1}\r\nNguồn: {2}\r\nMáy gửi: {3}\r\nMáy in: {4}\r\nSố bản: {5}  |  Dung lượng: {6}\r\nTạo lúc: {7}\r\nHoàn tất: {8}\r\n\r\nGhi chú:\r\n{9}",
                    j.DocumentName, TranslateStatus(j.Status), j.Source, j.ClientName, j.PrinterName,
                    j.Copies, FormatBytes(j.FileSizeBytes), j.CreatedAt, j.CompletedAt, j.StatusMessage);
                MessageBox.Show(detail, "Chi tiết lệnh in", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            wrapper.Controls.Add(_dgvHistory);
            wrapper.Controls.Add(bar);

            Panel pad = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(12) };
            pad.Controls.Add(wrapper);
            page.Controls.Add(pad);
        }

        private static FlowLayoutPanel MakeFlowRow(int padBottom)
        {
            return new FlowLayoutPanel()
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, padBottom)
            };
        }

        private static Label MakeFlowLabel(string text, Font font, Color fg)
        {
            return new Label()
            {
                Text = text,
                UseMnemonic = false,
                Font = font,
                ForeColor = fg,
                AutoSize = true,
                Margin = new Padding(0, 6, 8, 4)
            };
        }

        private void BuildSettingsTab(TabPage page)
        {
            // DPI-safe vertical stack of auto-sizing cards (never clips or overlaps at 125%/150% Windows scaling!)
            FlowLayoutPanel stack = new FlowLayoutPanel()
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(12),
                BackColor = BgCanvas
            };

            // 1. Auto-update card
            Panel updateCard = CreateCard();
            updateCard.Size = new Size(990, 68);
            updateCard.Margin = new Padding(0, 0, 0, 10);
            updateCard.Padding = new Padding(14, 10, 14, 10);

            FlowLayoutPanel updateRight = new FlowLayoutPanel()
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 4, 0, 0),
                BackColor = Color.Transparent
            };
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
            _btnCheckUpdate.AutoSize = true; _btnCheckUpdate.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _btnCheckUpdate.Padding = new Padding(12, 5, 12, 5); _btnCheckUpdate.Margin = new Padding(0, 0, 8, 0);
            _btnCheckUpdate.Click += delegate { CheckForUpdatesAsync(true); };

            Button btnOpenReleases = MakeFlatButton("Trang Release", Color.FromArgb(226, 232, 240), TextDark, 122, 32);
            btnOpenReleases.AutoSize = true; btnOpenReleases.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnOpenReleases.Padding = new Padding(12, 5, 12, 5); btnOpenReleases.Margin = new Padding(0);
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
            stack.Controls.Add(updateCard);

            // 2. Mode card
            Panel modeCard = CreateCard();
            modeCard.AutoSize = true;
            modeCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            modeCard.Margin = new Padding(0, 0, 0, 10);
            modeCard.Padding = new Padding(14, 12, 14, 10);

            FlowLayoutPanel modeRow = MakeFlowRow(0);
            _radServerMode = new RadioButton() { Text = "MÁY CHỦ — Cài trên LAPTOP (cắm USB máy in nhiệt)", UseMnemonic = false, Font = _fontMain, AutoSize = true, Margin = new Padding(0, 4, 24, 4) };
            _radClientMode = new RadioButton() { Text = "MÁY TRẠM — Cài trên PC (điều khiển Laptop qua LAN)", UseMnemonic = false, Font = _fontMain, AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
            _radServerMode.CheckedChanged += OnModeRadioChanged;
            modeRow.Controls.AddRange(new Control[] { _radServerMode, _radClientMode });

            Label lm = new Label() { Text = "Chọn vai trò của máy tính đang chạy phần mềm này:", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
            modeCard.Controls.Add(modeRow);
            modeCard.Controls.Add(lm);
            stack.Controls.Add(modeCard);

            // 3. Single Custom Paper Profile & Sync Card
            Panel profileCard = CreateCard();
            profileCard.AutoSize = true;
            profileCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            profileCard.Margin = new Padding(0, 0, 0, 10);
            profileCard.Padding = new Padding(14, 12, 14, 12);

            _lblProfileStatus = new Label()
            {
                Text = "Chọn nơi lưu bên trên rồi bấm 'Lưu & Đồng bộ khổ custom'.",
                UseMnemonic = false,
                Font = _fontSmall,
                ForeColor = TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            FlowLayoutPanel profBtns = MakeFlowRow(2);
            Button btnSaveProf = MakeFlatButton("Lưu & Đồng bộ khổ custom", SuccessGreen, Color.White, 195, 32);
            btnSaveProf.AutoSize = true; btnSaveProf.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSaveProf.Padding = new Padding(12, 5, 12, 5); btnSaveProf.Margin = new Padding(0, 0, 8, 4);
            btnSaveProf.Click += OnSaveAndSyncPaperProfileClick;

            Button btnPullProf = MakeFlatButton("Lấy từ Máy chủ", PrimaryBlue, Color.White, 130, 32);
            btnPullProf.AutoSize = true; btnPullProf.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnPullProf.Padding = new Padding(12, 5, 12, 5); btnPullProf.Margin = new Padding(0, 0, 8, 4);
            btnPullProf.Click += OnPullProfilesFromServerClick;

            Button btnOpenFormTool = MakeFlatButton("Công cụ tạo / xóa khổ (CMD)", Color.FromArgb(124, 58, 237), Color.White, 195, 32);
            btnOpenFormTool.AutoSize = true; btnOpenFormTool.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnOpenFormTool.Padding = new Padding(12, 5, 12, 5); btnOpenFormTool.Margin = new Padding(0, 0, 8, 4);
            btnOpenFormTool.Click += delegate
            {
                string prn = (_config.Mode == (int)AppMode.Server)
                    ? (_cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter)
                    : (_txtPcNewPrinter != null ? _txtPcNewPrinter.Text.Trim() : "MayInNhiet_LAN");
                using (PaperFormToolDialog dlg = new PaperFormToolDialog(prn, _txtProfileName.Text.Trim(), (double)_numProfileW.Value, (double)_numProfileH.Value))
                {
                    dlg.ShowDialog(this);
                }
            };
            profBtns.Controls.AddRange(new Control[] { btnSaveProf, btnPullProf, btnOpenFormTool });

            FlowLayoutPanel saveTargets = MakeFlowRow(6);
            Label lTo = MakeFlowLabel("Nơi lưu / áp dụng:", _fontBold, TextDark);
            _chkSaveToServer = new CheckBox() { Text = "Lưu Máy chủ (Laptop)", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 5, 14, 4) };
            _chkApplyLaptopPrinter = new CheckBox() { Text = "Áp dụng máy in Laptop", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 5, 14, 4) };
            _chkSaveToClient = new CheckBox() { Text = "Lưu Máy trạm (PC)", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 5, 14, 4) };
            _chkApplyPcPrinter = new CheckBox() { Text = "Áp dụng máy in PC (Ctrl+P)", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 5, 0, 4) };
            saveTargets.Controls.AddRange(new Control[] { lTo, _chkSaveToServer, _chkApplyLaptopPrinter, _chkSaveToClient, _chkApplyPcPrinter });

            FlowLayoutPanel profInputs = MakeFlowRow(6);
            _txtProfileName = new TextBox() { Width = 160, Text = "custom", Margin = new Padding(0, 3, 14, 4) };
            _numProfileW = new NumericUpDown() { Width = 84, DecimalPlaces = 1, Minimum = 10, Maximum = 80, Value = 72, Margin = new Padding(0, 3, 14, 4) };
            _numProfileH = new NumericUpDown() { Width = 84, DecimalPlaces = 1, Minimum = 10, Maximum = 1000, Value = 105, Margin = new Padding(0, 3, 14, 4) };
            Label lNoteW = new Label() { Text = "(XP-80C tối đa Rộng 72.1 mm — khuyến nghị 72 × 105 mm)", UseMnemonic = false, Font = _fontSmall, ForeColor = TextMuted, AutoSize = true, Margin = new Padding(0, 7, 0, 4) };
            _cboPaperProfile = new ComboBox() { Visible = false, DropDownStyle = ComboBoxStyle.DropDownList };
            _chkProfileRoll = new CheckBox() { Visible = false, Checked = false };
            profInputs.Controls.AddRange(new Control[]
            {
                MakeFlowLabel("Tên khổ:", _fontMain, TextDark), _txtProfileName,
                MakeFlowLabel("Rộng (mm):", _fontMain, TextDark), _numProfileW,
                MakeFlowLabel("Dài (mm):", _fontMain, TextDark), _numProfileH,
                lNoteW, _cboPaperProfile, _chkProfileRoll
            });

            Label lProfTitle = new Label() { Text = "Thiết lập & Đồng bộ khổ in custom (XP-80C / Chrome Ctrl+P)", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
            profileCard.Controls.Add(_lblProfileStatus);
            profileCard.Controls.Add(profBtns);
            profileCard.Controls.Add(saveTargets);
            profileCard.Controls.Add(profInputs);
            profileCard.Controls.Add(lProfTitle);
            stack.Controls.Add(profileCard);

            // 4A. Server config box (DPI-safe FlowLayout rows)
            _pnlServerBox = CreateCard();
            _pnlServerBox.AutoSize = true;
            _pnlServerBox.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _pnlServerBox.Margin = new Padding(0, 0, 0, 10);
            _pnlServerBox.Padding = new Padding(14, 12, 14, 14);

            _txtServerLog = new TextBox()
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 8.8f),
                Dock = DockStyle.Top,
                Height = 128
            };
            Label lSrvLog = new Label() { Text = "Nhật ký hoạt động Máy chủ", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 10, 0, 6) };

            FlowLayoutPanel shareRow = MakeFlowRow(6);
            _txtShareName = new TextBox() { Width = 180, Text = "MayInNhiet", Margin = new Padding(0, 3, 12, 4) };
            Button btnSetupFw = MakeFlatButton("Mở Firewall & Chia sẻ máy in (Admin)", SuccessGreen, Color.White, 270, 34);
            btnSetupFw.AutoSize = true; btnSetupFw.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSetupFw.Padding = new Padding(14, 6, 14, 6); btnSetupFw.Margin = new Padding(0, 0, 0, 4);
            btnSetupFw.Click += OnSetupLaptopFirewallShare;
            shareRow.Controls.AddRange(new Control[] { MakeFlowLabel("Tên chia sẻ máy in:", _fontMain, TextDark), _txtShareName, btnSetupFw });
            Label lShareTitle = new Label() { Text = "Cấu hình 1 lần để PC in bằng lệnh Ctrl+P gốc (Windows Sharing & Firewall)", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 10, 0, 6) };

            FlowLayoutPanel saveSrvRow = MakeFlowRow(6);
            Button btnSaveServer = MakeFlatButton("Lưu cài đặt & Khởi động lại Máy chủ", PrimaryBlue, Color.White, 270, 34);
            btnSaveServer.AutoSize = true; btnSaveServer.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSaveServer.Padding = new Padding(14, 6, 14, 6);
            btnSaveServer.Click += OnSaveServerSettings;
            saveSrvRow.Controls.Add(btnSaveServer);

            FlowLayoutPanel trayRow = MakeFlowRow(8);
            _chkAutoStart = new CheckBox() { Text = "Tự khởi động cùng Windows (ẩn dưới khay hệ thống)", UseMnemonic = false, AutoSize = true, Margin = new Padding(0, 4, 22, 4) };
            _chkCloseToTray = new CheckBox() { Text = "Thu nhỏ xuống khay khi bấm dấu X (giữ kết nối in liên tục)", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 4) };
            trayRow.Controls.AddRange(new Control[] { _chkAutoStart, _chkCloseToTray });

            FlowLayoutPanel portsRow = MakeFlowRow(8);
            _numHttpPort = new NumericUpDown() { Width = 84, Minimum = 1024, Maximum = 65535, Value = 9105, Margin = new Padding(0, 3, 14, 4) };
            _numRawPort = new NumericUpDown() { Width = 84, Minimum = 1024, Maximum = 65535, Value = 9100, Margin = new Padding(0, 3, 14, 4) };
            _chkEnableRaw = new CheckBox() { Text = "Bật cổng RAW TCP (POS / Ctrl+P)", UseMnemonic = false, AutoSize = true, Checked = true, Margin = new Padding(0, 5, 14, 4) };
            _txtServerPin = new TextBox() { Width = 120, Margin = new Padding(0, 3, 0, 4) };
            portsRow.Controls.AddRange(new Control[]
            {
                MakeFlowLabel("Cổng HTTP LAN:", _fontMain, TextDark), _numHttpPort,
                MakeFlowLabel("Cổng RAW TCP:", _fontMain, TextDark), _numRawPort,
                _chkEnableRaw,
                MakeFlowLabel("Mã PIN (tùy chọn):", _fontMain, TextDark), _txtServerPin
            });

            FlowLayoutPanel ipRow = MakeFlowRow(8);
            _lblServerLanInfo = new Label() { Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = PrimaryBlue, AutoSize = true, Margin = new Padding(0, 5, 16, 4) };
            Button btnCopyIp = MakeFlatButton("Copy IP", Color.FromArgb(226, 232, 240), TextDark, 84, 28);
            btnCopyIp.AutoSize = true; btnCopyIp.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnCopyIp.Padding = new Padding(12, 4, 12, 4);
            btnCopyIp.Click += delegate
            {
                Clipboard.SetText(SystemSetup.GetPrimaryLanIp());
                SetFooter("Đã sao chép địa chỉ IP: " + SystemSetup.GetPrimaryLanIp());
            };
            ipRow.Controls.AddRange(new Control[] { _lblServerLanInfo, btnCopyIp });

            Label lSrvTitle = new Label() { Text = "Thông tin Máy chủ trên Laptop", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
            _pnlServerBox.Controls.Add(_txtServerLog);
            _pnlServerBox.Controls.Add(lSrvLog);
            _pnlServerBox.Controls.Add(shareRow);
            _pnlServerBox.Controls.Add(lShareTitle);
            _pnlServerBox.Controls.Add(saveSrvRow);
            _pnlServerBox.Controls.Add(trayRow);
            _pnlServerBox.Controls.Add(portsRow);
            _pnlServerBox.Controls.Add(ipRow);
            _pnlServerBox.Controls.Add(lSrvTitle);
            stack.Controls.Add(_pnlServerBox);

            // 4B. Client config box (DPI-safe FlowLayout rows)
            _pnlClientBox = CreateCard();
            _pnlClientBox.AutoSize = true;
            _pnlClientBox.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _pnlClientBox.Margin = new Padding(0, 0, 0, 10);
            _pnlClientBox.Padding = new Padding(14, 12, 14, 14);

            Label lTip = new Label()
            {
                UseMnemonic = false,
                Dock = DockStyle.Top,
                AutoSize = true,
                Font = _fontSmall,
                ForeColor = TextMuted,
                Padding = new Padding(0, 6, 0, 0),
                Text = "Mẹo: Khi in Ctrl+P trên Chrome, chọn khổ 'custom' (lề: Không có). Dùng nút 'Công cụ tạo / xóa khổ (CMD)' phía trên nếu cần đổi kích thước 'custom'."
            };

            FlowLayoutPanel paperActions = MakeFlowRow(4);
            Button btnSyncPaper = MakeFlatButton("Đồng bộ khổ giấy từ Laptop", SuccessGreen, Color.White, 210, 30);
            btnSyncPaper.AutoSize = true; btnSyncPaper.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSyncPaper.Padding = new Padding(12, 5, 12, 5); btnSyncPaper.Margin = new Padding(0, 0, 8, 4);
            btnSyncPaper.Click += OnSyncPaperSizeClick;

            Button btnOpenPref = MakeFlatButton("Mở Printing Preferences", Color.FromArgb(226, 232, 240), TextDark, 180, 30);
            btnOpenPref.AutoSize = true; btnOpenPref.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnOpenPref.Padding = new Padding(12, 5, 12, 5); btnOpenPref.Margin = new Padding(0, 0, 8, 4);
            btnOpenPref.Click += delegate
            {
                string m;
                SystemSetup.OpenPrinterPreferences(_txtPcNewPrinter.Text.Trim(), out m);
                SetFooter(m);
            };

            Button btnOpenProp = MakeFlatButton("Mở Properties (Device Settings)", Color.FromArgb(226, 232, 240), TextDark, 210, 30);
            btnOpenProp.AutoSize = true; btnOpenProp.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnOpenProp.Padding = new Padding(12, 5, 12, 5); btnOpenProp.Margin = new Padding(0, 0, 0, 4);
            btnOpenProp.Click += delegate
            {
                string m;
                SystemSetup.OpenPrinterProperties(_txtPcNewPrinter.Text.Trim(), out m);
                SetFooter(m);
            };
            paperActions.Controls.AddRange(new Control[] { btnSyncPaper, btnOpenPref, btnOpenProp });

            FlowLayoutPanel tcpRow = MakeFlowRow(8);
            _txtPcNewPrinter = new TextBox() { Width = 170, Text = "MayInNhiet_LAN", Margin = new Padding(0, 3, 12, 4) };
            _cboPcDriver = new ComboBox() { Width = 230, DropDownStyle = ComboBoxStyle.DropDown, Margin = new Padding(0, 3, 10, 4) };
            Button btnReloadDrv = MakeFlatButton("Tải lại", Color.FromArgb(226, 232, 240), TextDark, 68, 30);
            btnReloadDrv.AutoSize = true; btnReloadDrv.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnReloadDrv.Padding = new Padding(10, 4, 10, 4); btnReloadDrv.Margin = new Padding(0, 0, 8, 4);
            btnReloadDrv.Click += delegate { RefreshPcDriverList(); };
            Button btnAddTcp = MakeFlatButton("Tạo / Cập nhật máy in TCP 9100", PrimaryBlue, Color.White, 220, 32);
            btnAddTcp.AutoSize = true; btnAddTcp.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnAddTcp.Padding = new Padding(12, 5, 12, 5); btnAddTcp.Margin = new Padding(0, 0, 0, 4);
            btnAddTcp.Click += OnInstallRawTcpPrinter;
            tcpRow.Controls.AddRange(new Control[]
            {
                MakeFlowLabel("Tên máy in PC:", _fontMain, TextDark), _txtPcNewPrinter,
                MakeFlowLabel("Driver trên PC:", _fontMain, TextDark), _cboPcDriver,
                btnReloadDrv, btnAddTcp
            });

            _lblLaptopDriverInfo = new Label() { Text = "Driver đang dùng trên Laptop: (chưa kết nối)", UseMnemonic = false, Font = _fontSmall, ForeColor = PrimaryBlue, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
            Label lc2 = new Label() { Text = "Cách chính (Khuyên dùng) — Máy in mạng TCP 9100 (dùng đúng driver giống Laptop, vd: XP-80C):", UseMnemonic = false, Font = _fontBold, ForeColor = SuccessGreen, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 4) };
            Label lCtrlP = new Label() { Text = "Cài đặt in trực tiếp bằng lệnh Ctrl+P trên PC", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 12, 0, 6) };

            _lstDiscovered = new ListBox() { Dock = DockStyle.Top, Height = 76, Font = _fontMain };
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
            Label ld = new Label() { Text = "Laptop tìm thấy trong mạng LAN (bấm đúp để chọn):", UseMnemonic = false, Font = _fontSmall, ForeColor = TextMuted, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 4) };

            FlowLayoutPanel connRow = MakeFlowRow(6);
            _txtClientHost = new TextBox() { Width = 180, Margin = new Padding(0, 3, 12, 4) };
            _numClientPort = new NumericUpDown() { Width = 84, Minimum = 1024, Maximum = 65535, Value = 9105, Margin = new Padding(0, 3, 12, 4) };
            _txtClientPin = new TextBox() { Width = 120, Margin = new Padding(0, 3, 12, 4) };
            Button btnSaveClient = MakeFlatButton("Lưu & Kết nối", PrimaryBlue, Color.White, 130, 32);
            btnSaveClient.AutoSize = true; btnSaveClient.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnSaveClient.Padding = new Padding(12, 5, 12, 5); btnSaveClient.Margin = new Padding(0, 0, 8, 4);
            btnSaveClient.Click += OnSaveClientSettings;
            Button btnDiscover = MakeFlatButton("Tìm Laptop tự động", SuccessGreen, Color.White, 155, 32);
            btnDiscover.AutoSize = true; btnDiscover.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnDiscover.Padding = new Padding(12, 5, 12, 5); btnDiscover.Margin = new Padding(0, 0, 0, 4);
            btnDiscover.Click += OnDiscoverServers;
            connRow.Controls.AddRange(new Control[]
            {
                MakeFlowLabel("IP Laptop:", _fontMain, TextDark), _txtClientHost,
                MakeFlowLabel("Cổng:", _fontMain, TextDark), _numClientPort,
                MakeFlowLabel("Mã PIN:", _fontMain, TextDark), _txtClientPin,
                btnSaveClient, btnDiscover
            });

            Label lCliTitle = new Label() { Text = "Kết nối tới Laptop cắm máy in (qua mạng LAN)", UseMnemonic = false, Font = _fontBold, ForeColor = TextDark, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
            _txtPcShareName = new TextBox() { Visible = false, Text = "MayInNhiet" };

            _pnlClientBox.Controls.Add(lTip);
            _pnlClientBox.Controls.Add(paperActions);
            _pnlClientBox.Controls.Add(tcpRow);
            _pnlClientBox.Controls.Add(_lblLaptopDriverInfo);
            _pnlClientBox.Controls.Add(lc2);
            _pnlClientBox.Controls.Add(lCtrlP);
            _pnlClientBox.Controls.Add(_lstDiscovered);
            _pnlClientBox.Controls.Add(ld);
            _pnlClientBox.Controls.Add(connRow);
            _pnlClientBox.Controls.Add(lCliTitle);
            _pnlClientBox.Controls.Add(_txtPcShareName);
            stack.Controls.Add(_pnlClientBox);

            stack.Resize += delegate
            {
                int w = Math.Max(780, stack.ClientSize.Width - 36);
                updateCard.Width = w;
                modeCard.MinimumSize = new Size(w, 0); modeCard.MaximumSize = new Size(w, 5000); modeCard.Width = w;
                profileCard.MinimumSize = new Size(w, 0); profileCard.MaximumSize = new Size(w, 5000); profileCard.Width = w;
                _pnlServerBox.MinimumSize = new Size(w, 0); _pnlServerBox.MaximumSize = new Size(w, 5000); _pnlServerBox.Width = w;
                _pnlClientBox.MinimumSize = new Size(w, 0); _pnlClientBox.MaximumSize = new Size(w, 5000); _pnlClientBox.Width = w;
            };

            page.Controls.Add(stack);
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

            double tplW = (_config.CustomWidthMm >= 10 && _config.CustomWidthMm <= 80) ? _config.CustomWidthMm : 72;
            bool autoLen = (_config.CustomHeightMm <= 0);
            double tplH = (_config.CustomHeightMm >= 10 && _config.CustomHeightMm <= 1000) ? _config.CustomHeightMm : 105;
            if (_numTplW != null) _numTplW.Value = (decimal)tplW;
            if (_chkTplRoll != null) _chkTplRoll.Checked = autoLen;
            if (_numTplH != null) { _numTplH.Value = (decimal)tplH; _numTplH.Enabled = !autoLen; }
            if (_chkTplCut != null) _chkTplCut.Checked = _config.AutoCutAfterPrint;
            if (_chkTplEscPos != null) _chkTplEscPos.Checked = _config.UseEscPosRaster;
            int feedVal = Math.Max(0, Math.Min(8, _config.FeedLinesAfterPrint));
            if (_numTplFeedLines != null) _numTplFeedLines.Value = feedVal;
            int thrVal = Math.Max(100, Math.Min(220, _config.DefaultThreshold > 0 ? _config.DefaultThreshold : 155));
            if (_numTplThreshold != null) _numTplThreshold.Value = thrVal;

            _config.EnableWatchFolder = false;
            if (_chkAutoUpdate != null) _chkAutoUpdate.Checked = _config.AutoCheckUpdate;
            if (_chkSaveToServer != null) _chkSaveToServer.Checked = _config.SyncPaperSaveToServer;
            if (_chkApplyLaptopPrinter != null) _chkApplyLaptopPrinter.Checked = _config.SyncPaperApplyLaptopPrinter;
            if (_chkSaveToClient != null) _chkSaveToClient.Checked = _config.SyncPaperSaveToClient;
            if (_chkApplyPcPrinter != null) _chkApplyPcPrinter.Checked = _config.SyncPaperApplyPcPrinter;
            RefreshPaperProfileUi();
            RefreshPcDriverList();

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
                    "• Hãy cài đúng driver '" + (string.IsNullOrEmpty(_lastLaptopDriver) ? "XP-80C" : _lastLaptopDriver) + "' trên PC rồi chọn lại ở đây.\r\n\r\n" +
                    "Bạn có chắc chắn vẫn muốn tạo với 'Generic / Text Only' không?",
                    "Cảnh báo driver Generic / Text Only",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }
            string msg;
            SystemSetup.InstallRawTcp9100PrinterOnPc(
                host, _config.RawTcpPort, _txtPcNewPrinter.Text.Trim(), driver,
                _lastLaptopPaperName, _lastLaptopPaperW, _lastLaptopPaperH, out msg);
            SetFooter(msg);
        }

        private void RefreshPaperProfileUi()
        {
            if (_cboPaperProfile == null) return;
            _updatingProfileUi = true;
            try
            {
                if (_config.PaperProfiles == null) _config.PaperProfiles = new List<PaperProfileDto>();
                _cboPaperProfile.Items.Clear();
                int selIdx = -1;
                for (int i = 0; i < _config.PaperProfiles.Count; i++)
                {
                    PaperProfileDto p = _config.PaperProfiles[i];
                    _cboPaperProfile.Items.Add(p);
                    if (string.Equals(p.Name, _config.ActivePaperProfileName, StringComparison.OrdinalIgnoreCase))
                        selIdx = i;
                }
                if (selIdx >= 0) _cboPaperProfile.SelectedIndex = selIdx;
                else if (_cboPaperProfile.Items.Count > 0) _cboPaperProfile.SelectedIndex = 0;

                if (_cboPaperProfile.SelectedItem is PaperProfileDto)
                {
                    PaperProfileDto cur = (PaperProfileDto)_cboPaperProfile.SelectedItem;
                    _txtProfileName.Text = string.IsNullOrEmpty(cur.Name) ? "custom" : cur.Name;
                    _numProfileW.Value = (decimal)Math.Max(10, Math.Min(80, cur.WidthMm > 0 ? cur.WidthMm : 72));
                    _chkProfileRoll.Checked = false;
                    _numProfileH.Value = (decimal)Math.Max(10, Math.Min(1000, cur.HeightMm > 0 ? cur.HeightMm : 105));
                    _numProfileH.Enabled = true;
                }
            }
            finally
            {
                _updatingProfileUi = false;
            }
        }

        private void OnPaperProfileSelectionChanged(object sender, EventArgs e)
        {
            if (_updatingProfileUi) return;
            PaperProfileDto cur = _cboPaperProfile.SelectedItem as PaperProfileDto;
            if (cur == null) return;
            _txtProfileName.Text = cur.Name;
            _numProfileW.Value = (decimal)Math.Max(20, Math.Min(350, cur.WidthMm));
            _chkProfileRoll.Checked = cur.IsContinuousRoll;
            _numProfileH.Value = (decimal)Math.Max(0, Math.Min(600, cur.HeightMm));
            _numProfileH.Enabled = !cur.IsContinuousRoll;
        }

        private void OnSaveAndSyncPaperProfileClick(object sender, EventArgs e)
        {
            string name = (_txtProfileName.Text ?? "").Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Hãy nhập tên khổ in (ví dụ: 74 x 105 mm (A7)).", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            PaperProfileDto prof = new PaperProfileDto();
            prof.Name = name;
            prof.WidthMm = (double)_numProfileW.Value;
            prof.IsContinuousRoll = _chkProfileRoll.Checked;
            prof.HeightMm = prof.IsContinuousRoll ? 0 : (double)_numProfileH.Value;
            prof.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            prof.SavedBy = Environment.MachineName;

            bool saveServer = _chkSaveToServer.Checked;
            bool applyLaptop = _chkApplyLaptopPrinter.Checked;
            bool saveClient = _chkSaveToClient.Checked;
            bool applyPc = _chkApplyPcPrinter.Checked;

            _config.SyncPaperSaveToServer = saveServer;
            _config.SyncPaperApplyLaptopPrinter = applyLaptop;
            _config.SyncPaperSaveToClient = saveClient;
            _config.SyncPaperApplyPcPrinter = applyPc;

            if (!saveServer && !applyLaptop && !saveClient && !applyPc)
            {
                MessageBox.Show("Hãy chọn ít nhất 1 nơi để lưu hoặc áp dụng khổ in.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<string> notes = new List<string>();
            bool isServer = (_config.Mode == (int)AppMode.Server);

            // Apply on local app print preset immediately if saving on current role
            if ((isServer && saveServer) || (!isServer && saveClient))
            {
                UpsertLocalPaperProfile(prof, true);
                ApplyProfileToTab0Controls(prof);
                notes.Add(isServer ? "Đã lưu trên Laptop" : "Đã lưu trên PC");
            }

            _store.SaveConfig(_config);

            if (isServer && applyLaptop && !prof.IsContinuousRoll)
            {
                string laptopPrinter = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
                if (!string.IsNullOrEmpty(laptopPrinter))
                {
                    string winMsg;
                    SystemSetup.SyncPcPrinterPaperSize(laptopPrinter, prof.Name, prof.WidthMm, prof.HeightMm, out winMsg);
                    notes.Add("Đã áp dụng máy in Laptop (" + laptopPrinter + ")");
                }
            }

            if (!isServer && (saveServer || applyLaptop))
            {
                try
                {
                    string apiMsg;
                    PaperProfilesPayload pl = _client.SavePaperProfile(prof, true, applyLaptop, out apiMsg);
                    notes.Add("Đã đồng bộ lên Máy chủ (Laptop)");
                    if (saveClient && pl != null && pl.Profiles != null)
                    {
                        _config.PaperProfiles = pl.Profiles;
                        _config.ActivePaperProfileName = pl.ActiveProfileName;
                        _store.SaveConfig(_config);
                    }
                }
                catch (Exception ex)
                {
                    notes.Add("Lỗi đồng bộ Laptop: " + ex.Message);
                }
            }

            if (!isServer && applyPc && !prof.IsContinuousRoll)
            {
                string pcPrinter = _txtPcNewPrinter.Text.Trim();
                if (!string.IsNullOrEmpty(pcPrinter))
                {
                    string winMsg;
                    SystemSetup.SyncPcPrinterPaperSize(pcPrinter, prof.Name, prof.WidthMm, prof.HeightMm, out winMsg);
                    notes.Add("Đã áp dụng máy in PC (" + pcPrinter + ")");
                }
            }

            RefreshPaperProfileUi();
            string summary = string.Join(" • ", notes.ToArray());
            _lblProfileStatus.Text = summary;
            _lblProfileStatus.ForeColor = summary.Contains("Lỗi") ? DangerRed : SuccessGreen;
            SetFooter(summary);
            RefreshAllAsync();
        }

        private void UpsertLocalPaperProfile(PaperProfileDto prof, bool setActive)
        {
            if (_config.PaperProfiles == null) _config.PaperProfiles = new List<PaperProfileDto>();
            int idx = -1;
            for (int i = 0; i < _config.PaperProfiles.Count; i++)
            {
                if (string.Equals(_config.PaperProfiles[i].Name, prof.Name, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            if (idx >= 0) _config.PaperProfiles[idx] = prof;
            else _config.PaperProfiles.Add(prof);

            if (setActive)
            {
                _config.ActivePaperProfileName = prof.Name;
                _config.LastPaperPresetId = "custom";
                _config.CustomWidthMm = prof.WidthMm;
                _config.CustomHeightMm = prof.IsContinuousRoll ? 0 : prof.HeightMm;
            }
        }

        private void ApplyProfileToTab0Controls(PaperProfileDto prof)
        {
            if (prof == null) return;
            if (_numTplW != null) _numTplW.Value = (decimal)Math.Max(10, Math.Min(80, prof.WidthMm > 0 ? prof.WidthMm : 72));
            if (_numTplH != null) _numTplH.Value = (decimal)Math.Max(0, Math.Min(1000, prof.IsContinuousRoll ? 0 : prof.HeightMm));
            if (_chkTplRoll != null) _chkTplRoll.Checked = prof.IsContinuousRoll;
        }

        private void OnPullProfilesFromServerClick(object sender, EventArgs e)
        {
            if (_config.Mode == (int)AppMode.Server)
            {
                RefreshPaperProfileUi();
                _lblProfileStatus.Text = "Bạn đang ở trên Máy chủ — đã tải lại danh sách khổ cục bộ.";
                _lblProfileStatus.ForeColor = PrimaryBlue;
                return;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    PaperProfilesPayload pl = _client.GetPaperProfiles();
                    SafeBeginInvoke(new Action(delegate
                    {
                        if (pl != null && pl.Profiles != null && pl.Profiles.Count > 0)
                        {
                            _config.PaperProfiles = pl.Profiles;
                            _config.ActivePaperProfileName = pl.ActiveProfileName;
                            _store.SaveConfig(_config);
                            RefreshPaperProfileUi();
                            _lblProfileStatus.Text = "Đã lấy " + pl.Profiles.Count + " khổ in từ Máy chủ (Laptop).";
                            _lblProfileStatus.ForeColor = SuccessGreen;
                            if (_cboPaperProfile.SelectedItem is PaperProfileDto)
                                ApplyProfileToTab0Controls((PaperProfileDto)_cboPaperProfile.SelectedItem);
                        }
                        else
                        {
                            _lblProfileStatus.Text = "Máy chủ chưa có khổ in tùy chỉnh nào.";
                            _lblProfileStatus.ForeColor = WarnAmber;
                        }
                    }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        _lblProfileStatus.Text = "Lỗi lấy từ Máy chủ: " + ex.Message;
                        _lblProfileStatus.ForeColor = DangerRed;
                    }));
                }
            });
        }

        private void OnDeletePaperProfileClick(object sender, EventArgs e)
        {
            string name = (_txtProfileName.Text ?? "").Trim();
            if (string.IsNullOrEmpty(name)) return;
            if (MessageBox.Show("Xóa khổ in '" + name + "' khỏi các nơi đang tích chọn?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            bool isServer = (_config.Mode == (int)AppMode.Server);
            if ((isServer && _chkSaveToServer.Checked) || (!isServer && _chkSaveToClient.Checked))
            {
                if (_config.PaperProfiles != null)
                {
                    for (int i = _config.PaperProfiles.Count - 1; i >= 0; i--)
                        if (string.Equals(_config.PaperProfiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
                            _config.PaperProfiles.RemoveAt(i);
                    if (string.Equals(_config.ActivePaperProfileName, name, StringComparison.OrdinalIgnoreCase))
                        _config.ActivePaperProfileName = _config.PaperProfiles.Count > 0 ? _config.PaperProfiles[0].Name : "";
                    _store.SaveConfig(_config);
                }
            }
            if (!isServer && _chkSaveToServer.Checked)
            {
                try { string msg; _client.DeletePaperProfile(name, out msg); } catch { }
            }
            RefreshPaperProfileUi();
            _lblProfileStatus.Text = "Đã xóa khổ in '" + name + "'.";
            _lblProfileStatus.ForeColor = TextMuted;
        }

        private void OnSyncPaperSizeClick(object sender, EventArgs e)
        {
            string pName = _txtPcNewPrinter.Text.Trim();
            if (string.IsNullOrEmpty(pName)) pName = "MayInNhiet_LAN";
            string msg;
            SystemSetup.SyncPcPrinterPaperSize(pName, _lastLaptopPaperName, _lastLaptopPaperW, _lastLaptopPaperH, out msg);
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
            if (_numCustomW == null || _chkRoll == null || _numCustomH == null || _picPreview == null) return;
            double pw = (double)_numCustomW.Value;
            bool isRoll = _chkRoll.Checked;
            double ph = isRoll ? 0 : (double)_numCustomH.Value;

            if (_lblPaperDim != null)
            {
                if (isRoll || ph <= 0)
                    _lblPaperDim.Text = string.Format("Khổ giấy: {0:0.#} mm (cuộn liên tục) • {1:0.0} in", pw, pw / 25.4);
                else
                    _lblPaperDim.Text = string.Format("Khổ giấy: {0:0.#} × {1:0.#} mm  ({2:0.0} × {3:0.0} in)", pw, ph, pw / 25.4, ph / 25.4);
            }

            if (_previewRawPages.Count == 0)
            {
                _btnPrevPage.Enabled = false;
                _btnNextPage.Enabled = false;
                if (_trkPreviewPage != null) _trkPreviewPage.Enabled = false;
                if (_lblPreviewInfo != null) _lblPreviewInfo.Text = "Trang 0 / 0";
                UpdatePrintSummaryText();
                return;
            }
            if (_previewPageIdx >= _previewRawPages.Count) _previewPageIdx = 0;

            Bitmap raw = _previewRawPages[_previewPageIdx];
            PrintOptions opts = CollectPrintOptions(false);
            int rot = opts.RotateDegrees;
            if (opts.AutoRotate && ((raw.Width > raw.Height) != (opts.Landscape || (!isRoll && pw > ph))))
                rot = (rot + 90) % 360;

            using (Bitmap processed = PdfAndImageRenderer.ApplyRotateAndThermalFilter(
                raw, rot, opts.Grayscale, opts.ConvertToMono, opts.UseDithering, opts.Threshold))
            {
                // Render realistic Foxit-style white paper sheet on gray backdrop!
                double paperH = (isRoll || ph <= 0) ? (pw * processed.Height / Math.Max(1.0, processed.Width) + Math.Max(4, opts.MarginMm * 2)) : ph;
                int canvasW = Math.Max(220, _picPreview.ClientSize.Width - 6);
                int canvasH = Math.Max(220, _picPreview.ClientSize.Height - 6);
                double pScale = Math.Min((canvasW - 24.0) / Math.Max(10.0, pw), (canvasH - 24.0) / Math.Max(10.0, paperH));
                int sheetW = Math.Max(40, (int)Math.Round(pw * pScale));
                int sheetH = Math.Max(40, (int)Math.Round(paperH * pScale));

                Bitmap canvas = new Bitmap(canvasW, canvasH, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    g.Clear(Color.FromArgb(226, 232, 240));
                    int sx = (canvasW - sheetW) / 2;
                    int sy = (canvasH - sheetH) / 2;

                    // Subtle drop shadow
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(60, 15, 23, 42)))
                        g.FillRectangle(shadow, sx + 3, sy + 3, sheetW, sheetH);

                    // White paper sheet
                    g.FillRectangle(Brushes.White, sx, sy, sheetW, sheetH);
                    g.DrawRectangle(Pens.Gray, sx, sy, sheetW - 1, sheetH - 1);

                    // Printable area inside margins
                    float mPx = (float)(Math.Max(0, opts.MarginMm) * pScale);
                    float usableW = Math.Max(10, sheetW - mPx * 2);
                    float usableH = Math.Max(10, sheetH - mPx * 2);

                    float docDrawW, docDrawH;
                    float fitFactor = Math.Min(usableW / Math.Max(1, processed.Width), usableH / Math.Max(1, processed.Height));
                    if (opts.ScaleMode == "custom")
                    {
                        float f = fitFactor * (opts.CustomScalePercent / 100f);
                        docDrawW = processed.Width * f;
                        docDrawH = processed.Height * f;
                    }
                    else if (opts.ScaleMode == "none")
                    {
                        float dpiRef = opts.Dpi >= 150 ? opts.Dpi : 203f;
                        float nativeMmW = processed.Width / dpiRef * 25.4f;
                        float nativeMmH = processed.Height / dpiRef * 25.4f;
                        docDrawW = (float)(nativeMmW * pScale);
                        docDrawH = (float)(nativeMmH * pScale);
                    }
                    else if (opts.ScaleMode == "reduce")
                    {
                        float dpiRef = opts.Dpi >= 150 ? opts.Dpi : 203f;
                        float nativeFactor = (float)((25.4 / dpiRef) * pScale);
                        float f = Math.Min(fitFactor, nativeFactor);
                        docDrawW = processed.Width * f;
                        docDrawH = processed.Height * f;
                    }
                    else
                    {
                        docDrawW = processed.Width * fitFactor;
                        docDrawH = processed.Height * fitFactor;
                    }

                    float dx = sx + mPx;
                    float dy = sy + mPx;
                    if (opts.AutoCenter)
                    {
                        dx = sx + mPx + (usableW - docDrawW) / 2f;
                        if (!isRoll) dy = sy + mPx + (usableH - docDrawH) / 2f;
                    }

                    g.SetClip(new Rectangle(sx, sy, sheetW, sheetH));
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    g.DrawImage(processed, dx, dy, docDrawW, docDrawH);
                    g.ResetClip();

                    if (_lblZoomInfo != null) _lblZoomInfo.Text = string.Format("Zoom xem trước: {0:0}%  •  Tỷ lệ in: {1}", pScale * 100.0 / 3.78, opts.ScaleMode.ToUpperInvariant());
                    if (_lblDocDim != null)
                    {
                        double dmW = processed.Width / 203.0 * 25.4;
                        double dmH = processed.Height / 203.0 * 25.4;
                        _lblDocDim.Text = string.Format("Tài liệu: {0} × {1} px  (tỷ lệ {2:0.00})", processed.Width, processed.Height, (double)processed.Width / Math.Max(1, processed.Height));
                    }
                }

                Image old = _picPreview.Image;
                _picPreview.Image = canvas;
                if (old != null) old.Dispose();
            }

            _lblPreviewInfo.Text = string.Format("Trang {0} / {1}", _previewPageIdx + 1, _previewRawPages.Count);
            _btnPrevPage.Enabled = _previewPageIdx > 0;
            _btnNextPage.Enabled = _previewPageIdx < _previewRawPages.Count - 1;
            if (_trkPreviewPage != null)
            {
                _updatingPreviewSlider = true;
                _trkPreviewPage.Minimum = 0;
                _trkPreviewPage.Maximum = Math.Max(0, _previewRawPages.Count - 1);
                _trkPreviewPage.Value = Math.Min(_trkPreviewPage.Maximum, Math.Max(0, _previewPageIdx));
                _trkPreviewPage.Enabled = _previewRawPages.Count > 1;
                _updatingPreviewSlider = false;
            }
            UpdatePrintSummaryText();
        }

        private void UpdatePrintSummaryText()
        {
            if (_lblPrintSummary == null) return;
            if (_previewRawPages.Count == 0 && _selectedFileBytes == null)
            {
                _lblPrintSummary.Text = "Sẵn sàng chọn tệp để in.";
                _lblPrintSummary.ForeColor = TextMuted;
                return;
            }
            int total = Math.Max(1, _previewRawPages.Count);
            PrintOptions opts = CollectPrintOptions(false);
            List<int> sel = PrintEngine.ResolvePageIndices(total, opts);
            int copies = (int)_numCopies.Value;
            _lblPrintSummary.Text = string.Format("Sẽ in: {0} trang × {1} bản = {2} tờ  •  Khổ {3:0.#}{4}",
                sel.Count, copies, sel.Count * copies, opts.PaperWidthMm,
                opts.IsContinuousRoll ? " mm (cuộn)" : string.Format("×{0:0.#} mm", opts.PaperHeightMm));
            _lblPrintSummary.ForeColor = TextDark;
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

        private void InitDefaultTemplateVars()
        {
            _templateVarValues["carrier"] = "SPX Express";
            _templateVarValues["route_code"] = "HCB-51-79-HM16-N";
            _templateVarValues["date"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            _templateVarValues["order_id"] = "SPXVN051234567890";
            _templateVarValues["shop_name"] = "HADO STORE";
            _templateVarValues["shop_phone"] = "0901 234 567";
            _templateVarValues["customer"] = "Nguyễn Văn A";
            _templateVarValues["phone"] = "0987 654 321";
            _templateVarValues["address"] = "123 Lê Lợi, Quận 1, TP.HCM";
            _templateVarValues["items"] = "1x Áo thun cotton (L), 1x Mũ lưỡi trai";
            _templateVarValues["qty"] = "2";
            _templateVarValues["discount"] = "0đ";
            _templateVarValues["cashier"] = "Admin";
            _templateVarValues["cod"] = "245.000đ";
            _templateVarValues["total"] = "75.000đ";
            _templateVarValues["table"] = "05";
            _templateVarValues["product_name"] = "Cà phê sữa đá";
            _templateVarValues["price"] = "25.000đ";
            _templateVarValues["sku"] = "CF-001";
            _templateVarValues["note"] = "Cho kiểm hàng — Cảm ơn quý khách!";
        }

        private void LoadTemplatesIntoUi()
        {
            if (_cboTemplate == null) return;
            _updatingTemplateUi = true;
            try
            {
                _templates = HtmlTemplateEngine.ListTemplates(_store);
                _cboTemplate.Items.Clear();
                foreach (HtmlTemplateItem t in _templates) _cboTemplate.Items.Add(t);
                if (_cboTemplate.Items.Count > 0) _cboTemplate.SelectedIndex = 0;
            }
            finally { _updatingTemplateUi = false; }
            OnTemplateSelected(this, EventArgs.Empty);
        }

        private void OnTemplateSelected(object sender, EventArgs e)
        {
            HtmlTemplateItem item = _cboTemplate != null ? (_cboTemplate.SelectedItem as HtmlTemplateItem) : null;
            if (item == null) return;
            _updatingTemplateUi = true;
            try
            {
                _txtHtmlEditor.Text = File.ReadAllText(item.FullPath, System.Text.Encoding.UTF8);
                RefreshTemplateVarsGrid(_txtHtmlEditor.Text);
            }
            catch { }
            finally { _updatingTemplateUi = false; }
            UpdateTextPreview();
        }

        private static string FriendlyVarLabel(string key)
        {
            switch ((key ?? "").ToLowerInvariant())
            {
                case "carrier": return "Đơn vị vận chuyển";
                case "route_code": return "Mã tuyến / phân loại";
                case "order_id": return "Mã vận đơn / đơn hàng";
                case "date": return "Ngày giờ";
                case "shop_name": return "Tên cửa hàng";
                case "shop_phone": return "SĐT người gửi";
                case "customer": return "Tên khách hàng";
                case "phone": return "SĐT người nhận";
                case "address": return "Địa chỉ";
                case "items": return "Sản phẩm / Món";
                case "qty": return "Số lượng";
                case "discount": return "Giảm giá";
                case "cashier": return "Thu ngân";
                case "cod": return "Thu hộ (COD)";
                case "total": return "Tổng cộng";
                case "note": return "Ghi chú";
                case "table": return "Số bàn";
                case "product_name": return "Tên sản phẩm";
                case "price": return "Giá bán";
                case "sku": return "Mã SKU";
                default: return key;
            }
        }

        private void RefreshTemplateVarsGrid(string html)
        {
            if (_dgvTemplateVars == null) return;
            bool prev = _updatingTemplateUi;
            _updatingTemplateUi = true;
            try
            {
                List<string> vars = HtmlTemplateEngine.ExtractVariables(html);
                _dgvTemplateVars.Rows.Clear();
                foreach (string k in vars)
                {
                    string val = "";
                    _templateVarValues.TryGetValue(k, out val);
                    int rIdx = _dgvTemplateVars.Rows.Add(FriendlyVarLabel(k), val ?? "");
                    _dgvTemplateVars.Rows[rIdx].Cells[0].Tag = k;
                }
            }
            finally { _updatingTemplateUi = prev; }
        }

        private void LayoutTemplatePaperPreview()
        {
            if (_pnlTplPaperHost == null || _pnlTplPaperFrame == null) return;
            double wMm = _numTplW != null ? (double)_numTplW.Value : 72;
            bool isAuto = (_chkTplRoll != null && _chkTplRoll.Checked);
            double hMm = (!isAuto && _numTplH != null) ? (double)_numTplH.Value : 0;
            if (wMm < 10) wMm = 72;

            int availW = Math.Max(220, _pnlTplPaperHost.ClientSize.Width - 36);
            int natW = (int)Math.Round(wMm / 25.4 * 96.0);
            int frameW = Math.Min(availW, Math.Max(272, natW));

            double effH = hMm;
            if (isAuto || hMm <= 0)
            {
                // Measure live rendered content height from WebBrowser so preview matches exact auto-cut paper length
                int docH = 0;
                try
                {
                    if (_wbTemplatePreview != null && _wbTemplatePreview.Document != null && _wbTemplatePreview.Document.Body != null)
                        docH = _wbTemplatePreview.Document.Body.ScrollRectangle.Height;
                }
                catch { }
                effH = docH > 40 ? Math.Round(docH / Math.Max(1.0, frameW) * wMm, 1) : (wMm * 1.45);
                if (effH < 25) effH = 25;
            }

            int frameH = (int)Math.Round(frameW * (effH / wMm));
            _pnlTplPaperFrame.Size = new Size(frameW + 2, frameH + 2);
            int lx = Math.Max(12, (_pnlTplPaperHost.ClientSize.Width - _pnlTplPaperFrame.Width) / 2);
            int ly = Math.Max(12, (_pnlTplPaperHost.ClientSize.Height - _pnlTplPaperFrame.Height) / 2);
            _pnlTplPaperFrame.Location = new Point(lx, ly);

            if (_lblTplPrevTitle != null)
            {
                _lblTplPrevTitle.Text = isAuto
                    ? string.Format("3. Preview — {0:0.#} mm × Tự cắt (~{1:0.#} mm)", wMm, effH)
                    : string.Format("3. Preview — {0:0.#} × {1:0.#} mm", wMm, hMm);
            }
        }

        private void OnNewTemplateClick(object sender, EventArgs e)
        {
            string dir = HtmlTemplateEngine.GetTemplatesDir(_store);
            string fname = "mau-moi-" + DateTime.Now.ToString("HHmmss") + ".html";
            string path = Path.Combine(dir, fname);
            string starter = "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n@page { size: 74mm 105mm; margin: 0; }\r\nbody { margin: 0; padding: 3mm; font-family: 'Segoe UI', Arial, sans-serif; color: #000; }\r\nh2 { text-align: center; margin: 0 0 2mm; }\r\n</style></head><body>\r\n<h2>{{shop_name}}</h2>\r\n<p>Khách: <b>{{customer}}</b></p>\r\n<p>{{note}}</p>\r\n</body></html>";
            File.WriteAllText(path, starter, System.Text.Encoding.UTF8);
            LoadTemplatesIntoUi();
            for (int i = 0; i < _templates.Count; i++)
            {
                if (_templates[i].FileName == fname) { _cboTemplate.SelectedIndex = i; break; }
            }
            if (_lblTplStatus != null) _lblTplStatus.Text = "Đã tạo mẫu mới: " + fname;
        }

        private void OnSaveTemplateClick(object sender, EventArgs e)
        {
            HtmlTemplateItem item = _cboTemplate.SelectedItem as HtmlTemplateItem;
            if (item == null) return;
            try
            {
                File.WriteAllText(item.FullPath, _txtHtmlEditor.Text, System.Text.Encoding.UTF8);
                RefreshTemplateVarsGrid(_txtHtmlEditor.Text);
                UpdateTextPreview();
                if (_lblTplStatus != null) { _lblTplStatus.Text = "Đã lưu mẫu: " + item.FileName; _lblTplStatus.ForeColor = SuccessGreen; }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không lưu được mẫu: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnDeleteTemplateClick(object sender, EventArgs e)
        {
            HtmlTemplateItem item = _cboTemplate.SelectedItem as HtmlTemplateItem;
            if (item == null) return;
            if (MessageBox.Show("Xóa mẫu HTML '" + item.DisplayName + "'?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { File.Delete(item.FullPath); } catch { }
            LoadTemplatesIntoUi();
        }

        private void ScheduleTextPreview()
        {
            if (_textPreviewTimer == null) return;
            _textPreviewTimer.Stop();
            _textPreviewTimer.Start();
        }

        private void UpdateTextPreview()
        {
            if (_wbTemplatePreview == null || _txtHtmlEditor == null) return;
            try
            {
                string raw = _txtHtmlEditor.Text;
                RefreshTemplateVarsGrid(raw);
                string merged = HtmlTemplateEngine.ApplyVariables(raw, _templateVarValues);
                double w = _numTplW != null ? (double)_numTplW.Value : 72;
                double h = _numTplH != null ? (double)_numTplH.Value : 105;
                bool roll = _chkTplRoll != null && _chkTplRoll.Checked;
                LayoutTemplatePaperPreview();
                _wbTemplatePreview.DocumentText = HtmlTemplateEngine.WrapPreviewHtml(merged, w, h, roll, true);
            }
            catch { }
        }

        private PrintOptions CollectPrintOptions(bool forText)
        {
            PrintOptions o = new PrintOptions();
            o.PrinterName = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : _config.SelectedPrinter;
            if (forText && _numTplW != null)
            {
                o.PaperWidthMm = (double)_numTplW.Value;
                o.IsContinuousRoll = _chkTplRoll.Checked;
                o.PaperHeightMm = o.IsContinuousRoll ? 0 : (double)_numTplH.Value;
                o.Copies = (int)_numTplCopies.Value;
                o.AutoCut = _chkTplCut.Checked;
                o.UseEscPosRaster = (_chkTplEscPos != null) && _chkTplEscPos.Checked;
                o.Threshold = (_numTplThreshold != null) ? (int)_numTplThreshold.Value : 155;
                o.FeedLinesAfterPrint = (_numTplFeedLines != null) ? (int)_numTplFeedLines.Value : _config.FeedLinesAfterPrint;
                o.FitToPage = true;
                o.ScaleMode = "fit";
                o.AutoCenter = true;
                o.MarginMm = 1;
                o.Dpi = _config.DefaultDpi >= 150 ? _config.DefaultDpi : 203;
                return o;
            }

            o.PaperWidthMm = (double)_numCustomW.Value;
            o.IsContinuousRoll = _chkRoll.Checked;
            o.PaperHeightMm = o.IsContinuousRoll ? 0 : (double)_numCustomH.Value;
            o.Copies = (int)_numCopies.Value;
            o.Collate = (_chkCollate != null) ? _chkCollate.Checked : true;
            o.Grayscale = (_chkGrayscale != null) && _chkGrayscale.Checked;
            o.OrientationMode = (_cboOrientation != null && _cboOrientation.SelectedIndex == 2) ? "landscape" :
                                ((_cboOrientation != null && _cboOrientation.SelectedIndex == 1) ? "portrait" : "auto");
            o.Landscape = (o.OrientationMode == "landscape");
            o.RotateDegrees = _cboRotate.SelectedIndex * 90;

            if (_radScaleCustom != null && _radScaleCustom.Checked) o.ScaleMode = "custom";
            else if (_radScaleNone != null && _radScaleNone.Checked) o.ScaleMode = "none";
            else if (_radScaleReduce != null && _radScaleReduce.Checked) o.ScaleMode = "reduce";
            else o.ScaleMode = "fit";
            o.FitToPage = (o.ScaleMode == "fit");
            o.CustomScalePercent = (_numScalePct != null) ? (int)_numScalePct.Value : 100;
            o.AutoCenter = (_chkAutoCenter == null) || _chkAutoCenter.Checked;
            o.AutoRotate = (_chkAutoRotate != null) && _chkAutoRotate.Checked;
            o.ChoosePaperByPdfSize = (_chkPaperByPdf != null) && _chkPaperByPdf.Checked;

            o.MarginMm = (int)_numMargin.Value;
            o.Dpi = _config.DefaultDpi >= 150 ? _config.DefaultDpi : 203;
            o.ConvertToMono = _chkMono.Checked;
            o.UseDithering = _chkDither.Checked;
            o.Threshold = _trkThreshold.Value;

            if (_radRangeCurrent != null && _radRangeCurrent.Checked)
                o.PageRangeSpec = (_previewPageIdx + 1).ToString();
            else if (_radRangeCustom != null && _radRangeCustom.Checked)
                o.PageRangeSpec = (_txtPageRangeSpec.Text ?? "").Trim();
            else
                o.PageRangeSpec = "";

            if (_cboSubset != null && _cboSubset.SelectedIndex == 1) o.PageSubset = "odd";
            else if (_cboSubset != null && _cboSubset.SelectedIndex == 2) o.PageSubset = "even";
            else o.PageSubset = "all";
            o.ReversePages = (_chkReversePages != null) && _chkReversePages.Checked;

            o.AutoCut = _chkAutoCut.Checked;
            o.UseEscPosRaster = (_chkEscPosRaster != null) ? _chkEscPosRaster.Checked : _config.UseEscPosRaster;
            o.FeedLinesAfterPrint = (_numFeedLines != null) ? (int)_numFeedLines.Value : _config.FeedLinesAfterPrint;
            return o;
        }

        private void PersistPrintDefaults()
        {
            if (_numTplW != null) _config.CustomWidthMm = (double)_numTplW.Value;
            if (_numTplH != null) _config.CustomHeightMm = (double)_numTplH.Value;
            if (_chkTplCut != null) _config.AutoCutAfterPrint = _chkTplCut.Checked;
            if (_chkTplEscPos != null) _config.UseEscPosRaster = _chkTplEscPos.Checked;
            if (_numTplFeedLines != null) _config.FeedLinesAfterPrint = (int)_numTplFeedLines.Value;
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

        private void OnPrintTemplateClick(object sender, EventArgs e)
        {
            string rawHtml = _txtHtmlEditor != null ? _txtHtmlEditor.Text : "";
            if (string.IsNullOrEmpty(rawHtml.Trim()))
            {
                MessageBox.Show("Nội dung HTML template đang trống.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string mergedHtml = HtmlTemplateEngine.ApplyVariables(rawHtml, _templateVarValues);
            double w = (double)_numTplW.Value;
            double h = (double)_numTplH.Value;
            bool roll = _chkTplRoll.Checked;
            PrintOptions opts = CollectPrintOptions(true);
            HtmlTemplateItem tpl = _cboTemplate.SelectedItem as HtmlTemplateItem;
            string docName = tpl != null ? tpl.DisplayName : "HTML Template";

            _btnPrintTemplate.Enabled = false;
            _lblTplStatus.Text = "Đang render HTML sang bản in sắc nét...";
            _lblTplStatus.ForeColor = PrimaryBlue;

            // Capture WebBrowser fallback PNG on UI thread before going async
            byte[] fallbackPng = null;
            try { fallbackPng = HtmlTemplateEngine.CaptureWebBrowserPng(_wbTemplatePreview, w); } catch { }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string renderErr;
                    byte[] pdfBytes = HtmlTemplateEngine.RenderHtmlToPdfViaBrowser(mergedHtml, w, h, roll, out renderErr);
                    byte[] sendBytes;
                    string ext;
                    string note;
                    if (pdfBytes != null && pdfBytes.Length > 0)
                    {
                        sendBytes = pdfBytes;
                        ext = ".pdf";
                        note = "Render PDF bằng Edge/Chrome headless.";
                    }
                    else if (fallbackPng != null && fallbackPng.Length > 0)
                    {
                        sendBytes = fallbackPng;
                        ext = ".png";
                        note = "Cảnh báo: dùng ảnh dự phòng 96 DPI (" + renderErr + ").";
                    }
                    else
                    {
                        throw new Exception("Không render được template HTML: " + renderErr);
                    }

                    string msg;
                    if (_config.Mode == (int)AppMode.Server)
                    {
                        _engine.EnqueueFileJob(docName + ext, ext, sendBytes, opts, "HTML Template", Environment.MachineName);
                        msg = "Đã gửi '" + docName + "' vào hàng đợi. " + note;
                    }
                    else
                    {
                        _client.PrintFile(docName + ext, ext, sendBytes, opts, out msg);
                        msg = msg + " " + note;
                    }

                    SafeBeginInvoke(new Action(delegate
                    {
                        _btnPrintTemplate.Enabled = true;
                        _lblTplStatus.Text = msg;
                        _lblTplStatus.ForeColor = SuccessGreen;
                        SetFooter(msg);
                        RefreshAllAsync();
                    }));
                }
                catch (Exception ex)
                {
                    SafeBeginInvoke(new Action(delegate
                    {
                        _btnPrintTemplate.Enabled = true;
                        _lblTplStatus.Text = "Lỗi in template: " + ex.Message;
                        _lblTplStatus.ForeColor = DangerRed;
                        MessageBox.Show("Không in được template HTML: " + ex.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                _lastLaptopPaperName = selInfo.DefaultPaperName ?? "";
                _lastLaptopPaperW = selInfo.DefaultPaperWidthMm;
                _lastLaptopPaperH = selInfo.DefaultPaperHeightMm;
                string paperInfo = "";
                if (!string.IsNullOrEmpty(_lastLaptopPaperName))
                {
                    paperInfo = string.Format("  |  Khổ Laptop: {0} ({1:0.#}×{2:0.#} mm)", _lastLaptopPaperName, _lastLaptopPaperW, _lastLaptopPaperH);
                }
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
                        _lblLaptopDriverInfo.Text = "Driver Laptop: " + drv + " (✓ Đã có trên PC)" + paperInfo;
                        _lblLaptopDriverInfo.ForeColor = SuccessGreen;
                    }
                    else
                    {
                        _lblLaptopDriverInfo.Text = "Driver Laptop: " + drv + " (⚠ PC chưa cài)" + paperInfo;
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
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Color.FromArgb(241, 245, 249);
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            g.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            g.DefaultCellStyle.SelectionForeColor = TextDark;
            g.RowTemplate.Height = 32;
            g.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs ev)
            {
                if (ev.ColumnIndex != 0 || ev.Value == null) return;
                string st = ev.Value.ToString();
                if (st.IndexOf("Hoàn tất", StringComparison.OrdinalIgnoreCase) >= 0 || st.IndexOf("Thành công", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ev.CellStyle.ForeColor = SuccessGreen;
                    ev.CellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                else if (st.IndexOf("Lỗi", StringComparison.OrdinalIgnoreCase) >= 0 || st.IndexOf("Hủy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ev.CellStyle.ForeColor = DangerRed;
                    ev.CellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                else if (st.IndexOf("Đang in", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ev.CellStyle.ForeColor = PrimaryBlue;
                    ev.CellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                else if (st.IndexOf("chờ", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ev.CellStyle.ForeColor = WarnAmber;
                    ev.CellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
            };
            return g;
        }
    }
}
