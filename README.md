# 录屏增强版 · ScreenRecorder for Windows

一个中文悬浮录屏工具，适用于 64 位 Windows 10 / 11。在 Windows 11 上测试过。视频保存为 H.264 MP4，目标帧率为 30 fps。

**[下载 Windows 版 EXE](https://github.com/wojiaowangyiyi/ScreenRecorder-Windows/releases/latest/download/ScreenRecorder.exe)** · [版本记录与校验值](https://github.com/wojiaowangyiyi/ScreenRecorder-Windows/releases) · **[下载 macOS 版 ZIP](https://github.com/wojiaowangyiyi/ScreenRecorder-Windows/releases/download/v1.0.0/ScreenRecorder-macOS.zip)**

## 快速开始

1. 双击 ScreenRecorder.exe。首次运行会在本机的 %LOCALAPPDATA%\ScreencapWin 解压 FFmpeg，无需另装 Python。
2. 在「录制范围」选择显示器、自定义区域或跟踪软件窗口。
3. 按需开启「放大镜」和音频。新用户默认静音。
4. 点击「录制」，可随时暂停、继续。点击「停止」后等待保存完成。

默认保存到桌面的 Screencap 文件夹。首次点击「目录」可选保存位置，之后左键打开、右键更改。拖动计时器可移动工具条，点击减号可折叠。

## 录制范围和鼠标效果

| 选项 | 操作 |
| --- | --- |
| 显示器 | 选择要录制的屏幕，按原始像素采集 |
| 自定义区域 | 输入左上角坐标和宽高，或用鼠标拖框。按 Esc 取消框选。奇数宽高会补齐至偶数 |
| 跟踪软件窗口 | 勾选一个或多个已打开的窗口。切换到已选窗口时自动跟随，切到其他软件时保留上一个已选窗口的画面 |
| 放大镜 | 可选 2、3、4 倍。半透明圆形放大镜跟随指针，效果会写入成片 |
| 声音 | 静音、系统声音、麦克风、系统声音与麦克风混录 |

## 使用提示

- 窗口模式以开始时的窗口尺寸为画布，比例不同时等比缩放并留边。所有选中窗口最小化时显示等待提示，关闭全部选中窗口会结束录制。
- 部分受保护或使用硬件加速的窗口可能黑屏。普通应用可改用区域录制，区域内的遮挡物也会被录下。
- **窗口选择只限制画面。** 系统声音会采集默认播放设备上的所有软件声音。录制前请检查音频设置和隐私内容。
- 录制期间会在保存目录写入临时视频和未压缩音频，请预留磁盘空间。异常中断时可检查 .tmp_ 开头的目录。
- 程序未进行数字签名。可用 PowerShell 的 Get-FileHash 核对下载文件与对应版本的 SHA-256。

## 从源码构建

在安装了 .NET Framework 4.8 的 64 位 Windows 上，在项目根目录运行 PowerShell 命令：

~~~powershell
.\build.ps1
~~~

脚本使用系统自带的 C# 编译器，下载并校验固定版本的依赖，输出到 build\ScreenRecorder.exe。已校验的依赖可以在 build 目录中重复使用。

## 第三方组件

- [NAudio 1.10.0](https://github.com/naudio/NAudio/tree/v1.10.0) 负责 WASAPI 音频采集，见 [MIT 许可](licenses/NAudio.txt)。
- [imageio-ffmpeg 0.6.0](https://pypi.org/project/imageio-ffmpeg/0.6.0/) 提供 Windows x64 wheel，见 [BSD 许可](licenses/imageio-ffmpeg.txt)。
- 其中的 FFmpeg 7.1 Essentials 是 [Gyan.dev](https://www.gyan.dev/ffmpeg/builds/) 提供的独立程序，本项目未修改它，通过子进程调用。见 [GPL v3](licenses/FFmpeg-GPLv3.txt)、[FFmpeg 7.1 源码](https://github.com/FFmpeg/FFmpeg/tree/n7.1) 和 [构建工具](https://github.com/m-ab-s/media-autobuild_suite)。使用解压出的 ffmpeg-7.1.exe -version 可查看配置。

上述许可分别适用于对应的第三方组件。
