using Python.Runtime;
using System.Diagnostics;
using System.IO;
using ReHatsuonTool.Localization;

namespace ReHatsuonTool.Services;

public static class PythonHatsuonService
{
    /// <summary>
    /// Result of a batch conversion. When <see cref="Success"/> is false the batch must not be
    /// appended: writing the serif as its own hatsuon produces a voice item that YukkuriMovieMaker
    /// cannot pronounce, and the user would only notice after opening the project.
    /// </summary>
    public sealed record ConversionResult(bool Success, string? Error, IReadOnlyDictionary<int, string> Hatsuon)
    {
        public static ConversionResult Failed(string error) => new(false, error, new Dictionary<int, string>());

        public static ConversionResult Completed(Dictionary<int, string> hatsuon) => new(true, null, hatsuon);
    }

    /// <summary>Probe text used by <see cref="Diagnose"/> to prove the whole chain works.</summary>
    private const string DiagnoseSample = "测试";

    private static string? _pythonDir;
    private static bool _initialized;
    private static string? _okDiagnostic;
    private static string? _failedDiagnostic;
    private static DateTime _failedAtUtc;
    private static readonly TimeSpan FailureCacheDuration = TimeSpan.FromSeconds(30);

    private static string PythonDir => _pythonDir ??= FindPythonDir();
    private static string PythonDll => Path.Combine(PythonDir, "python313.dll");
    private static string LibSitePackages => Path.Combine(PythonDir, "Lib", "site-packages");

    private static string FindPythonDir()
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir != null)
        {
            var candidate = Path.Combine(dir, "python");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "python313.dll")))
                return candidate;
            dir = Path.GetDirectoryName(dir);
        }
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "python");
    }

    public static bool IsAvailable => File.Exists(PythonDll);

    /// <summary>True once a diagnostic succeeded, i.e. further <see cref="Diagnose"/> calls are cheap.</summary>
    public static bool IsReady => _okDiagnostic != null;

    /// <summary>Reports the state of the whole chain, caching both success and failure.</summary>
    public static string Diagnose()
    {
        if (_okDiagnostic != null)
            return _okDiagnostic;

        if (_failedDiagnostic != null && DateTime.UtcNow - _failedAtUtc < FailureCacheDuration)
            return _failedDiagnostic;

        var result = DiagnoseCore();
        if (_okDiagnostic == null)
        {
            _failedDiagnostic = result;
            _failedAtUtc = DateTime.UtcNow;
        }
        return result;
    }

    /// <summary>
    /// Reports the state of the whole chain: the runtime, the Python.NET bridge and a real
    /// conversion through yukkurimandarin. A healthy result is cached, because the check loads
    /// the jieba dictionary.
    /// </summary>
    private static string DiagnoseCore()
    {
        if (_okDiagnostic != null)
            return _okDiagnostic;

        if (!IsAvailable)
            return string.Format(Texts.PythonDllNotFound, PythonDir);

        try
        {
            EnsureInitialized();
        }
        catch (Exception ex)
        {
            return string.Format(Texts.PythonNetError, ShortError(ex));
        }

        try
        {
            using (Py.GIL())
            {
                dynamic sys = Py.Import("sys");
                // sys.version starts with the bare version, then build/compiler details.
                string runtimeVersion = sys.version.ToString().Split('\n')[0].Trim().Split(' ')[0];

                try
                {
                    dynamic ym = Py.Import("yukkurimandarin");
                    string packageVersion = ym.__version__.ToString();
                    string sample = ym.text_convert(DiagnoseSample).ToString();

                    _okDiagnostic = string.Format(Texts.PythonMandarinOk,
                        runtimeVersion, packageVersion, sample);
                    return _okDiagnostic;
                }
                catch (Exception ex)
                {
                    return string.Format(Texts.PythonMandarinError, runtimeVersion, ShortError(ex));
                }
            }
        }
        catch (Exception ex)
        {
            return string.Format(Texts.PythonNetError, ShortError(ex));
        }
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        Runtime.PythonDLL = PythonDll;
        PythonEngine.Initialize();
        
        // Add site-packages to path
        using (Py.GIL())
        {
            dynamic sys = Py.Import("sys");
            sys.path.insert(0, LibSitePackages);
        }
        
        _initialized = true;
    }

    public static ConversionResult Convert(
        IEnumerable<(int Index, string Serif)> items,
        bool includeAccentMarks = true)
    {
        var inputList = items.ToList();
        var hatsuon = new Dictionary<int, string>();
        if (inputList.Count == 0)
            return ConversionResult.Completed(hatsuon);

        if (!IsAvailable)
            return ConversionResult.Failed(string.Format(Texts.PythonDllNotFound, PythonDir));

        try
        {
            EnsureInitialized();
        }
        catch (Exception ex)
        {
            return ConversionResult.Failed(string.Format(Texts.PythonNetError, ShortError(ex)));
        }

        try
        {
            using (Py.GIL())
            {
                PyObject convertFunc;
                try
                {
                    using PyObject ym = Py.Import("yukkurimandarin");
                    convertFunc = ym.GetAttr("text_convert");
                }
                catch (Exception ex)
                {
                    return ConversionResult.Failed(
                        string.Format(Texts.PythonMandarinImportFailed, ShortError(ex)));
                }

                // ToPython() yields a real Python bool; FromManagedObject() would wrap a
                // System.Boolean proxy, which is always truthy and silently ignores the option.
                using (convertFunc)
                using (PyObject withoutAccent = (!includeAccentMarks).ToPython())
                {
                    // text_convert declares without_accent as keyword-only, which dynamic dispatch
                    // cannot express, so the argument is marshalled through an explicit keyword
                    // dict instead. includeAccentMarks is the save page option, i.e. the inverse.
                    using var kwargs = new PyDict { ["without_accent"] = withoutAccent };

                    foreach (var item in inputList)
                    {
                        try
                        {
                            var converted = convertFunc
                                .Invoke(new PyObject[] { new PyString(item.Serif) }, kwargs)
                                .ToString() ?? string.Empty;

                            // A CJK serif must produce kana; an empty result would silently create a
                            // voice item without any pronunciation.
                            if (string.IsNullOrWhiteSpace(converted) && ContainsCjk(item.Serif))
                            {
                                return ConversionResult.Failed(string.Format(
                                    Texts.PythonConvertEmpty, item.Index + 1, item.Serif));
                            }

                            hatsuon[item.Index] = converted;
                        }
                        catch (Exception ex)
                        {
                            // A single failure aborts the batch: a line must never be written with
                            // its serif as hatsuon just because the conversion threw.
                            return ConversionResult.Failed(string.Format(
                                Texts.PythonConvertFailed, item.Index + 1, ShortError(ex)));
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Python.NET] Error: {ex}");
            return ConversionResult.Failed(string.Format(Texts.PythonNetError, ShortError(ex)));
        }

        return ConversionResult.Completed(hatsuon);
    }

    /// <summary>True when the text contains a CJK ideograph, i.e. a character that needs kana.</summary>
    private static bool ContainsCjk(string text)
    {
        foreach (var c in text)
        {
            if (c is >= '\u3400' and <= '\u9FFF') return true;
        }
        return false;
    }

    /// <summary>
    /// Python exceptions carry a multi-line traceback; keep the line that explains the failure.
    /// </summary>
    private static string ShortError(Exception ex)
    {
        var lines = ex.Message
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("at ", StringComparison.Ordinal))
            .ToList();

        if (lines.Count == 0)
            return ex.GetType().Name;

        var message = lines.FirstOrDefault(l => l.Contains("rror", StringComparison.OrdinalIgnoreCase)
                                                || l.Contains("xception", StringComparison.OrdinalIgnoreCase))
                      ?? lines[^1];

        return message.Length > 300 ? message[..300] + "…" : message;
    }
}
