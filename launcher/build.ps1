# Biên dịch WS Launcher và tạo manifest.txt từ file pak vá.
# Ví dụ:
#   powershell -ExecutionPolicy Bypass -File launcher\build.ps1 -Version 1.24.32-vi1 -Pak D:\VietHoa_WanderingSword\build\pak\Wandering_Sword-WindowsNoEditor_P.pak -Url https://github.com/CongTuDanhNguoi/WS/releases/download/v1.24.32-vi1/Wandering_Sword-WindowsNoEditor_P.pak
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Pak,
    [Parameter(Mandatory = $true)][string]$Url,
    [string]$Notes = "Bản Việt hóa mới."
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "Không thấy csc.exe tại $csc" }
if (-not (Test-Path $Pak)) { throw "Không thấy file pak: $Pak" }
if (-not $Url.StartsWith('https://')) { throw 'Url phải bắt đầu bằng https://' }

# 1. Tạo manifest: SHA-256 và kích thước lấy từ đúng file sẽ phát hành.
$hash = (Get-FileHash -LiteralPath $Pak -Algorithm SHA256).Hash.ToLowerInvariant()
$size = (Get-Item -LiteralPath $Pak).Length
$notesOneLine = $Notes -replace "`r?`n", '\n'
$lines = @(
    "# Tự sinh bởi launcher\build.ps1. Không sửa tay.",
    "version=$Version",
    "url=$Url",
    "sha256=$hash",
    "size=$size",
    "notes=$notesOneLine"
)
$manifest = Join-Path $here 'manifest.txt'
Set-Content -LiteralPath $manifest -Value $lines -Encoding UTF8
Write-Output "Đã tạo $manifest"
Write-Output "  version=$Version size=$size sha256=$hash"

# 2. Biên dịch launcher.
$exe = Join-Path $here 'WSLauncher.exe'
# Nhúng ảnh nền và file pak và manifest vào exe, để chỉ cần một file exe duy nhất.
$bg = Join-Path $here 'assets\background.png'
$ico = Join-Path $here 'assets\app.ico'
$qr = Join-Path $here 'assets\donate_qr.png'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll `
    "/win32icon:$ico" "/resource:$bg,WSLauncher.bg.png" "/resource:$qr,WSLauncher.donate_qr.png" "/resource:$Pak,WSLauncher.patch.pak" "/resource:$manifest,WSLauncher.manifest.txt" `
    /out:$exe (Join-Path $here 'Updater.cs') (Join-Path $here 'MainForm.cs')
if ($LASTEXITCODE -ne 0) { throw 'Biên dịch thất bại.' }
