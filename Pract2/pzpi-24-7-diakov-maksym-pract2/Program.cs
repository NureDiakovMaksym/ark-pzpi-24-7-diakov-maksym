using System.Text;
using RefactoringMethods.Verification;

Console.OutputEncoding = Encoding.UTF8;
Console.WriteLine("ПЗ №2 — Методи рефакторингу програмного коду C#");
Console.WriteLine("Д’яков Максим | ПЗПІ-24-7");
Console.WriteLine();

try
{
    await RegressionChecks.RunAsync();
    Console.WriteLine("\nУсі регресійні перевірки пройдено.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine($"FAIL: {error}");
    return 1;
}
