# Hado Print

Phần mềm Windows `.exe` độc lập (~160 KB, **không cần cài đặt**) giúp điều khiển **máy in nhiệt hóa đơn / tem nhãn** (Xprinter, Rongta, Gprinter, HPRT, TSC...) đang cắm USB trên **Laptop (Wi-Fi)** từ **PC (dây mạng LAN)** — có **tự động cập nhật từ GitHub Releases**.

## Tính năng chính
- **1 tệp `HadoPrint.exe` duy nhất** cho cả 2 máy:
  - **MÁY CHỦ (Laptop cắm máy in USB)**: HTTP LAN (`9105`), RAW TCP (`9100`), UDP auto-discovery (`9106`), tùy chọn mã PIN, chạy ngầm khay hệ thống & tự khởi động cùng Windows.
  - **MÁY TRẠM (PC dùng dây mạng)**: tự tìm Laptop trong mạng LAN, gửi file / văn bản / theo dõi hàng đợi / hủy lệnh / lịch sử & in lại.
- **In PDF / Ảnh / TXT / PRN** trực tiếp với xem trước bản in (render PDF bằng `Windows.Data.Pdf` gốc của Windows 10/11), preset khổ nhiệt (`80mm`, `58mm`, `100×150`, `75×100`, `50×30`, `40×30`, `35×22`, `A5`, `A4`), lọc đen trắng / dithering, chỉnh độ đậm & **tự động cắt giấy ESC/POS**.
- **In `Ctrl+P` từ PC đúng định dạng & tự cắt giấy** (3 cách):
  1. **Thư mục tự động in (`HadoPrint_AutoIn`)**: `Ctrl+P` → `Microsoft Print to PDF` → lưu vào thư mục → tự gửi in đúng trang gốc & tự cắt (không cần driver hãng trên PC).
  2. **Chia sẻ máy in Windows (SMB)**.
  3. **RAW TCP 9100** (tự hiển thị driver Laptop, kiểm tra trùng khớp driver trên PC, cảnh báo `Generic / Text Only`; server tự nhận diện PDF / ảnh / text thuần / ESC/POS / TSPL / ZPL).
- **Tự động cập nhật từ GitHub Releases (không cần installer, không cần copy lại giữa 2 máy)**:
  - Tự động kiểm tra khi mở (và mỗi 6 giờ), tự tải `HadoPrint.exe` mới kèm kiểm tra tệp PE (`MZ`) và mã **SHA-256**.
  - **Đóng & mở lại là tự lên phiên bản mới** (hoặc bấm nút **Cập nhật & khởi động lại ngay**). Toàn bộ cấu hình, IP, mã PIN và lịch sử trong `HadoPrint_Data\` được giữ nguyên.

## Tải xuống
Tải bản mới nhất tại mục **[Releases](https://github.com/dreamboyhdd/hado-print/releases)** → chọn **`HadoPrint.exe`**.

> Xem hướng dẫn sử dụng chi tiết tại [HUONG_DAN.md](HUONG_DAN.md).

## Tự biên dịch & phát hành bản mới (GitHub Actions)
- Biên dịch cục bộ (không cần cài Visual Studio, dùng `csc.exe` có sẵn trên Windows):
  ```powershell
  powershell -ExecutionPolicy Bypass -File build.ps1 -Version "1.0.0"
  ```
- Phát hành phiên bản mới (tự build & đăng Release lên GitHub để cả Laptop & PC tự cập nhật):
  ```bash
  git add .
  git commit -m "Cap nhat tinh nang ..."
  git tag v1.0.1
  git push origin main --tags
  ```
  GitHub Actions (`.github/workflows/release.yml`) sẽ tự động biên dịch `dist/HadoPrint.exe`, tạo `SHA256SUMS.txt` và đăng Release `v1.0.1`.
