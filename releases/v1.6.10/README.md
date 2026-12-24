# 喵师傅 1.6.10 · 原分辨率截图与本地试录

[下载 Windows x64 安装包](https://github.com/ZHC00813/Master-Miao/releases/download/v1.6.10/MasterMiao-1.6.10-Setup-x64.exe) · [校验值](SHA256SUMS.txt)

升级前请保存工作并关闭喵师傅。示教功能需要 Microsoft Edge WebView2 Runtime。

## 在副屏上截图

1. 在「人在回路」中选择录屏清晰度，点击「授权并检测麦克风」，或勾选「不录入声音」。
2. 点击「开始示教」，选择要操作的整个屏幕。若出现蓝框，点击刚才共享的屏幕确认位置。
3. 点击共享区的悬浮球或按页面显示的截图快捷键，拖动选框，按 Enter 保存或 Esc 取消。整屏共享时按显示器原分辨率截图，录屏清晰度单独设置。共享单个应用窗口时，截图来自窗口共享流。
4. 录制时「结束示教」显示深灰底白色粗体字。首次使用建议勾选「本地试录」，90 秒自动停止，结束后可查看视频大小和截图绘制耗时。

## 录制内容和数据处理

示教会记录共享区域的鼠标操作、当前窗口和支持的应用中打开的文档信息。整屏截图包含目标屏幕上当时可见的内容。请先收起敏感窗口和通知。

本地试录不会自动上传素材或生成在线总结。普通示教结束后会使用已配置的 DeepSeek 服务处理语音、抽帧、标注截图、活动记录及部分文档内容。截图工具中的在线翻译等操作会单独发送所选内容。请仅处理有权分享的资料。

## 构建和验证

此目录包含工作台源码、页面、安装脚本和回归测试。使用 Windows x64、.NET Framework 4.8、Node.js 和 Inno Setup 6。依赖沿用已安装的 1.6.10 运行时。将下方路径换成实际安装路径，在本目录运行。请勿提交安装目录的个人数据。

```powershell
$runtime = "$env:LOCALAPPDATA\Programs\MasterMiao"
$libs = 'Core','MasterMiao.ico','MasterMiao.exe.config','MasterMiao.Pcb.dll','MasterMiao.Weld.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll'
foreach ($name in $libs) { Copy-Item -LiteralPath (Join-Path $runtime $name) -Destination app -Recurse -Force }
.\build-workspace.ps1
node tests/capture-frame.cjs
node tests/teaching-package.cjs
.\build-workspace.ps1 tests/RecordingSmoke.cs RecordingSmoke
.\app\RecordingSmoke.exe
.\build-workspace.ps1 tests/CaptureRegression.cs CaptureRegression
.\app\CaptureRegression.exe
```

桌面测试会在显示器上短暂显示测试图，需可交互的 Windows 桌面和 OCR 语言包。试录测试使用生成的画面，不申请麦克风权限。打包时另需从干净的发布运行时补齐 release1610.iss 中列出的其余依赖，再运行 ISCC.exe release1610.iss。
