# DeepSeek 余额桌宠（DsBalancePet）

一个 Windows 桌面宠物：常驻桌面右下角，用 DeepSeek 娘 GIF 动画实时展示 DeepSeek 官方账户余额。

- 每 60 秒在后台请求 `GET https://api.deepseek.com/user/balance`（可配置 15–3600 秒）
- 桌宠旁常驻余额小标签 `¥28.64`；点击桌宠或标签弹出详情气泡，气泡底部带“访问 DeepSeek 官网 ↗”超链接，点击调用系统默认浏览器打开 https://www.deepseek.com/
- 余额小标签随桌宠大小（100–400 px，以 200 px 为基准）**同比例缩放**：字号、内边距、圆角、上下间距全部按比例变化
- 桌宠透明度可在设置中调整（20%–100%，默认 100%），**同时作用于桌宠 GIF、余额小标签和余额详情气泡**
- 8 个动画场景均支持自定义 GIF：设置 → “GIF 动画”中逐个“选择…”或“恢复默认”/“全部恢复默认”；内置 GIF 保留为默认。非 GIF 文件会被拒绝；自定义文件缺失或损坏时自动回退到默认 GIF；成功/点击/增减等一次性动画按自定义 GIF 自身时长播放一次（加 120 ms 缓冲，限制在 0.35–10 秒）
- 每次成功刷新若余额比上次**减少**，播放 `balance_down.gif`（拿走我的钱）一次；若**增加**，播放 `balance_up.gif`（庆祝）一次，播放完回到当前状态动画。余额变化动画优先于“手动刷新成功”动画；手动刷新且余额没变时仍播放 `success.gif`（耶）
- 余额低于阈值（默认 ¥10）或 `is_available=false` 时标签变红并切换到预警动画
- 断网 / Key 无效 / 接口异常时显示错误动画，保留上次成功余额并标注更新时间
- 系统托盘 + 右键菜单、设置窗口、开机自启、单实例运行
- API Key 使用 Windows DPAPI（当前用户）加密保存，不写日志

技术栈：**C# / WPF / .NET 8（`net8.0-windows`）**，仅使用 WPF 与 WinForms（托盘）自带库及两个 NuGet 包（`WpfAnimatedGif`、`System.Security.Cryptography.ProtectedData`）。

## 快速开始

- **直接运行**：双击 `run.bat`，或运行 `publish\win-x64-framework-dependent\DsBalancePet.exe`
  - 该发布为框架依赖模式且已设置 `<RollForward>Major</RollForward>`：机器上装有 **.NET 8 或 .NET 10 的 Desktop Runtime / SDK** 均可运行（仅装基础 .NET Runtime 不带 `Microsoft.WindowsDesktop.App` 无法运行 WPF）。
- **首次使用**：没有检测到 API Key 时会自动弹出设置窗口，粘贴 Key 后点“测试连接”确认，再点“保存”。
- **环境变量**：设置 `DEEPSEEK_API_KEY` 时优先级最高，会覆盖设置窗口里保存的 Key。
- **设置**：右键桌宠或托盘图标 → “设置...”，窗口分为两个标签页：
  - **常规**：Key、刷新间隔、低额阈值、币种、桌宠大小（100–400 px，余额标签同比例缩放）、桌宠透明度（20%–100%，同时作用于桌宠、余额标签和详情气泡）、置顶、开机自启、是否显示余额小标签。
  - **GIF 动画**：为待机 / 思考刷新 / 低余额 / 出错 / 手动刷新成功 / 点击 / 余额减少 / 余额增加 8 个场景分别选择自定义 GIF（仅接受有效 GIF 图片）或恢复默认；修改在点击“保存”后立即生效。

## 交互说明

| 操作 | 效果 |
|---|---|
| 左键点击桌宠/小标签 | 播放“摸头”动画并展开/收起余额详情气泡 |
| 点击气泡中的“访问 DeepSeek 官网 ↗” | 调用系统默认浏览器打开 DeepSeek 官网（https://www.deepseek.com/），浏览器打开后气泡自动收起 |
| 按住拖动 | 移动桌宠，松手后自动记住位置 |
| 右键桌宠 | 余额详情 / 立即刷新 / 设置 / 始终置顶 / 开机自启 / 隐藏桌宠 / 退出 |
| 左键单击托盘图标 | 桌宠隐藏时显示桌宠+详情；已显示时切换详情气泡 |
| 右键托盘图标 | 与桌宠右键菜单相同（含显示桌宠） |
| 再次启动 exe | 不产生第二个实例，而是唤出现有桌宠并显示详情 |

气泡内容：总余额、赠送余额、充值余额、今日消耗（估算）、预警提示、更新失败原因与尝试时间、最后更新时间，以及底部的“访问 DeepSeek 官网 ↗”超链接（未获取到余额时也会显示）。多币种时额外列出其他币种。气泡是不可激活的置顶卡片，点击链接不会抢走桌宠焦点，点击气泡外区域或浏览器打开后气泡自动收起。

**动画状态**：

| 动画 | 触发条件 |
|---|---|
| `idle.gif` | 正常待机（循环） |
| `thinking.gif` | 首次加载 / 手动刷新请求中（自动轮询静默进行，不打断当前动画） |
| `low.gif` | 余额低于阈值或账户不可用（循环） |
| `error.gif` | 最近一次请求失败（循环，保留上次成功余额） |
| `balance_down.gif` | 每次成功刷新余额比上次减少时播放一次（约 1.25 秒） |
| `balance_up.gif` | 每次成功刷新余额比上次增加时播放一次（约 1.45 秒） |
| `success.gif` | 手动刷新成功、余额没变且状态正常时播放一次（约 0.9 秒） |
| `click.gif` | 点击桌宠时播放一次（约 0.7 秒） |

短暂动画（增减、刷新成功、点击）期间标签和气泡立即更新为最新数据，播放结束后自动回到当前基础状态（待机 / 低余额 / 错误）。首次启动的第一次获取没有可比较的上一次余额，不会播放增减动画。

## 数据与估算口径

接口响应示例：

```json
{
  "is_available": true,
  "balance_infos": [
    { "currency": "CNY", "total_balance": "28.64", "granted_balance": "0.00", "topped_up_balance": "28.64" }
  ]
}
```

**今日消耗（估算）**：DeepSeek 余额接口没有消费明细，程序把每次成功获取的余额快照存到 `history.json`（保留 7 天），用当天相邻快照之间的**余额下降额**累加得到今日消耗；余额上升（充值/赠送）不计入消耗、也不会抹掉此前已累计的消耗。当天第一条快照之前若有前一天的快照，则以前一天最后一条作为起点。该数值仅供参考。

**错误分类**：`401/403` → Key 无效；`429` → 请求频繁；其他非 2xx → 服务异常；超时 15 秒；网络错误；响应解析失败。任何一次失败后会在下一个刷新周期自动重试。

## 文件位置

| 路径 | 内容 |
|---|---|
| `%APPDATA%\DeepSeekPet\config.json` | 设置；`apiKeyProtected` 为 DPAPI 密文（Base64），仅当前 Windows 用户可解密；`customGifs` 保存自定义 GIF 的绝对路径（键为 `Idle` / `Thinking` / `Low` / `Error` / `Success` / `Click` / `BalanceDown` / `BalanceUp`） |
| `%APPDATA%\DeepSeekPet\history.json` | 最近 7 天余额快照，用于估算今日消耗 |
| `%TEMP%\.net\DsBalancePet\...` | 仅自包含单文件发布时的运行时解压缓存（框架依赖发布不使用） |

## 构建与测试

开发环境：**.NET 8 SDK 8.0.428**，以用户级方式安装在 `C:\Users\zhusl\.dotnet`（未改动系统级运行时）。系统 PATH 里原有的 `C:\Program Files\dotnet\dotnet.exe` 仍是不带 SDK 的 8.0.8 运行时，所以终端里直接敲 `dotnet` 会提示找不到 SDK；请使用完整路径 `C:\Users\zhusl\.dotnet\dotnet.exe`，或直接运行 `run.bat`（会自动选用用户级 SDK）。

```powershell
# 在仓库根目录 D:\project\ds-balance-pc
dotnet build DsBalancePet.sln -c Release
dotnet test DsBalancePet.sln -c Release --no-build
```

测试共 94 个（xUnit），覆盖：余额 JSON 解析与异常载荷、状态切换/阈值/标签文本、余额增减趋势判断（多币种与币种变化）、动画资源映射与自定义 GIF 解析/回退、GIF 格式校验与帧时长读取、今日消耗估算（跨日基线、充值跳变、多币种、时区偏移）、气泡内容构建（含官网超链接）、配置读写与归一化（含透明度范围夹取与 customGifs 清理）、DPAPI 加解密、历史记录持久化与 7 天清理、表单校验、金额格式化、开机自启命令拼装。

调试时可用环境变量 `DSBALANCEPET_API_BASE` 覆盖余额接口基址（默认 `https://api.deepseek.com`，请求路径仍为 `/user/balance`），便于配合本地 mock 服务验证增减动画与错误状态。

## 发布

```powershell
# 1) 框架依赖（体积小，推荐；目标机需 .NET 8 或 .NET 10 Desktop Runtime）
dotnet publish src\DsBalancePet\DsBalancePet.csproj -c Release -r win-x64 --self-contained false -o publish\win-x64-framework-dependent

# 2) 自包含单文件（免运行时，任意 Windows 10/11 x64；约 157 MB）
dotnet publish src\DsBalancePet\DsBalancePet.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o publish\win-x64-self-contained
```

两种发布产物均已生成在 `publish\` 下：`win-x64-framework-dependent\`（建议拷贝整个文件夹）和 `win-x64-self-contained\DsBalancePet.exe`（单个 exe）。

> 框架依赖发布时请拷贝**整个输出文件夹**（exe 依赖同目录的 dll / `runtimeconfig.json` / `deps.json`），不能只拷贝 exe。
> 项目已设置 `<RollForward>Major</RollForward>`：只有 .NET 10 桌面运行时、没有 .NET 8 的电脑也能启动 .NET 8 编译的程序；跨大版本运行建议在目标机实际点一次“测试连接”确认。

## 素材

`assets/` 中为从 `C:\Users\zhusl\Pictures\deepseek-chan-emotes-500px-30fps-v1.0.0\gifs` 复制并改名的 8 个 GIF（构建时作为 WPF `Resource` 嵌入程序集）及程序图标 `app.ico`：

| 文件 | 原 GIF | 场景 |
|---|---|---|
| `idle.gif` | `deepseek娘_PNGTuber 闲置_2026-09-28-22-25-20.gif` | 正常待机（循环） |
| `thinking.gif` | `deepseek娘_思考(认真地)_2026-09-28-22-32-25.gif` | 首次加载 / 手动刷新中 |
| `low.gif` | `deepseek娘_要米_2026-09-28-22-23-49.gif` | 余额低于阈值或账户不可用（循环） |
| `error.gif` | `deepseek娘_问号_2026-09-28-22-26-12.gif` | Key 无效、断网、接口异常（循环） |
| `success.gif` | `deepseek娘_耶_2026-09-28-22-35-22.gif` | 手动刷新成功、余额未变且状态正常时播放一次（约 0.9 秒） |
| `click.gif` | `deepseek娘_摸头_2026-09-28-22-24-52.gif` | 点击桌宠时播放一次（约 0.7 秒） |
| `balance_down.gif` | `deepseek娘_拿走我的钱_2026-09-28-22-31-23.gif` | 最新余额比上次减少时播放一次（约 1.25 秒） |
| `balance_up.gif` | `deepseek娘_庆祝_2026-09-28-22-14-47.gif` | 最新余额比上次增加时播放一次（约 1.45 秒） |

替换内置素材后重新构建即可；某个 GIF 加载失败时会自动使用代码绘制的占位小团子（`Views/PlaceholderArt.cs`）。

### 自定义 GIF（无需重新构建）

打开 **设置 → GIF 动画**，每个场景对应一行，显示当前使用的是“默认：xxx.gif”还是自定义文件名：

- **选择…**：弹出文件选择框（过滤 `*.gif`），选中后会校验 GIF 文件头并实际解码首帧；非 GIF 或损坏文件会提示“所选文件不是有效的 GIF 图片”并拒绝。选择只在点击 **保存** 后生效，取消则放弃本次改动。
- **恢复默认**：该场景改回内置 GIF；**全部恢复默认**：清空所有自定义。保存后桌宠当前动画立即按新配置重新加载，无需重启。
- 自定义路径写入 `config.json` 的 `customGifs`（只存路径，不复制 GIF 文件）；如果所选文件之后被移动/删除，程序运行时自动回退到该场景的内置默认 GIF，设置页会显示“文件不存在，将使用默认 GIF”。
- 自定义 GIF 建议使用正方形或接近正方形的透明/纯色背景动图；显示时会按“桌宠大小”等比缩放适配（`Stretch=Uniform`）。

## 项目结构

```
DsBalancePet.sln
assets/                         8 个 GIF + app.ico
src/DsBalancePet/
  App.xaml(.cs)                 启动、单实例、轮询编排、气泡/托盘/菜单、设置应用
  GlobalUsings.cs               解决 WPF 与 WinForms 命名空间冲突的全局别名
  Models/                       BalanceModels / PetState / BubbleModels / HistoryModels / AppConfig
  Services/
    BalanceClient.cs            请求 + 解析 + 错误分类
    BalanceMonitor.cs           串行化请求并分发结果
    ConfigStore.cs              config.json 读写（原子替换）
    HistoryStore.cs             history.json 持久化与 7 天清理
    DailyUsageCalculator.cs     今日消耗估算（纯函数）
    PetStateResolver.cs         状态/动画/标签文本决策（纯函数）
    BubblePresenter.cs          气泡内容构建（纯函数）
    CurrencyFormatter.cs        金额格式化与截断
    SecretProtector.cs          DPAPI 加解密
    SettingsRules.cs            表单校验与配置归一化
    StartupManager.cs           HKCU Run 开机自启
    SingleInstance.cs           命名 Mutex + 事件唤醒
    AssetCatalog.cs             内嵌默认资源 URI、自定义 GIF 解析/校验/时长读取与回退
  Views/
    MainWindow.xaml(.cs)        透明置顶桌宠窗口、GIF 状态机、等比缩放的余额标签、整体透明度、拖动、右键菜单
    BubbleWindow.xaml(.cs)      可交互详情气泡（含 DeepSeek 官网超链接，调用默认浏览器）
    SettingsWindow.xaml(.cs)    设置对话框（常规 + GIF 动画标签页）+ 测试连接
    PlaceholderArt.cs           缺失素材时的占位绘制
tests/DsBalancePet.Tests/       xUnit 测试
README.md / run.bat / .gitignore
```

## 注意事项

- **.NET 8 已于 2026-11-10 停止官方支持**；本项目按要求固定在 .NET 8，后续如需升级，只需把 `TargetFramework` 改为 `net10.0-windows` 并用 .NET 10 SDK 重新构建。
- 微软官方对 .NET 10 在 Windows 10 上的支持仅列 LTSC/Enterprise 版本；普通 Windows 10 22H2 通常可安装运行但已不在官方支持范围。
- 不要把 API Key 提交到仓库或发到公开场合；如 Key 已外泄，请在 DeepSeek 控制台重置后在设置窗口更新。
- 程序不写日志文件；运行异常会以弹窗提示。
