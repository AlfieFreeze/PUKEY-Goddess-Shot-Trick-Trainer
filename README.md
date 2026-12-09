# PUKEY GODDESS SHOT TRICK · Real-Time Trainer (实时修改器)

[中文说明](#中文说明) | [English](#english)

> **Disclaimer / 免责声明**: This project is an open-source educational / single-player utility for **PUKEY GODDESS SHOT TRICK** (Unreal Engine 5, Windows x64). All release binaries are automatically compiled from this public source code via GitHub Actions. Always back up your save files before modifying progression data.

---

## 中文说明

基于 Windows x64 进程内存 AOB 特征码扫描与原生主线程调用的独立桌面修改器，支持 **中 / 英文实时切换（默认中文）**、高 DPI 自适应缩放、退出自动还原全部补丁与时间流速。

### 下载使用
1. 前往右侧 **[Releases](../../releases)** 页面下载最新版本：
   - **`PUKEY_Trainer_SelfContained.exe`（推荐）**：内置完整运行环境，下载即用，无需额外安装组件；
   - **`PUKEY_Trainer.exe`（轻量版，~2 MB）**：需本机已安装 [.NET 9 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/9.0)。
2. 运行修改器并启动游戏（先后顺序均可，修改器会自动等待游戏窗口与 UE5 引擎就绪后再附加）。
3. 如遇权限不足提示，请右键选择 **以管理员身份运行**。

### 核心功能

#### 标签页 1 · 核心修改 & 全局热键（`F1` – `F9`）
- **实时数值编辑**：
  - **金币**（上限 `999`）：自定义写入 / `+100` / `999满额`
  - **玩家等级**（上限 `Lv.20`）：原生 `+1 级` / `一键满级 (Lv.20)`
  - **生命蜡烛 (LP)**：自定义当前 `LP`、`LP 上限`、`补满`
  - **玩家醉酒 / 对手醉酒**：自定义当前值与上限值、清零、**动态一键灌醉对手**（自动按对手实时上限 `+50`）
- **全局热键开关**：
  | 热键 | 功能 | 说明 |
  | :---: | --- | --- |
  | `F1` | 金币修改模式 | 锁定金币（不变）/ 消费不减 / 不减反增（上限 999） |
  | `F2` | 战斗经验倍率 | 支持 `1–999` 自定义倍数 |
  | `F3` | 玩家醉酒锁定清零 | 喝不醉 |
  | `F4` | 对手醉酒倍率 | 支持 `1–999` 自定义倍数 |
  | `F5` | 技能 / 道具无限使用 | 使用次数不减 |
  | `F6` | 解除出牌 / Trick 限制 | 无视回合、费用与过载自爆限制 |
  | `F7` | 无限生命 LP | 蜡烛不减 |
  | `F8` | 喝酒演出加速 | 默认「仅干杯/结算自动加速」（选牌与开局自动 1.0x），也支持全局加速（安全上限 5.0x，推荐 2.0–3.0x） |
  | `F9` | 透视酒杯 | 原生翻开桌上全部酒杯显示度数（盖杯 / 新回合生效） |

#### 标签页 2 · 技能升级 & 解锁
- 实时读取当前游戏语言下的全部技能名称与等级，支持单独设置 `Rank 1–3` 或 **一键已解锁技能全满级**。
- 支持通过游戏原生函数解锁指定饮品或全部饮品及其关联技能（不含收集品）。
- **存档备份路径**：`%LOCALAPPDATA%\PUKEY_GODDESS_SHOT_TRICK\Saved\SaveGames\`（解锁前界面提供一键打开目录与二次确认提示）。

#### 标签页 3 · 战斗发牌（吊架酒牌必出队列 + 技能/道具牌）
- **酒牌必出队列**：拦截游戏原生 `PickRandomDrink`，提前加入 1 瓶或连加 3 瓶指定酒（即使尚未解锁也可刷出），随后点击游戏左下角 **「更改」** 或进入下一轮即可在吊架上立即刷出。
- **技能 / 道具牌**：无视手牌上限直接加入当前手牌。

---

## English

A standalone Windows x64 real-time memory trainer for **PUKEY GODDESS SHOT TRICK** (Unreal Engine 5), featuring dynamic AOB signature scanning, game-thread native calls, **live Chinese/English UI toggle** (defaults to Chinese), High-DPI scaling, and full clean patch restoration on exit.

### Download & Usage
1. Download the latest build from **[Releases](../../releases)**:
   - **`PUKEY_Trainer_SelfContained.exe` (Recommended)**: Zero external runtime required; runs out of the box on Windows 10/11 x64.
   - **`PUKEY_Trainer.exe` (~2 MB Lightweight)**: Requires [.NET 9 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/9.0).
2. Launch the trainer and the game in any order (auto-attaches safely after the game window and UE5 engine initialize).
3. Click **`English`** in the top-right corner to switch the interface to English at any time.

### Features
- **Live Stat Editor**: Coins (`0–999`), Player Level (`+1 Lv` / `Max Lv.20`), Candles (`LP` & `Max LP`), Player & Enemy Alcohol (Current & Max + Dynamic Bust Enemy).
- **Global Hotkeys (`F1`–`F9`)**:
  - `F1` Coin Mode (`Lock Frozen` / `No Decrease` / `Spend Increases ≤999`)
  - `F2` Custom Battle XP Multiplier (`1–999x`)
  - `F3` Lock Player Alcohol at 0
  - `F4` Custom Enemy Alcohol Multiplier (`1–999x`)
  - `F5` Infinite Skill / Item Uses
  - `F6` Remove All Trick Restrictions (Turn / Coin Cost / Overuse)
  - `F7` Infinite LP (Candles)
  - `F8` Drink / Cheer Phase Auto Speedup (`1.5x–5.0x`; stays `1.0x` during player selection & round intro, or Global mode)
  - `F9` Glass X-Ray (natively reveals all table glasses when closed / next round)
- **Skills & Unlocks**: Set skill rank (`Rank 1–3`), Max all unlocked skills, unlock selected or all drinks & linked skills (with save-backup path & confirmation).
- **Battle Spawner**: Queue 1 or 3 target drinks (including locked drinks) to guarantee them on the next hanging shelf / **"Change" reroll**, and add any skill/item card directly to hand.

### Build from Source
Requires [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) on Windows x64:
```powershell
dotnet publish PUKEYTrainer.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o out
```
