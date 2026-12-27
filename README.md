# IT Restructure / IT 产业重构

- [English](#english) — 1. Features · 2. Install · 3. Limits · 4. Next
- [中文](#中文) — 一、功能 · 二、安装 · 三、局限 · 四、下一步

> Cities: Skylines 1.21.2-f5 (offline / non-Steam build). 城市天际线 1.21.2-f5（离线版）. Self-made, personal use. 自制，个人使用。

## English

**IT Restructure 0.1.2** — Separates IT and financial offices: IT employs many more people and earns more per tile (and still produces goods); financial offices earn the most inside the Stock Exchange / International Trade Building tax-bonus area.

### 1. Features

- IT jobs per tile 55 -> 340 (vanilla formula and education mix); IT income base 260 -> 750.
- Financial income base 140/200/300 -> 233/333/500 (vanilla used the generic office table).
- Stock Exchange / International Trade Building: 10 tax points each as in vanilla, but they now add up (TaxBonus cap 100 -> 200): +20 where both cover; a switch restores vanilla overlap.
- Weekly income diagnostics (commercial / financial / IT / generic) in a JSONL trace.

### 2. Install

Building on section 1, installing is a file copy. Tested on 1.21.2-f5 only.

1. Copy the release folder `ITRestructure` (dll + CitiesHarmony.API.dll if present) to `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`.
2. Requires the Harmony mod (CitiesHarmony) unless the mod is read-only.
3. Enable it in Content Manager → Mods. All settings are in Options → Mod Settings and apply immediately.

### 3. Limits

- The International Trade Building still needs a Stock Exchange in the city (vanilla behaviour).
- Many more IT jobs need many university graduates; not yet tested in game.

### 4. Next

Report issues with the game's `output_log.txt`; the mod logs with its own prefix.

---

## 中文

**IT 产业重构 0.1.2**：把 IT 和金融分开：IT 人多、每块地更挣钱，照样产货物；金融在证券交易所、国际贸易大厦的加税光环里最挣钱。

### 一、功能

- IT 每格岗位 55 → 340（原版公式和学历比例）；IT 收入基数 260 → 750。
- 金融收入基数 140/200/300 → 233/333/500（原版金融直接套传统办公的表）。
- 证券交易所、国际贸易大厦每座照原版加 10 个点，但改成相加（加税池封顶 100 → 200）：两座都罩着 +20；开关可改回原版重叠。
- 每周写一条收入诊断（商业 / 金融 / IT / 传统办公）到追踪日志。

### 二、安装

承接上一节，安装就是拷文件。只在 1.21.2-f5 上测过。

1. 把发布包里的 `ITRestructure` 文件夹（dll，以及附带的 CitiesHarmony.API.dll）拷到 `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`。
2. 需要先装 Harmony（CitiesHarmony），只读类 mod 除外。
3. 在「内容管理器 → 模组」里勾选。设置都在「选项 → 模组设置」，改了立即生效。

### 三、局限

- 国际贸易大厦仍然要城里有证券交易所才起作用（原版如此）。
- IT 岗位大增需要大量大学生；还没实机测过。

### 四、下一步

遇到问题附上游戏的 `output_log.txt`，本 mod 的日志都带自己的前缀。
