# Thiết kế WS Launcher

## Lỗi của bản cũ

- Bắt người dùng tự tìm thư mục, dù máy tự dò được.
- Nút chính luôn là "Cài đặt Việt hóa", kể cả khi đã cài xong. Cài xong không có nút vào game.
- Trạng thái đọc từ file cấu hình, không đọc từ game, nên báo sai khi file vá bị xóa hoặc game cập nhật.
- Hiện dữ liệu máy chủ mà người chơi không cần ("mới nhất trên máy chủ", "đã kiểm tra máy chủ").
- Cỡ chữ tăng theo DPI còn khung thì không, nên chữ bị cắt.

## Nguyên tắc

Mỗi lúc chỉ có một câu trạng thái và một nút chính. Người đã cài rồi chỉ cần một lần bấm để vào game.

## Luồng

| Trạng thái | Câu chính | Nút chính | Phụ |
|---|---|---|---|
| Đang tìm | Đang tìm game | (thanh chạy) | |
| Không thấy | Chưa tìm thấy game | Chọn file JH.exe | |
| Chưa cài | Sẵn sàng cài Việt hóa | Cài Việt hóa | Đổi thư mục |
| Có bản mới | Có bản Việt hóa mới | Cập nhật | Vào game, Gỡ Việt hóa |
| Đã cài | Đã cài Việt hóa | Vào game | Cài lại, Gỡ Việt hóa |
| Đang cài | Đang cài Việt hóa | (tiến trình) | |
| Lỗi | Chưa cài được | Thử lại | Đổi thư mục |

- Tự dò: thư mục đã lưu, thư viện Steam, rồi các ổ đĩa (sâu 4 cấp).
- Bản đã cài được nhận bằng SHA-256 của file vá trong thư mục game.
- Bản để cài là bản mới hơn giữa bản trong exe và bản trên mạng. Kiểm tra mạng chạy ngầm, không bắt chờ.
- Lỗi và cảnh báo hiện ngay trong cửa sổ, không bật hộp thoại.

## Hình thức

- Cửa sổ 880×520, ảnh nền phủ kín. Lưỡi kiếm trong tranh chia phần tên (trên) và phần thao tác (dưới).
- Màu: nền mực `#080B12`, chữ `#F3F6FB`, chữ phụ `#B4C1D3`, nút chính xanh ánh kiếm `#BFE3FA`, vàng `#ECBC5C` chỉ dành cho nút ủng hộ, đỏ `#FF8A8A` cho lỗi.
- Chữ: tiêu đề Palatino Linotype, còn lại Segoe UI. Cỡ nhỏ nhất 13 px.
- Mọi kích thước, kể cả cỡ chữ, nhân cùng một hệ số DPI (`Ui.K`).
- Phần ủng hộ nằm trong cùng cửa sổ, Esc để quay lại.
- Dùng được bằng bàn phím: Tab, Enter, Space, có viền focus.
