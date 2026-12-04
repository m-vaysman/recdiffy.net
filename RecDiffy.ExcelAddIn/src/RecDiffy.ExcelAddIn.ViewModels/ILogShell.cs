namespace RecDiffy.ExcelAddIn.ViewModels;

public interface ILogShell
{
    string FileStatus { get; }

    void Copy(string text);

    void OpenFolder();
}
