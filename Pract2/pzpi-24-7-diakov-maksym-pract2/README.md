# ПЗ №2 — Методи рефакторингу програмного коду мовою C#

**Д’яков Максим Сергійович, ПЗПІ-24-7**

Навчальний демонстраційний проєкт на основі серверної частини Stellora (гілка `feature/auth-login`). Зміни ізольовані від робочого репозиторію Stellora.

| Метод | До | Після |
|---|---|---|
| Inline Method | `Before/HealthController.cs` | `After/HealthController.cs` |
| Move Method | `Before/IanaTimeZoneAttribute.cs` | `After/IanaTimeZoneAttribute.cs`, `After/TimeZoneRules.cs` |
| Extract Class | `Before/AuthController.cs` | `After/AuthController.cs`, `After/SessionRevocationService.cs` |

## Запуск

Потрібен .NET SDK 10.0 та доступ до NuGet для першого відновлення пакетів.

```powershell
dotnet restore
dotnet build
dotnet run
```

Консольний запуск виконує регресійні перевірки обох варіантів. Контролери викликаються напряму, без HTTP-сервера та JWT middleware. Для перевірки оновлень використовується справжній реляційний EF Core SQLite з базою в пам'яті, а не EF InMemory. Дані зникають після завершення запуску. PostgreSQL, Docker і доступ до Stellora не потрібні.

У Stellora сервіс реєструється як `builder.Services.AddScoped<SessionRevocationService>();`. У демонстрації відповідну реєстрацію виконує `Verification/RegressionChecks.cs`.

## Очікувані результати

- Health: HTTP 200 та однакові поля JSON.
- TimeZone: однакові результати для обох варіантів; доступність окремих часових поясів залежить від системних даних.
- Logout: 401 для некоректних claims, 204 для коректних; лише відповідна активна сесія змінюється, повторний виклик безпечний; Cache-Control збережено.

Перевірки призначені для запуску локально; вони не є інтеграційними тестами розгорнутого Stellora.

## Джерела

- [Inline Function](https://refactoring.com/catalog/inlineFunction.html)
- [Move Function](https://refactoring.com/catalog/moveFunction.html)
- [Extract Class](https://refactoring.com/catalog/extractClass.html)
- [Stellora: feature/auth-login](https://github.com/stellora-team/stellora/tree/feature/auth-login)
- [Відеодоповідь](https://youtu.be/qK1hyMLbVEg)
