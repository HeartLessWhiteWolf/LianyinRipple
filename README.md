<p align="center">
  <img src="docs/assets/logo.png" width="76" alt="涟音 Ripple 图标">
</p>

<h1 align="center">涟音 Ripple</h1>
<p align="center"><strong>让声音，抵达想听的人。</strong></p>
<p align="center">Windows 11 本地音效库 · 指定应用混音 · 麦克风发送 · 录音剪辑</p>
<p align="center"><code>Windows 11 x64</code> &nbsp; <code>.NET 10 / WPF</code> &nbsp; <code>本机处理</code> &nbsp; <code>MIT</code></p>
<p align="center">
  <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/releases">下载发行版</a> ·
  <a href="#快速开始">快速开始</a> ·
  <a href="#界面预览">界面预览</a> ·
  <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/issues">反馈问题</a>
</p>

![涟音 Ripple：本地音效库、应用混音与麦克风发送](docs/assets/banner.png)

涟音 Ripple 把本地音效、指定应用的声音和你的麦克风原声汇入一处。可以只在耳机里听，也可以通过 **RippleMic** 发送给游戏或语音软件。主程序无需账号；音效、录音和处理结果保存在本机。

> **版本说明**：当前仓库源码标记为 **1.6.0**，包含仍在本地测试的功能。公开可下载的版本和安装包内容请以 [Releases](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases) 为准；下文标为「源码版」的功能不保证已进入公开发行版。

## 可以做什么

| 场景 | 功能 |
| --- | --- |
| **收集与播放** | 拖入音频或文件夹；收藏、分组、搜索、全局热键、独立音量、网格 / 列表视图。导入时保存本地副本，外部源文件移动后仍可使用。 |
| **分享指定应用** | 按进程及其子进程捕获音频，单独调节发送音量；不会退回到整个桌面的采集。 |
| **发送给队友** | RippleMic 将音效与共享应用混入绑定的实体麦克风；可按场景屏蔽原声。耳机监听保留立体声，发送端按麦克风格式下混。 |
| **录制与编辑** | 录制电脑输出或默认麦克风；波形选区、反向、淡入淡出、音量调整，导出 48 kHz / 16 位 WAV。 |
| **日常控制** | 总控台、电平、托盘、浮动快捷栏、全部停止、垃圾箱与还原。 |

**当前源码版还包含**离线普通话口令、实时 DSP 变声与耳返、音色管理、音效队列与批量整理、剪辑试听及完整备份 / 恢复。口令只匹配关键词，不做声纹鉴别；变声和口令监听默认关闭。完整状态见 [更新记录](docs/CHANGELOG.md)。

## 界面预览

以下是演示数据界面；设备名称已替换为示例名称。截图展示了基础布局，源码版部分页面和控件可能已有变化。

<table>
  <tr><td width="50%"><strong>总控台</strong><br><sub>共享应用、当前音效、发送与监听音量</sub></td><td width="50%"><strong>音效库</strong><br><sub>封面、分组、搜索与快捷播放</sub></td></tr>
  <tr><td><img src="docs/assets/screenshot-dashboard.png" alt="涟音总控台界面" width="100%"></td><td><img src="docs/assets/screenshot-library.png" alt="涟音音效库界面" width="100%"></td></tr>
  <tr><td><strong>录音与剪辑</strong><br><sub>波形选区与 WAV 导出</sub></td><td><strong>应用混音</strong><br><sub>选择要发送的应用</sub></td></tr>
  <tr><td><img src="docs/assets/screenshot-studio.png" alt="涟音录音剪辑界面" width="100%"></td><td><img src="docs/assets/screenshot-mixer.png" alt="涟音应用混音界面" width="100%"></td></tr>
</table>

<details><summary>更多界面：深色列表、封面悬停与音效属性</summary>

| 深色列表 | 封面悬停 | 音效属性 |
| --- | --- | --- |
| <img src="docs/assets/screenshot-dark-list.png" alt="深色列表视图" width="100%"> | <img src="docs/assets/screenshot-cover-hover.png" alt="封面悬停播放层" width="100%"> | <img src="docs/assets/screenshot-properties.png" alt="音效属性编辑" width="100%"> |

</details>

## 下载与安装

从 [GitHub Releases](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases) 选择对应版本。发布页若同时提供完整 / 轻量安装版和便携版：

| 包类型 | 使用方式 |
| --- | --- |
| **完整安装版** | 带 .NET 运行时；按向导安装，提供开始菜单和可选桌面快捷方式。 |
| **轻量安装版** | 需要先安装对应的 .NET 10 桌面运行时 x64。 |
| **自包含便携版** | 解压后运行 `Ripple/Ripple.exe`，无需安装主程序。 |
| **轻量便携版** | 同样需要 .NET 10 桌面运行时 x64。 |

**系统要求**：Windows 11 x64。主程序以普通用户权限运行；安装或更新 RippleMic 扩展时需要管理员权限。公开包当前没有 Authenticode 代码签名，Windows 可能显示「未知发布者」；请从项目发布页获取，并核对随包提供的 SHA-256 文件。

所有版本的数据默认保存在 `%LOCALAPPDATA%\Ripple`。更新前退出 Ripple，再运行新版安装程序或覆盖便携目录；卸载时本地数据默认保留。不要把便携包里的 `mic`、`speech`、`licenses` 子目录单独删除，具体文件以所下载包为准。

### 需要把声音发送到麦克风时

1. 打开「偏好设置」，选择要绑定的实体麦克风。
2. 点击「安装扩展」，按 UAC 提示继续。此操作会短暂重启 Windows 音频服务，请先结束通话。
3. 在游戏或语音软件中选择**同一只实体麦克风**作为输入设备。

扩展只绑定选中的设备，可在偏好设置中卸载。只使用音效库、耳机监听或录音剪辑时，无需安装扩展。

## 快速开始

**播放音效**：把音频拖进音效库，点击卡片播放。右键卡片可编辑名称、分组、封面、热键与音量；底栏选择「自己和队友」「仅自己」或「仅队友」。`Ctrl + F` 搜索，`Ctrl + Alt + Pause` 全部停止。

**分享应用**：到「应用混音」选择正在发声的应用进程，调整应用发送音量。目标进程退出后共享会结束。浏览器标签可能共用进程；不要选正在通话的软件，以免造成回声。受保护内容、独占音频或绕过系统音效的路径可能无法捕获。

**录音剪辑**：在「录音与剪辑」中录制，再调整波形选区、淡入淡出等参数，导出 WAV 或存入音效库。单次剪辑最长 10 分钟；请只录制有权使用的声音。

> **热键提示**：单独绑定字母、数字或空格这类普通键时，Windows 全局热键会让前台程序收不到该键。建议加上 `Ctrl` / `Alt` / `Shift`，或使用功能键。

## 隐私与本地数据

音效与录音在本机处理，不要求账号，也没有音频上传服务。源码版的「数据与诊断」可导出完整备份，恢复会替换当前列表与设置；跨目录离线测试已通过，跨电脑恢复尚未实测。诊断摘要会去除文件名、路径、设备 ID、口令和热键。

| 数据 | 默认位置 |
| --- | --- |
| 设置与索引 | `%LOCALAPPDATA%\Ripple\library.json` |
| 导入的音频副本 | `%LOCALAPPDATA%\Ripple\Sounds\` |
| 录音与剪辑 | `%LOCALAPPDATA%\Ripple\Recordings\` |
| 封面副本 | `%LOCALAPPDATA%\Ripple\Covers\` |
| RippleMic 扩展与短时发送缓冲 | `%ProgramFiles%\RippleMic\` |

RippleMic 的发送缓冲可能在异常退出后短暂保留最近的应用或音效采样；原始麦克风信号不写入该缓冲。软件静音和「全部停止」不能替代设备静音键：需要隐私保障时请使用设备静音。离线口令、耳返和变声按需开启，最小化到托盘时会保留已开启状态。

## 常见问题

<details><summary><strong>为什么队友听到的是单声道？</strong></summary>

发送路径跟随绑定麦克风的声道格式；单声道端点会把音效下混成单声道。耳机监听是独立的立体声路径。

</details>

<details><summary><strong>导入后删除原文件会影响音效库吗？</strong></summary>

不会。导入时 Ripple 在 `Sounds` 中保存独立副本。永久删除 Ripple 中的条目只清理这份副本，不会删除外部源文件。

</details>

<details><summary><strong>应用共享或录音没有声音？</strong></summary>

确认目标进程确实在发声、输入与输出设备选择正确，并检查软件是否使用独占或受保护音频。选择正在通话的软件可能带来回声。

</details>

<details><summary><strong>支持哪些音频格式？</strong></summary>

支持 WAV、MP3，以及 Windows 解码器可打开的格式；部分格式会尝试调用 PATH 中的 FFmpeg 离线转码。文件夹导入读取第一层。

</details>

## 从源码构建

需要 .NET 10 SDK、Visual Studio C++ x64 工具链与 Windows SDK。应用使用 C# / WPF；原生层负责进程回环采集和 RippleMic 用户态音频效果。首次构建离线语音组件时，脚本会从上游下载并校验模型；**运行时识别在本机完成**。

```powershell
.\build.ps1             # 构建原生组件并发布到 dist\Ripple
.\tests\run.ps1       # 关闭 Ripple 后运行回归测试
.\packaging\Release.ps1  # 生成发行包与校验文件
```

更多信息：[设计说明](docs/设计.md) · [技术依据](docs/技术依据.md) · [验收记录](docs/验收记录.md) · [更新记录](docs/CHANGELOG.md)。

## 许可

项目自有代码采用 [MIT 许可证](LICENSE)，© 2026 HeartLessWhiteWolf。NAudio、TagLibSharp 与离线语音组件适用各自的第三方许可，随对应发布包附带。欢迎通过 [Issues](https://github.com/HeartLessWhiteWolf/LianyinRipple/issues) 反馈问题。
