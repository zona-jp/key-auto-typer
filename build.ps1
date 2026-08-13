<#
    キー自動入力ツール ビルドスクリプト

    Windows 10 / 11 に標準搭載されている .NET Framework 4.x の C# コンパイラ (csc.exe) を使い、
    追加インストールなしで単体 EXE を生成します。

    使い方:
        powershell -ExecutionPolicy Bypass -File build.ps1
    出力:
        dist\KeyAutoTyper.exe
#>

$ErrorActionPreference = 'Stop'

$root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir  = Join-Path $root 'src'
$distDir = Join-Path $root 'dist'
$outExe  = Join-Path $distDir 'KeyAutoTyper.exe'

# --- C# コンパイラを探す -------------------------------------------------
$cscCandidates = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    throw ".NET Framework 4.x の csc.exe が見つかりません。Windows 10/11 では標準で存在します。"
}
Write-Host "コンパイラ : $csc"

# --- 参照アセンブリ ------------------------------------------------------
$refDir = Split-Path -Parent $csc
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll') |
    ForEach-Object { "/reference:$(Join-Path $refDir $_)" }

# --- ソース --------------------------------------------------------------
$sources = Get-ChildItem -Path $srcDir -Filter *.cs -Recurse | ForEach-Object { $_.FullName }
if ($sources.Count -eq 0) { throw "ソースファイルが見つかりません: $srcDir" }
Write-Host "ソース     : $($sources.Count) ファイル"

if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

# --- ビルド --------------------------------------------------------------
$arguments = @(
    '/nologo'
    '/target:winexe'
    '/platform:anycpu'
    '/optimize+'
    '/debug-'
    '/warnaserror-'
    '/codepage:65001'                                   # ソースを UTF-8 として読む
    "/win32manifest:$(Join-Path $srcDir 'app.manifest')"
    "/out:$outExe"
) + $references + $sources

& $csc $arguments
if ($LASTEXITCODE -ne 0) { throw "ビルドに失敗しました (exit code $LASTEXITCODE)" }

$size = [math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host ""
Write-Host "ビルド成功 : $outExe ($size KB)" -ForegroundColor Green
