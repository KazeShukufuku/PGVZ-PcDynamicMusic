# PcDynamicMusic

## 语言

- [English description](README.md)
- [中文说明](README.zh-CN.md)

用于[植物娘大战僵尸](https://ifdian.net/a/plants)的 PC 风格动态背景音乐模组。

本模组会修改游戏打包内的 `Lawn.deps.json` 和 `Lawn.runtimeconfig.json`
来加载 .NET startup hook，再通过 RuntimeDetour 与 BASS 播放 PC 版原始
`mainmusic.mo3`。它复刻了 PvZ-Portable 风格的动态音乐规则：

- 当棋盘上可见、存活的敌方僵尸数量 `>= 10` 时，进入激烈段。
- 当该数量降到 `< 4` 时，退出激烈段。
- 白天、泳池、雾夜、屋顶通过调整 `mainmusic.mo3` 的通道音量来混入鼓点等轨道。
- 夜晚曲 `Moongrains` 的鼓点段在不同 order 范围内，因此使用第二个 BASS 流同步播放。

## 引用与致谢

本模组参考了以下项目与文章，并包含由其改编而来的实现细节：

- wszqkzqk，《PvZ-Portable Music System》：
  <https://wszqkzqk.github.io/2026/03/02/PvZ-Portable-Music-System/>
- `wszqkzqk/PvZ-Portable`：
  <https://github.com/wszqkzqk/PvZ-Portable>

动态 BGM 规则、MO3 order 范围、轨道/通道分组、状态机计时以及夜晚曲双流播放
方案，均改编自 PvZ-Portable 的音乐系统说明和相关源码。

本模组面向[植物娘大战僵尸](https://ifdian.net/a/plants)开发，并在构建时
与其 `Lawn.dll` 程序集交互，运行时则通过 detour 接管相关音乐方法。

详细致谢与第三方声明见 `THIRD_PARTY_NOTICES.md`。

## AI 辅助声明

本模组在开发过程中使用了 AI 工具辅助进行代码分析、实现、文档撰写与调试。
最终发布的代码和文档由维护者审阅并测试。

## 用户需要自行提供的资源

可发布的模组源码/包不应包含 PvZ 版权音乐或 BASS 二进制文件。

安装前请自行放入：

```text
mods/PcDynamicMusic/assets/mainmusic.mo3
mods/PcDynamicMusic/native/bass.dll
```

`mainmusic.mo3` 应来自你合法拥有的 PvZ PC 版。`bass.dll` 应来自 [Un4seen
官方 BASS](https://www.un4seen.com/) 发布包，并且要匹配平台。本游戏构建为 win-x64，因此需要 64 位
`bass.dll`。如果放入 32 位 `bass.dll`，模组会回退到原本的 OGG 音乐系统，
避免游戏启动崩溃。

## 安装

在游戏根目录运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\mods\PcDynamicMusic\install.ps1
```

安装器会创建：

```text
PcDynamicMusicMod.dll
mods/PcDynamicMusic/.backup/Lawn.exe.pcdynamicmusic.bak
mods/PcDynamicMusic/.patched/Lawn.deps.json
mods/PcDynamicMusic/.patched/Lawn.runtimeconfig.json
mods/PcDynamicMusic/PcDynamicMusic.ini
```

日志默认关闭。需要诊断日志时，编辑：

```text
mods/PcDynamicMusic/PcDynamicMusic.ini
```

并设置：

```ini
EnableLog=true
```

日志会写入：

```text
mods/PcDynamicMusic/PcDynamicMusic.log
```

## 卸载

```powershell
powershell -ExecutionPolicy Bypass -File .\mods\PcDynamicMusic\uninstall.ps1
```

## 说明

如果缺少必要资源，hook 会把控制权交还给原本的 OGG 音乐系统，游戏应当像未安装
本模组时一样运行。

暂停关卡后切换场景时，本模组会按关卡记录 MO3 播放断点。再次进入同一关卡时，
会从该关卡自己的断点恢复；进入另一关即使 BGM 相同，也不会共用断点。

## 许可证

本模组源码采用 GNU Lesser General Public License v3.0 or later
（`LGPL-3.0-or-later`）授权，与 `wszqkzqk/PvZ-Portable` 声明的许可证保持一致。

参见：

```text
mods/PcDynamicMusic/LICENSE
mods/PcDynamicMusic/COPYING
mods/PcDynamicMusic/THIRD_PARTY_NOTICES.md
```

该许可证仅适用于本目录中的模组源码。它不授予重新分发 PopCap/EA
《Plants vs. Zombies》音乐、游戏资源、此改版游戏本体或 Un4seen BASS
二进制文件的权利。用户需要自行从合法拥有的 PvZ PC 版中提供 `mainmusic.mo3`，
并按照 Un4seen 的 BASS 许可获取和使用 `bass.dll`。
