# Proven Patterns — `reporting-printing-agent`

## Safe Excel Cell Formula-Injection Sanitizer (C# & VB.NET)
```csharp
public static string SanitizeSpreadsheetCell(string? value)
{
    if (string.IsNullOrEmpty(value)) return string.Empty;
    return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
}
```
```vbnet
Public Shared Function SanitizeSpreadsheetCell(value As String) As String
    If String.IsNullOrEmpty(value) Then Return String.Empty
    Dim firstChar As Char = value(0)
    If firstChar = "="c OrElse firstChar = "+"c OrElse firstChar = "-"c OrElse firstChar = "@"c OrElse firstChar = ControlChars.Tab OrElse firstChar = ControlChars.Cr Then
        Return "'" & value
    End If
    Return value
End Function
```
