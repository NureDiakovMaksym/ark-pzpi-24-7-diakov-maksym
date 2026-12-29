using System.ComponentModel.DataAnnotations;

namespace RefactoringMethods.Before;

public sealed class IanaTimeZoneAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is null)
            return true;

        if (value is not string timeZoneId)
            return false;

        if (timeZoneId == "UTC")
            return true;

        if (!TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out _))
            return false;

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}
