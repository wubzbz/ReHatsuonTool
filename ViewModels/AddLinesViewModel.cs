using Microsoft.Win32;
using ReHatsuonTool.Models;
using ReHatsuonTool.Services;
using ReHatsuonTool.Localization;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;

namespace ReHatsuonTool.ViewModels;

public class AddLinesViewModel : BaseViewModel
{
    private readonly AppConfig _config;
    private List<CharacterInfo> _allCharacters = [];
    private CharacterInfo? _lastCharacter;

    private string? _selectedTimelineName;
    private string? _loadedCharacterSettingsPath;
    private bool _hasValidLines;

    public AddLinesViewModel(AppConfig config)
    {
        _config = config;
        ImportCsvCommand = new RelayCommand(ImportCsv);
        DeleteLineCommand = new RelayCommand<LineViewModel>(DeleteLine);
    }

    public ObservableCollection<LineViewModel> Lines { get; } = [];
    public ObservableCollection<string> TimelineNames { get; } = [];
    public ICommand ImportCsvCommand { get; }
    public ICommand DeleteLineCommand { get; }

    public string? SelectedTimelineName
    {
        get => _selectedTimelineName;
        set => SetProperty(ref _selectedTimelineName, value);
    }

    public bool HasValidLines
    {
        get => _hasValidLines;
        set => SetProperty(ref _hasValidLines, value);
    }

    public IEnumerable<LineViewModel> ValidLines =>
        Lines.Where(l => !string.IsNullOrWhiteSpace(l.Text) && l.Character != null);

    /// <summary>
    /// True when the table still holds typed text, i.e. closing the window would drop work the
    /// user has not written to a CSV or the project yet. The trailing blank row never counts.
    /// </summary>
    public bool HasUnsavedLines => Lines.Any(l => !string.IsNullOrWhiteSpace(l.Text));

    public List<CharacterInfo> AllCharacters => _allCharacters;

    public void Load()
    {
        // Reload when the detected character settings file changes (YMM4 updated or a different
        // install was selected); keep the previous list when the path did not change.
        var settingsPath = _config.CharacterSettingsPath;
        if (!string.Equals(_loadedCharacterSettingsPath, settingsPath, StringComparison.OrdinalIgnoreCase))
        {
            _loadedCharacterSettingsPath = settingsPath;
            _allCharacters = string.IsNullOrEmpty(settingsPath)
                ? []
                : CharacterLoader.Load(settingsPath);
            OnPropertyChanged(nameof(AllCharacters));
        }

        var currentSelection = SelectedTimelineName;
        TimelineNames.Clear();
        var ymmpPath = _config.YmmpFilePath;
        if (!string.IsNullOrEmpty(ymmpPath))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(ymmpPath));
                var timelines = doc.RootElement.GetProperty("Timelines");
                foreach (var tl in timelines.EnumerateArray())
                {
                    var name = tl.GetProperty("Name").GetString() ?? "?";
                    TimelineNames.Add(name);
                }
            }
            catch { }
        }

        if (currentSelection != null && TimelineNames.Contains(currentSelection))
            SelectedTimelineName = currentSelection;
        else
            SelectedTimelineName = TimelineNames.FirstOrDefault();

        if (Lines.Count == 0)
            AddNewLineInternal(null);
    }

    public void AddNewLine() => AddNewLineInternal(_lastCharacter);

    private void AddNewLineInternal(CharacterInfo? defaultChar)
    {
        // Previous last line becomes deletable
        if (Lines.Count > 0) Lines[^1].CanDelete = true;

        // Default to first character if none specified
        defaultChar ??= _allCharacters.FirstOrDefault();

        var line = new LineViewModel(defaultChar) { CanDelete = false };
        line.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LineViewModel.Character))
            {
                RefreshHasValidLines();
                return;
            }

            if (e.PropertyName != nameof(LineViewModel.IsTextValid)) return;

            // Clearing the text must refresh the navigation state as well, not only setting it.
            RefreshHasValidLines();
            if (!line.IsTextValid) return;

            _lastCharacter = line.Character;
            if (line == Lines[^1] && !string.IsNullOrWhiteSpace(line.Text))
                AddNewLineInternal(_lastCharacter);
        };
        Lines.Add(line);
        RefreshHasValidLines();
    }

    public void DeleteLine(LineViewModel? line)
    {
        if (line == null || Lines.Count <= 1) return;
        Lines.Remove(line);
        RefreshHasValidLines();
    }

    private void RefreshHasValidLines()
    {
        HasValidLines = Lines.Any(l => l.IsTextValid && l.Character != null);
    }

    private void ImportCsv()
    {
        var dialog = new OpenFileDialog
        {
            Title = Texts.SaveImportCsvTitle,
            Filter = Texts.SaveImportCsvFilter
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            var charMap = _allCharacters.ToDictionary(
                c => c.Name, StringComparer.OrdinalIgnoreCase);

            var bytes = File.ReadAllBytes(dialog.FileName);
            var text = CsvFile.Decode(bytes, candidate => CountKnownCharacters(candidate, charMap));
            var rows = CsvFile.Parse(text, out var malformed);

            if (Lines.Count == 0)
                AddNewLineInternal(null);

            var existing = Lines.Count(l => !string.IsNullOrWhiteSpace(l.Text));
            if (existing > 0)
            {
                var choice = System.Windows.MessageBox.Show(
                    string.Format(Texts.CsvImportConfirmMessage, existing),
                    Texts.CsvImportTitle,
                    System.Windows.MessageBoxButton.YesNoCancel,
                    System.Windows.MessageBoxImage.Question);

                if (choice == System.Windows.MessageBoxResult.Cancel)
                    return;

                if (choice == System.Windows.MessageBoxResult.No)
                {
                    Lines.Clear();
                    AddNewLineInternal(null);
                }
            }

            var imported = 0;
            var skippedBlank = 0;
            var skippedUnknown = 0;
            var unknown = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (charName, serif) in rows)
            {
                if (string.IsNullOrWhiteSpace(serif))
                {
                    skippedBlank++;
                    continue;
                }

                if (!charMap.TryGetValue(charName, out var character))
                {
                    unknown.Add(charName);
                    skippedUnknown++;
                    continue;
                }

                _lastCharacter = character;

                // If last line is empty, fill it; otherwise add via internal method
                var last = Lines[^1];
                if (string.IsNullOrWhiteSpace(last.Text))
                {
                    last.Character = character;
                    last.Text = serif;
                }
                else
                {
                    AddNewLineInternal(character);
                    Lines[^1].Text = serif;
                }
                imported++;
            }

            // Ensure trailing empty line
            if (Lines.Count == 0 || !string.IsNullOrWhiteSpace(Lines[^1].Text))
                AddNewLineInternal(_lastCharacter);
            RefreshHasValidLines();

            ReportImport(imported, skippedBlank + skippedUnknown + malformed,
                skippedBlank + malformed, skippedUnknown, unknown);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                string.Format(Texts.CsvImportFailed, ex.Message), Texts.SaveMessageBoxErrorTitle);
        }
    }

    private static int CountKnownCharacters(string text, Dictionary<string, CharacterInfo> charMap)
        => CsvFile.Parse(text).Count(row => charMap.ContainsKey(row.Character));

    private static void ReportImport(
        int imported,
        int skippedTotal,
        int skippedFormat,
        int skippedUnknown,
        IReadOnlyCollection<string> unknownNames)
    {
        if (skippedTotal > 0)
        {
            var message = string.Format(Texts.CsvImportSummary, imported, skippedTotal)
                          + string.Format(Texts.CsvImportSkippedDetail, skippedFormat, skippedUnknown);

            if (unknownNames.Count > 0)
            {
                var names = string.Join("、", unknownNames.Take(5));
                if (unknownNames.Count > 5) names += "…";
                message += string.Format(Texts.CsvImportUnknownNames, names);
            }

            System.Windows.MessageBox.Show(
                message, Texts.CsvImportTitle,
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        if (imported == 0)
        {
            System.Windows.MessageBox.Show(
                Texts.CsvImportEmpty,
                Texts.CsvImportTitle, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
    }
}
