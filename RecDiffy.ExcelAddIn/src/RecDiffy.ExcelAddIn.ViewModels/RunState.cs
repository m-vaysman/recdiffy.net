using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace RecDiffy.ExcelAddIn.ViewModels;

public enum RunState
{
    NotRun,
    Running,
    Completed,
    Canceled,
    Failed,
}
