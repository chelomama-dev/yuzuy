namespace Yuzuy.Domain.Monitors;

public enum AssertionType
{
    StatusCode = 0,
    JsonPath = 1,
    Regex = 2,
    Header = 3,
    MaxLatencyMs = 4,
    MinSslDays = 5
}
