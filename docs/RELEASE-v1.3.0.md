## 涟音 Ripple v1.3.0

**把每一个声音，放到该出现的地方。**

涟音 Ripple 是一款面向 Windows 11 的本地音效库与应用混音工具：导入自己的音效和音乐，用一条热键或一次点击，把声音送进耳机、麦克风和队友的耳朵里。

### 本次更新

- **默认首页改为「总控台」**：当前音效、共享应用与三路音量电平一屏掌握。
- **封面与外观**：音效库优先读取音频内嵌的专辑封面，没有封面时统一显示音乐图标；「编辑音效」支持自定义封面、8 种图标与 8 种颜色；未指定颜色时波形取封面主色，并适应浅色 / 深色主题；悬停或播放时，封面上叠加半透明播放 / 暂停层。
- **旧库自动回填**：已有的音效库在首次启动时自动扫描内嵌封面，封面副本保存到 `%LOCALAPPDATA%\Ripple\Covers`。
- **音频链路**：耳机监听保留曲目的真实立体声与原始动态；发送给队友的音效下混为单声道，单独做发送音量均衡与接近满幅时的软限幅；剪辑导出保留单声道或双声道（48 kHz / 16 位 WAV）。
- **1.2 的全部改进**一并包含：导入 / 合并列表保存独立副本、垃圾箱与跨页批量删除、星标 / 最近播放 / 分组 / 搜索组合筛选、应用混音页重排、移除文字转语音。

### 下载选择

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `Ripple-1.3.0-setup-x64.exe` | 完整安装版（推荐） | 自带 .NET 10 运行时。安装到 `Program Files\Ripple`，创建开始菜单与可选桌面快捷方式，带卸载项；安装时需要一次 UAC。约 50 MB。 |
| `Ripple-1.3.0-setup-lite-x64.exe` | 轻量安装版 | 体积约 2.5 MB，需要目标电脑已安装 .NET 10 桌面运行时（x64）；缺失时会提示并可打开官方下载页。 |
| `Ripple-1.3-portable-win-x64.zip` | 绿色便携版 · 自包含 | 自带 .NET 10 运行时，解压后运行 `Ripple\Ripple.exe`，不写安装目录，不需要管理员权限。约 66 MB 压缩包，解压后约 166 MB。 |
| `Ripple-1.3-win-x64.zip` | 轻量便携版 | 约 0.8 MB，需要目标电脑已安装 .NET 10 桌面运行时。 |

每个发布包旁边都附有 `.sha256` 校验文件；可用 `Get-FileHash <文件> -Algorithm SHA256` 核对。

所有发布包都使用同一套清爽目录：根目录只有单文件 `Ripple.exe`、`README.md` 和 `LICENSE`，其余归入 `mic\`（MicSetup.ps1、RippleMic.dll）与 `licenses\`（第三方许可）。不再有满目录的 .NET 系统 DLL；安装版装好后的目录也是这个结构。

### 安装提示

- 三种版本都把音效库、封面、录音和配置保存在 `%LOCALAPPDATA%\Ripple`；升级会保留数据。卸载安装版时会默认保留数据，并询问是否移除已安装的 RippleMic 扩展。
- 要让队友听见 Ripple 的声音，需要打开「偏好设置 → 发送麦克风」，确认设备后点「安装扩展」。RippleMic 会注册一个用户态 COM / APO 扩展并短暂重启 Windows 音频服务，请先结束通话；它只绑定到所选的麦克风，不安装常驻服务。
- 本机实测的 PD200X 麦克风端点是单声道（48 kHz / 24-bit / 1 声道）。RippleMic 是原位 APO，无法改变声道数：**耳机监听是真实立体声，发送给队友的那一路是单声道下混**。立体声麦克风需要额外的虚拟声卡或内核驱动，不在本版本范围内。
- 1.3.0 未做 Authenticode 代码签名（没有证书），Windows SmartScreen 可能提示「未知发布者」。确认校验和后可选择「更多信息 → 仍要运行」。文件属性中的公司、版权与注释标明了作者 `HeartLessWhiteWolf`，这是署名元数据，不是证书签名。
- 热键是 Windows 全局热键：单独绑定数字 / 字母 / 空格等字符键会独占该键，前台程序无法再输入它。建议使用 `Ctrl / Alt / Shift + 键` 或 F1–F24；「放行原键」模式不在本版本中。

### 验证

- `tests/ui.log`：106 行 PASS（含 PASS ALL），覆盖音效库、封面与外观、悬停播放层、导入副本、垃圾箱、批量删除、热键、电平、立体声监听、发送端独立均衡与立体声剪辑。
- 立体声监听实测（左 440 Hz、右 1320 Hz，50% 监听）：`L440=0.00999 · L1320=0.00000 · R440=0.00000 · R1320=0.00999`；发送端独立均衡后 RMS `0.01024`，未均衡基准 `0.00700`，监听幅度未变。
- 发送总线隔离 `tests/isolation.log`：约 72–81 dB（随调度与相位波动）。
- 完整安装版与轻量安装版都已在本机做静默安装 → 安装后的 `Ripple.exe --verify` 全部通过 → 静默卸载验证：快捷方式与卸载项被清理，`%LOCALAPPDATA%\Ripple` 数据与已安装的 RippleMic 扩展保持不变（卸载询问的默认选项为保留）。

### 文档

- [README](https://github.com/HeartLessWhiteWolf/LianyinRipple#readme) · [更新记录](https://github.com/HeartLessWhiteWolf/LianyinRipple/blob/main/docs/CHANGELOG.md) · [设计说明](https://github.com/HeartLessWhiteWolf/LianyinRipple/blob/main/docs/设计.md) · [技术依据](https://github.com/HeartLessWhiteWolf/LianyinRipple/blob/main/docs/技术依据.md) · [验收记录](https://github.com/HeartLessWhiteWolf/LianyinRipple/blob/main/docs/验收记录.md)

由 HeartLessWhiteWolf 制作 · MIT License（第三方组件 NAudio / TagLibSharp 适用各自许可）。
