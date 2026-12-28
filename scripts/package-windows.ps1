# 编 Windows x64 发布包：给玩家的 zip，和给启动器自己更新用的 exe。
# 更新时只替换一个 exe，所以编成自包含的单文件。
# 用法：pwsh scripts/package-windows.ps1 -Version 0.1.0
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $root 'dist/win-x64'
$name = "PCL-RUST-$Version-windows-x64"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish "$root/PCL.Launcher/PCL.Launcher.csproj" -c Release -r win-x64 -p:Platform=x64 `
    --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -o $out
if ($LASTEXITCODE) { throw "编译失败：$LASTEXITCODE" }

$program = Join-Path $out 'PCL RUST.exe'
Move-Item (Join-Path $out 'PCL.Launcher.exe') $program
Copy-Item $program "$root/dist/$name.exe" -Force
$files = @($program, "$root/README.md") +
    @('LICENSE', 'LICENCE.PCL.Launcher', 'LICENCE.PCL.Launcher.Core' | ForEach-Object { Join-Path $out $_ })
Compress-Archive -Path $files -DestinationPath "$root/dist/$name.zip" -Force
Get-Item "$root/dist/$name.*" | ForEach-Object { "$($_.Name)  $($_.Length)  $((Get-FileHash $_).Hash)" }
