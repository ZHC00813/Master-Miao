# 喵师傅 1.6.4 · 人在回路

在主窗口左侧打开「人在回路」，选择共享窗口或屏幕即可录制操作和讲解。设置中可直接按组合键，分别设置开始示教和截图快捷键。

收到截图指令后，喵师傅先冻结共享画面，再在原窗口显示蓝色选框。选区外变暗，拖动边角可调整范围。工具栏提供矩形、椭圆、箭头、画笔、马赛克、打点和橡皮。文字输入后可拖动、缩放、旋转和双击修改。还可滚动拼接长图、提取文字、翻译或钉图。截图功能可独立于微信使用。[截图操作与验收记录](截图交互与验收.md)

结束示教后自动开始转写，并复用 AI 助手已配置的 DeepSeek 密钥整理讲解和标注。导出的 ZIP 包含 PDF、Markdown、原始录制，以及本次示教保存的截图。

[下载 Windows x64 安装包](https://github.com/ZHC00813/Master-Miao/releases/download/v1.6.4/MasterMiao-1.6.4-Setup-x64.exe)。升级前请保存工作并关闭喵师傅。示教模块需要 Microsoft Edge WebView2 Runtime。

## 开发验证

在此目录使用 Windows PowerShell。将 `$runtime` 设为已安装的喵师傅 1.6.4 目录，其中应包含 `Core\MasterMiao.exe`。以下命令编译工作台和测试程序，分别检查工作台取帧和 Windows 原生窗口。

```powershell
.\build.ps1 -RuntimeDir $runtime -WithTests
node .\tests\capture-frame.cjs
.\bin\CaptureRegression.exe
```

原生测试在可交互的 Windows 桌面运行，OCR 测试使用本机语言包。追加 `--online` 可使用已配置的 DeepSeek 账户检查两张合成图的翻译和隐私区域识别。
