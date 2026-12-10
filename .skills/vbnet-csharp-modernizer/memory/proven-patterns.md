# Proven Patterns — `vbnet-csharp-modernizer`

Battle-tested VB.NET & C# polyglot patterns.

## 1. Multi-Targeted Shared Guard Helper (`net48;net8.0` VB.NET)
```vbnet
Option Strict On
Option Explicit On

Public Module Guard
    Public Sub ThrowIfNull(value As Object, paramName As String)
#If NET8_0_OR_GREATER Then
        ArgumentNullException.ThrowIfNull(value, paramName)
#Else
        If value Is Nothing Then Throw New ArgumentNullException(paramName)
#End If
    End Sub
End Module
```

## 2. Safe `WithEvents` / `AddHandler` Cleanup in a WinForms `Form` (VB.NET)
```vbnet
Protected Overrides Sub Dispose(disposing As Boolean)
    If disposing Then
        RemoveHandler _eventBus.PriceChanged, AddressOf OnPriceChanged
        If components IsNot Nothing Then components.Dispose()
    End If
    MyBase.Dispose(disposing)
End Sub
```
