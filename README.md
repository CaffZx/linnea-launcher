# 莉奈娅启动器 · Linnea Launcher

> 粉奶油风的《原神》本地精简启动器：一键启动并注入 FufuLauncher 插件（解锁帧率、镜头/画面开关等），
> 带游戏内 FPS 悬浮窗、启动参数预设、自定义弹窗；界面与图标来自作者自绘的贴纸素材。

> **非官方、非商业的个人学习交流项目**：与米哈游 / HoYoverse、FufuLauncher 官方均无关联。
> 本工具会向游戏进程注入第三方插件、修改游戏表现，**可能违反游戏服务条款并带来账号风险**；
> 请自行评估、自行承担使用风险，不要用于商业用途或破坏游戏公平性。仓库不包含任何游戏本体文件。

![主界面](screenshots/主界面.png)

![游戏内 FPS 悬浮窗](screenshots/FPS悬浮窗.png)

## 功能

- **启动 / 注入**：选定 `YuanShen.exe`，调用 `Launcher.dll` 注入 `FufuLauncher.UnlockerIsland.dll` 后启动游戏；带「启动中…」防连点。
- **启动画面预设**：额外启动参数一键填「全屏 / 无边框 / 1600×900 / 1280×720 / 默认」，也可自定义；当前参数匹配时高亮。
- **全部插件开关**：左侧 5 个分类覆盖 FufuLauncher 插件的全部配置项（帧率与画面 / 视角与镜头 / 玩法与快捷 / 高级 DEV），改动即时写入 `config.ini`。
- **自定义弹窗**：游戏运行中再次启动时会弹出同风格确认框（取消 / 结束并重启），默认焦点在「取消」，避免误触关掉游戏。
- **FPS 悬浮窗**：游戏内左上角奶油圆角小卡片，显示 FPS / CPU / GPU；可整张拖动、右下角小把手等比缩放（0.6×–2.4×），位置和大小会记住；可在侧栏或「帧率与画面」里关闭。
- **深色 / 奶油风界面**：圆角卡片、粉色小开关、贴纸图标、自绘启动按钮（呼吸 + 悬停放大 + 点击回弹）。

## 系统要求

- Windows 10 / 11 x64
- 《原神》**游戏 7.3**（`YuanShen.exe`；插件按 7.3 特征码构建，其他版本不保证可用）
- 管理员权限（启动器本身带 `requireAdministrator`，启动时会弹 UAC）
- **轻量版**需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)（装「Desktop Runtime」即可）
- **完整版（自带运行时）** 无需安装 .NET；体积更大

## 下载

到本仓库的 **Releases** 页面下载：

- `linnea-launcher-v1.9-win-x64.zip`（轻量版，需 .NET 8 Desktop Runtime，约 14MB）
- `linnea-launcher-v1.9-win-x64-selfcontained.zip`（完整版，自带运行时，约 76MB，推荐给朋友）

两种包里的功能完全一致，区别只在于是否要自己装 .NET 8 Desktop Runtime；**不想折腾运行时的朋友建议直接下完整版**。

## 使用

1. 把压缩包解压到任意目录（**不要只把 exe 单独拖出来**，`Launcher.dll` 和 `Plugins\` 必须和 exe 在一起）。
2. 双击 `莉奈娅启动器.exe`（会自动请求管理员权限）。
3. 确认「游戏路径」指向你的 `YuanShen.exe`（默认 `D:\Yuanshen\Genshin Impact\Genshin Impact Game\YuanShen.exe`；不对就点「浏览...」）。
4. 需要的话调一下启动画面预设 / 快速开关。
5. 点 **「原神启动！」**；若游戏已经开着，会先弹出确认框询问是否结束并重启。
6. 游戏内左上角会出现 FPS 悬浮窗。拖到合适位置、用右下角小方块缩放；位置和大小会自动保存。

> 说明：关闭启动器后 FPS 悬浮窗会一起消失；玩的时候让启动器留在后台（最小化即可）就行。
> 用 `莉奈娅启动器.exe --launch` 命令行启动时不显示悬浮窗（启动器会直接退出）。

### 启动参数预设

| 预设 | 实际参数 |
|---|---|
| 全屏 | `-screen-fullscreen 1` |
| 无边框 | `-screen-fullscreen 0 -popupwindow` |
| 1600×900 | `-screen-fullscreen 0 -screen-width 1600 -screen-height 900` |
| 1280×720 | `-screen-fullscreen 0 -screen-width 1280 -screen-height 720` |
| 默认 | 留空（按游戏自身设置） |

参数只影响本次启动的窗口模式/分辨率，不改游戏文件，也不影响插件注入。

### 设置说明

- 插件开关改动即时保存到 `Plugins\FuFuPlugin\config.ini`（右上角闪“已保存 ✓”）；数值非法会还原、超范围会夹到允许区间；快捷键点按钮后按一下要设的键（Esc 取消）。
- 「移除大招动画镜头（放Q不拉镜头）」= 插件的 `DisableCameraMove`（放 Q 时不再拉镜头/运镜），**不是**删除整个大招特写动画。
- 悬浮窗开关：左侧「游戏状态」卡片里的「FPS 悬浮窗」，或「帧率与画面 → 帧率」里的「显示 FPS 悬浮窗」；状态存 `ui-settings.ini`。
- 悬浮窗位置/大小：`ui-settings.ini` 里的 `FpsOverlayLeft / FpsOverlayTop / FpsOverlayScale`；删掉这三项即恢复默认（16 / 16 / 0.9）。
- 退出：直接关闭启动器窗口即可；想恢复游戏原状，删掉本目录（对 FufuLauncher 无影响）。

### 默认配置（发布包）

为安全起见，发布包里的 `config.ini` 只默认开启：**解锁帧率（120） / 禁用垂直同步 / 解帧防弹窗 / 移除大招镜头 / 反角色虚化**。
其余（包括**原石领取**、反和谐、隐藏 UID、自由视角等）默认关闭，需要的请自行在界面里打开。**尤其「使用原石领取奖励」会消耗原石，请确认后再开。**

## 常见问题

- **Windows 提示“已保护你的电脑” / 杀毒软件报毒**：程序未做数字签名，且包含 DLL 注入与 ETW 读取，容易被安全软件启发式误报。确认来源后可「更多信息 → 仍要运行」并放行；不放心可自行按下方“从源码构建”编译。
- **点了「原神启动！」没反应 / 报错**：看 `Launcher.log`（同目录）；确认 `Launcher.dll` 和 `Plugins\FuFuPlugin\` 都在；确认游戏路径正确。
- **游戏能进但帧率没解锁 / 大招镜头没变**：确认 `Plugins\FuFuPlugin\config.ini` 里对应开关为 1；游戏必须为 7.3；看 `Plugins\FuFuPlugin\heartbeat.log` 是否有 `=== DLL Loaded ===`。
- **没有 FPS 悬浮窗**：确认侧栏「FPS 悬浮窗」是开的；启动器要留着（别关）；游戏得是启动器启动/已经在运行；`fps_overlay_debug.log` 有 ETW 记录；杀软可能拦截 ETW。
- **FPS 悬浮窗数字很小**：游戏在后台/最小化时会被限速，切回游戏前台就是真实帧率。
- **点悬浮窗后游戏没反应了**：悬浮窗现在是可交互的（为了拖动/缩放），点它会暂时拿走焦点；点回游戏即可。想要“点击穿透”可自行改 `FpsOverlayWindow.cs`（去掉 `OnCardMouseDown` 的 `DragMove` 或加 `WS_EX_TRANSPARENT`）。
- **不要同时开独立解帧器或 FufuLauncher 的 FPS 悬浮窗**：会冲突 / 叠两个悬浮窗。
- **游戏更新到 7.4+**：插件特征码可能失效，需要换对应版本的新插件（替换 `Plugins\FuFuPlugin\FufuLauncher.UnlockerIsland.dll` 与 `Launcher.dll` 重新构建）。

## 目录结构

```
莉奈娅启动器.exe                 主程序（WPF，.NET 8）
Launcher.dll                     注入模块（由 AGPL 上游源码用 MinGW 编译）
Plugins\FuFuPlugin\
  FufuLauncher.UnlockerIsland.dll  插件（游戏 7.3）
  config.ini                       插件开关配置
ui-settings.ini                  界面设置（游戏路径 / 启动参数 / 悬浮窗位置大小），首次运行自动生成
Launcher.log                     注入日志
fps_overlay_debug.log            悬浮窗日志
screenshots\                     界面预览
source\                          源码（与仓库一致；含 third_party 上游源码）
README.md                        本说明
LICENSE                          AGPL-3.0（本仓库整体）
THIRD-PARTY-NOTICES.md           第三方组件与许可说明
```

## 从源码构建

需要 .NET 8 SDK（Windows x64）。在仓库根目录：

```powershell
dotnet publish LinneaLauncher.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
# 轻量版：publish\莉奈娅启动器.exe
# 完整版（自带运行时）：把 --self-contained false 改成 true 再加 -p:EnableCompressionInSingleFile=true
```

`Launcher.dll` 的编译（AGPL 上游 `third_party/FuFuPlugin-source.tar.gz` 里的 `source/Launcher/Launcher.cpp`，
本仓库带两处 MinGW 兼容补丁，见 `third_party/launcher-build/`）：

```powershell
g++ -std=c++17 -O2 -shared -static -DLAUNCHER_EXPORTS -o Launcher.dll Launcher.cpp -lshlwapi -luser32
```

（用 w64devkit / MinGW-w64 g++；补丁只把 `std::ofstream/std::ifstream` 的 `std::wstring` 参数改成 `.c_str()`。）

## 许可与来源

- 本仓库整体以 **AGPL-3.0** 发布（见 `LICENSE`）。
- 插件与注入模块来自 [FufuLauncher/FufuLauncher.UnlockerIsland](https://github.com/FufuLauncher/FufuLauncher.UnlockerIsland)（提交 `4955579`，AGPL-3.0），
  由 [Haku-taku/FufuLauncher.UnlockerIsland.Build](https://github.com/Haku-taku/FufuLauncher.UnlockerIsland.Build) 的构建配方打包；
  上游完整源码快照在 `third_party/FuFuPlugin-source.tar.gz`。本仓库未修改插件行为，仅对 `Launcher.cpp` 做了两处 MinGW 兼容改动。
- FPS 悬浮窗思路与早期实现参考 [FufuLauncher](https://github.com/FufuLauncher/FufuLauncher)（MIT，© 2025 Dev. CodeCubist），
  本仓库重写为 WPF 圆角卡片并加入拖动/缩放；MIT 许可文本见 `third_party/FufuLauncher-LICENSE-MIT.txt`。
- `Microsoft.Diagnostics.Tracing.TraceEvent`（MIT，© Microsoft）用于读取 ETW DXGI Present 事件。
- MinHook（MIT）随上游插件源码提供。
- 更多细节与许可文本见 `THIRD-PARTY-NOTICES.md`。

## 免责声明

本项目仅供个人学习、研究与交流使用，**非官方、非商业**。使用本工具修改游戏客户端可能违反游戏的用户协议，
由此产生的任何后果（包括账号封禁、数据损失等）由使用者自行承担。请勿将本工具用于商业用途、代练/外挂服务或破坏游戏公平性的行为；
如你所在地区或游戏规则不允许此类修改，请勿使用。游戏《原神》及相关角色、素材版权归米哈游 / HoYoverse 所有；
本仓库不包含游戏本体文件，角色名仅作描述性使用。若相关权利方认为本仓库不合适，请联系删除。
