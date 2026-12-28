using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace HadoPrint
{
    public class PaperFormToolDialog : Form
    {
        private static readonly Color BgCanvas = Color.FromArgb(244, 246, 250);
        private static readonly Color PrimaryBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessGreen = Color.FromArgb(16, 150, 96);
        private static readonly Color DangerRed = Color.FromArgb(220, 38, 38);
        private static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        private ComboBox _cboPrinter;
        private TextBox _txtFormName;
        private NumericUpDown _numW;
        private NumericUpDown _numH;
        private CheckBox _chkUpdateCustomForm;
        private CheckBox _chkSetDefault;
        private Label _lblDriverInfo;
        private Label _lblWidthWarn;
        private CheckBox _chkOnlyUser;
        private TextBox _txtSearch;
        private DataGridView _dgvForms;
        private TextBox _txtCmdPreview;
        private Label _lblStatus;

        private List<WinSpoolHelper.WindowsFormInfo> _allForms = new List<WinSpoolHelper.WindowsFormInfo>();
        private List<WinSpoolHelper.WindowsFormInfo> _filteredForms = new List<WinSpoolHelper.WindowsFormInfo>();
        private List<WinSpoolHelper.DriverPaperInfo> _driverPapers = new List<WinSpoolHelper.DriverPaperInfo>();

        public PaperFormToolDialog(string initialPrinter, string initialName, double initialW, double initialH)
        {
            Text = "Công cụ tạo & quản lý khổ in nhanh (Windows Forms / CMD) - Hado Print";
            Size = new Size(1000, 695);
            MinimumSize = new Size(880, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = BgCanvas;
            Font = new Font("Segoe UI", 9.3f);
            ForeColor = TextDark;

            BuildUi(initialPrinter, initialName, initialW, initialH);
            LoadFormsList();
            UpdateCmdPreview();
        }

        private void BuildUi(string initialPrinter, string initialName, double initialW, double initialH)
        {
            Panel root = new Panel() { Dock = DockStyle.Fill, Padding = new Padding(12) };

            // Top bar: target printer
            Panel top = new Panel() { Dock = DockStyle.Top, Height = 40 };
            Label lp = new Label() { Text = "Máy in đích:", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), AutoSize = true, Location = new Point(2, 9) };
            _cboPrinter = new ComboBox() { Location = new Point(92, 5), Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string p in PrinterSettings.InstalledPrinters) _cboPrinter.Items.Add(p);
            if (!string.IsNullOrEmpty(initialPrinter) && _cboPrinter.Items.Contains(initialPrinter))
                _cboPrinter.SelectedItem = initialPrinter;
            else if (_cboPrinter.Items.Count > 0)
                _cboPrinter.SelectedIndex = 0;
            _cboPrinter.SelectedIndexChanged += delegate { LoadFormsList(); UpdateCmdPreview(); };

            Button btnOpenPrintSrv = MakeBtn("Mở Print Server Properties", Color.FromArgb(226, 232, 240), TextDark);
            btnOpenPrintSrv.Location = new Point(424, 3);
            btnOpenPrintSrv.Click += delegate
            {
                string msg;
                SystemSetup.OpenPrintServerProperties(out msg);
                SetStatus(msg, TextMuted);
            };
            top.Controls.AddRange(new Control[] { lp, _cboPrinter, btnOpenPrintSrv });

            // Bottom: Driver note + CMD script preview + status
            Panel bottom = new Panel() { Dock = DockStyle.Bottom, Height = 174, Padding = new Padding(0, 8, 0, 0) };
            _lblDriverInfo = new Label()
            {
                Text = "Lưu ý driver máy in: đang kiểm tra khổ mà Chrome Ctrl+P nhận...",
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 42,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8.6f),
                ForeColor = Color.FromArgb(146, 64, 14),
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(8, 3, 8, 3)
            };
            Label lCmd = new Label() { Text = "Xem trước kịch bản lệnh CMD sẽ tạo / chạy:", Font = new Font("Segoe UI", 9f, FontStyle.Bold), Dock = DockStyle.Top, Height = 22, Padding = new Padding(0, 3, 0, 0) };
            _txtCmdPreview = new TextBox()
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font("Consolas", 8.6f),
                BackColor = Color.FromArgb(24, 32, 48),
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _lblStatus = new Label() { Text = "Sẵn sàng.", UseMnemonic = false, Dock = DockStyle.Bottom, Height = 20, Font = new Font("Segoe UI", 8.5f), ForeColor = TextMuted };
            bottom.Controls.Add(_txtCmdPreview);
            bottom.Controls.Add(lCmd);
            bottom.Controls.Add(_lblDriverInfo);
            bottom.Controls.Add(_lblStatus);

            // Middle 2-col: Left create form, Right list & delete forms
            TableLayoutPanel grid = new TableLayoutPanel() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 6, 0, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));

            // LEFT CARD: Create Form
            GroupBox grpCreate = new GroupBox()
            {
                Text = "Tạo khổ in nhanh",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.White,
                Padding = new Padding(12),
                Margin = new Padding(0, 0, 8, 0)
            };
            int y = 26;
            grpCreate.Controls.Add(new Label() { Text = "Chọn mẫu kích thước nhanh:", Font = new Font("Segoe UI", 8.8f), ForeColor = TextMuted, AutoSize = true, Location = new Point(12, y) });
            y += 20;

            FlowLayoutPanel quickBtns = new FlowLayoutPanel() { Location = new Point(10, y), Size = new Size(360, 60), BackColor = Color.Transparent };
            AddQuickSize(quickBtns, "72×105", "72 x 105 mm", 72, 105);
            AddQuickSize(quickBtns, "74×105 A7", "74 x 105 mm (A7)", 74, 105);
            AddQuickSize(quickBtns, "76×105", "76 x 105 mm", 76, 105);
            AddQuickSize(quickBtns, "76×130", "76 x 130 mm", 76, 130);
            AddQuickSize(quickBtns, "100×150 A6", "100 x 150 mm (A6)", 100, 150);
            AddQuickSize(quickBtns, "50×30", "50 x 30 mm", 50, 30);
            grpCreate.Controls.Add(quickBtns);
            y += 66;

            grpCreate.Controls.Add(new Label() { Text = "Tên khổ in (Form Name):", Font = new Font("Segoe UI", 9.2f), AutoSize = true, Location = new Point(12, y) });
            y += 21;
            _txtFormName = new TextBox() { Location = new Point(12, y), Width = 340, Font = new Font("Segoe UI", 9.5f), Text = string.IsNullOrEmpty(initialName) ? "72 x 105 mm (A7)" : initialName };
            _txtFormName.TextChanged += delegate { UpdateCmdPreview(); };
            grpCreate.Controls.Add(_txtFormName);
            y += 34;

            Label lw = new Label() { Text = "Rộng (mm):", Font = new Font("Segoe UI", 9.2f), AutoSize = true, Location = new Point(12, y + 4) };
            _numW = new NumericUpDown() { Location = new Point(92, y), Width = 78, Minimum = 10, Maximum = 400, DecimalPlaces = 1, Value = (decimal)Math.Max(10, Math.Min(400, initialW > 0 ? initialW : 72)) };
            _numW.ValueChanged += delegate { UpdateWidthWarning(); UpdateCmdPreview(); };
            Label lh = new Label() { Text = "Dài (mm):", Font = new Font("Segoe UI", 9.2f), AutoSize = true, Location = new Point(186, y + 4) };
            _numH = new NumericUpDown() { Location = new Point(254, y), Width = 78, Minimum = 10, Maximum = 1000, DecimalPlaces = 1, Value = (decimal)Math.Max(10, Math.Min(1000, initialH > 0 ? initialH : 105)) };
            _numH.ValueChanged += delegate { UpdateCmdPreview(); };
            grpCreate.Controls.AddRange(new Control[] { lw, _numW, lh, _numH });
            y += 30;

            _lblWidthWarn = new Label()
            {
                Text = "",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = DangerRed,
                Location = new Point(12, y),
                Size = new Size(348, 28)
            };
            grpCreate.Controls.Add(_lblWidthWarn);
            y += 30;

            _chkUpdateCustomForm = new CheckBox()
            {
                Text = "Cập nhật luôn khổ 'custom' (để Chrome Ctrl+P nhận mm)",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = PrimaryBlue,
                AutoSize = true,
                Checked = true,
                Location = new Point(12, y)
            };
            _chkUpdateCustomForm.CheckedChanged += delegate { UpdateCmdPreview(); };
            grpCreate.Controls.Add(_chkUpdateCustomForm);
            y += 24;

            _chkSetDefault = new CheckBox()
            {
                Text = "Đặt làm khổ mặc định & ghi DEVMODE custom",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Checked = true,
                Location = new Point(12, y)
            };
            _chkSetDefault.CheckedChanged += delegate { UpdateCmdPreview(); };
            grpCreate.Controls.Add(_chkSetDefault);
            y += 30;

            FlowLayoutPanel actionBtns = new FlowLayoutPanel() { Location = new Point(12, y), Size = new Size(356, 120), FlowDirection = FlowDirection.TopDown, WrapContents = false };
            Button btnRunNow = MakeBtn("Tạo khổ in ngay (chạy CMD Admin)", SuccessGreen, Color.White);
            btnRunNow.AutoSize = false;
            btnRunNow.Size = new Size(344, 34);
            btnRunNow.Margin = new Padding(0, 0, 0, 8);
            btnRunNow.Click += OnRunCreateCmdNow;

            Button btnExportCmd = MakeBtn("Xuất bản file .CMD (để chạy / copy sang máy khác)", PrimaryBlue, Color.White);
            btnExportCmd.AutoSize = false;
            btnExportCmd.Size = new Size(344, 34);
            btnExportCmd.Margin = new Padding(0, 0, 0, 8);
            btnExportCmd.Click += OnExportCmdClick;

            Button btnCopyCmd = MakeBtn("Copy nội dung lệnh CMD", Color.FromArgb(226, 232, 240), TextDark);
            btnCopyCmd.AutoSize = false;
            btnCopyCmd.Size = new Size(344, 32);
            btnCopyCmd.Margin = new Padding(0);
            btnCopyCmd.Click += delegate
            {
                Clipboard.SetText(_txtCmdPreview.Text);
                SetStatus("Đã copy kịch bản CMD vào Clipboard!", SuccessGreen);
            };
            actionBtns.Controls.AddRange(new Control[] { btnRunNow, btnExportCmd, btnCopyCmd });
            grpCreate.Controls.Add(actionBtns);

            // RIGHT CARD: List & Delete Forms
            GroupBox grpList = new GroupBox()
            {
                Text = "Danh sách khổ in Windows (để xem / xóa)",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.White,
                Padding = new Padding(10),
                Margin = new Padding(0)
            };

            Panel listBar = new Panel() { Dock = DockStyle.Top, Height = 38 };
            Label ls = new Label() { Text = "Tìm:", Font = new Font("Segoe UI", 8.8f), AutoSize = true, Location = new Point(0, 10) };
            _txtSearch = new TextBox() { Location = new Point(32, 6), Width = 112, Font = new Font("Segoe UI", 9f) };
            _txtSearch.TextChanged += delegate { ApplyFormsFilter(); };
            _chkOnlyUser = new CheckBox() { Text = "Chỉ khổ tự tạo", UseMnemonic = false, Font = new Font("Segoe UI", 8.8f), AutoSize = true, Location = new Point(152, 8) };
            _chkOnlyUser.CheckedChanged += delegate { ApplyFormsFilter(); };

            FlowLayoutPanel rightBtns = new FlowLayoutPanel() { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            Button btnReload = MakeBtn("Lấy danh sách", PrimaryBlue, Color.White);
            btnReload.Margin = new Padding(0, 2, 6, 0);
            btnReload.Click += delegate { LoadFormsList(); };
            Button btnDelete = MakeBtn("Xóa khổ chọn", DangerRed, Color.White);
            btnDelete.Margin = new Padding(0, 2, 0, 0);
            btnDelete.Click += OnDeleteSelectedForm;
            rightBtns.Controls.AddRange(new Control[] { btnReload, btnDelete });
            listBar.Controls.AddRange(new Control[] { ls, _txtSearch, _chkOnlyUser, rightBtns });

            _dgvForms = new DataGridView()
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 28
            };
            _dgvForms.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            _dgvForms.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            _dgvForms.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            _dgvForms.Columns.Add("Name", "Tên khổ in (Form)");
            _dgvForms.Columns.Add("Size", "Kích thước (mm)");
            _dgvForms.Columns.Add("Kind", "Loại");
            _dgvForms.Columns["Name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvForms.Columns["Size"].Width = 115;
            _dgvForms.Columns["Kind"].Width = 118;
            _dgvForms.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs ev)
            {
                if (ev.RowIndex < 0 || ev.RowIndex >= _filteredForms.Count) return;
                WinSpoolHelper.WindowsFormInfo wf = _filteredForms[ev.RowIndex];
                _txtFormName.Text = wf.Name;
                if (wf.WidthMm >= 10 && wf.WidthMm <= 400) _numW.Value = (decimal)wf.WidthMm;
                if (wf.HeightMm >= 10 && wf.HeightMm <= 1000) _numH.Value = (decimal)wf.HeightMm;
            };

            grpList.Controls.Add(_dgvForms);
            grpList.Controls.Add(listBar);

            grid.Controls.Add(grpCreate, 0, 0);
            grid.Controls.Add(grpList, 1, 0);

            root.Controls.Add(grid);
            root.Controls.Add(bottom);
            root.Controls.Add(top);
            Controls.Add(root);
        }

        private void AddQuickSize(FlowLayoutPanel panel, string label, string formName, decimal w, decimal h)
        {
            Button b = MakeBtn(label, Color.FromArgb(241, 245, 249), TextDark);
            b.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            b.Padding = new Padding(7, 3, 7, 3);
            b.Margin = new Padding(0, 0, 5, 5);
            b.Click += delegate
            {
                _txtFormName.Text = formName;
                _numW.Value = w;
                _numH.Value = h;
            };
            panel.Controls.Add(b);
        }

        private void LoadFormsList()
        {
            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : "";
            _allForms = WinSpoolHelper.ListWindowsForms(printer);
            _driverPapers = WinSpoolHelper.ListDriverPaperSizes(printer);
            ApplyFormsFilter();
            UpdateDriverInfoBanner(printer);
            UpdateWidthWarning();
            SetStatus("Đã tải " + _allForms.Count + " khổ Windows Forms & " + _driverPapers.Count + " khổ driver (" + printer + ").", PrimaryBlue);
        }

        private void UpdateDriverInfoBanner(string printer)
        {
            if (_lblDriverInfo == null) return;
            WinSpoolHelper.DriverPaperInfo customInfo = null;
            foreach (WinSpoolHelper.DriverPaperInfo dp in _driverPapers)
            {
                if (dp.IsCustom) { customInfo = dp; break; }
            }

            if (customInfo != null)
            {
                _lblDriverInfo.Text = string.Format(
                    "Driver '{0}' cố định cứng {1} khổ (bỏ qua tên form mới trong Chrome / XP-80C Advanced Options).\r\n" +
                    "Giải pháp: tích 'Cập nhật luôn khổ {2}' — hiện '{2}' đang là {3:0.#} × {4:0.#} mm. Khi in Ctrl+P, chọn '{2}'.",
                    printer, _driverPapers.Count, customInfo.Name, customInfo.WidthMm, customInfo.HeightMm);
                _lblDriverInfo.BackColor = Color.FromArgb(254, 243, 199);
                _lblDriverInfo.ForeColor = Color.FromArgb(146, 64, 14);
            }
            else if (_driverPapers.Count > 0)
            {
                _lblDriverInfo.Text = string.Format(
                    "Driver '{0}' báo cáo {1} khổ qua Windows DeviceCapabilities. Tùy hãng driver có hiện form tự tạo trong hộp thoại Ctrl+P hay không.",
                    printer, _driverPapers.Count);
                _lblDriverInfo.BackColor = Color.FromArgb(239, 246, 255);
                _lblDriverInfo.ForeColor = PrimaryBlue;
            }
            else
            {
                _lblDriverInfo.Text = "Không đọc được danh sách khổ từ driver '" + printer + "'.";
            }
        }

        private void UpdateWidthWarning()
        {
            if (_lblWidthWarn == null || _numW == null) return;
            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString().ToLowerInvariant() : "";
            bool is80 = printer.Contains("xp-80") || printer.Contains("xp80") || printer.Contains("k80") || printer.Contains("mayinnhiet");
            if (is80 && (double)_numW.Value > 72.1)
            {
                _lblWidthWarn.Text = "Lưu ý: Đầu in XP-80C tối đa 72.1 mm (576 dots). Nếu cập nhật 'custom' nên chọn Rộng ≤ 72 mm (vd: 72 × 105 mm).";
                _lblWidthWarn.ForeColor = Color.FromArgb(180, 83, 9);
            }
            else
            {
                _lblWidthWarn.Text = "";
            }
        }

        private void ApplyFormsFilter()
        {
            string q = (_txtSearch != null ? _txtSearch.Text : "").Trim().ToLowerInvariant();
            bool onlyUser = (_chkOnlyUser != null && _chkOnlyUser.Checked);
            _filteredForms.Clear();
            foreach (WinSpoolHelper.WindowsFormInfo wf in _allForms)
            {
                if (onlyUser && !wf.IsUserForm) continue;
                if (!string.IsNullOrEmpty(q) && wf.Name.ToLowerInvariant().IndexOf(q) < 0) continue;
                _filteredForms.Add(wf);
            }
            _dgvForms.Rows.Clear();
            foreach (WinSpoolHelper.WindowsFormInfo wf in _filteredForms)
            {
                int idx = _dgvForms.Rows.Add(wf.Name, string.Format("{0:0.#} × {1:0.#}", wf.WidthMm, wf.HeightMm), wf.KindText);
                if (wf.IsUserForm)
                {
                    _dgvForms.Rows[idx].Cells[2].Style.ForeColor = SuccessGreen;
                    _dgvForms.Rows[idx].Cells[2].Style.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                }
            }
        }

        public static string GenerateCreateFormCmdScript(string printerName, string formName, double widthMm, double heightMm, bool setDefault)
        {
            return GenerateCreateFormCmdScript(printerName, formName, widthMm, heightMm, setDefault, true);
        }

        public static string GenerateCreateFormCmdScript(string printerName, string formName, double widthMm, double heightMm, bool setDefault, bool updateCustomForm)
        {
            string safePrinter = (printerName ?? "").Replace("'", "''");
            string safeForm = (formName ?? "").Replace("'", "''");
            int wUm = (int)Math.Round(widthMm * 1000.0);
            int hUm = (int)Math.Round(heightMm * 1000.0);
            double customW = widthMm;
            string prnLower = (printerName ?? "").ToLowerInvariant();
            if ((prnLower.Contains("xp-80") || prnLower.Contains("xp80") || prnLower.Contains("k80") || prnLower.Contains("mayinnhiet")) && customW > 72.0)
                customW = 72.0;
            int customWUm = (int)Math.Round(customW * 1000.0);
            short dmW = (short)Math.Round(customW * 10.0);
            short dmH = (short)Math.Round(heightMm * 10.0);

            StringBuilder ps = new StringBuilder();
            ps.AppendLine("Add-Type -TypeDefinition @'");
            ps.AppendLine("using System; using System.Runtime.InteropServices;");
            ps.AppendLine("public static class HadoCmdForm {");
            ps.AppendLine("  [StructLayout(LayoutKind.Sequential)] public struct SIZEL { public int cx; public int cy; }");
            ps.AppendLine("  [StructLayout(LayoutKind.Sequential)] public struct RECTL { public int left; public int top; public int right; public int bottom; }");
            ps.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct FORM_INFO_1 { public uint Flags; public string pName; public SIZEL Size; public RECTL ImageableArea; }");
            ps.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PRINTER_DEFAULTS { public IntPtr pDatatype; public IntPtr pDevMode; public uint DesiredAccess; }");
            ps.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PRINTER_INFO_9 { public IntPtr pDevMode; }");
            ps.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool OpenPrinter(string n, out IntPtr h, ref PRINTER_DEFAULTS pd);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", SetLastError=true)] public static extern bool ClosePrinter(IntPtr h);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool AddForm(IntPtr h, uint lvl, ref FORM_INFO_1 f);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool SetForm(IntPtr h, string n, uint lvl, ref FORM_INFO_1 f);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool DeleteForm(IntPtr h, string n);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern int DocumentProperties(IntPtr hw, IntPtr h, string d, IntPtr o, IntPtr i, int m);");
            ps.AppendLine("  [DllImport(\"winspool.drv\", SetLastError=true)] public static extern bool SetPrinter(IntPtr h, uint lvl, IntPtr p, uint cmd);");
            ps.AppendLine("  public static void Create(string prn, string name, int wUm, int hUm, int cWUm, short dmW, short dmH, bool setDef, bool updCustom) {");
            ps.AppendLine("    PRINTER_DEFAULTS pd = new PRINTER_DEFAULTS(); pd.DesiredAccess = 0x000F000C;");
            ps.AppendLine("    IntPtr h; if (!OpenPrinter(prn, out h, ref pd)) { Console.WriteLine(\"LOI OpenPrinter: \" + Marshal.GetLastWin32Error()); return; }");
            ps.AppendLine("    try {");
            ps.AppendLine("      if (!string.Equals(name, \"custom\", StringComparison.OrdinalIgnoreCase)) {");
            ps.AppendLine("        DeleteForm(h, name);");
            ps.AppendLine("        FORM_INFO_1 fi = new FORM_INFO_1(); fi.Flags = 0; fi.pName = name;");
            ps.AppendLine("        fi.Size = new SIZEL { cx = wUm, cy = hUm }; fi.ImageableArea = new RECTL { left = 0, top = 0, right = wUm, bottom = hUm };");
            ps.AppendLine("        if (AddForm(h, 1, ref fi)) Console.WriteLine(\"[OK] Da tao Windows Form: \" + name);");
            ps.AppendLine("        else Console.WriteLine(\"[LOI] AddForm '\" + name + \"': \" + Marshal.GetLastWin32Error());");
            ps.AppendLine("      }");
            ps.AppendLine("      if (updCustom) {");
            ps.AppendLine("        FORM_INFO_1 fc = new FORM_INFO_1(); fc.Flags = 0; fc.pName = \"custom\";");
            ps.AppendLine("        fc.Size = new SIZEL { cx = cWUm, cy = hUm }; fc.ImageableArea = new RECTL { left = 0, top = 0, right = cWUm, bottom = hUm };");
            ps.AppendLine("        if (SetForm(h, \"custom\", 1, ref fc)) Console.WriteLine(\"[OK] Da cap nhat kho 'custom' -> \" + (cWUm/1000.0) + \" x \" + (hUm/1000.0) + \" mm\");");
            ps.AppendLine("        else if (AddForm(h, 1, ref fc)) Console.WriteLine(\"[OK] Da tao kho 'custom' -> \" + (cWUm/1000.0) + \" x \" + (hUm/1000.0) + \" mm\");");
            ps.AppendLine("        else Console.WriteLine(\"[CANH BAO] Khong cap nhat duoc 'custom' (ma \" + Marshal.GetLastWin32Error() + \")\");");
            ps.AppendLine("      }");
            ps.AppendLine("      if (!setDef) return;");
            ps.AppendLine("      int sz = DocumentProperties(IntPtr.Zero, h, prn, IntPtr.Zero, IntPtr.Zero, 0);");
            ps.AppendLine("      if (sz <= 0) { Console.WriteLine(\"[LOI] DocumentProperties size\"); return; }");
            ps.AppendLine("      IntPtr dm = Marshal.AllocHGlobal(sz); IntPtr pi9 = IntPtr.Zero;");
            ps.AppendLine("      try {");
            ps.AppendLine("        DocumentProperties(IntPtr.Zero, h, prn, dm, IntPtr.Zero, 2);");
            ps.AppendLine("        int f = Marshal.ReadInt32(dm, 72);");
            ps.AppendLine("        f = (f | 0x0E) & ~0x00010000;");
            ps.AppendLine("        Marshal.WriteInt32(dm, 72, f);");
            ps.AppendLine("        Marshal.WriteInt16(dm, 78, 256); Marshal.WriteInt16(dm, 80, dmH); Marshal.WriteInt16(dm, 82, dmW);");
            ps.AppendLine("        byte[] z = new byte[64]; Marshal.Copy(z, 0, new IntPtr(dm.ToInt64() + 102), 64);");
            ps.AppendLine("        DocumentProperties(IntPtr.Zero, h, prn, dm, dm, 10);");
            ps.AppendLine("        PRINTER_INFO_9 p9 = new PRINTER_INFO_9(); p9.pDevMode = dm;");
            ps.AppendLine("        pi9 = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(PRINTER_INFO_9))); Marshal.StructureToPtr(p9, pi9, false);");
            ps.AppendLine("        bool ok = SetPrinter(h, 9, pi9, 0);");
            ps.AppendLine("        Console.WriteLine(ok ? \"[OK] Da ghi DEVMODE custom mac dinh: \" + (dmW/10.0) + \" x \" + (dmH/10.0) + \" mm\" : \"[LOI] SetPrinter(9): \" + Marshal.GetLastWin32Error());");
            ps.AppendLine("      } finally { if (pi9 != IntPtr.Zero) Marshal.FreeHGlobal(pi9); Marshal.FreeHGlobal(dm); }");
            ps.AppendLine("    } finally { ClosePrinter(h); }");
            ps.AppendLine("  }");
            ps.AppendLine("}");
            ps.AppendLine("'@");
            ps.AppendLine(string.Format("[HadoCmdForm]::Create('{0}', '{1}', {2}, {3}, {4}, {5}, {6}, ${7}, ${8})",
                safePrinter, safeForm, wUm, hUm, customWUm, dmW, dmH, setDefault ? "true" : "false", updateCustomForm ? "true" : "false"));
            ps.AppendLine("Write-Host 'Luu y: Driver XP-80C chi hien 7 kho co dinh; khi in Chrome Ctrl+P hay chon kho [custom].' -ForegroundColor Yellow");

            string b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps.ToString()));

            string safeEchoForm = SanitizeBatchEcho(formName);
            string safeEchoPrinter = SanitizeBatchEcho(printerName);

            StringBuilder cmd = new StringBuilder();
            cmd.AppendLine("@echo off");
            cmd.AppendLine("chcp 65001 > nul");
            cmd.AppendLine("title Hado Print - Tao kho in nhanh");
            cmd.AppendLine("net session >nul 2>&1 || (powershell -Command \"Start-Process '%~f0' -Verb RunAs\" & exit /b)");
            cmd.AppendLine(string.Format("echo === TAO KHO IN: {0} ({1:0.#} x {2:0.#} mm) ===", safeEchoForm, widthMm, heightMm));
            cmd.AppendLine("echo May in: " + safeEchoPrinter);
            cmd.AppendLine("powershell -NoProfile -ExecutionPolicy Bypass -EncodedCommand " + b64);
            cmd.AppendLine("echo.");
            cmd.AppendLine("pause");
            return cmd.ToString();
        }

        private static string SanitizeBatchEcho(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return input
                .Replace("^", "^^")
                .Replace("&", "^&")
                .Replace("<", "^<")
                .Replace(">", "^>")
                .Replace("|", "^|")
                .Replace("%", "%%");
        }

        private void UpdateCmdPreview()
        {
            if (_txtCmdPreview == null) return;
            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : "XP-80C";
            string name = (_txtFormName.Text ?? "").Trim();
            if (string.IsNullOrEmpty(name)) name = "72 x 105 mm";
            _txtCmdPreview.Text = GenerateCreateFormCmdScript(
                printer,
                name,
                (double)_numW.Value,
                (double)_numH.Value,
                _chkSetDefault.Checked,
                _chkUpdateCustomForm != null && _chkUpdateCustomForm.Checked);
        }

        private void OnRunCreateCmdNow(object sender, EventArgs e)
        {
            string name = (_txtFormName.Text ?? "").Trim();
            if (string.IsNullOrEmpty(name)) { MessageBox.Show("Nhập tên khổ in trước.", "Hado Print"); return; }
            string tmpCmd = Path.Combine(Path.GetTempPath(), "hadoprint_create_form_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".cmd");
            try
            {
                File.WriteAllText(tmpCmd, _txtCmdPreview.Text, new UTF8Encoding(false));
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + tmpCmd + "\"");
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process p = Process.Start(psi);
                if (p != null) p.WaitForExit(30000);
                LoadFormsList();
                SetStatus("Đã chạy lệnh tạo khổ '" + name + "'.", SuccessGreen);
            }
            catch (Exception ex)
            {
                SetStatus("Lỗi chạy CMD: " + ex.Message, DangerRed);
            }
            finally
            {
                try { if (File.Exists(tmpCmd)) File.Delete(tmpCmd); } catch { }
            }
        }

        private void OnExportCmdClick(object sender, EventArgs e)
        {
            string name = (_txtFormName.Text ?? "").Trim();
            if (string.IsNullOrEmpty(name)) name = "kho-in";
            string safeFile = name;
            foreach (char c in Path.GetInvalidFileNameChars()) safeFile = safeFile.Replace(c, '-');
            safeFile = safeFile.Replace(' ', '_');

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Xuất bản file .CMD tạo khổ in nhanh";
                sfd.Filter = "Windows Command Script (*.cmd)|*.cmd";
                sfd.FileName = "tao-kho-in-" + safeFile + ".cmd";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    File.WriteAllText(sfd.FileName, _txtCmdPreview.Text, new UTF8Encoding(false));
                    SetStatus("Đã xuất file CMD: " + sfd.FileName, SuccessGreen);
                    if (MessageBox.Show("Đã xuất file:\r\n" + sfd.FileName + "\r\n\r\nBạn muốn chạy file CMD này ngay bây giờ không?", "Xuất bản thành công", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(sfd.FileName);
                            psi.Verb = "runas";
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch { }
                    }
                }
            }
        }

        private void OnDeleteSelectedForm(object sender, EventArgs e)
        {
            if (_dgvForms.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn 1 khổ in trong danh sách để xóa.", "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int idx = _dgvForms.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filteredForms.Count) return;
            WinSpoolHelper.WindowsFormInfo wf = _filteredForms[idx];

            if (!wf.IsUserForm)
            {
                MessageBox.Show("'" + wf.Name + "' là khổ " + wf.KindText + " của Windows/driver — chỉ có thể xóa các khổ 'Tự tạo (User)'.", "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.Equals(wf.Name, "custom", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Khổ 'custom' được driver máy in nhiệt (ví dụ XP-80C) dùng cho tùy chỉnh kích thước khi in Ctrl+P — không nên xóa khổ này.", "Bảo vệ khổ driver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show("Xóa khổ in tự tạo '" + wf.Name + "' (" + wf.WidthMm + " × " + wf.HeightMm + " mm)?", "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string printer = _cboPrinter.SelectedItem != null ? _cboPrinter.SelectedItem.ToString() : "";
            string safePrinter = printer.Replace("'", "''");
            string safeForm = wf.Name.Replace("'", "''");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Add-Type -TypeDefinition @'");
            sb.AppendLine("using System; using System.Runtime.InteropServices;");
            sb.AppendLine("public static class HadoDelForm {");
            sb.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PRINTER_DEFAULTS { public IntPtr pDatatype; public IntPtr pDevMode; public uint DesiredAccess; }");
            sb.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool OpenPrinter(string n, out IntPtr h, ref PRINTER_DEFAULTS pd);");
            sb.AppendLine("  [DllImport(\"winspool.drv\", SetLastError=true)] public static extern bool ClosePrinter(IntPtr h);");
            sb.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool DeleteForm(IntPtr h, string n);");
            sb.AppendLine("  public static bool Del(string p, string n) { PRINTER_DEFAULTS pd = new PRINTER_DEFAULTS(); pd.DesiredAccess = 0x000F000C; IntPtr h; if (!OpenPrinter(p, out h, ref pd)) return false; try { return DeleteForm(h, n); } finally { ClosePrinter(h); } }");
            sb.AppendLine("}");
            sb.AppendLine("'@");
            sb.AppendLine("if ([HadoDelForm]::Del('" + safePrinter + "', '" + safeForm + "')) { Write-Host '-> Da xoa thanh cong: " + safeForm + "' -ForegroundColor Green } else { Write-Host '-> Khong xoa duoc (co the dang duoc may in su dung).' -ForegroundColor Red }");
            sb.AppendLine("Start-Sleep -Seconds 2");

            string msg;
            SystemSetup.RunElevatedPowerShell(sb.ToString(), out msg);
            LoadFormsList();
            SetStatus("Đã thực hiện xóa '" + wf.Name + "'.", PrimaryBlue);
        }

        private void SetStatus(string text, Color color)
        {
            if (_lblStatus != null) { _lblStatus.Text = text; _lblStatus.ForeColor = color; }
        }

        private static Button MakeBtn(string text, Color bg, Color fg)
        {
            Button b = new Button();
            b.Text = text;
            b.UseMnemonic = false;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(10, 4, 10, 4);
            b.BackColor = bg;
            b.ForeColor = fg;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI", 8.9f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }
    }
}
