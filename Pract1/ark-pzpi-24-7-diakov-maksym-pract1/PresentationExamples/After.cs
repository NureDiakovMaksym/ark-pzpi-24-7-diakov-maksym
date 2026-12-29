using CodeConventions.PresentationExamples;

namespace CodeConventions.PresentationExamples.After;

// 1. PascalCase для класів і методів, camelCase для параметрів.
public class OrderService
{
    public decimal CalculateTotal(decimal subtotal) => subtotal * 1.2m;
}

public sealed class Examples
{
    public List<string> Actions { get; } = new();

    // 2. Відступи та фігурні дужки: стиль Allman.
    public void Process(bool isValid, Order order)
    {
        if (isValid)
        {
            ProcessOrder(order);
            LogOrder(order);
        }
    }

    // 3. Явний тип для результату, var для очевидного типу.
    public (decimal Amount, Customer Customer) Describe(Order order)
    {
        decimal amount = CalculateTotal(order);
        var customer = new Customer();
        return (amount, customer);
    }

    // 4. Іменована константа пояснює ставку.
    public decimal AddServiceFee(decimal subtotal)
    {
        const decimal ServiceFeeRate = 0.05m;
        decimal fee = subtotal * ServiceFeeRate;
        return subtotal + fee;
    }

    // 5. Ранній вихід зменшує вкладеність.
    public void ShipOrder(Order? order)
    {
        if (order is null || !order.IsPaid)
        {
            return;
        }

        Ship(order);
    }

    // 6. Назва методу передає призначення.
    public void SubmitOrder(Order order)
    {
        Validate(order);
        Save(order);
        NotifyCustomer(order);
    }

    // 7. Коментар пояснює бізнес-правило.
    public DateTime ReserveUntil(DateTime createdAt)
    {
        // Замовлення резервується на 24 години.
        var dueDate = createdAt.AddDays(1);
        return dueDate;
    }

    // 8. Nullable reference types та запасне значення.
    public string FormatName(Customer? customer)
    {
        return customer?.Name.Trim() ?? "Невідомий";
    }

    // 9. Обробка лише очікуваного винятку.
    public string LoadSettings(string path)
    {
        const string defaults = "default";
        try
        {
            return ReadSettings(path);
        }
        catch (FileNotFoundException)
        {
            return defaults;
        }
    }

    private static decimal CalculateTotal(Order order) => order.Subtotal;
    private void ProcessOrder(Order order) => Actions.Add("process");
    private void LogOrder(Order order) => Actions.Add("log");
    private void Ship(Order order) => Actions.Add("ship");
    private void Validate(Order order) => Actions.Add("validate");
    private void Save(Order order) => Actions.Add("save");
    private void NotifyCustomer(Order order) => Actions.Add("notify");

    private static string ReadSettings(string path)
    {
        string settings = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(settings))
            throw new InvalidDataException("Порожній файл налаштувань.");
        return settings;
    }
}
