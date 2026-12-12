# AGENTS.md

本文件记录本仓库的开发惯例，供自动化代理与人类贡献者参考。动手前先读这里，再读要改的代码。

## 项目概览

Re-Hatsuon Tool 是一个 WPF 桌面工具（`net8.0-windows`，x64），把中文台词经 yukkuri-mandarin 转成含音声记号的假名发音，批量追加为 YMM4（YukkuriMovieMaker4）`.ymmp` 项目里的语音物件。

- 技术栈：WPF + MaterialDesignThemes 4.9，pythonnet 3 + 嵌入式 Python 3.13（`python/` 目录，不入库）。
- 没有 DI 容器、没有 MVVM 框架：手写 `BaseViewModel` + `RelayCommand`，在 `MainViewModel` 构造函数里组装三个页面 ViewModel。
- 面向用户的说明书是 `README.md`；阶段性任务在 `TODO.txt`。

## 目录结构

| 路径 | 内容 |
| --- | --- |
| `MainWindow.xaml(.cs)` | 唯一窗口：左侧导航 + 三个页面（初始设定 / 添加台词 / 保存到），页面用叠放的 Grid 淡入淡出切换 |
| `ViewModels/` | `MainViewModel`（导航、退出、更新检查）、`SetupViewModel`、`AddLinesViewModel`、`SaveViewModel`、`LineViewModel`（单行台词） |
| `Services/` | 纯逻辑与 IO：YMM4 检测、角色设置解析、ymmp 校验与追加、CSV 编解码、Python 桥、更新检查 |
| `Models/` | `AppConfig`（JSON 配置）、`CharacterInfo` |
| `Localization/Texts.cs` | 所有面向用户的文案常量 |
| `Views/Converters.cs` | XAML 值转换器 |
| `tests/ReHatsuonTool.Tests/` | xUnit v3 测试工程（本身就是可执行程序） |
| `Images/`、`docs/assets/` | 界面图片资源、README 截图 |
| `.github/workflows/` | `ci.yml`（PR 构建 + 测试）、`cd.yml`（master 发版） |

## 常用命令

```powershell
# 构建（Debug、Release 都必须能过）
dotnet build ReHatsuonTool.csproj -c Debug
dotnet build ReHatsuonTool.sln -c Release

# 跑全量测试 —— 不要用 dotnet test
dotnet run --project tests\ReHatsuonTool.Tests\ReHatsuonTool.Tests.csproj -c Debug

# 只跑某个测试类（测试工程本身是 exe）
tests\ReHatsuonTool.Tests\bin\Debug\net8.0-windows\ReHatsuonTool.Tests.exe -class "*AddLinesViewModelTests"

# 本地发布（需要先按 README 准备 python/）
dotnet publish ReHatsuonTool.csproj -c Release -r win-x64 --self-contained false -o publish
```

不要用 `dotnet test`：测试工程是 xUnit.net v3 + Microsoft.Testing.Platform，`dotnet test` 在受限环境会因回连 MSBuild 命名管道而失败（README 有说明）。

提交前至少跑一遍 Release 构建 + 全量测试；CI 执行的正是 `dotnet build ReHatsuonTool.sln -c Release` 与 `dotnet run ... -c Release`。

## 代码约定

### 语言与风格

- C# 12 / .NET 8，`Nullable` 与 `ImplicitUsings` 已开启；文件级 namespace；集合表达式 `[]`、目标类型 `new()`。
- 注释与 XML 文档用英文，只解释“为什么”和边界条件，不复述代码；面向用户的文案一律中文。
- 私有字段 `_camelCase`；服务类多为 `static`；需要返回失败原因的地方用 `sealed record`（如 `AppendResult`、`ConversionResult`），不靠抛异常传递业务失败。
- 只捕获预期异常，`catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)`；确实需要兜底时用裸 `catch { }` 并写注释说明为什么不影响用户。
- 保持改动聚焦：不顺手重排代码、不改变现有换行/编码（部分 `.cs` 带 UTF-8 BOM，行尾由 `.gitattributes` 归一化）。
- 加依赖要克制：包集合保持精简，能用 BCL 就不引第三方。

### MVVM

- 状态属性用 `SetProperty(ref field, value)`；派生属性在 setter 里 `OnPropertyChanged(nameof(...))`。
- 命令用 `RelayCommand` / `RelayCommand<T>`；可用性尽量用绑定的 `IsEnabled` 表达，而不是在命令里再判断一遍。
- 导航只走 `MainViewModel.CurrentPage`（`Navigate`）和 `MainWindow.SwitchPage`；进入页面调用 `Load()`，离开调用 `Leave()` 清理未开始的定时工作。
- 导航门槛集中在 `MainViewModel.CanNavigateTo*`（例如没有有效台词就不允许进入保存页），XAML 绑定到 `IsEnabled`。
- XAML：`TextBox.Text` 用 `UpdateSourceTrigger=PropertyChanged`；列表用 `ObservableCollection`；可见性用 `BooleanToVisibilityConverter` / `InverseBoolConverter`。

### 用户可见文案

- 一律加到 `Localization/Texts.cs`，按现有分区与前缀（`Save*`、`Ymmp*`、`Csv*`、`Python*`、`Detect*` …），不要散落在代码或 XAML 里。
- XAML 用 `{x:Static loc:Texts.Xxx}`；代码里用 `string.Format(Texts.Xxx, ...)`；只有纯符号或品牌名（如按钮 “...”、侧栏标题 “Re-Hatsuon Tool”）可以内联。
- 带悬停提示的文本用应用级 `HintedText` 样式（灰色虚线下划线），让用户看得出可以悬停：`<ContentControl Style="{StaticResource HintedText}" Content="{x:Static loc:Texts.Xxx}" ToolTip="{x:Static loc:Texts.XxxHint}" />`。纯符号按钮（如 “❌”）不加这条下划线。
- 弹框标题也来自 `Texts`；在 `MainWindow` 等窗口代码里用带 owner 的重载（`MessageBox.Show(this, ...)`）并给出默认按钮，在 ViewModel 里沿用现有的无 owner 写法。
- 错误提示要能指导下一步，尽量把 `ex.Message` 填进 `Texts.*` 的 `{0}` 占位符。

### 文件与数据

- 配置：`%LOCALAPPDATA%\Re-Hatsuon-Tool\config.json`；`AppConfig.Save()` 先写 `.tmp` 再替换，且只持久化校验通过的值（例如输错的 YMM4 目录不保存）。
- 未处理异常写 `%LOCALAPPDATA%\Re-Hatsuon-Tool\error.log`；正常流程不写日志文件，调试用 `Debug.WriteLine`。
- 写用户项目（`.ymmp`）：先写同目录临时文件再 `File.Replace` 原子替换；可选生成 `.ymmp.bak`；写入前比对文件长度与 `LastWriteTimeUtc`，发现被外部修改就放弃写入。任何失败都不能留下半个文件或覆盖用户数据。
- CSV 输出固定 UTF-8 BOM；读入统一走 `CsvFile.Decode` 自动识别编码（UTF-8 / Shift-JIS / GBK），并保持对旧版无引号格式的兼容。

### 线程与生命周期

- pythonnet 要求初始化与关闭在同一线程：Python 相关工作留在 UI 线程（预热用 `DispatcherTimer` 延后到页面淡入结束之后），不要丢进 `Task.Run`。
- 后台任务（更新检查等）用 `_cts.Token` 取消。`App.OnExit` 的顺序是：先释放单实例 mutex → 取消后台任务 → `PythonEngine.Shutdown()`，这样关窗后立刻重启不会被误判为“已在运行”。
- 单实例用命名 mutex（`Local\ReHatsuonTool.SingleInstance`）防止两个进程同时写同一个项目和配置。
- 丢弃用户输入前必须确认：关闭窗口时若还有未保存的台词，弹“有尚未保存的台词，是否丢弃并退出？”（`MainWindow.ConfirmClose`），默认不丢弃。
- 系统注销/关机时（`App.IsSessionEnding`）不要弹模态框，避免拖住关机流程。

### 错误处理

- 坏配置、坏路径、坏项目文件都不能让窗口打不开：检测失败落成 `IsXxxValid = false` + 具体错误文案，而不是抛出去。
- 不给“静默成功”：写入或转换失败要显示原因并保持数据不变（例如发音转换失败就不写 ymmp）。
- 缺失字段、文件被占用、越界输入都要有专门文案，不要让用户只看到 `NullReferenceException`。

## 测试约定

- xUnit v3；一个被测类型一个 `XxxTests.cs`，类写成 `public sealed class XxxTests`。
- 只用 `[Fact]`（仓库现状没有 `[Theory]`），方法名是英文行为句，可按子句用下划线分段：`StartsAfterTheFurthestItem_NotAfterTheLastArrayElement`。
- 断言要带信息：`Assert.True(result.Success, result.Error ?? "append failed")`。
- 涉及文件的测试用 `TestDirectory.Create()`（临时目录不可写时回退到输出目录），在 `IDisposable.Dispose` 里释放。
- 测试数据在内存里造（`TestYmmps.Create / AddItem / Write`），不依赖本机 YMM4 安装或样例 ymmp 文件。
- 只测可测的纯逻辑：不要在测试里 `new MainViewModel()`（会读写真实配置并发起网络请求），也不要构造 `Window`。
- 新行为要配测试，优先覆盖边界：空输入、空台词、未知角色/时间线、外部修改文件、失败后文件保持原样。

## 版本、分支与发布

- 版本号唯一来源是 `ReHatsuonTool.csproj` 的 `<Version>`（`x.y.z`）；CD 从它生成 tag `v<version>`、发行包名，并拒绝与已有 release 重复发布。
- 分支：`dev/vX.Y.Z` 做阶段开发，`fix/<topic>` 之类做修复；合并进 `master` 触发 CD。
- 提交信息用 Conventional Commits：`feat:` / `fix:` / `chore:` / `docs:` / `ci:` / `tests:` / `build:`，描述可用中文（仓库现状中英都有）。改版本号单独一条 `chore: bump version to x.y.z`。
- CD 会跑测试、打完整版与轻量版两个 zip，并检查包内有 `python\python313.dll`、`yukkurimandarin`，以及两次真实转换探测（带音声记号、不带音声记号各一次）。改动 Python 相关逻辑时要保证这两个探测仍能通过。
- `yukkuri-mandarin` **刻意不锁版本**：README 的安装命令与 CD 都是 `pip install "yukkuri-mandarin[jieba]"`（不带版本号、不用缓存），保证每次构建和发版都用上游最新版，及时拿到音声记号规则与发音数据的修复。代价是上游破坏性更新可能让构建失败，所以 CD 发版前会用打包的 Python 真实转换一次兜底；不要给这个包加版本上限或固定版本。
- `python/`、`bin/`、`obj/`、`publish*/`、`packages/`、`.vs/`、`*.user` 均不入库。

## 文档与待办

- 用户可见的行为或界面变化要同步更新 `README.md`（中文使用说明），截图放 `docs/assets/` 并沿用 `usage*.png` 的命名。
- 阶段任务写在 `TODO.txt`，按条目实现；完成一项就更新那一行，不要顺手改无关条目。

## 提交前检查清单

- [ ] `dotnet build ReHatsuonTool.sln -c Release` 0 警告 0 错误
- [ ] `dotnet run --project tests\ReHatsuonTool.Tests\ReHatsuonTool.Tests.csproj -c Release` 全部通过
- [ ] 新增或修改的用户可见文案都进了 `Texts.cs`
- [ ] 新行为有对应测试，边界情况有覆盖
- [ ] 用户可见变化已同步到 `README.md`
- [ ] 改动范围聚焦，没有无关重排或编码差异
