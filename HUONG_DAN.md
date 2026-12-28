# Hướng dẫn sử dụng Hado Print v1.0.3

## 1. Trên LAPTOP (đang cắm dây USB máy in nhiệt)
1. Tải **`HadoPrint.exe`** từ [GitHub Releases](https://github.com/dreamboyhdd/hado-print/releases) và mở lên.
2. Lần đầu hỏi vai trò → bấm **`YES`** (**MÁY CHỦ**).
3. Ở thanh trên cùng, chọn đúng máy in nhiệt (ví dụ `XP-80C`).
4. Vào tab **`Kết nối LAN & Ctrl+P`**:
   - Bấm **`Mở Firewall & Chia sẻ máy in (Admin)`** (chỉ làm 1 lần).
   - Có thể tích **Tự khởi động cùng Windows** và **Thu nhỏ xuống khay khi bấm dấu X**.

## 2. Trên PC (dùng dây mạng LAN)
1. Tải **`HadoPrint.exe`** và mở lên → bấm **`NO`** (**MÁY TRẠM**).
2. Vào tab **`Kết nối LAN & Ctrl+P`** → bấm **`Tìm Laptop tự động`** → **`Lưu & Kết nối`**.
3. Góc trên phải hiện **`● Sẵn sàng`** là đã thông mạng.

## 3. Đồng bộ khổ giấy (ví dụ `74 x 105 mm (A7)`) & in `Ctrl+P` từ PC
- Trong tab **`Kết nối LAN & Ctrl+P`**:
  1. Ở thẻ **`Thiết lập & Đồng bộ khổ in tùy chỉnh`**, chọn hoặc nhập **`74 x 105 mm (A7)`**, tích các nơi muốn lưu/áp dụng (**Laptop / máy in Laptop / PC / máy in PC**) rồi bấm **`Lưu & Đồng bộ khổ in`**.
  2. Ở mục **`Cách chính (Khuyên dùng) — Máy in mạng TCP 9100`**:
     - Chọn đúng driver giống Laptop (ví dụ **`XP-80C`** — **không** chọn `Generic / Text Only`).
     - Bấm **`Tạo / Cập nhật máy in TCP 9100`** (tên mặc định `MayInNhiet_LAN`).
     - Nếu Foxit/Chrome vẫn hiện khổ dài `2.8 × 11.7 inch`, bấm **`Đồng bộ khổ giấy từ Laptop`** (hoặc **`Mở Printing Preferences`**) rồi mở lại hộp thoại `Ctrl+P`.
- Từ đây, bấm **`Ctrl+P`** ở bất kỳ ứng dụng nào (Foxit, Chrome, Word, Excel...) → chọn **`MayInNhiet_LAN`**.

## 4. Các tab chính
- **`In tệp (PDF / Ảnh)`**: hộp thoại in chuyên nghiệp kiểu Foxit (chọn trang `1,3-5`, lẻ/chẵn, ngược thứ tự, tỷ lệ `%`, căn giữa, tự xoay, thang xám/đen trắng, `ESC/POS Raster` chống giấy trắng, tắt/bật cắt rời).
- **`In nhanh Template (HTML)`**: soạn mẫu HTML/CSS, thay biến `{{ten_bien}}` nhanh, xem trước trực tiếp & in ngay.
- **`Hàng đợi in` & `Lịch sử in`**: theo dõi, hủy lệnh, in lại, **nhấp đúp** dòng lịch sử để xem chi tiết đầy đủ.

## 5. Tự động cập nhật
- Hado Print tự kiểm tra bản mới qua `github.com/.../releases/latest` (không dính giới hạn API `403`).
- Khi thanh xanh báo đã tải sẵn bản mới → chỉ cần **đóng & mở lại** (hoặc bấm **`Cập nhật & khởi động lại ngay`**).
