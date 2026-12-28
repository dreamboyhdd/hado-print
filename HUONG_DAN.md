# Hướng dẫn sử dụng Hado Print (Laptop cắm máy in ↔ PC dùng dây mạng)

**Hado Print** là phần mềm `.exe` độc lập (~160 KB, **không cần cài đặt**), chạy trực tiếp trên Windows 10/11:
- Điều khiển máy in nhiệt hóa đơn / tem nhãn đang cắm dây USB trên **Laptop (Wi-Fi)** từ **PC (dây mạng)**.
- **Tự động cập nhật từ GitHub Releases** (`dreamboyhdd/hado-print`): không cần copy qua lại giữa 2 máy — có bản mới chỉ cần đóng và mở lại (hoặc bấm *Cập nhật & khởi động lại ngay*).

---

## 1. Cài đặt lần đầu trên LAPTOP (cắm máy in USB)
1. Tải **`HadoPrint.exe`** từ [GitHub Releases](https://github.com/dreamboyhdd/hado-print/releases).
2. Mở **`HadoPrint.exe`**: lần đầu sẽ hỏi vai trò → bấm **`YES`** (LAPTOP — **MÁY CHỦ**).
3. Ở thanh trên cùng, chọn đúng **máy in nhiệt** đang cắm USB.
4. Vào tab **`Kết nối LAN & Ctrl+P`**:
   - Ghi lại **IP Laptop** (ví dụ `192.168.1.7`).
   - *(Tùy chọn)* Đặt **Mã PIN** và tích **Tự khởi động cùng Windows** / **Thu nhỏ xuống khay khi bấm dấu X**.
   - Bấm **`Lưu cài đặt & Khởi động lại Máy chủ`**.
   - Bấm **`Mở Firewall & Chia sẻ máy in (Admin)`** (1 lần duy nhất).

---

## 2. Cài đặt lần đầu trên PC (máy bàn dùng dây mạng)
1. Tải **`HadoPrint.exe`** từ [GitHub Releases](https://github.com/dreamboyhdd/hado-print/releases).
2. Mở **`HadoPrint.exe`**: lần đầu sẽ hỏi vai trò → bấm **`NO`** (PC — **MÁY TRẠM**).
3. Trong tab **`Kết nối LAN & Ctrl+P`**, bấm **`Tìm Laptop tự động`** (hoặc gõ IP Laptop) → bấm **`Lưu & Kết nối`**.
4. Nhìn góc trên phải hiện **`● Sẵn sàng`** màu xanh lá là kết nối xong! Bấm **`In thử kết nối`** ở tab *In tệp* để kiểm tra.

---

## 3. Cách in bằng `Ctrl+P` trên PC đúng định dạng & tự cắt giấy
Vào tab **`Kết nối LAN & Ctrl+P`** bên PC:
- **Cách 1 (Khuyên dùng — không cần cài driver Xprinter trên PC)**:
  - Tích **`Bật tự động in`** (mặc định: `Documents\HadoPrint_AutoIn`).
  - Khi bấm **`Ctrl+P`** → chọn **`Microsoft Print to PDF`** → lưu vào thư mục `HadoPrint_AutoIn`.
  - Hado Print tự gửi PDF sang Laptop, **render đúng trang gốc & tự động cắt giấy**, rồi chuyển file vào `DaGui\`.
- **Cách 2 (Chia sẻ Windows SMB)**:
  - Bấm **`Kết nối máy in chia sẻ (Ctrl+P)`** *(nếu bị hỏi tài khoản/treo, kiểm tra Wi-Fi Laptop đang ở `Private network` hoặc dùng Cách 1)*.
- **Cách 3 (Cổng RAW TCP 9100)**:
  - Cài **đúng driver giống dòng `Driver trên Laptop`** hiện ngay bên trên, chọn driver đó trong dropdown → bấm **`Tạo máy in TCP 9100`**.
  - **KHÔNG** chọn `Generic / Text Only` nếu muốn in PDF/ảnh/hóa đơn có định dạng!

---

## 4. Tự động cập nhật phiên bản mới
- Hado Print tự kiểm tra bản mới trên GitHub Releases khi mở (và mỗi 6 giờ).
- Khi có bản mới, phần mềm **tự tải sẵn `HadoPrint.exe.new`** (kiểm tra chữ ký PE & SHA-256) và hiện thanh thông báo màu xanh ở trên cùng.
- Bạn chỉ cần **đóng và mở lại Hado Print** (hoặc bấm nút **`Cập nhật & khởi động lại ngay`**) là tự lên phiên bản mới — toàn bộ cấu hình & lịch sử trong `HadoPrint_Data\` được giữ nguyên.

---

## 5. Cách bạn phát hành phiên bản mới lên GitHub
```bash
git add .
git commit -m "Mo ta thay doi"
git tag v1.0.1
git push origin main --tags
```
GitHub Actions sẽ tự động build `HadoPrint.exe` và đăng lên mục **Releases** — cả Laptop và PC sẽ tự động nhận cập nhật!
