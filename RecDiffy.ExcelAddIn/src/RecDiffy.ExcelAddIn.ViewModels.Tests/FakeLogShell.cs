using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeLogShell : ILogShell
{
    public List<string> Copied { get; } = [];

    public int FolderOpened { get; private set; }

    public string FileStatus => "Also saved to RecDiffy-test.log.";

    public void Copy(string text) => Copied.Add(text);

    public void OpenFolder() => FolderOpened++;
}
