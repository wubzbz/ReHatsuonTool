using System.IO;
using System.Windows.Input;
using Microsoft.Win32;
using ReHatsuonTool.Localization;
using ReHatsuonTool.Models;
using ReHatsuonTool.Services;

namespace ReHatsuonTool.ViewModels;

public class SetupViewModel : BaseViewModel
{
    private readonly AppConfig _config;
    private string _ymm4Directory = string.Empty;
    private string _ymmpFilePath = string.Empty;
    private string _ymm4Status = string.Empty;
    private string _ymmpStatus = string.Empty;
    private string _versionInfo = string.Empty;
    private string _charactersSummary = string.Empty;
    private bool _isYmm4Valid;
    private bool _isYmmpValid;
    private bool _isSetupComplete;
    private string _ymm4Error = string.Empty;

    public SetupViewModel(AppConfig config)
    {
        _config = config;

        _ymm4Directory = config.Ymm4Directory ?? string.Empty;
        _ymmpFilePath = config.YmmpFilePath ?? string.Empty;

        BrowseYmm4Command = new RelayCommand(BrowseYmm4);
        BrowseYmmpCommand = new RelayCommand(BrowseYmmp);

        try
        {
            if (!string.IsNullOrEmpty(_ymm4Directory))
                ValidateYmm4();
            if (!string.IsNullOrEmpty(_ymmpFilePath))
                ValidateYmmp();
        }
        catch (Exception ex)
        {
            // A bad saved path must never prevent the window from opening.
            IsYmm4Valid = false;
            IsYmmpValid = false;
            Ymm4Error = string.Format(Texts.DetectFailed, ex.Message);
            UpdateSetupComplete();
        }
    }

    public string Ymm4Directory
    {
        get => _ymm4Directory;
        set
        {
            if (!SetProperty(ref _ymm4Directory, value)) return;

            ValidateYmm4();
            // Persist only a working directory: a typo must not become the startup path.
            if (IsYmm4Valid)
            {
                _config.Ymm4Directory = value;
                _config.Save();
            }
        }
    }

    public string YmmpFilePath
    {
        get => _ymmpFilePath;
        set
        {
            if (SetProperty(ref _ymmpFilePath, value))
            {
                _config.YmmpFilePath = value;
                _config.Save();
                ValidateYmmp();
            }
        }
    }

    public string Ymm4Status
    {
        get => _ymm4Status;
        set => SetProperty(ref _ymm4Status, value);
    }

    /// <summary>Why the YMM4 setup is not usable yet; shown in the warning box.</summary>
    public string Ymm4Error
    {
        get => _ymm4Error;
        set => SetProperty(ref _ymm4Error, value);
    }

    public string YmmpStatus
    {
        get => _ymmpStatus;
        set => SetProperty(ref _ymmpStatus, value);
    }

    public string VersionInfo
    {
        get => _versionInfo;
        set => SetProperty(ref _versionInfo, value);
    }

    public string CharactersSummary
    {
        get => _charactersSummary;
        set => SetProperty(ref _charactersSummary, value);
    }

    public bool IsYmm4Valid
    {
        get => _isYmm4Valid;
        set => SetProperty(ref _isYmm4Valid, value);
    }

    public bool IsYmmpValid
    {
        get => _isYmmpValid;
        set => SetProperty(ref _isYmmpValid, value);
    }

    public bool IsSetupComplete
    {
        get => _isSetupComplete;
        set => SetProperty(ref _isSetupComplete, value);
    }

    public ICommand BrowseYmm4Command { get; }
    public ICommand BrowseYmmpCommand { get; }

    private void ValidateYmm4()
    {
        var result = Ymm4Detector.Detect(_ymm4Directory);

        var characterCount = result.CharacterSettingsPath != null
            ? CharacterLoader.Load(result.CharacterSettingsPath).Count
            : 0;

        IsYmm4Valid = result.ExeFound && result.Version != null
                      && result.CharacterSettingsPath != null && characterCount > 0;

        if (!result.ExeFound)
        {
            Ymm4Status = Texts.YmmpErrorPrefix + (result.Error ?? "");
            VersionInfo = "";
            CharactersSummary = "";
            Ymm4Error = result.Error ?? Texts.DetectExeNotFound;
        }
        else
        {
            Ymm4Status = result.ExePath!;

            if (result.Version == null)
            {
                VersionInfo = "";
                CharactersSummary = "";
                Ymm4Error = result.Error ?? Texts.DetectVersionFailed;
            }
            else
            {
                VersionInfo = string.Format(Texts.DetectVersionFormat, result.Version);
                CharactersSummary = result.CharactersSummary ?? "";

                if (result.CharacterSettingsPath == null)
                    Ymm4Error = result.Error ?? string.Format(Texts.DetectNoCharSettings, result.Version);
                else if (characterCount == 0)
                    Ymm4Error = Texts.DetectNoAquesTalkChars;
                else
                    Ymm4Error = "";

                if (IsYmm4Valid)
                {
                    _config.DetectedVersion = result.Version;
                    _config.CharacterSettingsPath = result.CharacterSettingsPath;
                }
            }
        }

        UpdateSetupComplete();
    }

    private void ValidateYmmp()
    {
        var result = YmmpValidator.Validate(_ymmpFilePath);
        IsYmmpValid = result.IsValid;

        if (result.IsValid)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Format(Texts.YmmpSummaryFormat, result.TimelineNames?.Count ?? 0, result.VoiceItemCount));
            if (result.TimelineNames != null)
            {
                foreach (var name in result.TimelineNames)
                    sb.AppendLine("    " + name);
            }
            YmmpStatus = sb.ToString().TrimEnd();
        }
        else
        {
            YmmpStatus = Texts.YmmpErrorPrefix + (result.ErrorMessage ?? "");
        }

        UpdateSetupComplete();
    }

    private void UpdateSetupComplete()
    {
        IsSetupComplete = IsYmm4Valid && IsYmmpValid;
    }

    private void BrowseYmm4()
    {
        var dialog = new OpenFolderDialog
        {
            Title = Texts.DlgYmm4Title,
            InitialDirectory = _ymm4Directory
        };

        if (dialog.ShowDialog() == true)
        {
            Ymm4Directory = dialog.FolderName;
        }
    }

    private void BrowseYmmp()
    {
        var dialog = new OpenFileDialog
        {
            Title = Texts.DlgYmmpTitle,
            Filter = Texts.DlgYmmpFilter,
            InitialDirectory = Path.GetDirectoryName(_ymmpFilePath),
            FileName = Path.GetFileName(_ymmpFilePath)
        };

        if (dialog.ShowDialog() == true)
        {
            YmmpFilePath = dialog.FileName;
        }
    }
}
