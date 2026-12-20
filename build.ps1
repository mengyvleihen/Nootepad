# Nootepad-- 一键构建脚本（Windows / PowerShell）
# 用法：powershell -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src'
$ico  = Join-Path $src  'app.ico'
$b64  = Join-Path $src  'app.ico.b64'

# 仓库内图标以 base64 文本保存（app.ico.b64），构建前还原为二进制 app.ico
if (-not (Test-Path $ico) -and (Test-Path $b64)) {
    $text = (Get-Content $b64 -Raw) -replace '\s', ''
    [IO.File]::WriteAllBytes($ico, [Convert]::FromBase64String($text))
    Write-Host "已还原图标：$ico"
}

$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnetCmd) {
    throw '未找到 dotnet 命令。请先安装 .NET SDK 8 或更高版本：https://dotnet.microsoft.com/download'
}

& $dotnetCmd.Source build (Join-Path $src 'Nootepad--.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "编译失败（exit $LASTEXITCODE）" }

$out = Join-Path $src 'bin\Release\net48\Nootepad--.exe'
Write-Host "构建完成：$out"
