# Hado Print

Phần mềm Windows `.exe` độc lập (~250 KB, **không cần cài đặt**) giúp điều khiển **máy in nhiệt hóa đơn / tem nhãn** (Xprinter XP-80C, Rongta, Gprinter, HPRT, TSC...) đang cắm USB trên **Laptop (Wi-Fi)** từ **PC (dây mạng LAN)** — có **tự động cập nhật từ GitHub Releases** (không bị lỗi giới hạn API 403).

## Tính năng chính
- **1 tệp `HadoPrint.exe` duy nhất** cho cả 2 máy:
  - **MÁY CHỦ (Laptop cắm máy in USB)**: HTTP LAN (`9105`), RAW TCP (`9100`), UDP auto-discovery (`9106`), tùy chọn mã PIN, chạy ngầm khay hệ thống & tự khởi động cùng Windows.
  - **MÁY TRẠM (PC dùng dây mạng)**: tự tìm Laptop trong mạng LAN, in trực tiếp, theo dõi hàng đợi / hủy lệnh / lịch sử chi tiết & in lại.
- **Tab `In tệp (PDF / Ảnh)` chuyên nghiệp kiểu hộp thoại in Foxit**:
  - Xem trước tờ giấy trắng có bóng đổ + thông số `Zoom`, `Tài liệu`, `Khổ giấy`, thanh trượt chuyển trang.
  - Phạm vi in (`Tất cả`, `Trang hiện tại`, `Chọn trang 1,3-5,8`, `Trang lẻ/chẵn`, `In ngược`).
  - Xử lý tỷ lệ (`None/100%`, `Fit`, `Reduce`, `Tùy chỉnh %`), `Auto-Rotate`, `Auto-Center`, `Collate`, `Grayscale`, `B&W/Dither`, `Độ đậm`.
  - Hỗ trợ chế độ **ESC/POS Raster (`GS v 0`)** khắc phục triệt để lỗi in giấy trắng trên máy in hóa đơn 58/80mm & tránh cắt giấy 2 lần.
- **Tab `In nhanh Template (HTML)`**:
  - Trình soạn thảo HTML/CSS nền tối + tự quét biến `{{ten_bien}}` thành bảng nhập nhanh + xem trước trực tiếp.
  - Kèm sẵn 4 mẫu: *Vận đơn 74×105 mm (A7)*, *Hóa đơn 80mm*, *Phiếu bếp 80mm*, *Tem giá 50×30 mm*.
- **Thiết lập & Đồng bộ khổ in tùy chỉnh** (ví dụ **`74 x 105 mm (A7)`**):
  - Linh hoạt chọn nơi lưu & áp dụng (**Laptop / máy in Laptop / PC / máy in PC**).
  - Tự tạo Print Server Form Windows thật qua Win32 `AddFormW` và gán mặc định qua `Set-PrintConfiguration` (sửa lỗi Foxit/Chrome hiện khổ dài `2.8 × 11.7 inch`).
- **In `Ctrl+P` từ PC** (khuyên dùng **Máy in mạng TCP 9100 `MayInNhiet_LAN`** với đúng driver giống Laptop; tự lọc bỏ gói TCP rỗng/`\f` gây `0 B` & in giấy trắng).
- **Tự động cập nhật từ GitHub Releases** qua HTTP 302 redirect (không dính giới hạn API 403) kèm kiểm tra PE (`MZ`) và **SHA-256**. Đóng & mở lại là tự lên phiên bản mới, giữ nguyên dữ liệu trong `HadoPrint_Data\`.

## Tải xuống
Tải **`HadoPrint.exe`** mới nhất tại **[Releases](https://github.com/dreamboyhdd/hado-print/releases)**.
Xem hướng dẫn chi tiết tại [HUONG_DAN.md](HUONG_DAN.md).
