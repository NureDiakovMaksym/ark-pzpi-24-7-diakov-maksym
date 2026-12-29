# ПЗ №1 — Правила оформлення програмного коду (Code Convention) мовою C#

Д’яков Максим Сергійович, ПЗПІ-24-7.

У проєкті збережено первинний приклад з розрахунком вартості товару (Before/product.cs, After/Product.cs) та додано приклади зі слайдів.

## Відповідність презентації

| Слайд | Тема | Файли |
|---|---|---|
| 2 | Іменування ідентифікаторів | PresentationExamples/Before.cs, After.cs |
| 3 | Відступи та фігурні дужки | Before.cs, After.cs: Process |
| 4 | Явні типи та var | Before.cs, After.cs: Describe |
| 5 | Іменовані константи | Before.cs, After.cs: AddServiceFee |
| 6 | Логічні умови | Before.cs, After.cs: ShipOrder |
| 7 | Структура методів | Before.cs: Handle, After.cs: SubmitOrder |
| 8 | Коментарі та документація | Before.cs, After.cs: ReserveUntil |
| 9 | Робота з null | Before.cs, After.cs: FormatName |
| 10 | Обробка винятків | Before.cs, After.cs: LoadSettings |
| 11 | Автоматичний контроль стилю | .editorconfig, dotnet format |

Варіанти Before навмисно містять погані практики. Приклади з nullable та винятками показують також навмисну зміну поведінки у помилкових сценаріях, на відміну від суто форматних змін.

## Запуск (SDK .NET 10)

```powershell
dotnet build
dotnet run
```

Очікується 7 розрахунків і 2 перевірки некоректних даних для Product, а також 14 додаткових перевірок для прикладів презентації. Перевірки виконуються під час запуску, без зовнішніх пакетів.

Для контролю стилю покращених прикладів:

```powershell
dotnet format whitespace --verify-no-changes --include After/Product.cs PresentationExamples/After.cs
```

Перевірка всього проєкту може виявити відхилення в Before — це навмисно. Не форматуйте погані приклади автоматично, якщо потрібно зберегти контраст.

## Джерела

- https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
- https://learn.microsoft.com/en-gb/dotnet/csharp/fundamentals/coding-style/identifier-names
- https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-format
