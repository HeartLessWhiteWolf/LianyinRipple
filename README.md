<p align="center">
  <img src="docs/assets/banner.png" width="100%" alt="涟音 Ripple · 把喜欢的声音带进通话">
</p>

<h1 align="center">涟音 Ripple</h1>

<p align="center">
  <a href="src/Ripple.csproj"><img src="docs/assets/badge-source.svg" alt="源码版本 1.6.0"></a>
  <img src="docs/assets/badge-platform.svg" alt="Windows 11 x64">
  <a href="src/Ripple.csproj"><img src="docs/assets/badge-runtime.svg" alt=".NET 10 WPF"></a>
  <a href="LICENSE"><img src="docs/assets/badge-license.svg" alt="MIT License"></a>
</p>

<p align="center">
  <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/releases"><strong>下载发行版</strong></a>　·　
  <a href="#start">第一次使用</a>　·　
  <a href="#gallery">界面预览</a>　·　
  <a href="#transfer">换机与备份</a>　·　
  <a href="docs/CHANGELOG.md">更新记录</a>
</p>

**一边说话，一边把选定应用的声音分享给队友。** Ripple 是一款 Windows 桌面音效板，可以把本地音效、指定进程的声音和你的人声混到同一个麦克风输入。你可以只在耳机里试听，也可以把声音送进游戏或语音软件。

![总控台，集中管理应用共享、音效热键、通话变声、语音触发和音量](docs/assets/screenshot-dashboard.png)

> 本页对应 [**v1.6.0**](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/tag/v1.6.0)。从旧版升级时，请先退出托盘中的 Ripple 并备份数据。

## 下载与安装

适用于 **Windows 11 x64**。前往 [GitHub Releases](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases) 查看可用文件。第一次用，优先选带运行时的完整安装版。

| 你想怎么用 | 文件名特征 | 需要另装 .NET 10 桌面运行时 x64 |
| --- | --- | :---: |
| 按向导安装，带开始菜单入口 | `…-setup-x64.exe` | 否 |
| 解压运行，免安装主程序 | `…-portable-win-x64.zip` | 否 |
| 已有运行时，下载轻量安装包 | `…-setup-lite-x64.exe` | 是 |
| 已有运行时，直接解压 | `…-win-x64.zip`，不含 `portable` | 是 |

便携版请**完整解压**，在解压目录直接打开 `Ripple.exe`，保留随包的子目录。若发行页提供 `.sha256` 文件，可用 PowerShell 的 `Get-FileHash` 比对下载文件。更新前从托盘退出旧版并备份数据。

<a id="start"></a>
## 第一次使用

1. **先在本地试听。** 将一个 WAV 或 MP3 文件拖入「音效库」，在底栏选择「仅自己」，点击音效。其他格式取决于系统解码器，部分格式可借助 PATH 中的 FFmpeg 转码。
2. **让队友听到。** 结束通话后，在「偏好设置 → 发送麦克风」选择实体麦克风，点击「安装扩展」。RippleMic 需要管理员权限，安装时音频服务会短暂重启。游戏或语音软件也要选这只麦克风。仅本地播放和剪辑无需安装扩展。
3. **选择发送内容。** 将音效切到「自己和队友」或「仅队友」。要分享应用，进入「应用混音」选择正在发声的进程。「应用发送」控制队友听到的应用音量，独立于音效播放模式。
4. **随时停下。** 点击底栏「全部停止」，或使用默认组合键 `Ctrl + Alt + Pause`。它会停止共享、播放和语音监听等任务。如需阻止任何应用采集人声，请使用硬件静音。

| 场景 | 入口与操作 |
| --- | --- |
| 整理音效 | 在音效库标签栏点「＋」新建分组。拖动音效调整顺序，拖到分组标签移动音效，拖到星标标签收藏。分组标签可拖动排序，右键可重命名或删除。删除后音效移回「我的音效」。「最近播放」按播放时间排序。 |
| 浮动快捷栏 | 右键固定音效后打开置顶小窗。可调节音效发送音量、切换变声与耳返，点击齿轮调节透明度。 |
| 游戏中快速播放 | 总控台 → 设置热键。同屏管理音效、动作、全部停止和游戏发言键，已绑定的音效排在前面。关闭音效热键可暂时释放按键，原绑定保留。建议使用组合键，避免占用游戏单键。 |
| 只分享一个应用 | 应用混音 → 选择应用。采集包括子进程，浏览器的多个标签页可能共用进程。避免选择当前通话软件，以免回声。 |
| 调整人声 | 实时变声 → 选择音色，调整音高、均衡和混响，保存个人预设。戴好耳机再打开变声耳返，耳返音量只影响本地。 |
| 说出口令执行动作 | 语音触发 → 新建规则。先用测试模式确认识别，再开启正式监听。识别在本机运行，口令本身可能被队友听见。 |
| 剪出一段音效 | 录音与剪辑 → 滚轮缩放波形，拖出选区，按空格试听。`Ctrl + Z` 撤销，`Ctrl + Shift + Z` 重做。一次最多导出 10 分钟。 |

独占音频、受保护内容或绕过系统音效处理的应用可能无法采集或混入。发送声道取决于麦克风端点和通话软件。请只录制和分享有权使用的内容。

<a id="gallery"></a>
## 界面预览

使用测试音效库截取。点击图片可看原图。

| 音效库 · 按封面找声音 | 深色列表 · 一眼查看热键 |
| :--- | :--- |
| [![音效库网格](docs/assets/screenshot-library.png)](docs/assets/screenshot-library.png) | [![深色列表](docs/assets/screenshot-dark-list.png)](docs/assets/screenshot-dark-list.png) |
| **应用混音 · 独立调整发送音量** | **波形剪辑 · 试听选区** |
| [![应用混音](docs/assets/screenshot-mixer.png)](docs/assets/screenshot-mixer.png) | [![波形剪辑与播放头](docs/assets/screenshot-studio.png)](docs/assets/screenshot-studio.png) |

<details>
<summary>查看封面悬停与音效属性</summary>

| 悬停播放 | 单条音效的热键、封面与音量 |
| --- | --- |
| ![封面悬停](docs/assets/screenshot-cover-hover.png) | ![音效属性](docs/assets/screenshot-properties.png) |

</details>

<a id="transfer"></a>
## 换机与备份

**偏好设置 → 数据与诊断 → 导出备份**。请保存到 Ripple 数据目录之外。`.ripple.zip` 包括在库和垃圾箱的音频、封面、口令规则、音色、热键及设置。**备份未加密，不能当诊断报告公开分享。** 如果还在旧版，请先保留原数据目录。只含路径的音效列表无法代替完整备份。

在另一台电脑上选「从备份恢复」。请先备份目标电脑的音效库。恢复会停止正在进行的音频任务，校验通过后**替换列表和设置**。原音频仍留在磁盘，不会合并到新列表。

- 新格式用归档编号关联音效与口令，逐项检查 SHA-256 和媒体可读性。校验用于发现损坏，请只恢复可信来源的文件。
- 老格式里无法对应到音效的播放口令会被停用。请到「语音触发」重新关联。原监听设备不可用时会切回系统默认输出并提示重选。
- 备份最多含 50,000 个媒体文件，媒体总量上限 64 GiB，单条音频上限 4 GiB，单张封面和单份配置上限各 16 MiB。恢复期间请为临时文件和新副本预留空间。缺失素材、无法解码的文件和失去关联的播放口令可能阻止导出，请先修复引用。
- 新电脑需自行配置 RippleMic 和麦克风。已测试同机跨目录恢复，尚未在两台实体电脑之间实测。

## 隐私与本机数据

音频处理与口令识别无需登录。关闭窗口后若仍留在托盘，已开启的监听可能继续运行。

| 内容 | 默认位置 |
| --- | --- |
| 音效库索引、设置和上次保存的副本 | `%LOCALAPPDATA%\Ripple\library.json` 与 `library.json.bak` |
| 导入副本、录音和封面 | `%LOCALAPPDATA%\Ripple\` 下的 `Sounds`、`Recordings`、`Covers` |
| 麦克风扩展与短时发送缓冲 | `%ProgramFiles%\RippleMic\` |

导入会创建本地副本。移到垃圾箱后仍可还原，永久删除时只清理可确认由 Ripple 管理的副本。异常退出后，发送缓冲可能短暂保留最近的应用或音效采样。原始麦克风信号不写入这个缓冲。

**反馈问题时**，在「数据与诊断」点击「预览摘要」，检查后保存 JSON。摘要仅包含版本、系统构建号、数量、开关状态和内存用量等固定字段，排除文件名、路径、设备 ID、口令、按键和异常原文。保存不会自动发送。

## 从源码构建

需要 .NET 10 SDK、Visual Studio C++ x64 工具链和 Windows SDK。首次构建需联网获取依赖和离线语音模型，构建脚本会校验模型压缩包。

```powershell
.\build.ps1       # 生成 dist\Ripple\Ripple.exe 与配套文件
.\tests\run.ps1   # 先退出 Ripple，会播放测试音。默认不运行实机麦克风测试
```

[设计说明](docs/设计.md) · [技术依据](docs/技术依据.md) · [历史验收](docs/验收记录.md) · [当前进度](docs/待优化表.md) · [图标预览](docs/assets/icon-preview.png)

项目代码采用 [MIT 许可证](LICENSE)。第三方许可见 [NAudio](docs/NAudio-LICENSE.txt)、[TagLibSharp](docs/TagLibSharp-LICENSE.txt) 和 [离线语音组件](docs/Speech-LICENSE.txt)。
