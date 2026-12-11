namespace HamyarGhasst.Domain.Enums;

public enum UserRole
{
    SystemAdmin = 1,
    OrganizationAdmin = 2,
    OrganizationFinance = 3,
    Merchant = 4,
    Employee = 5
}

public enum EmployeeStatus
{
    Active = 1,
    Suspended = 2,
    Terminated = 3
}

public enum ApiKeyOwnerType
{
    Merchant = 1,
    Organization = 2
}

public enum ApiKeyStatus
{
    Active = 1,
    Revoked = 2,
    Expired = 3
}

public enum InstallmentOrderStatus
{
    AwaitingOtp = 0,
    Approved = 1,
    Rejected = 2,
    Completed = 3,
    Cancelled = 4
}

public enum InstallmentStatus
{
    Pending = 0,
    DeductedFromPayroll = 1,
    PayrollDeductionFailed = 2,
    Paid = 3,
    Overdue = 4,
    Cancelled = 5
}

public enum PayrollDeductionResult
{
    Succeeded = 1,
    Failed = 2,
    Partial = 3
}

public enum OtpChallengeStatus
{
    Pending = 0,
    Verified = 1,
    Expired = 2,
    LockedOut = 3,
    Superseded = 4
}

public enum RemainderAllocationMode
{
    AddToLastInstallment = 1,
    AddToFirstInstallment = 2
}
