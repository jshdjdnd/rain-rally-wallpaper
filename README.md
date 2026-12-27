# 雨林拉力 · 桌面壁纸

**[下载 Windows 单文件版](https://github.com/jshdjdnd/rain-rally-wallpaper/releases/latest/download/RainRally.exe)**　·　[发行记录和文件校验值](https://github.com/jshdjdnd/rain-rally-wallpaper/releases/latest)　·　[自己开一圈](https://nathanlamb.dev/rally/)

## 把这句话发给能操作电脑的 AI

> 请按 https://github.com/jshdjdnd/rain-rally-wallpaper 的说明，在我的 Windows 电脑上下载并校验最新版 RainRally.exe，启动实时自动驾驶壁纸，确认右下角的网格滑杆可以从 0% 拖到 100%，不要设置开机启动。

## 自己装只要两步

1. 点击上面的「下载 Windows 单文件版」。保存一个 **RainRally.exe** 就够了，无需安装 Git、Python 或壁纸软件。
2. 双击打开，回到桌面。车会在图标后面行驶，默认静音。点右下角的小喇叭，就能听到引擎声。点击控制台右侧的 **退出** 就能恢复原桌面。再次双击同一个 EXE 也可以退出。

适用于 Windows 10 / 11 x64 的主屏幕，需要 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。程序没有数字签名，下载后可以在发布页核对 SHA-256。无需修改系统壁纸或开机启动设置。

![同一辆车，左侧显示三维网格，右侧显示实际渲染](docs/compare.jpg)

## 桌面右下角能做什么

<img src="docs/compare_panel.png" width="555" alt="网格比例滑杆、静音按钮、播放速度、收起和退出">

| 操作 | 效果 |
| --- | --- |
| 网格滑杆 | 从 0% 的完整渲染拖到 100% 的完整线框。中间位置是左边线框、右边渲染，双击滑杆居中 |
| 小喇叭 | 带叉是静音，点击开启引擎声，再点关闭。只控制壁纸本身的声音。每次重新启动默认静音 |
| 1× | 选择 0.5、0.75、1、1.25、1.5 或 2 倍播放速度 |
| 左边六个点 | 按住拖到桌面的其他位置 |
| 小箭头 | 收起面板，点击小图标展开 |
| 退出 | 停车并关闭壁纸，显示之前的桌面背景 |

面板不见了，可以在任务栏通知区域右键山路图标，选「把开关放回右下角」。

| 渲染 | 网格 |
| --- | --- |
| ![雨林道路](docs/render.jpg) | ![三维线框](docs/mesh.jpg) |

## 车是在自己开，还是在放录像

- **实时自动驾驶**会打开 Nathan Lamb 的 [Wet Forest Rally](https://nathanlamb.dev/rally/)，选择网页内置的 Watch it drive。只有圈速开始走动，画面才会切到实时驾驶。网格和对比功能使用网页自带的显示选项。
- **本地循环**播放随程序提供的 40 秒实机录像，音轨来自游戏实录，只保留车声。首次加载、网站暂时不可用时会先显示录像并等待重试。录像可以开关声音、调整速度，无法改变网格比例。右键托盘图标可以固定为离线模式，减少显卡负担。
- 速度设置改变画面播放节奏。不会把一条固定赛道变成无限生成的道路。电脑进入睡眠或关机时会停下。
- 如果网页改版或连接不稳定，实时模式可能暂时不可用。右键托盘图标查看实际模式。想自己控制方向，可以去原网页选择 Drive。

## 给电脑助手的部署步骤

1. 确认当前系统为 Windows x64。向 [GitHub 最新正式发布接口](https://api.github.com/repos/jshdjdnd/rain-rally-wallpaper/releases/latest) 获取元数据，只选择名为 `RainRally.exe` 的附件。无需克隆源码或使用管理员权限。
2. 下载到用户可写目录，例如 `%LOCALAPPDATA%\Programs\RainRally\RainRally.exe`。将 `Get-FileHash -Algorithm SHA256` 的结果与附件的 `digest` 或发布说明中的 SHA-256 核对。校验值缺失或不符就停下。保留用户原有文件，不要关闭系统安全功能。
3. 运行 `RainRally.exe --live`。正在运行时使用这个参数可避免双击导致退出。不要添加开机启动项。要把缓存也留在独立的测试目录，首次启动时可用 `RainRally.exe --live --portable`，工作目录会放在 EXE 旁的 `RainRallyData`。
4. 运行 `RainRally.exe --status`，稍等片刻读取工作目录的 `state\status.txt`，核对 UTC 时间是刚刚更新的。重复两次，确认 `mode=live`、`desktop=True`，并且 `frame` 中的计时在前进。新开实例应为 `muted=True`。如果是正在运行的壁纸，保留用户原来的声音设置。`loading` 或 `retrying` 表示仍在播放备选录像，不能报告实时模式已成功。
5. 确认面板出现并可操作。左右端点也有命令行控制，便于部署验收。先记录原始 `mesh` 比例，使用 `--render` 和 `--mesh` 切换，每次等待一秒后重新请求状态，分别核对 `mesh=0` 和 `mesh=100`，最后恢复原显示模式。`--compare` 恢复上次使用的分屏比例。如果用户只要求试用并清理，在测试完成后用 `--stop` 关闭测试实例，只删除本次测试产生的目录和文件。

## 声音和退出

小喇叭和右键托盘菜单的「静音」控制同一项。切换在线和离线模式时保持当前选择，始终只播放当前画面的声音。要用命令行控制已启动的实例，可以用 `RainRally.exe --mute` 或 `RainRally.exe --unmute`，用 `RainRally.exe --stop` 退出。关闭程序会恢复桌面，不改变系统音量。

## 文件与隐私

默认工作目录为 `%LOCALAPPDATA%\BlueprintFleet\RainRally`。首次运行会校验并解出本地视频、WebView2 组件和图标，保存模式偏好、运行日志与独立网页缓存。使用 `--check` 诊断时只保存壁纸播放器内部画面。应用不读取个人浏览器配置，不记录其他窗口或桌面文件。联网模式会访问原游戏网站。

要移除程序，先退出，再删除下载的 EXE。需要清空本地偏好和缓存时，再删除对应工作目录。保留用户自己放入的文件。

## 本地构建

源代码位于 [src](src/)，使用 Windows 自带的 .NET Framework 4.x C# 编译器。构建脚本下载指定版本的 WebView2 SDK 并核对包校验值。准备一段自己有权使用的横屏 H.264 MP4 录像作为离线画面，可选 AAC 音轨。要提供离线引擎声，请使用独立录制的游戏音轨，运行下面的命令。

```powershell
.\build.ps1 -Video 'D:\Videos\forest.mp4'
```

单文件输出到 `dist\RainRally.exe`。仓库不包含原游戏代码、模型、纹理或个人浏览器数据。网页及游戏属于原作者，录像和壁纸程序由大鹅制作。本项目为独立制作的桌面工具。WebView2 许可见 [第三方许可](assets/WebView2-LICENSE.txt)。
