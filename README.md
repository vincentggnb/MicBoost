# MicBoost

[![Build & Release](https://github.com/vincentggnb/MicBoost/actions/workflows/build.yml/badge.svg)](https://github.com/vincentggnb/MicBoost/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-blue.svg)](https://www.microsoft.com/windows)

一个简约的 Windows 麦克风软件前级（Preamp）工具，Effectively Equalizer APO-style 的麦克风增益调节。

对麦克风信号做**软件增益**，可任意增加 dB、不依赖硬件增益上限，**不会修改扬声器 / 耳机音量**。

![MicBoost 界面](docs/screenshot.png)

## 功能特性

- **实时电平表**：对着麦克风说话时电平条跳动，直观确认麦克风检测成功、信号正在被放大
- **软件前级增益**：范围 -60 ~ +60 dB，可超过硬件上限；大号增益数字 + − / + / 归零快捷按钮
- **自动切换默认麦克风**：启动前级时把虚拟麦克风设为系统默认输入，微信 / 游戏 / 会议软件直接用默认设备就能听到放大后的声音，**无需手动切换**；停止前级或退出程序时自动恢复原来的设备。可在界面关闭此功能
- **全局热键**：默认 `F8` 开启前级、`F9` 关闭前级；支持单键与组合键，可在界面按键或手工输入绑定
- **简约深色界面**：紧凑布局，托盘驻留，配置保存在 `%AppData%\MicBoost\config.json`
- **开箱即用**：自包含单文件程序，目标电脑无需安装 .NET

## 工作原理

```
真实麦克风 → WASAPI 采集 → 软件增益 (+N dB) → 虚拟音频输出 (CABLE Input)
                                                        ↓
                                        系统默认输入 = CABLE Output（自动切换）
                                                        ↓
                                        应用从默认麦克风录音，听到放大后的声音
```

与 Equalizer APO 的 `Preamp:` 节点思路相同：在 PCM 数据上直接乘增益系数，而不是动硬件音量滑杆。因此 +20 dB / +30 dB 都能生效。本项目只处理**采集（capture）**端点，不会触碰任何播放设备。

## 安装

### 下载安装包（推荐）

前往 [Releases](https://github.com/vincentggnb/MicBoost/releases) 下载最新的 `MicBoost-Setup.exe`，双击安装。安装向导为简体中文，可选择安装路径、是否创建桌面快捷方式，并自带卸载器。

### 前提条件：VB-CABLE 虚拟音频驱动

MicBoost 的软件前级依赖 VB-CABLE 虚拟音频设备。

- **安装包已内置**：`MicBoost-Setup.exe` 首次安装时会**自动安装 VB-CABLE 驱动**（安装向导中可取消）。驱动安装后需要重启电脑才能生效。
- 安装过程中 Windows 可能弹出"是否安装此设备软件"的系统提示，请选择"安装"——这是 Windows 的安全机制，无法由安装包跳过。
- 安装完成后，录制设备列表里出现 `CABLE Output (VB-Audio Virtual Cable)` 即表示就绪。

VB-CABLE 由 VB-Audio Software 开发，属于 donationware（捐赠软件），本安装包按官方条款原样附带并标注出处，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。官网：<https://www.vb-cable.com/>

## 使用方法

1. 启动程序，确认「输入」是你的真实麦克风、「输出」是 `CABLE Input`，状态显示"运行中"。
2. 在增益框输入 `20`，点「应用增益」——虚拟麦克风里的声音已被放大 20 dB。
3. 保持「启动时自动把虚拟麦克风设为默认输入」勾选，应用会直接使用放大后的声音，**不用再改任何麦克风设置**。
4. 不想放大时按 `F9` 或点「停止前级」，默认麦克风会自动恢复成原来的设备。

## 从源码构建

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。在 Windows 上执行：

```bat
tools\build.bat
```

脚本会：发布自包含单文件程序 → 通过 NuGet 还原 Inno Setup 编译器 → 编译生成 `MicBoost-Setup.exe`。

也可以手动分步：

```bat
dotnet publish src/MicBoost/MicBoost.csproj -c Release -r win-x64 --self-contained true -o output/publish
```

GitHub Actions 会在 push 时自动验证构建；推送 `v*` 标签（如 `v1.4.1`）时自动编译安装包并发布到 Release。

## 项目结构

| 路径 | 说明 |
| --- | --- |
| `src/MicBoost/` | 源码（.NET 8 WinForms + NAudio 2.2.1） |
| `SoftwarePreamp.cs` | WASAPI 采集 → 浮点增益 → 虚拟输出的核心管线 |
| `DefaultDeviceSwitcher.cs` | 通过 IPolicyConfig 切换 / 恢复系统默认麦克风 |
| `LevelMeter.cs` | 自绘实时电平表 |
| `HotkeyCaptureDialog.cs` | 支持单键的热键绑定对话框 |
| `installer/MicBoost.iss` | Inno Setup 安装包脚本（含 VB-CABLE 静默安装集成） |
| `vendor/vbcable/` | VB-CABLE 原始驱动包（AS IS 分发，见 THIRD_PARTY_NOTICES.md） |
| `THIRD_PARTY_NOTICES.md` | 第三方软件声明与出处 |
| `tools/build.bat` | 一键构建脚本 |
| `.github/workflows/build.yml` | CI 构建与自动发布 |
| `docs/screenshot.png` | 界面截图 |

## 常见问题

**检测不到麦克风？**
确认麦克风已连接且未被禁用。早期版本曾因自写 COM 枚举类与 NAudio 冲突导致设备列表为空，现已全部改用 NAudio 统一枚举。

**应用里还是没有声音变化？**
确认「自动把虚拟麦克风设为默认输入」已勾选；个别软件若锁定了特定麦克风设备（不走系统默认），需在软件内手动选 `CABLE Output`。

**自动切换默认麦克风的原理？**
使用 Windows 未公开的 `IPolicyConfig.SetDefaultEndpoint` 接口。它在当前 Windows 10/11 上工作正常；若系统更新导致失效，可在系统声音设置里手动指定，或关闭此功能。

## 技术说明

- 设备枚举与音频处理基于 [NAudio](https://github.com/naudio/NAudio)，只枚举 `DataFlow.Capture` 的活动端点
- 增益在浮点样本上做乘法（`factor = 10^(dB/20)`），并做软限幅避免极端值
- 默认设备切换通过 `CoCreateInstance` 创建 `IPolicyConfig`（避免与 NAudio 的 COM 激活缓存冲突）

## 贡献

欢迎提交 Issue 和 Pull Request。提交代码前请确保 `dotnet build` 通过。

## 作者

- **vincentggnb** — 项目发起人与需求设计
- **WorkBuddy** — 程序开发、界面设计与实现

## 许可证

[MIT License](LICENSE) © 2026 vincentggnb & WorkBuddy

## 版本

1.4.4（修复切换麦克风时扬声器默认被联动改变；1.4.3 首次启动提示"无效果请重启"；1.4.2 安装完成可选择立即重启或稍后；1.4.1 修复安装包运行时常量错误；安装包内置 VB-CABLE 虚拟音频驱动，首次安装自动配置；完整第三方声明）
