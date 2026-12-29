using System.ComponentModel.DataAnnotations;

namespace RefactoringMethods.After;

public sealed class IanaTimeZoneAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        return TimeZoneRules.IsValid(value);
    }
}
