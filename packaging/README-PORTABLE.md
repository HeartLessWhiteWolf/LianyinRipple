# 涟音 Ripple 1.3.0

Windows 11 x64 本地音效库、应用混音与麦克风发送。作者：HeartLessWhiteWolf。

完整说明、界面截图和更新记录：[github.com/HeartLessWhiteWolf/LianyinRipple](https://github.com/HeartLessWhiteWolf/LianyinRipple)

## 开始使用

- **自包含便携版**：已经自带 .NET 10 运行时。把整个文件夹放到一个固定位置，双击 `Ripple.exe` 即可。
- **轻量版**：需要系统已经安装 [.NET 10 桌面运行时（x64）](https://dotnet.microsoft.com/download/dotnet/10.0)，然后双击 `Ripple.exe`。

主程序以普通用户权限运行，不需要安装。只有使用「把声音送给队友」时才需要安装 RippleMic 麦克风扩展：在「偏好设置 → 发送麦克风」确认设备后点击「安装扩展」（需要一次 UAC，会短暂重启 Windows 音频服务，请先结束通话）。

## 目录结构

```text
Ripple.exe                 主程序（单文件）
mic\
  MicSetup.ps1             麦克风扩展安装 / 卸载脚本
  RippleMic.dll            用户态 COM / APO 扩展
licenses\                  第三方组件许可
README.md                  本说明
LICENSE                    MIT 许可证
```

`Ripple.exe` 已内置界面、音频引擎、NAudio、TagLibSharp 和原生进程捕获模块；运行时文件不再散落在目录里。

## 数据放在哪

所有版本都把数据保存在 `%LOCALAPPDATA%\Ripple`，不会写入程序目录：

- `library.json`：音效索引、设置、封面路径与外观
- `Sounds\`：导入的音频副本
- `Recordings\`：录音与另存到音效库的剪辑
- `Covers\`：内嵌或自定义封面副本

更新时退出 Ripple，直接用新版本替换程序文件即可，数据不受影响。不使用安装版时没有卸载步骤：在「偏好设置」里卸载 RippleMic 扩展后，退出托盘里的 Ripple 并删除整个文件夹即可；`%LOCALAPPDATA%\Ripple` 可自行保留或删除。

## 几个要点

- 耳机监听保留曲目的真实立体声和原始动态；发送给队友的音效是单声道下混，并单独做发送音量均衡和软限幅。单声道物理麦克风（如 PD200X）不能接收立体声，这是系统与设备的限制。
- 全局热键会独占按键：把数字、字母或空格单独设为热键后，其他程序无法再输入这个键。建议使用 `Ctrl / Alt / Shift + 键` 或 F1–F24。
- 当前版本没有 Authenticode 代码签名。Windows SmartScreen 出现「未知发布者」提示时，确认来源后选择「更多信息 → 仍要运行」。文件属性中的作者、公司、版权与注释是署名元数据。
- 本程序没有账号、广告或联网服务，不收集、不上传音频与录音。

## 许可

涟音 Ripple 自有代码采用 MIT 许可证，Copyright (c) 2026 HeartLessWhiteWolf。第三方组件继续适用各自的许可证（见 `licenses\`）。
