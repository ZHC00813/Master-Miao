param([string]$TestSource,[string]$TestMain)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    $framework='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
    $system='System.Net.Http','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime'
    $references=@($system | ForEach-Object {"/reference:$framework/$_.dll"})
    $references+=@('ApplicationModel','Storage','Graphics','Media','Foundation','Globalization'|ForEach-Object {"/reference:C:/Windows/System32/WinMetadata/Windows.$_.winmd"})
    $references+=@('Core/MasterMiao.exe','MasterMiao.Pcb.dll','MasterMiao.Weld.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'|ForEach-Object {"/reference:app/$_"})
    $sources=@((Get-ChildItem src/*.cs).FullName)
    if($TestSource){$sources+=(Resolve-Path $TestSource).Path;$output="app/$TestMain.exe";$mode='/target:exe';$main=$TestMain}
    else{$output='MasterMiao.Workspace.exe';$mode='/target:winexe';$main='ReleaseLauncher'}
    & "$framework/csc.exe" /nologo /codepage:65001 /platform:x64 $mode "/main:$main" /win32icon:app/MasterMiao.ico "/out:$output" $references $sources
    if($LASTEXITCODE){throw '编译失败'}
    if($TestSource){Copy-Item app/MasterMiao.exe.config "$output.config" -Force}
}finally{Pop-Location}
