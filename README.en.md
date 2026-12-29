<p align="center"><a href="README.md">简体中文</a> · <strong>English</strong></p>

![Freefall Desk for Windows with the dark task panel open](docs/images/cover.png)

# Freefall Desk

> **Built on Freefall** · [github.com/walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)
>
> Freefall powers the desktop automation in Freefall Desk. Thank you to [walidboulanouar](https://github.com/walidboulanouar) and everyone who contributed to Freefall. By sharing your work as open source, you made it possible for us to build a Chinese-language interface for Windows.

**Preview a desktop task before you let it run.** Press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F</kbd>, type or dictate a task, and choose an app. You can review the steps, run supported actions in the background, or follow the instructions yourself.

Freefall Desk is an unofficial Windows client developed by the community. Its compact C# and WPF interface takes inspiration from the macOS app. **The interface is currently in Simplified Chinese.** This guide pairs each action with its Chinese label. Install the official Windows core separately.

[Install](#install) · [First run](#first-run) · [Screenshots](#screenshots) · [Models and privacy](#models-and-privacy) · [Report an issue](https://github.com/ULooksLikeCXK/freefall-desk/issues)

## Install

Use **64-bit Windows**, Windows PowerShell and .NET Framework 4.8. The build script uses the system’s 64-bit C# compiler. You can build from source without Visual Studio.

1. Download `Freefall-windows-x64.msi` from the [Freefall v0.4.0 release](https://github.com/walidboulanouar/freefall/releases/tag/v0.4.0). Install it in the default location, `%ProgramFiles%\Freefall`.
2. [Download the source ZIP](https://github.com/ULooksLikeCXK/freefall-desk/archive/refs/heads/main.zip) and extract it, or clone this repository. Open PowerShell in the folder containing `build.ps1`.
3. Run the commands below to build and start the client for your Windows account. When updating, quit the previous instance from the system tray first.

```powershell
$dest = Join-Path $env:LOCALAPPDATA 'Programs\FreefallDesktop'
.\build.ps1 -OutputFolder $dest
Start-Process (Join-Path $dest 'FreefallDesktop.exe')
```

To launch it again, open `%LOCALAPPDATA%\Programs\FreefallDesktop\FreefallDesktop.exe`. The **×** button hides the panel. Click the orange tray icon to bring it back, or right-click and choose **退出** to quit.

## First run

Leave the default local command provider selected. None of these examples requires an API key.

1. **Run the offline demo (离线演示).** Watch five steps complete on a simulated desktop. The demo reads no real screen and sends no input to your apps.
2. **Try Guide (引导).** Paste `全选` and press Enter. The panel explains how to select all with `Ctrl + A`. This local guide works without sharing a window.
3. **Preview typing in Notepad.** Open a blank document. Choose **预演** and **记事本**, click the `输入 你好` example, then click **开始**. Review and confirm the sharing prompt. The core reads the window and leaves the document blank.
4. **To actually type**, place the caret in the blank document, select **后台操作**, check the target again and confirm. Click **停止** to stop a running task.

| Mode | What happens | What you share |
| --- | --- | --- |
| Dry run · 预演 | Review steps without sending clicks or keystrokes | One app or the primary screen |
| Background · 后台操作 | Click, type or scroll in a supported app. Actions can modify files | One app only |
| Guide · 引导 | Follow instructions and perform each action yourself | Nothing for built-in commands. Model guidance can use one app or the primary screen |

**Windows limits** — Freefall 0.4.0 for Windows does not support `drive` or background shortcuts with modifier keys. Use Dry run or Guide for commands such as Find, Undo and Next tab. The picker identifies apps by process name. If several windows match, bring the intended one to the front and hide sensitive content before confirming.

## Screenshots

| Task input and app selection | Dark theme |
| :---: | :---: |
| ![Light panel targeting Notepad in dry-run mode](docs/images/home.png) | ![Dark panel with built-in Chinese commands](docs/images/dark.png) |
| **Five-step offline demo** | **Provider and general settings** |
| ![Completed demo on a simulated desktop](docs/images/demo.png) | ![Provider settings with an empty API key field](docs/images/settings.png) |

Dictation uses Windows speech recognition and prefers the Simplified Chinese speech pack. You can edit the transcript before pressing `Enter` to submit. Use `Shift + Enter` for a new line. The history panel lets you inspect previous steps or reuse a prompt.

## Preferences and notes

At the bottom of the settings page you can tell the model about your habits. **Global preferences** (up to 5 lines) are supplied with every target app; **per-app notes** are supplied only when that app is the shared target. Write one note per line, up to 200 characters each. App notes come first and share a cap of 5 lines per app with the global preferences. Notes reach the model as “the user’s preferences” and never change the safety rules: sends, deletes, payments and credential confirmations still apply. Notes are attached only when a target app is selected; whole-screen runs carry none, because the Windows core does not report the frontmost app.

![Preferences and notes in the settings page](docs/images/notes.png)

## Models and privacy

- **Built-in commands** include `输入 你好` (type “你好”), `向上滚动` / `向下滚动` (scroll up or down), `上一个标签页` / `下一个标签页` (previous or next tab), `放大` / `缩小` (zoom in or out), `撤销` (undo), `全选` (select all) and `查找` (find). Keep the space after `输入` when replacing the sample text.
- **Free-form tasks** require a vision-capable model. Open the gear menu, choose OpenRouter, OpenAI, Anthropic, Google Gemini, Ollama, LM Studio or a custom OpenAI-compatible endpoint, and enter the model ID and any required credentials or URL. Start local servers and load the model first. Saving a new provider replaces the previous configuration.
- **Before sharing**, check the destination in the confirmation dialog. A remote provider may receive your task text and selected screen content and may charge for requests, including dry runs and guidance. Keep passwords and API keys out of prompts.
- **Local storage** lives in `%LOCALAPPDATA%\FreefallDesktop`. Windows DPAPI protects `settings.dat` and optional `history.dat` under your Windows account. Preferences are written to `session\.freefall\app-notes.json` for the local core to read; only your Windows account can access that folder. History stays in memory by default. Enabling persistence keeps up to 30 tasks. Turning it off deletes saved history. Keep the local service’s `session` directory out of bug reports.

## Development and testing

Run these commands from the repository root. The default build goes into `bin`. Tests and screenshot generation use the installed official core with a simulated desktop.

```powershell
.\build.ps1
.\test.ps1
.\bin\FreefallDesktop.exe --preview
```

`Panel.xaml` and `Panel.cs` implement the interface. `Engine.cs` launches the core, translates commands and stores preferences. `Test.cs` contains the tests. Preview images appear in `bin\preview`. Simulated tests do not exercise real applications or paid model calls.

When [reporting an issue](https://github.com/ULooksLikeCXK/freefall-desk/issues), include your Windows version, core version, task mode and steps to reproduce. Redact private information from screenshots.

## Credits and license

Thanks to [Freefall](https://github.com/walidboulanouar/freefall) for the desktop automation core. Freefall Desk is a community project under the [MIT License](LICENSE). The [upstream license](Freefall-LICENSE.txt) preserves the original copyright notice.
