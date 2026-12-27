using System.Globalization;
using System.Windows.Controls;

namespace poligon_pezeglądarka_grafiki.View.Converters;

/// <summary>Reguła walidacji wymaganego pola formularza.</summary>
public class NotEmptyValidationRule : ValidationRule
{
    /// <summary>Odrzuca wartości puste i złożone wyłącznie z białych znaków.</summary>
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return string.IsNullOrWhiteSpace((value ?? "").ToString())
            ? new ValidationResult(false, Txt.Get("Message.ThisFieldIsRequired"))
            : ValidationResult.ValidResult;
    }
}
