<p align="center">
  <img src="assets/Recall.png" width="88" alt="Recall 双箭头图标">
</p>

<h1 align="center">Recall for Windows</h1>

<p align="center">
  <strong>按下 <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>空格</kbd>，再按 <kbd>↑</kbd> <kbd>↓</kbd> <kbd>→</kbd>，终端就位。</strong>
</p>
<p align="center">
  <a href="https://github.com/niudalilili/Recall-Windows/releases/latest/download/Recall-Windows-x64.zip"><strong>下载 Windows x64 便携版</strong></a>
  · <a href="https://github.com/niudalilili/Recall-Windows/releases">版本记录</a>
  · <a href="使用说明.md">使用说明</a>
</p>

> **原作与授权**<br>
> 这是 [tropical-algae](https://github.com/tropical-algae) 开发的 macOS 启动器 [Recall](https://github.com/tropical-algae/Recall) 的**非官方 Windows 移植版**。本项目以 [原作 v1.0.0](https://github.com/tropical-algae/Recall/tree/v1.0.0) 为基础，由 [niudalilili](https://github.com/niudalilili) 使用 C# 和 WPF 重写，沿用 [Apache 2.0 许可](LICENSE)。

## 第一次呼出

1. 下载并解压 `Recall-Windows-x64.zip`，双击 `Recall.exe`。首次启动会打开指令管理页，关闭窗口后程序常驻系统托盘。
2. 在任意应用里按 <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>空格</kbd>。战备栏会出现在鼠标所在屏幕的右上角。
3. 依次按方向键。箭头逐个点亮，匹配成功后立即启动应用，无需回车。

<p align="center">
  <img src="assets/hud.png" width="340" alt="输入上、下后，终端和 Visual Studio Code 保持高亮，其他应用变暗">
  <br>
  <em>已输入 ↑ ↓，再按 → 打开终端，按 ← 打开 VS Code。</em>
</p>

按错方向会保留之前按对的部分。用 <kbd>Backspace</kbd> 或 <kbd>Delete</kbd> 撤销一步，用 <kbd>Esc</kbd> 收起。连续 5 秒没有输入，战备栏会自动关闭。

## 默认指令

| 应用 | 按键顺序 |
| --- | --- |
| 终端 | ↑ ↓ → |
| Visual Studio Code | ↑ ↓ ← |
| Microsoft Edge | ↓ → ↑ |
| 记事本 | ← ← ↓ ↑ |
| 媒体播放器 | ↑ → ↓ ↓ |
| 计算器 | → ↑ → |

首次启动会根据本机安装情况生成列表。默认显示最近使用的 5 条，所有启用的指令都能匹配。即使计算器没出现在前 5 条，也可以直接按 **→ ↑ →** 打开。

## 配置自己的战备栏

右键点击系统托盘里的黄色双箭头，选择「设置」。再次运行 `Recall.exe` 也会打开设置。

![Windows 版指令管理界面，展示应用、方向指令、启用开关和编辑操作](assets/settings.png)

- **添加应用**　点「新建指令」，搜索开始菜单，或选择、拖入 `.exe` 和 `.lnk` 文件。可以更换名称和图标。
- **录入按键**　每条指令支持 1 至 8 个方向键。设置页会提示重复和前缀冲突，停用的指令仍会保留按键。
- **调整顺序**　拖动列表左侧的手柄，在「通用设置」中选择「手动排序」或「最近使用」。
- **调整外观**　可设置显示数量、背景压暗、面板透明度、底栏文字和动画。如果快捷键已被占用，也可以在这里重新录制。

## 运行环境与数据

面向 Windows x64，依赖 .NET Framework 4.8 或更高版本。已在 Windows 11 x64 上验证，包含 100% 和 150% 缩放的双屏环境。便携包无需安装，程序未做代码签名。

程序离线运行，使用 Windows 的 `RegisterHotKey` 注册呼出快捷键。方向指令由获得焦点的战备栏接收。登录时自动启动默认关闭。

配置和自定义图标保存在 `%LOCALAPPDATA%\RecallWindows\settings.json`，同目录的 `settings.json.bak` 保留上一次保存的版本。恢复前请从托盘退出 Recall。

## 从源码构建

在 Windows 上安装包含 Roslyn 编译器的 .NET SDK。进入仓库根目录，用 PowerShell 执行以下命令。如果同一路径的程序正在运行，先从托盘退出。

```powershell
.\build.ps1
.\dist\Recall.exe
```

脚本使用系统自带的 .NET Framework 程序集，无需还原第三方包。运行时界面和图标均已嵌入可执行文件。

<details>
<summary>测试与源码结构</summary>

```powershell
.\build.ps1 -Test
.\build.ps1 -Live
```

- `-Test` 在 `artifacts` 下使用独立配置，检查指令、图标、设置保存与重载，并渲染界面。当前测试假定本机装有上表中的 6 个示例应用。
- `-Live` 需要交互式桌面和空闲的默认快捷键，请先退出 Recall。测试会短暂切换窗口焦点，检查输入、超时、缩放和应用启动。如果计算器未运行，会打开并关闭测试用的计算器窗口。

| 文件 | 用途 |
| --- | --- |
| `src/Core.cs` | 指令校验、候选列表和本地配置 |
| `src/Program.cs` | 托盘、单实例和全局快捷键 |
| `src/Overlay.cs`、`src/HudCard.cs` | 键盘输入、战备栏、动画和多屏定位 |
| `src/Shell.cs` | Windows 应用发现、启动、图标和自启选项 |
| `src/Settings.cs`、`src/General.cs`、`src/Editor.cs` | 设置和指令编辑 |
| `src/UI.cs`、`src/Theme.xaml` | 控件和样式 |

</details>

## 致谢与许可

感谢 [tropical-algae/Recall](https://github.com/tropical-algae/Recall) 提供原始设计和开源实现。方向指令的交互、战备栏布局和动效参考原作，Windows 版的 ICO 和 PNG 图标由原项目的 [Recall.icns](https://github.com/tropical-algae/Recall/blob/v1.0.0/Recall/Recall.icns) 裁切转换而来。

本仓库独立维护 Windows 版本，使用系统托盘、开始菜单和 Windows 应用启动接口。原作的完整提交编号和改动说明见 [NOTICE.txt](NOTICE.txt)，许可全文见 [LICENSE](LICENSE)。
