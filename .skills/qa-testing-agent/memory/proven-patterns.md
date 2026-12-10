# Proven Patterns — `qa-testing-agent`

Reusable test harness recipes for C# & VB.NET.

## 1. VB.NET xUnit Async Presenter Test (Headless WinForms MVP)
```vbnet
Option Strict On
Option Explicit On

Imports Xunit

Public Class InvoicePresenterTests
    <Fact>
    Public Async Function SaveAsync_EmptyCustomerCode_SetsValidationErrorWithoutCallingRepo() As Task
        Dim fakeView As New FakeInvoiceView With {.CustomerCode = ""}
        Dim fakeRepo As New FakeInvoiceRepository()
        Dim presenter As New InvoicePresenter(fakeView, fakeRepo)

        Await presenter.SaveAsync(CancellationToken.None)

        Assert.Equal("Customer code is required.", fakeView.LastValidationError)
        Assert.Equal(0, fakeRepo.SaveCallCount)
    End Function
End Class
```

## 2. `WebApplicationFactory` Custom Harness with `FakeTimeProvider` (C#)
```csharp
public sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
```
