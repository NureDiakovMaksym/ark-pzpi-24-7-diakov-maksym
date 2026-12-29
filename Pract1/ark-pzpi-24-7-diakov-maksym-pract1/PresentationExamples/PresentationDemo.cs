namespace CodeConventions.PresentationExamples;

public static class PresentationDemo
{
    public static void Run()
    {
        int passed = 0;
        var before = new Before.Examples();
        var after = new After.Examples();
        var paidOrder = new Order { Subtotal = 100m, IsPaid = true };
        var unpaidOrder = new Order { Subtotal = 100m };

        void Check(bool success, string description)
        {
            if (!success)
                throw new InvalidOperationException(description);

            passed++;
            Console.WriteLine($"PASS | {description}");
        }

        Console.WriteLine("Демонстрація прикладів зі слайдів ПЗ №1");

        Check(new Before.order_service().calc(100m) == 120m &&
              new After.OrderService().CalculateTotal(100m) == 120m,
              "1. Іменування ідентифікаторів");

        before.Process(false, paidOrder);
        after.Process(false, paidOrder);
        Check(before.Actions.Count == 0 && after.Actions.Count == 0,
            "2. Невалідне замовлення не обробляється");
        before.Process(true, paidOrder);
        after.Process(true, paidOrder);
        Check(before.Actions.SequenceEqual(new[] { "process", "log" }) &&
              after.Actions.SequenceEqual(before.Actions),
              "2. Відступи та фігурні дужки");
        before.Actions.Clear();
        after.Actions.Clear();

        Check(before.Describe(paidOrder).Amount == 100m &&
              after.Describe(paidOrder).Amount == 100m,
              "3. Явні типи та var");
        Check(before.AddServiceFee(100m) == 105m &&
              after.AddServiceFee(100m) == 105m,
              "4. Іменовані константи");

        before.ShipOrder(null);
        after.ShipOrder(null);
        before.ShipOrder(unpaidOrder);
        after.ShipOrder(unpaidOrder);
        Check(before.Actions.Count == 0 && after.Actions.Count == 0,
            "5. null і неоплачене замовлення");
        before.ShipOrder(paidOrder);
        after.ShipOrder(paidOrder);
        Check(before.Actions.SequenceEqual(new[] { "ship" }) &&
              after.Actions.SequenceEqual(before.Actions),
              "5. Ранній вихід та однаковий результат");
        before.Actions.Clear();
        after.Actions.Clear();

        before.Handle(paidOrder);
        after.SubmitOrder(paidOrder);
        Check(before.Actions.SequenceEqual(new[] { "validate", "save", "notify" }) &&
              after.Actions.SequenceEqual(before.Actions),
              "6. Структура методів");

        var start = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
        Check(before.ReserveUntil(start) == start.AddDays(1) &&
              after.ReserveUntil(start) == start.AddDays(1),
              "7. Коментарі та документація");

        var customer = new Customer { Name = " Максим " };
        Check(before.FormatName(customer) == "Максим" &&
              after.FormatName(customer) == "Максим",
              "8. Коректне ім’я клієнта");
        Check(after.FormatName(null) == "Невідомий",
            "8. Безпечна обробка null");

        // 9. Реальні файли: перевіряємо успіх, відсутність та помилку даних.
        string directory = Directory.CreateTempSubdirectory("code-conventions-").FullName;
        try
        {
            string valid = Path.Combine(directory, "valid.txt");
            string missing = Path.Combine(directory, "missing.txt");
            string invalid = Path.Combine(directory, "invalid.txt");
            File.WriteAllText(valid, "settings");
            File.WriteAllText(invalid, "");

            Check(before.LoadSettings(valid) == "settings" &&
                  after.LoadSettings(valid) == "settings",
                  "9. Налаштування з файлу");
            Check(before.LoadSettings(missing) == "default" &&
                  after.LoadSettings(missing) == "default",
                  "9. Відсутній файл → стандартні налаштування");

            bool propagated = false;
            try
            {
                after.LoadSettings(invalid);
            }
            catch (InvalidDataException)
            {
                propagated = true;
            }

            Check(before.LoadSettings(invalid) == "default" && propagated,
                "9. Неочікувана помилка не приховується після покращення");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }

        // 10. Для правил форматування використовується .editorconfig.
        // Перевірку dotnet format потрібно виконувати окремо.
        Console.WriteLine("10. Автоматичний контроль стилю: .editorconfig, dotnet format.");
        Console.WriteLine($"PASS: {passed} перевірок прикладів презентації.");
    }
}
