using System.IO;

namespace ReHatsuonTool.Tests;

/// <summary>
/// Creates a disposable directory for a test. The system temp folder is preferred, but some
/// restricted environments deny writes there while the build output stays writable, so the
/// output directory is used as a fallback.
/// </summary>
internal sealed class TestDirectory : IDisposable
{
    private TestDirectory(string path) => Path = path;

    public string Path { get; }

    public static TestDirectory Create()
    {
        var name = "rehatsuon-tests-" + Guid.NewGuid().ToString("N")[..8];
        var candidates = new[] { System.IO.Path.GetTempPath(), AppContext.BaseDirectory };

        foreach (var root in candidates)
        {
            try
            {
                var path = System.IO.Path.Combine(root, name);
                Directory.CreateDirectory(path);
                return new TestDirectory(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Try the next candidate.
            }
        }

        throw new InvalidOperationException(
            "Could not create a test directory in: " + string.Join(", ", candidates));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch
        {
            // Best effort: a leftover directory must not fail the test.
        }
    }
}
