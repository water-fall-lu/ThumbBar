# ThumbBar

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%2010)-0078D6.svg)](https://github.com/water-fall-lu/ThumbBar/releases)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-waterfall-FFDD00?logo=buy-me-a-coffee&logoColor=black)](https://buymeacoffee.com/waterfall)

[English](README.md) | **简体中文**

**ThumbBar** 是一款 100% 离线、零广告、专为 Windows 触屏平板与单手拇指操作打造的轻量级侧边圆弧快捷工具栏——特别适合平板通过 Type-C 一线直连或远程桌面（RDP）操控电脑、配合豆包语音等语音输入法日常办公与轻度开发的场景。

---

## 为什么做 ThumbBar？

当你在平板上通过 Type-C 直连或 RDP 操作 Windows，并且大部分打字都交给语音输入法完成时，其实很少需要呼出占满半块屏幕的系统虚拟键盘——真正高频需要的往往只是**唤起语音、回车、退格、方向微调光标、选窗口、复制粘贴撤销**等寥寥几个按键。

**ThumbBar** 像一把轻盈克制的触屏瑞士军刀，以同心圆角磨砂玻璃形态贴附于屏幕左右边缘，**永不抢占输入焦点**，并在拇指最舒服的扇形轨迹内展开圆弧抽屉——**纯本地离线、零广告、MIT 开源**。

---

## 核心特性

### 1. 同心圆角玻璃外框 & 直接拖动吸附
- **灵巧零焦点（`WS_EX_NOACTIVATE`）**：点按任意按键或展开圆弧时绝不抢夺当前软件的光标与输入法焦点。
- **直接拖拽 + 全圆角胶囊形态**：按住任意外侧按键轻滑即可上下调整高度；拖离屏幕边缘时外框切换为完整对称圆角胶囊，可自由吸附到左右任一侧；向屏幕外侧轻甩即可滑入边缘半隐藏。
- **自动收起模式**：支持平时缩成贴边细小条，滑出操作完自动平滑缩回屏幕边缘，顶部自带迷你临时小锁（`🔒`）可一键暂留。

### 2. 头锚定圆弧文件夹抽屉
- 支持在侧边条任意位置插入多个**圆弧分组**。
- 点击分组按钮后，原位旋转切换为 `✕` 关闭球，抽屉沿拇指自然 60°–80° 弧线平滑展开；组内项目超出单页时支持**顺滑惯性圆弧滚动**，外侧配有高对比度圆弧滚动条与独立迷你**锁定小圆球（`🔒`）**。
- 未锁定时，点击或触屏轻点其他区域（包括已聚焦的浏览器/应用画面）或外侧其他按键会自动平滑收起抽屉。

### 3. 内侧弹出式双模方向键圆盘
- 点击方向键向**屏幕内侧**弹出悬浮磨砂圆盘，彻底告别贴边向右滑动撞到屏幕外侧的尴尬：
  - **1:1 相对触控板滑动**：手指在圆盘上任意轻滑，光标 1:1 精准跟随，手停光标即停（内置水平/垂直防误漂移阻尼）。
  - **精准十字键点按与连发**：轻点四侧箭头单步移动，长按自动平滑加速连发。

### 4. 单手长按锁定修饰键 + 拇指上方防遮挡进度环
- 长按 `Ctrl / Shift / Alt` 时，不仅按钮边缘亮起圆环，还会在手指上方弹出防遮挡悬浮进度环；满格后锁定高亮，单手轻松完成框选、多选或滚轮缩放，再点一下即解除。

### 5. 分应用独立场景、公共模板库与「同步引用块」
- 自动识别当前活跃窗口进程 `.exe` 并无缝切换对应快捷键布局。
- 支持空白新建、复制已有场景、将按键**批量推送**至多个场景，还支持把通用按键收进**公共模板库**并以**同步引用块**接入各应用（源模板改动自动全局同步，也可随时一键“转为独立副本”）。

### 6. Per-Monitor DPI V2 多屏适配 & 一笔画拇指校准
- 完整支持 **Per-Monitor V2 高分屏感知**，在 100% / 125% / 150% / 200% / 250% 不同缩放的笔记本、外接屏与 RDP 之间来回切换始终清晰锐利，同心圆比例严丝合缝。
- 按显示器硬件指纹独立保存停靠边、大小手感、自动收起或**自动隐藏**规则（如在无触屏的笔记本主屏自动隐藏）。
- **一笔画拇指舒适区校准**：在屏幕上顺着拇指自然滑出一道弧线，自动为你算出最贴合手感的按钮大小、圆弧半径与角度。
- **内置 80+ 纯矢量 SVG 图标库**：搜索即选、不模糊不发虚，新建快捷键未填名称时自动按按键组合命名（如 `Win+V`）。

### 7. 双输入引擎（免驱动 + 内置一键驱动级 HID）
- **标准硬件扫描码引擎（`SendInput`）**：开箱即用，无需任何驱动即可满足绝大多数软件快捷键。
- **驱动级 HID 引擎（Interception）**：内置开源 [oblitum/Interception](https://github.com/oblitum/Interception) 驱动，支持在设置内**一键安装 / 一键卸载**，可原生触发只认物理 HID 键盘的豆包语音等全局热键，并内置**分会话自动追槽**（本地直连优先物理 USB 键盘，平板/手机 RDP 远程切换自动追踪最新 `TS_KBD` 槽位）。

---

## 隐私与离线说明

- **纯本地离线运行**：ThumbBar 不发起任何网络请求，零广告、零遥测、零云端上传。
- 你的所有按键与屏幕配置均保存在本地 `%AppData%\ThumbBar\config.json`。

---

## 系统要求与使用方式

- **Windows 10 / Windows 11（64 位 x64）**
- 前往 [Releases](https://github.com/water-fall-lu/ThumbBar/releases) 下载对应版本：
  - **`ThumbBar-win-x64-standalone.exe`**：独立打包单文件版，双击即用，无需安装任何运行库。
  - **`ThumbBar-win-x64-net10.exe`**：轻量单文件版（约 1.1 MB），适合已安装 [.NET 10 桌面运行时 (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) 的电脑。
- **中英文自动适配**：界面默认跟随 Windows 系统语言切换 **简体中文 / English**，也可在设置中手动指定。
- *（可选：配合豆包语音等需硬件 HID 触发的工具）*：打开 **设置 → 引擎与通用 → 一键安装内置驱动级 HID**，按提示重启电脑一次即可生效。

---

## 默认外侧条与圆弧布局

| 位置 | 按键 / 分组 | 默认功能 |
| :--- | :--- | :--- |
| **1** | **豆包语音**（`🎤`） | `RAlt + Space`（按下说话再按结束，可在设置自由修改） |
| **2** | **回车**（`↵`） | `Enter` |
| **3** | **退格**（`⌫`） | `Backspace`（支持轻点与长按连发） |
| **4** | **方向键**（`✥`） | 内侧弹出双模触控方向盘 |
| **5** | **选窗口**（`⊞`） | `LCtrl + LAlt + Tab` |
| **6** | **回桌面** | `LWin + D` |
| **7** | **分组：编辑**（`✎`） | 圆弧抽屉：复制、粘贴、全选、撤销、剪切、删除、长按锁 `Ctrl`、长按锁 `Shift` |

所有按键顺序、图标、快捷键与分应用规则均可在**设置**中自由定制。

---

## 从源码构建

需要 Windows 环境下的 **.NET 10 SDK**：

```powershell
# 轻量单文件版（依赖系统 .NET 10 桌面运行时）
dotnet publish ThumbBar.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o publish/net10

# 独立单文件版（内置运行时，双击即用）
dotnet publish ThumbBar.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o publish/standalone
```

---

## 支持与赞赏

ThumbBar 坚持永久免费、MIT 开源、零广告、零联网。如果它让你在 Windows 平板或触屏上操控电脑更加顺手，欢迎自愿请作者喝杯咖啡（100% 自愿无偿赞赏，不附带额外付费服务或权益）：

- **Buy Me a Coffee（银行卡 / Apple Pay / Google Pay）**：[buymeacoffee.com/waterfall](https://buymeacoffee.com/waterfall)

| 微信赞赏 | Buy Me a Coffee |
| :---: | :---: |
| <img src="docs/assets/wechat_donate.jpg" width="200" alt="微信赞赏码" /> | <img src="docs/assets/buymeacoffee_qr.png" width="200" alt="Buy Me a Coffee QR" /> |

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。Copyright (c) 2026 [waterfall](https://github.com/water-fall-lu).
