# Re-Hatsuon Tool

<div align="center">
	<img src="./docs/assets/banner.png" alt="Re-Hatsuon Tool" width="100%" />
</div>

为 [YukkuriMovieMaker4](https://manjubox.net/ymm4/) 添加普通话发音语音物件（Voice Item）的桌面工具。

通过 [python.NET](https://github.com/pythonnet/pythonnet) 嵌入 Python 运行时，调用 [yukkuri-mandarin](https://github.com/wubzbz/yukkuri-mandarin) 将中文台词转换为可带音声记号的假名发音，批量追加到 YMM4 项目中。

## 系统要求

- Windows 10 / 11 (x64)

- [YukkuriMovieMaker4](https://manjubox.net/ymm4/) 本体

	- 需要至少运行过一次以生成配置文件，工具才能正确检测安装目录和版本。

> Python 运行时随 Release 包分发，无需单独安装。

## 下载

> [!NOTE]
> 完整版和轻量版的区别：完整版下载就能用，但是体积较大；轻量版体积小，但需要安装.NET 8.0桌面运行时。两者功能完全相同。

### 完整版

前往 [Releases](https://github.com/wubzbz/ReHatsuonTool/releases) 下载最新 `ReHatsuonTool-vX.X.X-win-x64.zip`，解压后运行 `ReHatsuonTool.exe`。

### 轻量版

首先确认你电脑上已经安装了 .NET 8.0 Desktop Runtime。如果没有，请在这里下载：

- [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/zh-cn/download/dotnet/thank-you/runtime-desktop-8.0.27-windows-x64-installer)

然后，前往 [Releases](https://github.com/wubzbz/ReHatsuonTool/releases) 下载最新 `ReHatsuonTool-vX.X.X-win-x64-lite.zip`，解压后运行 `ReHatsuonTool.exe`。

> [!NOTE]
> 为什么会有“开发者未知”的安全提示？<br>
> 因为这个工具是我个人开发的，尚未进行代码签名认证，所以 Windows 可能会显示安全警告。请放心，这个工具是安全的（代码开源，使用Github Actions构建并发布），你可以选择“仍要运行”来使用它。

## 使用流程

![usage1](./docs/assets/usage1.png)

1. **初始设定** — 分别选择 YMM4 安装目录（上图1）和要编辑的 `.ymmp` 项目文件（上图2）。 工具会自动检测 YMM4 版本和项目中已有的角色列表，供后续添加台词时选择。

![usage2](./docs/assets/usage2.png)

2. **添加台词** — 选择目标时间线[^1]（上图3），逐行输入角色和台词；或点击“从 CSV 导入”（上图4）批量导入。 CSV 文件应包含两列：角色名称和台词文本，支持 UTF-8、Shift-JIS、GBK 编码（工具会自动识别）。 导入后可在表格中预览和编辑台词。

> [!TIP]
> 目前仅支持以 AquesTalk 为 TTS 引擎的角色。

3. **编辑台词** - 在表格中编辑角色和台词文本，角色来自 YMM4 中的“角色设置”（下图）。如果无法选择角色，请先在 YMM4 中添加至少一个角色并保存项目。点击台词文本单元格右侧的“❌”按钮，可以删除该行。

![ymm4-char](./docs/assets/ymm4-char.png)

![usage3](./docs/assets/usage3.png)

4. **保存到** — 可以导出为 CSV（上图5），或把台词追加到 ymmp 项目（上图6）（自动追加到当前时间线的末尾）。为防止重复添加，已添加的台词会被清除。如果需要在追加后继续编辑台词，请勾选“在追加后保留台词”（上图7）；或者先保存为 CSV，再从 CSV 导入进行编辑。追加前可勾选“追加前备份原项目”，上一版会保留为 `<项目>.ymmp.bak`（每次追加覆盖该文件）。“包含音声记号”（上图8）默认勾选，会按普通话声调在发音里标出高低音；取消后只写入假名，发音会更平（更接近棒读）。“追加前备份原项目”和“包含音声记号”会记住上次的选择。

[^1]: 所谓时间线（Timeline）就是 YMM4 中的“主合成”与“次合成”。也类似于Premiere等视频编辑软件中的序列（Sequence）。工具会自动检测项目中已有的时间线供选择。

![ymm4-finish](./docs/assets/ymm4-finish.png)

5. **完成** — 打开 YMM4 项目，检查新添加的台词物件是否正确生成。如果需要修改或删除已添加的台词，请在 YMM4 中直接编辑或删除对应的语音物件。

> [!TIP]
> 关闭窗口时如果台词表格里还有内容，工具会先询问“有尚未保存的台词，是否丢弃并退出？”，选“否”即可返回继续编辑。Windows 注销或关机时不会弹出这个提示。

## 更新和卸载

- 更新：下载新版本覆盖旧文件。

- 卸载：删除 `ReHatsuonTool` 文件夹即可。

## 开发构建

> 以下内容是为开发者准备的。

### 1. 准备 Python 运行时和依赖包

`python/` 目录不纳入版本库（见 `.gitignore`），需要本地准备。前往 [Python 官方网站](https://www.python.org/downloads/windows/) 下载 **Python 3.13 嵌入版**（Windows x86-64 embeddable zip file），解压到仓库根目录下的 `python/`（与 `ReHatsuonTool.csproj` 同级），然后在 PowerShell 中执行：

```powershell
cd python

# 安装 pip
.\python.exe -c "import urllib.request; urllib.request.urlretrieve('https://bootstrap.pypa.io/get-pip.py', 'get-pip.py')"
.\python.exe get-pip.py --no-warn-script-location

# 启用 site 模块，让 Lib\site-packages 进入 sys.path
$pthFile = 'python313._pth'
(Get-Content $pthFile) -replace '#import site', 'import site' | Set-Content $pthFile

# 安装 yukkuri-mandarin 和依赖包
.\python.exe -m pip install setuptools wheel
.\python.exe -m pip install "yukkuri-mandarin[jieba]"
```

### 2. 构建

```powershell
dotnet build ReHatsuonTool.csproj -c Release
```

> [!NOTE]
> 普通 `dotnet build` 只生成程序本体，不会复制 `python/`。需要可直接运行的分发包时用 `dotnet publish`，`CopyPythonEmbedded` 目标会把 `python/` 复制到输出目录：
>
> ```powershell
> dotnet publish ReHatsuonTool.csproj -c Release -r win-x64 --self-contained false -o publish
> ```

### 3. 运行测试

```powershell
dotnet run --project tests\ReHatsuonTool.Tests\ReHatsuonTool.Tests.csproj -c Debug
```

> [!NOTE]
> 测试工程基于 xUnit.net v3 + Microsoft.Testing.Platform，本身就是一个可执行程序，用 `dotnet run` 直接运行。这里刻意不用 `dotnet test`：在部分受限环境中它需要回连 MSBuild 的命名管道（或打开父进程句柄），会被系统拒绝而无法执行测试。

<div align = "center">
	<a href="https://github.com/wubzbz/yukkuri-mandarin"><img src="./Images/badge.png" alt="badge" width="200"/></a>
</div>

## 许可证

MIT License © 2026 wubzbz
