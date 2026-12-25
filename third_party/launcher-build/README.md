# Launcher.dll 构建说明（AGPL 对应源码）

`Launcher.dll` 是插件注入模块，来源于 AGPL-3.0 上游：

- 上游仓库：<https://github.com/FufuLauncher/FufuLauncher.UnlockerIsland>
- 快照提交：`4955579d4a9e5211b694966e69f0dfd9bba8ed0c`
- 上游源码：`third_party/FuFuPlugin-source.tar.gz` 内 `source/Launcher/Launcher.cpp`、`source/Launcher/Launcher.h`
- 打包配方：<https://github.com/Haku-taku/FufuLauncher.UnlockerIsland.Build>（tag `upstream-4955579d4a9e-49996608106.1`）

## 本仓库的改动

只做了两处 MinGW-w64 兼容改动（不改变逻辑与导出函数）：

- `std::ofstream` / `std::ifstream` 不接受 `std::wstring`，改为 `.c_str()`。
- 补丁：`Launcher-mingw.patch`（`git diff --no-index` 格式，可直接对照）。

导出函数与上游一致：`LaunchGameAndInject`、`GetDefaultDllPath`、`ValidateGamePath`、`ValidateDllPath`。

## 编译（Windows x64）

使用 [w64devkit](https://github.com/skeeto/w64devkit)（GCC 16.2.0，MinGW-w64）：

```powershell
g++ -std=c++17 -O2 -shared -static -DLAUNCHER_EXPORTS -o Launcher.dll Launcher.cpp -lshlwapi -luser32
```

- 本仓库根目录的 `Launcher.dll` 用上述命令编译（2,720,216 字节，未做数字签名）。
- 其他工具链/版本编出的二进制哈希可能不同，行为应一致；如遇导入表/链接错误，按报错补 `-l` 库即可。

## 文件

- `Launcher.cpp` / `Launcher.h`：已打补丁的源码（与 `Launcher.dll` 对应）
- `Launcher-mingw.patch`：相对上游的差异
- 上游完整源码：`third_party/FuFuPlugin-source.tar.gz`
