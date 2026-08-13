<#
    自己テスト（動作確認）の実行スクリプト

        powershell -ExecutionPolicy Bypass -File tools\run-selftest.ps1

    注意: 実際に SendInput でキーを送るため、実行中の数秒間はテスト用ウィンドウが前面になります。
#>

$ErrorActionPreference = 'Stop'

$root    = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$srcDir  = Join-Path $root 'src'
$testDir = Join-Path $root 'tools\SelfTest'
$outDir  = Join-Path $root 'tools\bin'
$outExe  = Join-Path $outDir 'SelfTest.exe'

$csc = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe が見つかりません。" }

$refDir = Split-Path -Parent $csc
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll') |
    ForEach-Object { "/reference:$(Join-Path $refDir $_)" }

# Core のソース + テストコードだけをビルドする（画面クラスは対象外）
$sources = @(Get-ChildItem -Path (Join-Path $srcDir 'Core') -Filter *.cs -Recurse | ForEach-Object { $_.FullName })
$sources += (Join-Path $testDir 'SelfTest.cs')

if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }

$arguments = @('/nologo', '/target:exe', '/platform:anycpu', '/codepage:65001', "/out:$outExe") + $references + $sources
& $csc $arguments
if ($LASTEXITCODE -ne 0) { throw "テストのビルドに失敗しました (exit code $LASTEXITCODE)" }

Write-Host "テストを実行します..." -ForegroundColor Cyan
& $outExe
$code = $LASTEXITCODE
Write-Host ""
if ($code -eq 0) { Write-Host "自己テスト: 成功" -ForegroundColor Green }
else { Write-Host "自己テスト: 失敗 (exit code $code)" -ForegroundColor Red }
exit $code
