<p align="center">
  <img src="docs/assets/logo.png" width="88" height="88" alt="涟音 Ripple 图标">
</p>

<h1 align="center">涟音 Ripple</h1>

<p align="center">
  <strong>把每一个声音，放到该出现的地方。</strong><br>
  Windows 11 本地音效库 · 应用混音 · 麦克风发送 · 录音与剪辑
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-11%20x64-5858E9?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11 x64">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10">
  <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/tag/v1.4.0"><img src="https://img.shields.io/badge/version-1.4.0-15936C?style=flat-square" alt="当前版本 1.4.0"></a>
  <img src="https://img.shields.io/badge/license-MIT-008E9F?style=flat-square" alt="MIT License">
</p>

<p align="center">
  <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4.0-setup-x64.exe"><strong>下载安装版</strong></a>
  · <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4-portable-win-x64.zip">下载绿色便携版</a>
  · <a href="#下载与安装">安装说明</a>
  · <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/issues">反馈问题</a>
</p>

<p align="center">
  <img src="docs/assets/banner.png" width="100%" alt="涟音 Ripple：本地音效库、应用混音、麦克风发送与录音剪辑">
</p>

涟音 Ripple 是一款为 Windows 11 打造的本地音效播放与混音工具。把喜欢的音效、音乐和录音拖进来，点一下卡片或按一个热键，就能让队友同时听见你和你的声音；也可以只把某个应用的声音分享出去，而不用共享整个桌面。

所有音频处理都在本机完成——不需要账号，不上传文件，也没有联网功能。

## 功能亮点

- **本地音效库** — 拖入音频或文件夹即可导入，支持 WAV、MP3 以及 Windows 解码器能打开的格式；部分格式可调用 PATH 中的 FFmpeg 离线转码。导入和合并列表都会保存独立副本，移动或删除外部原文件不影响已导入的声音。
- **封面与外观** — 优先读取音频内嵌的专辑封面；没有封面时统一使用音乐图标。右键「编辑音效」可自定义封面、图标和颜色，未指定颜色时卡片底色与波形会取自封面的主色。封面悬停或播放时叠加半透明播放 / 暂停按钮。
- **整理与检索** — 星标音效、最近播放、分组筛选和关键词搜索可以组合使用；支持网格 / 列表两种视图、收藏排序、每条音效独立音量与全局热键，每页最多显示 32 条。
- **应用混音** — 在「应用混音」顶部选择应用，Ripple 会捕获所选进程及其子进程的音频；应用本身仍按原方式在本地播放，不会叠放第二次。拖动「应用发送音量」可单独控制队友听到的应用音量。
- **麦克风发送** — 通过用户态音频处理对象 RippleMic，把音效与共享应用混入同一个发送麦克风，保留你的真实原声。开启「发送时屏蔽人声」后，只发送应用与音效；共享期间即使应用静音，也会保持屏蔽。
- **耳机真立体声** — 本地监听保留曲目的左右声道和原始动态；发送给队友的那一路下混为单声道，并单独做发送音量均衡与接近满幅时的软限幅。RippleMic 跟随采集设备的声道格式，单声道物理麦克风无法接收立体声。
- **录音与剪辑** — 录制默认电脑输出或默认麦克风；在波形上调整起止点、反向、淡入淡出和音量，导出 48 kHz / 16 位 WAV，保留原声道数。剪辑单次最长 10 分钟，录制会先保存为本地文件。
- **顺手的小工具** — 全局热键、`Ctrl + Alt + Pause` 全部停止、标题栏置顶、浮动快捷栏、托盘常驻与单实例唤回；关闭窗口可不打断后台播放和共享。
- **垃圾箱与撤销** — 移到垃圾箱会保留文件与外观设置，可随时还原；也支持跨页批量永久删除。永久删除只清理 Ripple 自己保存的副本，不会碰你的导入源文件。

## 界面一览

<table>
  <tr>
    <td width="50%" align="center"><strong>音效库</strong><br><sub>内嵌封面、统一音乐图标、主色波形与收藏筛选</sub></td>
    <td width="50%" align="center"><strong>总控台</strong><br><sub>当前音效、共享应用、三路音量与实时电平，一屏掌握</sub></td>
  </tr>
  <tr>
    <td><a href="docs/assets/screenshot-library.png"><img src="docs/assets/screenshot-library.png" width="100%" alt="涟音 Ripple 音效库：封面、音乐图标、自定义图标和主色波形"></a></td>
    <td><a href="docs/assets/screenshot-dashboard.png"><img src="docs/assets/screenshot-dashboard.png" width="100%" alt="涟音 Ripple 总控台：共享应用、当前音效、音量与电平"></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><strong>录音与剪辑</strong><br><sub>波形编辑、淡入淡出、反向与 WAV 导出</sub></td>
    <td width="50%" align="center"><strong>音效属性</strong><br><sub>自定义封面、8 种图标与 8 种颜色</sub></td>
  </tr>
  <tr>
    <td><a href="docs/assets/screenshot-studio.png"><img src="docs/assets/screenshot-studio.png" width="100%" alt="涟音 Ripple 录音与剪辑：快速录制和波形剪辑"></a></td>
    <td><a href="docs/assets/screenshot-properties.png"><img src="docs/assets/screenshot-properties.png" width="100%" alt="涟音 Ripple 音效属性：名称、分组、热键、封面、图标与颜色"></a></td>
  </tr>
</table>

<details>
<summary><strong>更多界面：深色列表、封面悬停播放、应用混音</strong></summary>
<br>
<table>
  <tr>
    <td width="50%" align="center"><strong>深色列表</strong><br><sub>六套主题色与浅色 / 深色 / 跟随系统模式</sub></td>
    <td width="50%" align="center"><strong>封面悬停播放</strong><br><sub>播放 / 暂停层叠加在封面上</sub></td>
  </tr>
  <tr>
    <td><a href="docs/assets/screenshot-dark-list.png"><img src="docs/assets/screenshot-dark-list.png" width="100%" alt="涟音 Ripple 深色列表视图"></a></td>
    <td><a href="docs/assets/screenshot-cover-hover.png"><img src="docs/assets/screenshot-cover-hover.png" width="100%" alt="涟音 Ripple 封面悬停播放层"></a></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><strong>应用混音</strong><br><sub>选择要分享的进程，调节应用发送音量</sub></td>
  </tr>
  <tr>
    <td colspan="2"><a href="docs/assets/screenshot-mixer.png"><img src="docs/assets/screenshot-mixer.png" width="100%" alt="涟音 Ripple 应用混音页面"></a></td>
  </tr>
</table>
</details>

## 下载与安装

| 版本 | 适合谁 | 需要 .NET 10 桌面运行时 | 大小 |
| --- | --- | --- | --- |
| **[完整安装版](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4.0-setup-x64.exe)** | 想一步装好，不关心目标电脑有没有 .NET；带开始菜单、可选桌面快捷方式与卸载项 | 不需要（自带运行时） | 约 50 MB |
| **[轻量安装版](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4.0-setup-lite-x64.exe)** | 已装 .NET 10 桌面运行时，想要一个很小的安装包 | 需要；缺失时会提示并打开官方下载页 | 约 2.5 MB |
| **[绿色便携版 · 自包含](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4-portable-win-x64.zip)** | 解压即用；放 U 盘或任意文件夹，不写安装目录 | 不需要（自带运行时） | 约 69 MiB 压缩包 |
| **[轻量便携版](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4-win-x64.zip)** | 已经安装 .NET 10 桌面运行时，想要一个极小的单文件程序 | 需要 | 约 0.8 MB |

**完整安装版** 推荐第一次使用的同学：下载后双击运行，按向导安装到 `Program Files\Ripple`（需要一次 UAC），然后从桌面或开始菜单打开。**轻量安装版** 只打包主程序，体积约 2.5 MB；检测不到 .NET 10 桌面运行时（x64）时会提示并可打开官方下载页面。

**绿色便携版** 解压后进入 `Ripple` 文件夹，双击 `Ripple.exe` 即可。主程序以普通用户权限运行，不需要安装。发布包已改为**单文件 `Ripple.exe` + 子文件夹**，不再是满目录散的 DLL：

```text
Ripple\
  Ripple.exe              主程序（自带运行时的版本约 166 MB）
  mic\
    MicSetup.ps1          麦克风扩展安装 / 卸载脚本
    RippleMic.dll         RippleMic 扩展
  licenses\               第三方组件许可
  README.md
  LICENSE
```

完整安装包装好后的目录也是同样的结构（另加卸载程序的小文件）。`Ripple.exe` 是单文件发布，首次启动时可能会稍等片刻解压原生组件。

**更新与数据**：四种版本都把配置、音效副本、封面和录音放在 `%LOCALAPPDATA%\Ripple`。更新时退出 Ripple，安装新版本或在旧目录上解压覆盖即可，音效库不受影响。卸载安装版时会询问是否一并移除 RippleMic 扩展与本地数据（默认保留数据）。

**关于签名**：当前版本没有 Authenticode 代码签名证书。Windows SmartScreen 可能提示「未知发布者」，可点击「更多信息 → 仍要运行」。文件属性里的公司、版权与注释显示了作者 `HeartLessWhiteWolf`，那是署名元数据，不是证书签名。

<details>
<summary>校验与下载链接</summary>

发行包均可从 [Releases](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/tag/v1.4.0) 下载，旁边附有 `.sha256` 校验文件：

```powershell
Get-FileHash .\Ripple-1.4-portable-win-x64.zip -Algorithm SHA256
```

- [安装版校验和](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4.0-setup-x64.exe.sha256)
- [轻量安装版校验和](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4.0-setup-lite-x64.exe.sha256)
- [绿色便携版校验和](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4-portable-win-x64.zip.sha256)
- [轻量便携版校验和](https://github.com/HeartLessWhiteWolf/LianyinRipple/releases/download/v1.4.0/Ripple-1.4-win-x64.zip.sha256)

</details>

### 麦克风扩展

要让队友听见 Ripple 播放的声音，需要绑定一次 RippleMic 麦克风扩展：

1. 打开「偏好设置」，在「发送麦克风」里确认要绑定的实体麦克风（例如本机的 PD200X）。
2. 点击「安装扩展」，按 UAC 提示继续——这一步会安装 COM / APO 注册并短暂重启 Windows 音频服务，请先结束通话并关闭会占用麦克风的应用。
3. 到游戏或语音软件里，把麦克风也选成同一个实体麦克风，而不是系统默认的通信设备或虚拟设备。

扩展只安装到当前选择的那一个麦克风，拒绝覆盖已有的流效果；它不会安装常驻服务。扩展的卸载也在「偏好设置」里完成。安装版卸载时也会询问是否一并移除扩展。

> 不用麦克风发送功能的同学不需要安装扩展——音效库、耳机监听、应用混音和录音剪辑都可以在普通用户权限下使用。

## 快速开始

### 让队友听见指定应用

1. 播放你有权共享的本地音频，打开「应用混音」，点击顶部「选择应用」。
2. 按进程名、窗口标题或 PID 搜索，例如「网易云音乐」或 `cloudmusic`；活跃音频进程会排在前面。
3. 选定后，横幅会显示应用名、PID 与实时电平；侧栏的绿点表示正在共享。用「应用发送音量」控制队友听到的响度。
4. 要保留自己说话的声音，请关闭「发送时屏蔽人声」；想加入音效，在底栏选择「双路」或「仅麦克风」。
5. 「停止共享」只断开应用；「全部停止」同时停止应用共享和音效。目标进程退出后共享自动结束，重新打开应用后需要再次选择。

Windows 捕获的是所选进程及其子进程。浏览器里的多个标签页可能共用一个进程；如果音乐软件有独立的播放进程，请选真正在发声的 PID。避免选择正在通话的软件，否则会把队友的声音传回去。受保护内容、独占音频或绕过系统音效的路径可能无法捕获；Ripple 不会回退到整桌面采集。

### 播放音效

- 单击卡片播放；播放中再次点击可按设置暂停 / 继续，空格也可暂停或继续。切换音效时上一条会停止。
- 右上角星标用于收藏。`Ctrl + F` 搜索，回车播放首项；顶部可切换「全部音效 / 星标音效 / 最近播放」，并与分组、关键词叠加筛选。
- 右键卡片可以改名、分组、设置全局热键、调单条音量、剪辑或移到垃圾箱。
- 底栏的耳机 / 麦克风 / 双路选择只影响音效，独立于应用共享；拖动进度条可跳转。
- 「自动按住游戏发言键」默认关闭。开启后会模拟按住你选的发言键（例如游戏里的 `T`），全部发送结束后松开；仅耳机播放不会触发。请选游戏专用键，并在切换窗口前先停止发送。

> **关于裸键热键**：Ripple 使用 Windows 全局热键（`RegisterHotKey`）。把数字、字母或空格这类按键单独设为热键时，它们会被系统交给 Ripple，**前台程序将收不到这个键**，聊天框里也打不出来。建议使用 `Ctrl / Alt / Shift + 键`，或 F1–F24 这类不负责文字输入的键。当前 1.4.0 暂不支持「放行原键」的旁听模式。

### 录音与剪辑

在「录音与剪辑」中点击「录制电脑声音」或「录制默认麦克风」，完成后保存到音效库。选择任意音效后，在波形区域调整起点 / 终点、反向、淡入淡出与音量，再「导出 WAV」或「另存到音效库」；单次剪辑最长 10 分钟，导出为 48 kHz / 16 位 WAV，保留原文件的单声道或双声道。只录制你获得授权的内容。

## 声音是怎么走的

```mermaid
flowchart LR
    APP["共享应用（进程树）"] -->|"进程回环采集"| MIX(("发送混音"))
    SFX["本地音效"] -->|"单声道下混"| MIX
    SFX -->|"立体声 · 原始动态"| HP["耳机监听"]
    MIX -->|"发送均衡 · 软限幅"| BUS["单声道共享缓冲"]
    BUS --> APO["RippleMic APO"]
    VOICE["你的麦克风原声"] --> APO
    APO --> GAME["游戏 / 语音软件"]
```

- 耳机监听走独立的立体声渲染路径，保留曲目本来的声场与动态；「发送音量均衡」只作用于发给队友的音效。
- 应用与音效在发送端合并后接近满幅时使用软限幅；开启「发送时屏蔽人声」会把麦克风原声静音，只留下 Ripple 的混音。
- RippleMic 是原位流效果，跟随采集端点的格式运行。本机 PD200X 端点是 48 kHz / 24-bit / 单声道，所以**发送给队友的一定是单声道下混**——不能把左右不同的立体声塞进单声道麦克风。要做到立体声麦克风需要额外的虚拟声卡或内核驱动，且语音软件通常仍按单声道处理。

## 隐私与数据

Ripple 没有账号、广告、统计或联网服务；不收集、不上传音频和录音。麦克风发送只在用户主动开启共享或播放时工作，测试与处理都在本机完成。

| 数据 | 位置 | 说明 |
| --- | --- | --- |
| 设置与音效索引 | `%LOCALAPPDATA%\Ripple\library.json` | 名称、分组、热键、封面路径、外观等 |
| 导入副本 | `%LOCALAPPDATA%\Ripple\Sounds\` | 导入和合并列表时保存的独立音频副本 |
| 录音与剪辑 | `%LOCALAPPDATA%\Ripple\Recordings\` | 录制和「另存到音效库」的 WAV |
| 封面缓存 | `%LOCALAPPDATA%\Ripple\Covers\` | 从音频提取或自定义选择的封面副本 |
| 麦克风扩展 | `%ProgramFiles%\RippleMic\` | RippleMic.dll、安装状态与 `bus.bin` |
| 发送缓冲 | `%ProgramFiles%\RippleMic\bus.bin` | 固定大小的短时缓冲（约 1.37 秒），正常停止时清零；异常退出后可能留有最近的应用或音效采样。**麦克风原始信号不写入此缓冲。** |

音频副本、封面和录音只留在你的电脑上。卸载主程序默认保留 `%LOCALAPPDATA%\Ripple`；只有显式确认后才会删除。扩展卸载会移除 RippleMic 的 COM / APO 注册、清理自建流效果并恢复端点原有效果；其他厂商的流效果与端点效果保持不变。

## 常见问题

<details>
<summary>为什么导入前还能播放，之后删掉原文件也没事？</summary>

导入和合并列表时，Ripple 会把音频复制到 `%LOCALAPPDATA%\Ripple\Sounds`；播放、封面提取和剪辑都使用这份副本。同名文件来自不同文件夹时也会分开保存，不会互相覆盖。

</details>

<details>
<summary>为什么设置了数字 / 字母热键，打字时打不出来？</summary>

因为它是系统级全局热键。没有 Ctrl / Alt / Shift 修饰的普通字符键会被系统交给 Ripple，前台应用收不到这个按键。请给热键加上修饰键，或改用 F1–F24 这类不输入文字的键；这是当前版本的已知限制，后续版本才会考虑「放行原键」的开关。

</details>

<details>
<summary>为什么队友听到的不是立体声？</summary>

发送端是单声道下混，这是 RippleMic 与单声道麦克风端点共同决定的：RippleMic 是原位 APO，不能改变采集声道数，Windows 在单声道端点上只提供单声道采集流。耳机监听则是独立的立体声输出，保留原始动态，不受此限制。

</details>

<details>
<summary>Windows 提示未知发布者 / SmartScreen 拦截怎么办？</summary>

当前发布包未使用受信任的代码签名证书签名。确认校验和之后，点击「更多信息 → 仍要运行」即可。若希望公开发布时显示「已验证的发布者」，需要购买代码签名证书或使用 Microsoft Trusted Signing；自签名证书在别人电脑上默认不受信任。

</details>

<details>
<summary>没有封面 / 封面不显示？</summary>

Ripple 优先读取音频内嵌的专辑封面；没有内嵌图的音频使用统一的音乐图标。旧音效库会在新版本首次启动时自动扫描一遍内嵌封面。你也可以在「编辑音效」中自己选择图片（PNG / JPG / BMP / GIF），副本会保存到 `Covers` 目录。

</details>

<details>
<summary>支持哪些格式？</summary>

WAV、MP3，以及 Windows 解码器能打开的 AAC、M4A、FLAC、WMA、MP4、OGG、OPUS、AIFF 等；部分格式会尝试调用 PATH 中的 `ffmpeg` 离线转码。文件夹导入只读取第一层。不支持的内容会给出提示，不会写入损坏的条目。

</details>

<details>
<summary>录音或应用共享没有声音？</summary>

先确认播放源确实在发声、所选进程就是正在发声的 PID，并检查游戏或语音软件的输入 / 输出设备是否选中了同一只 PD200X 麦克风。应用若使用独占音频、受保护内容或绕过 Windows 音效路径，可能无法捕获；Ripple 不会退回到全桌面录音。共享时出现回声，通常是因为选到了正在通话的软件。

</details>

## 1.4 使用提示

- 切换监听设备时，应用共享会继续。原设备不可用时，耳机监听会尝试切换到系统默认输出，可能从扬声器播放。
- 导入过程中按 Esc 可取消本次导入，并停止当前播放与共享。FFmpeg 对单个文件的转码超时为两分钟。
- 配置写入采用后台排队与原子替换，上一份保存在 library.json.bak。无法解析的配置会保留为 library.json.bad-*。备份不包含音频本体。
- 开启屏蔽人声后，独立线程在混音短暂停顿时补静音。整个应用退出、被挂起或发送通道断开后，扩展仍会恢复麦克风原声。需要持续静音时，请使用设备静音键。
- 正向剪辑按块处理。倒放使用临时磁盘空间，完成后自动释放。

## 技术栈与构建

- **应用**：C# / WPF（.NET 10，x64），NAudio 2.2.1 负责音频编解码、采集、重采样与设备枚举，TagLibSharp 2.3.0 负责读取内嵌封面。
- **原生层**：`RippleCapture.dll` 通过 Windows Application Loopback 按进程树采集音频；`RippleMic.dll` 是用户态 COM / APO 流效果，读取单写多读的共享发送缓冲，断流时透明直通原声。原生 DLL 以 `/MT` 静态链接运行库。
- **界面**：自绘 WPF 控件、浅色 / 深色 / 跟随系统主题与 6 套配色；卡片封面、主色波形和电平动画都支持关闭动效。

从源码构建需要 Visual Studio C++ x64 工具链、Windows SDK 与 .NET 10 SDK。根目录运行：

```powershell
.\build.ps1          # 原生 reader 测试 + Release 发布到 dist\Ripple
.\tests\run.ps1      # 关闭 Ripple 后运行独立回归测试
.\packaging\Release.ps1   # 构建两种便携包、两种安装版和 SHA-256 校验文件
```

`tests\run.ps1 -Microphone` 会在已安装的 RippleMic 扩展上发送低音量合成测试音，需要先关闭所有通话软件。安装包脚本在 `installer\Ripple.iss`，用 Inno Setup 6 编译；完整说明见 [设计说明](docs/设计.md)、[技术依据](docs/技术依据.md) 与 [验收记录](docs/验收记录.md)。

```text
src/          WPF 主程序、音频引擎、导入与界面
native/       C++ 进程捕获与 RippleMic APO
assets/       应用图标与原创示例音效生成脚本
docs/         设计、技术依据、验收记录与 README 素材
tests/        自动化回归、fixtures 与测试输出
installer/    Inno Setup 安装包脚本与中文语言文件
```

## 更新记录

详见 [docs/CHANGELOG.md](docs/CHANGELOG.md)。

- **1.4.0** — 发送保护与监听故障隔离、后台预读、分块剪辑、配置备份恢复、可取消导入和有容量上限的缓存。测试工具已移出正式程序。
- **1.3.0** — 总控台设为默认首页；音效库支持内嵌封面、自定义封面 / 图标 / 颜色、封面主色波形与悬停播放层；耳机监听改为真立体声，发送端独立均衡与软限幅；剪辑保留双声道。
- **1.2** — 导入与合并保存独立副本；垃圾箱、还原与批量删除；星标 / 最近播放 / 分组筛选；移除文字转语音。
- **1.1** — 实时暂停图标、自动按住游戏发言键、实时电平、底部运输条与总控台。
- **1.0** — 初始版本：本地音效库、进程混音、RippleMic 麦克风发送、录音与剪辑。

## 许可

涟音 Ripple 自有代码采用 [MIT 许可证](LICENSE)，Copyright (c) 2026 HeartLessWhiteWolf。

第三方组件继续适用各自的许可证：[NAudio](https://github.com/naudio/NAudio) 2.2.1（MIT）、[TagLibSharp](https://github.com/mono/TagLibSharp) 2.3.0（LGPL-2.1），许可文件随发布包附在程序目录。Windows 端参考了 Microsoft Application Loopback 示例和 Onion Board 关于 COM 聚合的实现说明；本项目使用 Windows SDK 接口独立实现，未附带其二进制文件，也未分发 Soundpad 的程序或素材。

<p align="center">
  由 <strong>HeartLessWhiteWolf</strong> 制作 · <a href="https://github.com/HeartLessWhiteWolf">GitHub</a> · <a href="https://github.com/HeartLessWhiteWolf/LianyinRipple/issues">提交 Issue</a>
</p>
