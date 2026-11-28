using System.Runtime.CompilerServices;
using System.Text;

namespace ReHatsuonTool.Tests;

internal static class TestEnvironment
{
    /// <summary>CsvFile.Decode needs the legacy code pages (GBK / Shift-JIS) registered.</summary>
    [ModuleInitializer]
    internal static void Initialize() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
}
