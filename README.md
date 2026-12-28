# Hado Print

[![Release](https://img.shields.io/github/v/release/dreamboyhdd/hado-print?label=Release&color=2563eb)](https://github.com/dreamboyhdd/hado-print/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0f172a)](https://github.com/dreamboyhdd/hado-print)
[![Framework](https://img.shields.io/badge/.NET%20Framework-4.x%20(csc.exe)-059669)](https://github.com/dreamboyhdd/hado-print)

**Hado Print** là ứng dụng Windows `.exe` độc lập (~300 KB, **không cần cài đặt**) giúp điều khiển **máy in nhiệt hóa đơn / tem nhãn** (như `Xprinter XP-80C`, Rongta, Gprinter, HPRT, TSC...) đang cắm USB trên **Laptop (Wi-Fi)** từ **PC (mạng LAN)** — hỗ trợ cả **in nhanh Template HTML** và **in trực tiếp bằng lệnh `Ctrl+P`** qua cổng RAW TCP `9100`, kèm **tự động cập nhật từ GitHub Releases**.

---

## Tính năng chính

- **1 tệp `HadoPrint.exe` duy nhất cho cả 2 máy:**
  - **MÁY CHỦ (Laptop cắm USB máy in):** lắng nghe HTTP LAN (`9105`), RAW TCP (`9100`), UDP tự tìm máy (`9106`), tùy chọn mã PIN bảo mật, chạy ngầm ở khay hệ thống và tự khởi động cùng Windows.
  - **MÁY TRẠM (PC qua dây mạng LAN):** tự động tìm Laptop trong LAN, gửi lệnh in từ xa, theo dõi hàng đợi, hủy lệnh, xem lịch sử chi tiết và in lại.
- **In nhanh Template (HTML) — Giao diện 3 cột trực quan:**
  - **Cột 1 — Nhập liệu:** tự trích xuất biến `{{ten_bien}}` thành bảng nhập liệu nhanh với nhãn tiếng Việt.
  - **Cột 2 — Thiết kế (HTML):** trình soạn thảo HTML/CSS nền tối, chỉnh sửa và lưu mẫu trực tiếp.
  - **Cột 3 — Preview:** khung xem trước tờ giấy trắng tự động co giãn đúng tỷ lệ khổ in.
  - **Tự động cắt theo độ dài nội dung** (hỗ trợ cả cuộn liên tục và chiều dài cố định) và **mặc định in Windows GDI (`GraphicsUnit.Millimeter`)** cho nét chữ thanh mảnh, giữ độ bền đầu in nhiệt (kèm tùy chọn `ESC/POS`, `Cắt giấy`, `Đẩy`, `Đậm`).
  - Tích hợp sẵn **10 mẫu nhiệt thanh mảnh chuẩn** (nét `1px`, không bôi đen): *Vận đơn Giao hàng, Hóa đơn Bán lẻ, Hóa đơn Cà phê/Trà sữa, Phiếu Bếp/Order, Phiếu Giao nhận COD, Tem dán Ly, Tem Giá & SKU, Phiếu Tạm tính, Phiếu Tiếp nhận/Bảo hành, Biên lai Thu tiền*.
- **In `Ctrl+P` từ Chrome / Windows qua TCP `9100`:**
  - Cài đặt nhanh máy in mạng **`MayInNhiet_LAN`** trên PC dùng đúng driver hãng giống Laptop.
  - Truyền nguyên bản luồng driver (không cắt giấy 2 lần), tự bỏ qua gói thăm dò rỗng `0 B`.
- **Công cụ tạo / xóa khổ in nhanh (CMD) & đồng bộ khổ `custom`:**
  - Hỗ trợ cập nhật trực tiếp kích thước khổ **`custom`** (vd: `72 × 105 mm` cho `XP-80C` / Chrome `Ctrl+P`), xuất file `.cmd` tự nâng quyền Admin, liệt kê và xóa các khổ người dùng tự tạo trong Windows Print Server.
- **Tự động cập nhật từ GitHub Releases:**
  - Kiểm tra phiên bản mới qua HTTP `302` redirect (không bị giới hạn API `403`), xác thực chữ ký PE (`MZ`) và `SHA256SUMS.txt`, giữ nguyên toàn bộ cấu hình và mẫu trong `HadoPrint_Data\`.

---

## Yêu cầu hệ thống

- **Hệ điều hành:** Windows 10 hoặc Windows 11 (đã tích hợp sẵn .NET Framework 4.x & WinRT PDF API).
- **Render PDF từ Template HTML:** Microsoft Edge hoặc Google Chrome (có sẵn trên Windows 10/11).
- **Mạng:** Laptop và PC kết nối cùng một mạng LAN / Wi-Fi nội bộ.

---

## Hướng dẫn nhanh

### 1. Trên Laptop (Máy chủ cắm USB máy in)
1. Tải **`HadoPrint.exe`** mới nhất tại [Releases](https://github.com/dreamboyhdd/hado-print/releases/latest) và chạy trực tiếp.
2. Chọn vai trò **MÁY CHỦ — Cài trên LAPTOP** → chọn đúng máy in nhiệt ở góc trên bên phải (vd: `XP-80C`).
3. Nhấn **Lưu cài đặt & Khởi động lại Máy chủ** (bật **Mở Firewall & Chia sẻ máy in** nếu cần mở cổng LAN).

### 2. Trên PC (Máy trạm điều khiển qua LAN)
1. Chạy **`HadoPrint.exe`** → chọn vai trò **MÁY TRẠM — Cài trên PC**.
2. Vào tab **Kết nối LAN & Ctrl+P** → bấm **Tìm Laptop tự động** → bấm đúp vào Laptop tìm thấy để kết nối.
3. Để in `Ctrl+P` từ Chrome: nhấn **Tạo / Cập nhật máy in TCP 9100** (chọn đúng driver `XP-80C`), sau đó dùng **Công cụ tạo / xóa khổ (CMD)** cập nhật khổ **`custom`** (`72 × 105 mm`). Khi bấm `Ctrl+P` trên Chrome, chọn máy in `MayInNhiet_LAN`, khổ **`custom`**, lề **`Không có`**.

---

## Cấu trúc dự án

```text
├── .github/workflows/
│   └── release.yml            # Tự động build & phát hành GitHub Release khi push tag v*
├── src/
│   ├── Program.cs             # Điểm khởi chạy ứng dụng
│   ├── MainForm.cs            # Giao diện chính 4 tab & điều phối DPI-safe
│   ├── PaperFormToolDialog.cs # Công cụ tạo / xóa khổ in & xuất script .CMD
│   ├── HtmlTemplateEngine.cs  # 10 mẫu nhiệt thanh mảnh, biến {{...}} & render PDF Edge/Chrome
│   ├── PdfAndImageRenderer.cs # Render WinRT PDF, cắt viền trắng & tạo luồng ESC/POS
│   ├── PrintEngine.cs         # Hàng đợi in, Windows GDI (Millimeter) & RAW ESC/POS
│   ├── LanServer.cs           # Máy chủ HTTP (9105), RAW TCP (9100), UDP discovery (9106)
│   ├── LanClient.cs           # Máy trạm giao tiếp API LAN
│   ├── WinSpoolHelper.cs      # Win32 winspool.drv (EnumForms, DeviceCapabilities, WritePrinter)
│   ├── SystemSetup.cs         # Thiết lập Firewall, TCP 9100, đồng bộ DEVMODE & PrintUI
│   ├── AutoUpdater.cs         # Tự động cập nhật từ GitHub Releases + kiểm tra SHA-256
│   ├── ConfigStore.cs         # Lưu cấu hình, lịch sử & di chuyển phiên bản
│   ├── JsonHelper.cs          # Đọc/ghi JSON nhẹ không phụ thuộc ngoài
│   ├── Models.cs              # DTOs, cấu hình mặc định & metadata phiên bản
│   └── AssemblyInfo.cs        # Thông tin assembly & phiên bản
├── build.ps1                  # Biên dịch HadoPrint.exe bằng csc.exe (.NET 4.x)
├── dev.ps1                    # Đóng app cũ, build lại & mở nhanh khi phát triển
├── dev.cmd                    # Chạy nhanh dev.ps1 bằng 1 cú nhấp đúp
├── HUONG_DAN.md               # Tài liệu hướng dẫn chi tiết
└── README.md
```

---

## Tự build từ mã nguồn

Không cần cài Visual Studio hay .NET SDK — chỉ cần Windows 10/11 với PowerShell:

```powershell
# Build bản chính thức vào dist\HadoPrint.exe
.\build.ps1 -Version "1.0.11"

# Hoặc đóng app cũ -> build -> mở lại ngay khi phát triển
.\dev.cmd
```

---

## Tải xuống & Tài liệu

- **Tải bản mới nhất:** [GitHub Releases](https://github.com/dreamboyhdd/hado-print/releases/latest)
- **Hướng dẫn chi tiết:** [HUONG_DAN.md](HUONG_DAN.md)
