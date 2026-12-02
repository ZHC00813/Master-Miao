param(
    [Parameter(Mandatory=$true)][string]$RuntimeDir,
    [switch]$WithTests
)
$ErrorActionPreference='Stop'
$runtime=(Resolve-Path -LiteralPath $RuntimeDir).Path
$output=Join-Path $PSScriptRoot 'bin'
$core=Join-Path $output 'Core'
$null=New-Item -ItemType Directory -Path $core -Force
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$metadata=Join-Path $env:WINDIR 'System32/WinMetadata'
$libraries='MasterMiao.Pcb.dll','MasterMiao.Weld.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'
$refs=@('System.Net.Http','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime' | ForEach-Object {"/reference:$framework/$_.dll"})
$refs+=@('ApplicationModel','Storage','Graphics','Media','Foundation','Globalization' | ForEach-Object {"/reference:$metadata/Windows.$_.winmd"})
$refs+=@($libraries | ForEach-Object {"/reference:$runtime/$_"})
$refs+="/reference:$runtime/Core/MasterMiao.exe"
$sources=(Get-ChildItem -Path (Join-Path $PSScriptRoot 'src/*.cs') -File).FullName
$compiler=Join-Path $framework 'csc.exe'
& $compiler /nologo /codepage:65001 /platform:x64 /target:winexe /main:ReleaseLauncher "/win32icon:$runtime/MasterMiao.ico" "/out:$output/MasterMiao.Workspace.exe" $refs $sources
if($LASTEXITCODE){throw '示教工作台编译失败'}
if($WithTests){
    & $compiler /nologo /codepage:65001 /platform:x64 /target:exe /main:CaptureRegression "/out:$output/CaptureRegression.exe" $refs $sources (Join-Path $PSScriptRoot 'tests/CaptureRegression.cs')
    if($LASTEXITCODE){throw '截图测试编译失败'}
    Copy-Item -LiteralPath "$runtime/Core/MasterMiao.exe" -Destination $core
    foreach($name in $libraries){Copy-Item -LiteralPath "$runtime/$name" -Destination $output}
    Copy-Item -LiteralPath "$runtime/MasterMiao.exe.config" -Destination "$output/CaptureRegression.exe.config"
}
