using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;

namespace RecDiffy.Excel.Tests.Support;

/// <summary>Skips a test with a clear message when LibreOffice is not available.</summary>
public sealed class LibreOfficeFactAttribute : FactAttribute
{
    public LibreOfficeFactAttribute()
    {
        if (LibreOffice.Available is false)
            Skip = LibreOffice.Missing;
    }
}
