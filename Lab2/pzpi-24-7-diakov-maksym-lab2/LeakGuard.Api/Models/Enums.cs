namespace LeakGuard.Api.Models;

public enum ContainerStatus
{
    Available,
    UnderTest,
    Quarantined
}

public enum TestStatus
{
    Planned,
    Running,
    Passed,
    Failed,
    Cancelled
}

public enum UserRole
{
    Operator,
    Admin
}
