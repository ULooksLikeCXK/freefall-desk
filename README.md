<p align="center"><strong>简体中文</strong> · <a href="README.en.md">English</a></p>

![Freefall Desk，Windows 上的 Freefall 中文悬浮面板](docs/images/cover.png)

# Freefall Desk

> **致敬开源项目 Freefall** · [github.com/walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)
>
> Freefall Desk 的桌面自动化能力来自 Freefall。感谢 [walidboulanouar](https://github.com/walidboulanouar) 和每一位贡献者将这一出色的项目开源，让我们能在它的基础上为 Windows 用户打造中文图形界面。

**把一句中文变成可以先查看、再执行的桌面操作。** 按 <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F</kbd> 唤起面板，输入或说出任务，选好应用，就能先看操作步骤。想自己动手时，切到「引导」就能查看提示。

Freefall Desk 是社区独立开发的非官方 Windows 客户端。界面参考 macOS 版，用 C# 和 WPF 开发。当前界面为简体中文，运行时需单独安装官方 Windows 核心。

*An unofficial Windows GUI for Freefall with Chinese voice input, dry runs, step-by-step guidance and background actions. [Read the English guide →](README.en.md)*

[安装](#安装) · [第一次使用](#第一次使用) · [界面预览](#界面预览) · [模型与隐私](#模型与隐私) · [反馈问题](https://github.com/ULooksLikeCXK/freefall-desk/issues)

## 安装

需要 **64 位 Windows**、Windows PowerShell 和 .NET Framework 4.8。当前提供源码构建，脚本直接调用系统的 64 位 C# 编译器，无需 Visual Studio。

1. 从 [Freefall v0.4.0 发布页](https://github.com/walidboulanouar/freefall/releases/tag/v0.4.0) 下载 `Freefall-windows-x64.msi`，安装到默认目录 `%ProgramFiles%\Freefall`。
2. [下载本项目源码 ZIP](https://github.com/ULooksLikeCXK/freefall-desk/archive/refs/heads/main.zip) 并解压，或用 Git 克隆本仓库。在包含 `build.ps1` 的目录打开 PowerShell。
3. 运行以下命令，将客户端编译到当前用户的程序目录并启动。更新前请先从托盘退出旧版。

```powershell
$dest = Join-Path $env:LOCALAPPDATA 'Programs\FreefallDesktop'
.\build.ps1 -OutputFolder $dest
Start-Process (Join-Path $dest 'FreefallDesktop.exe')
```

以后可直接双击 `%LOCALAPPDATA%\Programs\FreefallDesktop\FreefallDesktop.exe`。右上角 **×** 会收起到托盘，点击橙色图标可以重新打开。要关闭程序，右键托盘图标选择「退出」。

## 第一次使用

保持默认的「本地快捷指令」，以下体验都不需要 API Key。

1. **先看离线演示。** 点击「离线演示」，观察五条指令依次完成。演示使用模拟桌面，不读取真实画面，也不向应用发送输入。
2. **试试引导。** 选择「引导」，输入 `全选`，按回车。面板会提示你按 `Ctrl + A`。这条本地指令不需要共享窗口。
3. **在记事本里预演。** 打开空白文档，选择「预演」和「记事本」，点击 `输入 你好` 示例，再按「开始」。核对共享范围并确认。程序会读取目标窗口，文档仍然是空白的。
4. **需要实际输入时**，先把光标放进空白文档，改选「后台操作」，再次检查目标并确认。运行中可点击「停止」。

| 模式 | 能做什么 | 共享范围 |
| --- | --- | --- |
| 预演 | 查看计划执行的操作，不发送点击或按键 | 应用窗口或整个主屏幕 |
| 后台操作 | 向支持的应用发送真实点击、文字或滚动，可能修改文件 | 仅指定应用 |
| 引导 | 给出说明，由你操作 | 本地快捷指令无需共享，模型引导可读取应用窗口或主屏幕 |

**Windows 限制**　Freefall 0.4.0 的 Windows 核心不支持 `drive` 模式，后台操作也不支持带修饰键的组合键。`查找`、`撤销`、`下一个标签页` 等指令请用预演或引导。多个窗口可能使用同一进程名，运行前请把目标窗口置前并隐藏敏感内容。

## 界面预览

| 输入任务与选择应用 | 深色模式 |
| :---: | :---: |
| ![浅色主面板，选择记事本并预演](docs/images/home.png) | ![深色主面板和本地快捷指令](docs/images/dark.png) |
| **离线演示的五步结果** | **模型与常规设置** |
| ![模拟桌面上完成五条指令](docs/images/demo.png) | ![模型设置，密钥栏为空](docs/images/settings.png) |

麦克风使用 Windows 本机语音识别，优先使用简体中文语音包。识别后可先编辑文字，按 `Enter` 提交，按 `Shift + Enter` 换行。历史页可展开查看过程，也能把旧任务填回输入框。

## 偏好与备注

在设置页底部可以直接告诉模型你的习惯。**全局偏好**（最多 5 条）随每个目标应用一起提供；**按应用备注**只在该应用作为共享范围时提供。每行一条，每条不超过 200 字；应用备注优先，与全局偏好合计每个应用最多 5 条。备注会作为「用户偏好」写进模型的提示，但不改变安全规则：发送、删除、付款和凭据确认照旧。备注仅在选择目标应用时附带，整屏模式不含备注（Windows 核心不上报前台应用）。

![设置页中的偏好与备注](docs/images/notes.png)

## 模型与隐私

- **本地指令**支持 `输入 你好`、`向上滚动`、`向下滚动`、`上一个标签页`、`下一个标签页`、`放大`、`缩小`、`撤销`、`全选` 和 `查找`。输入文字时在「输入」后留一个空格。
- **自由描述任务**需要支持图像的模型。点击齿轮，选择 OpenRouter、OpenAI、Anthropic、Google Gemini、Ollama、LM Studio 或自定义 OpenAI 兼容接口，填写模型 ID 和所需的密钥或地址。使用本地服务前先启动服务并加载模型。保存新服务会替换上一组配置。
- **确认共享前**请核对接收地址。使用远程模型时，即使是预演或引导，任务文字与所选画面也可能发送给服务商并产生费用。不要在任务中输入密码或密钥。
- **本机存储**位于 `%LOCALAPPDATA%\FreefallDesktop`。客户端通过 Windows 当前账户的 DPAPI 加密 `settings.dat` 和可选的 `history.dat`。偏好与备注随任务写入 `session\.freefall\app-notes.json` 供本地核心读取，该文件夹仅当前 Windows 账户可访问。历史默认仅在本次运行中可见，启用保存后最多保留 30 条，关闭保存会删除已存历史。`session` 目录供本地服务使用，请勿随问题报告上传。

## 开发与验证

在仓库根目录执行以下命令。默认构建输出到 `bin`，测试和界面预览需要已安装的官方核心，使用模拟桌面。

```powershell
.\build.ps1
.\test.ps1
.\bin\FreefallDesktop.exe --preview
```

`Panel.xaml` 和 `Panel.cs` 实现界面与交互，`Engine.cs` 负责启动核心、转换指令和保存配置，`Test.cs` 包含测试。预览图片生成在 `bin\preview`。模拟测试不覆盖真实应用操作或付费模型调用。

遇到问题时，请在 [Issues](https://github.com/ULooksLikeCXK/freefall-desk/issues) 中提供 Windows 版本、核心版本、所选模式和复现步骤。请先遮挡截图中的个人信息。

## 致谢与许可

感谢 [Freefall](https://github.com/walidboulanouar/freefall) 提供桌面自动化核心。Freefall Desk 由社区独立开发，采用 [MIT 许可证](LICENSE)。上游版权和许可声明见 [Freefall-LICENSE.txt](Freefall-LICENSE.txt)。
