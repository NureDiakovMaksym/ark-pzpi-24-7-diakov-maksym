using CodeConventions.PresentationExamples;

namespace CodeConventions.PresentationExamples.Before;

// 1. Іменування ідентифікаторів: навмисно поганий стиль.
public class order_service
{
    public decimal calc(decimal x)
        => x * 1.2m;
}

public sealed class Examples
{
    public List<string> Actions { get; } = new();

    // 2. Відступи та фігурні дужки.
    public void Process(bool isValid, Order order)
    {
        if(isValid){
        ProcessOrder(order);
        LogOrder(order);}
    }

    // 3. Явні типи та var.
    public (decimal Amount, Customer Customer) Describe(Order order)
    {
        var amount = CalculateTotal(order);
        var customer = new Customer();
        return (amount, customer);
    }

    // 4. Неіменована константа.
    public decimal AddServiceFee(decimal subtotal)
    {
        decimal fee = subtotal * 0.05m;
        return subtotal + fee;
    }

    // 5. Вкладені логічні умови.
    public void ShipOrder(Order? order)
    {
        if (order != null)
        {
            if (order.IsPaid)
            {
                Ship(order);
            }
        }
    }

    // 6. Неоднозначна назва методу.
    public void Handle(Order order)
    {
        Validate(order);
        Save(order);
        NotifyCustomer(order);
    }

    // 7. Коментар повторює реалізацію.
    public DateTime ReserveUntil(DateTime createdAt)
    {
        // Додаємо один день.
        var dueDate = createdAt.AddDays(1);
        return dueDate;
    }

    // 8. Припущення, що customer не є null.
    public string FormatName(Customer customer)
    {
        return customer.Name.Trim();
    }

    // 9. Надто широкий catch: приховує інші помилки.
    public string LoadSettings(string path)
    {
        const string defaults = "default";
        try
        {
            return ReadSettings(path);
        }
        catch (Exception)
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
