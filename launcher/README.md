# WS Launcher

Trình cài đặt Việt hóa Wandering Sword, chỉ cần một file `WSLauncher.exe`.

**Cách dùng:** mở exe, chọn thư mục cài game (thư mục có `JH.exe`), bấm **Cài đặt Việt hóa**. Trình tự lấy bản mới nhất nếu có mạng, không có mạng thì dùng bản có sẵn trong exe. Không cần biết phiên bản game. Tắt game trước khi cài.

Bản gốc được sao lưu một lần, nút **Khôi phục bản gốc** sẽ trả lại như cũ.

## Cách hoạt động

1. Đọc `version.txt` trên nhánh `main` (đường dẫn trong `Updater.cs`, hằng `ManifestUrl`).
2. So `version` với phiên bản đã cài trong `%APPDATA%\WSLauncher\config.txt`.
3. Nếu mới hơn: tải file từ `url`, so SHA-256 với `sha256`. Sai thì hủy, không chạm vào game.
4. Lần đầu ghi đè thì sao lưu pak gốc thành `.bak` (chỉ một lần, không ghi đè bản sao lưu gốc bằng bản vá cũ).
5. Ghi đè `Wandering_Sword\Content\Paks\Wandering_Sword-WindowsNoEditor_P.pak`.

Trình không cài tự động trong nền. Người dùng phải bấm nút, và phải tắt game trước (kiểm bằng tiến trình `JH-Win64-Shipping.exe`).

## Biên dịch và phát hành

```powershell
powershell -ExecutionPolicy Bypass -File launcher\build.ps1 -Version 1.24.32.1 -Pak <đường dẫn pak> -Url <đường dẫn https của asset> -Notes "Ghi chú"
```

Script biên dịch `WSLauncher.exe` bằng `csc.exe` có sẵn của .NET Framework, rồi ghi `version.txt` với SHA-256 và kích thước đúng của file pak. Không sửa `version.txt` bằng tay.

`version` phải là số kiểu `1.2.3.4` (lớp `System.Version` không đọc được hậu tố như `-vi1`).

Quy trình phát hành: tạo Release và đính kèm pak, sau đó commit `launcher/version.txt` lên `main`.

## Lưu ý

- Chỉ chấp nhận URL `https://`.
- `Install` ghi trực tiếp lên pak, nếu copy bị gián đoạn giữa chừng thì dùng **Khôi phục bản gốc** hoặc tải lại.
- Dự án chỉ dùng .NET Framework 4.x, không cần cài thêm gì.
