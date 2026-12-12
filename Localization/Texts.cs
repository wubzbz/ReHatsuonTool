namespace ReHatsuonTool.Localization;

/// <summary>
/// Centralized UI text resources. Edit strings here instead of hunting through code.
/// </summary>
public static class Texts
{
    // Navigation
    public const string LicenseInfo = "MIT License © 2026 by wubzbz";

    // Window / Page titles
    public const string WindowTitle = "Re-Hatsuon Tool - 添加普通话语音物件";
    public const string NavSetup = "初始设定";
    public const string NavAdd = "添加台词";
    public const string NavSave = "保存到...";

    // Setup page
    public const string SetupPageTitle = "初始设定";
    public const string SetupCompleteBanner = "初始设定已完成，可以开始编辑台词啦！";
    public const string Ymm4StepTitle = "1. 选择 YMM4 安装目录";
    public const string Ymm4StepExeLabel = "EXE: ";
    public const string Ymm4StepHint = "path/to/YukkuriMovieMaker/";
    public const string YmmpStepTitle = "2. 选择 ymmp 项目";
    public const string YmmpStepHint = "YourProject.ymmp";
    public const string YmmpStepWarning = "请选择有效的 ymmp 项目（Timelines 非空，且每条时间线包含 Items）";

    // AddLines page
    public const string AddLinesPageTitle = "添加台词";
    public const string AddLinesTimelineLabel = "时间线: ";
    public const string AddLinesTimelineHint = "选择目标时间线";
    public const string AddLinesImportCsvButton = "从 CSV 导入";
    public const string AddLinesCharacterHint = "角色";
    public const string AddLinesSerifHint = "台词文本";
    public const string AddLinesDeleteTooltip = "删除此行";
    public const string AddLinesDeleteSymbol = "❌";

    // Save page
    public const string SavePageTitle = "保存到...";
    public const string SaveExportSectionTitle = "导出为 CSV 台本";
    public const string SaveYmmpAppendSectionTitle = "追加到 ymmp 项目";
    public const string SaveExportButton = "导出到...";
    public const string SaveExportDesc1 = "将保存 ";
    public const string SaveExportDesc2 = " 条台词为 CSV 台本文件。编码格式为 UTF-8 BOM。";
    public const string SaveExportedTo = "已保存到 ";
    public const string SaveAppendButton = "追加到 ymmp";
    public const string SaveAppendButtonInitializing = "初始化，请稍后…";
    public const string SaveKeepLines = "在追加后保留台词";
    public const string SaveBackupBeforeAppend = "追加前备份原项目（生成 .ymmp.bak）";
    public const string SaveIncludeAccentMarks = "包含音声记号";
    public const string SaveIncludeAccentMarksHint = "勾选时按普通话声调标注高低音（音声记号）；取消后只输出假名，发音会更接近棒读。";
    public const string SaveYmmpPathLabel = "项目路径:";
    public const string SaveYmmpTimelineLabel = " 时 间 线:";
    public const string SaveYmmpItemCountLabel = "已有物件:";
    public const string SaveYmmpStartTimeLabel = "追加起点:";
    public const string SaveYmmpNotSet = "（未设置）";
    public const string SaveAppendSuccess = "已在 {0} 追加 {1} 个语音物件到时间线 \"{2}\"";
    public const string SaveAppendSuccessBackedUp = "已在 {0} 追加 {1} 个语音物件到时间线 \"{2}\"（上一版已备份为 .bak）";
    public const string SaveYmmpNotFound = "ymmp 文件不存在";
    public const string SavePythonUnavailable = "Python 不可用。请检查 python 文件夹位置。";
    public const string SaveConversionFailed = "发音转换失败，未写入项目: {0}";
    public const string SaveYmmpAppendFailed = "追加失败: {0}";
    public const string SaveCsvExportFailed = "CSV 导出失败: {0}";
    public const string SaveCsvDialogTitle = "导出 CSV 台本";
    public const string SaveCsvDialogFilter = "CSV 文件 (*.csv)|*.csv";
    public const string SaveCsvDefaultExt = "csv";
    public const string SaveCsvDefaultFileName = "script.csv";
    public const string SaveImportCsvTitle = "导入 CSV 台本";
    public const string SaveImportCsvFilter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*";

    // CSV import report
    public const string CsvImportTitle = "导入 CSV";
    public const string CsvImportFailed = "CSV 导入失败: {0}";
    public const string CsvImportEmpty = "没有从 CSV 读到可用的台词。\n\n格式应为「角色名,台词」，一行一条；角色名需与 YMM4 的角色设置一致。";
    public const string CsvImportSummary = "已导入 {0} 条，跳过 {1} 条。";
    public const string CsvImportSkippedDetail = "\n其中空台词或格式不符 {0} 条，角色不存在 {1} 条。";
    public const string CsvImportUnknownNames = "\n找不到这些角色: {0}";
    public const string CsvImportConfirmMessage = "表格中已有 {0} 条台词。\n\n是：追加到现有台词之后\n否：替换为导入内容\n取消：不导入";
    public const string SaveYmmpItemsCountUnit = " 个";
    public const string SaveYmmpStartTimeFormat = "时间码：{0:D2}:{1:D2}:{2:D2}.{3:D2}  |  帧数：{4}";
    public const string SaveMessageBoxErrorTitle = "错误";

    // Application lifecycle
    public const string AlreadyRunning = "Re-Hatsuon Tool 已在运行，请在任务栏切回已打开的窗口。";
    public const string ExitUnsavedLinesTitle = "退出确认";
    public const string ExitUnsavedLinesMessage = "有尚未保存的台词，是否丢弃并退出？";
    public const string UnexpectedError = "发生未预期的错误：\n{0}\n\n可以继续操作，但建议保存工作后重启本工具。";

    // Ymmp appender error messages
    public const string YmmpAppendFileNotFound = "项目文件不存在";
    public const string YmmpAppendNoValidLines = "没有可追加的台词";
    public const string YmmpAppendJsonParseFailed = "项目文件不是有效的 JSON";
    public const string YmmpAppendNoTimelinesFound = "项目中没有 Timelines";
    public const string YmmpAppendTimelineNotFound = "找不到时间线 \"{0}\"";
    public const string YmmpAppendCharacterMissing = "项目中找不到角色: {0}";
    public const string YmmpAppendFileAccessFailed = "无法读写项目文件（请确认 YMM4 没有打开它）: {0}";
    public const string YmmpAppendBackupFailed = "备份原项目失败，未写入项目（可关闭备份后重试）: {0}";
    public const string YmmpAppendTimelineNotSelected = "尚未选择目标时间线";
    public const string YmmpAppendTimelineAmbiguous = "存在多条名为 \"{0}\" 的时间线，无法确定要写入哪一条";
    public const string YmmpAppendFpsMissing = "无法确定时间线帧率（VideoInfo.FPS 缺失或不是整数）";
    public const string YmmpAppendTempWriteFailed = "无法写入临时文件（磁盘空间或权限不足）: {0}";
    public const string YmmpAppendReplaceFailed = "无法替换项目文件（可能被占用或只读）: {0}";
    public const string YmmpAppendFileChanged = "项目文件在追加期间被其他程序修改，已取消写入，请重试";

    // Ymm4 detection
    public const string DetectDirEmpty = "请输入 YMM4 安装目录";
    public const string DetectDirNotFound = "目录不存在";
    public const string DetectExeNotFound = "未找到 YukkuriMovieMaker.exe";
    public const string DetectNoUserSetting = "找到 exe，但 user\\setting 目录不存在（可能尚未运行过 YMM4）";
    public const string DetectNoVersionFolder = "user\\setting 下未找到版本号文件夹";
    public const string DetectNoCharSettings = "找到版本 {0}，但角色设定文件不存在";
    public const string DetectNoAquesTalkChars = "角色设置里没有 AquesTalk 角色，请先在 YMM4 中添加一个 AquesTalk 角色";
    public const string DetectFailed = "检测 YMM4 目录失败: {0}";    public const string DetectVersionFormat = "YMM4 版本: {0}";
    public const string DetectVersionFailed = "无法检测版本";

    // Ymmp validation
    public const string YmmpFileNotFound = "文件不存在";
    public const string YmmpNoTimelines = "缺少 Timelines 字段";
    public const string YmmpTimelinesEmpty = "Timelines 为空";
    public const string YmmpTimelineMissingItems = "时间线 \"{0}\" 缺少 Items 字段";
    public const string YmmpItemsNotArray = "时间线 \"{0}\" 的 Items 不是数组";
    public const string YmmpJsonInvalid = "JSON 格式无效: {0}";
    public const string YmmpReadFailed = "读取失败: {0}";
    public const string YmmpSummaryFormat = "  Timelines: {0}, VoiceItems: {1}";
    public const string YmmpTimelineItemFormat = "{0} ({1} 个语音物件)";
    public const string YmmpErrorPrefix = "【错误】";

    // Character settings
    public const string CharsEmpty = "0 个角色";
    public const string CharsSummaryFormat = "  共 {0} 个角色:";
    public const string CharsMoreFormat = "    ... 还有 {0} 个";
    public const string CharsUnknownName = "?";

    // File dialogs
    public const string DlgYmm4Title = "选择 YMM4 安装目录";
    public const string DlgYmmpTitle = "选择 ymmp 项目文件";
    public const string DlgYmmpFilter = "YMM4 项目 (*.ymmp)|*.ymmp|所有文件 (*.*)|*.*";

    // Python diagnostics
    public const string PythonDllNotFound = "找不到 Python 运行库，已尝试: {0}";
    public const string PythonNetError = "Python.NET 初始化失败: {0}";
    public const string PythonMandarinOk = "Python.NET {0} · yukkurimandarin {1} · 试转换「{2}」";
    public const string PythonMandarinError = "Python.NET {0} 已就绪，但 yukkurimandarin 不可用: {1}";
    public const string PythonMandarinImportFailed = "yukkurimandarin 加载失败: {0}";
    public const string PythonConvertFailed = "第 {0} 行发音转换失败: {1}";
    public const string PythonConvertEmpty = "第 {0} 行没有生成发音（{1}），已取消写入";
    public const string PythonInitializing = "正在初始化转换引擎…";

    // Update checking
    public const string UpdateAvailable = "✨发现新版本{0} 点击更新";
}
