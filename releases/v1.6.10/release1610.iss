[Setup]
#ifdef Validation
AppId=MasterMiao.Verify1610
Uninstallable=no
UsePreviousAppDir=no
#else
AppId=MasterMiao.Workspace
#endif
AppName=喵师傅 Master Miao
AppVersion=1.6.10
DefaultDirName={localappdata}\Programs\MasterMiao
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\MasterMiao.ico
SetupIconFile=app\MasterMiao.ico
OutputDir=release
#ifdef Validation
OutputBaseFilename=Validation1610
#else
OutputBaseFilename=MasterMiao-1.6.10-Setup-x64
#endif
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
[Files]
Source: "app\jszip.min.js"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\开始示教.html"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\焊接体分组说明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Blankedge.SWHoleTools.BatchExporter.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Blankedge.SWHoleTools.BatchExporter.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Blankedge.SWHoleTools.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Cleanup-HoleTools.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Install-HoleTools.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "MasterMiao.Workspace.exe"; DestName: "MasterMiao.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.Pcb.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.PcbNative.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.PcbSwImport.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.StepMacro.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\MasterMiao.Weld.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\PCB单实体连接说明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Register-Addin.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\RenderDrawingPdf.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\SolidWorks.Interop.sldworks.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\SolidWorks.Interop.swconst.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\SolidWorks.Interop.swpublished.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\THIRD_PARTY_NOTICE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\Core\MasterMiao.exe"; DestDir: "{app}\Core"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app\PcbEngine\*"; DestDir: "{app}\PcbEngine"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app\PcbRuntime\*"; DestDir: "{app}\PcbRuntime"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app\SplitFaceColor.dll"; DestDir: "{app}"; Flags: ignoreversion
#ifndef Validation
[Icons]
Name: "{userprograms}\喵师傅"; Filename: "{app}\MasterMiao.exe"; IconFilename: "{app}\MasterMiao.ico"
Name: "{userdesktop}\喵师傅"; Filename: "{app}\MasterMiao.exe"; IconFilename: "{app}\MasterMiao.ico"

#endif






