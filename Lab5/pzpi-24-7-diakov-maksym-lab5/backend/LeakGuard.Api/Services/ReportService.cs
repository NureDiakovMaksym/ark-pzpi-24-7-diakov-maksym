using System.Text;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Models;

namespace LeakGuard.Api.Services;

public class ReportService
{
    public string Generate(
        ImmersionTest test,
        TestSummaryResponse summary)
    {
        var report = new StringBuilder();

        report.AppendLine("LEAKGUARD TEST REPORT");
        report.AppendLine($"Test ID: {test.Id}");
        report.AppendLine($"Container: {test.ContainerId}");
        report.AppendLine($"Status: {test.Status}");
        report.AppendLine(
            $"Humidity threshold: {test.HumidityThreshold:F1}%");

        report.AppendLine(
            $"Measurements: {summary.MeasurementCount}");

        report.AppendLine(
            $"Leak signals: {summary.LeakSignals}");

        report.AppendLine(
            $"Humidity violations: {summary.HumidityViolations}");

        report.AppendLine(
            $"Average temperature: {summary.AverageTemperature:F2} C");

        report.AppendLine(
            $"Average humidity: {summary.AverageHumidity:F2}%");

        report.AppendLine(
            $"Maximum humidity: {summary.MaxHumidity:F2}%");

        report.AppendLine();

        if (summary.MeasurementCount == 0)
        {
            report.AppendLine("Insufficient measurement data.");
        }
        else if (summary.HasViolation)
        {
            report.AppendLine(
                "Violations detected. Review the container " +
                "and perform a repeat test.");
        }
        else
        {
            report.AppendLine(
                "No threshold violations were found " +
                "in the recorded measurements.");
        }

        report.AppendLine(
            "Final decision requires authorized review.");

        report.AppendLine(
            "Simulation results do not certify physical waterproofing.");

        return report.ToString();
    }
}
