namespace Yuzuy.Domain.Monitors;

public enum AssertionOperator
{
    Equals = 0,
    NotEquals = 1,
    Contains = 2,
    Matches = 3,
    LessThanOrEqual = 4,
    GreaterThanOrEqual = 5,
    Exists = 6
}
