# WS Launcher

Trình cài Việt hóa Wandering Sword, chỉ cần một file `WSLauncher.exe`.

**Cách dùng:** mở exe, trình tự tìm game, bấm **Cài Việt hóa**, rồi bấm **Vào game**. Không tìm thấy game thì chọn file `JH.exe` trong thư mục game. Tắt game trước khi cài.

Trong game, vào **Settings**, mục **Language**, chọn **Tiếng Việt** (thay chỗ của tiếng Trung giản thể). English giữ nguyên.

**Gỡ Việt hóa** xóa file vá và trả file chạy của game về như cũ.

## Cách hoạt động

1. Tìm game: thư mục đã lưu, thư viện Steam, rồi các ổ đĩa (sâu 4 cấp).
2. Nhận bản đã cài bằng SHA-256 của `Wandering_Sword\Content\Paks\Wandering_Sword-WindowsNoEditor_P.pak`.
3. Đọc `manifest.txt` trên nhánh `main` qua API GitHub. Bản trên mạng mới hơn bản trong exe thì tải và so SHA-256, không thì cài bản trong exe.
4. Đổi tên mục ngôn ngữ trong `JH-Win64-Shipping.exe` (19 byte, lớp `LanguageName`), gỡ thì trả lại đúng từng byte. Bản game có cấu trúc khác thì bỏ qua bước này, bản dịch vẫn nằm ở mục 简体中文.

Thiết kế giao diện và luồng: [THIET_KE.md](THIET_KE.md).

## Biên dịch và phát hành

```powershell
powershell -ExecutionPolicy Bypass -File launcher\build.ps1 -Version 1.24.32.10 -Pak <đường dẫn pak> -Url <đường dẫn https của asset> -Notes "Ghi chú"
```

Script ghi `manifest.txt` rồi biên dịch exe bằng `csc.exe` có sẵn của .NET Framework 4.x. Không sửa `manifest.txt` bằng tay. `version` phải là số kiểu `1.2.3.4`.

Tạo Release và đính kèm pak **trước**, đẩy `manifest.txt` lên `main` **sau**. Làm ngược thì người dùng được báo có bản mới mà không tải được.
