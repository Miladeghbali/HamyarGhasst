using System.Data;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Application.Options;
using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Application.Services;

public sealed record ExternalInquiryRequest(string NationalCode, string? OrganizationCode = null);

public sealed record ExternalInquiryResponse(
    bool Eligible,
    string? IneligibilityReason,
    string EmployeeFullName,
    string OrganizationCode,
    string OrganizationName,
    decimal CreditLimit,
    decimal CommittedAmount,
    decimal AvailableCredit,
    bool HasOverdueInstallments,
    string Currency,
    decimal MinOrderAmount,
    decimal MaxOrderAmount,
    int MinInstallments,
    int MaxInstallments);

public sealed record PurchaseRequestOtpRequest(
    string NationalCode,
    string? OrganizationCode,
    string InvoiceReference,
    decimal Amount,
    int InstallmentCount,
    string? IdempotencyKey = null);

public sealed record PurchaseRequestOtpResponse(
    Guid OrderId,
    string OrderNumber,
    Guid ChallengeId,
    DateTimeOffset ExpiresAtUtc,
    string MaskedMobile,
    decimal Amount,
    int InstallmentCount,
    string Currency,
    bool AlreadyApproved);

public sealed record PurchaseConfirmRequest(
    Guid OrderId,
    Guid ChallengeId,
    string OtpCode,
    string InvoiceReference,
    decimal Amount);

public sealed record InstallmentScheduleDto(
    Guid Id,
    int InstallmentNumber,
    DateTimeOffset DueDateUtc,
    decimal Amount,
    decimal PaidAmount,
    string Currency,
    InstallmentStatus Status);

public sealed record PurchaseConfirmResponse(
    Guid OrderId,
    string OrderNumber,
    InstallmentOrderStatus Status,
    decimal PrincipalAmount,
    string Currency,
    int InstallmentCount,
    DateTimeOffset ApprovedAtUtc,
    IReadOnlyList<InstallmentScheduleDto> Schedules);

public sealed class ExternalPurchaseService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentContext _current;
    private readonly ISecretCryptoService _crypto;
    private readonly ISmsService _smsService;
    private readonly IAuditLogService _audit;
    private readonly OtpOptions _otpOptions;
    private readonly InstallmentPolicyOptions _policy;

    public ExternalPurchaseService(
        IAppDbContext db,
        ICurrentContext current,
        ISecretCryptoService crypto,
        ISmsService smsService,
        IAuditLogService audit,
        IOptions<OtpOptions> otpOptions,
        IOptions<InstallmentPolicyOptions> policy)
    {
        _db = db;
        _current = current;
        _crypto = crypto;
        _smsService = smsService;
        _audit = audit;
        _otpOptions = otpOptions.Value;
        _policy = policy.Value;
    }

    public async Task<AppResult<ExternalInquiryResponse>> InquireAsync(
        ExternalInquiryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsApiKeyAuthenticated || !_current.ApiOwnerType.HasValue || !_current.ApiOwnerId.HasValue)
            return AppResult<ExternalInquiryResponse>.Failure("UNAUTHORIZED", "احراز هویت کلید API الزامی است.", 401);

        if (!IranianIdentifiersValidator.IsValidNationalCode(request.NationalCode))
            return AppResult<ExternalInquiryResponse>.Failure("INVALID_NATIONAL_CODE", "شماره ملی معتبر نیست.", 400);

        var employeeResult = await FindEmployeeAsync(request.NationalCode.Trim(), request.OrganizationCode, cancellationToken);
        if (!employeeResult.IsSuccess)
        {
            await _audit.WriteAsync("ExternalInquiry", "Failure", entityType: "Employee", safeDetails: new { reason = employeeResult.Error!.Code }, cancellationToken: cancellationToken);
            return AppResult<ExternalInquiryResponse>.Failure(employeeResult.Error!.Code, employeeResult.Error.Message, employeeResult.Error.StatusCode);
        }

        var employee = employeeResult.Value!;
        var now = DateTimeOffset.UtcNow;
        var summary = InstallmentCalculator.ComputeCreditSummary(employee.CreditLimit, employee.Currency, employee.Orders, now);

        string? ineligibilityReason = null;
        if (!employee.Organization.IsActive)
            ineligibilityReason = "سازمان کارمند غیرفعال است.";
        else if (employee.Status != EmployeeStatus.Active)
            ineligibilityReason = "وضعیت کارمند فعال نیست.";
        else if (summary.HasOverdueInstallments)
            ineligibilityReason = "کارمند دارای قسط معوق است.";
        else if (summary.AvailableCredit < _policy.MinAmount)
            ineligibilityReason = "اعتبار آزاد کارمند برای خرید اقساطی کافی نیست.";

        var eligible = ineligibilityReason is null;

        await _audit.WriteAsync(
            "ExternalInquiry",
            eligible ? "Success" : "Denied",
            organizationId: employee.OrganizationId,
            merchantId: _current.ApiOwnerType == ApiKeyOwnerType.Merchant ? _current.ApiOwnerId : null,
            entityType: "Employee",
            entityId: employee.Id.ToString(),
            safeDetails: new { eligible, availableCredit = summary.AvailableCredit },
            cancellationToken: cancellationToken);

        return AppResult<ExternalInquiryResponse>.Success(new ExternalInquiryResponse(
            eligible,
            ineligibilityReason,
            employee.FullName,
            employee.Organization.Code,
            employee.Organization.Name,
            summary.CreditLimit,
            summary.CommittedAmount,
            summary.AvailableCredit,
            summary.HasOverdueInstallments,
            summary.Currency,
            _policy.MinAmount,
            _policy.MaxAmount,
            _policy.MinInstallments,
            _policy.MaxInstallments));
    }

    public async Task<AppResult<PurchaseRequestOtpResponse>> RequestOtpAsync(
        PurchaseRequestOtpRequest request,
        string? headerIdempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsApiKeyAuthenticated || _current.ApiOwnerType != ApiKeyOwnerType.Merchant || !_current.ApiOwnerId.HasValue)
            return AppResult<PurchaseRequestOtpResponse>.Failure("FORBIDDEN", "این عملیات فقط برای کلید API فروشگاه مجاز است.", 403);

        var merchantId = _current.ApiOwnerId.Value;
        var idempotencyKey = !string.IsNullOrWhiteSpace(headerIdempotencyKey)
            ? headerIdempotencyKey.Trim()
            : request.IdempotencyKey?.Trim();

        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return AppResult<PurchaseRequestOtpResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "کلید یکتای Idempotency-Key الزامی است.", 400);

        if (!IranianIdentifiersValidator.IsValidNationalCode(request.NationalCode))
            return AppResult<PurchaseRequestOtpResponse>.Failure("INVALID_NATIONAL_CODE", "شماره ملی کارمند معتبر نیست.", 400);

        if (string.IsNullOrWhiteSpace(request.InvoiceReference))
            return AppResult<PurchaseRequestOtpResponse>.Failure("INVOICE_REF_REQUIRED", "شماره فاکتور فروشگاه الزامی است.", 400);

        if (request.Amount < _policy.MinAmount || request.Amount > _policy.MaxAmount)
            return AppResult<PurchaseRequestOtpResponse>.Failure("INVALID_AMOUNT", $"مبلغ خرید باید بین {_policy.MinAmount:N0} تا {_policy.MaxAmount:N0} {_policy.Currency} باشد.", 400);

        if (request.InstallmentCount < _policy.MinInstallments || request.InstallmentCount > _policy.MaxInstallments)
            return AppResult<PurchaseRequestOtpResponse>.Failure("INVALID_INSTALLMENT_COUNT", $"تعداد اقساط باید بین {_policy.MinInstallments} تا {_policy.MaxInstallments} قسط باشد.", 400);

        var merchant = await _db.Merchants.AsNoTracking().FirstOrDefaultAsync(m => m.Id == merchantId && m.IsActive, cancellationToken);
        if (merchant is null)
            return AppResult<PurchaseRequestOtpResponse>.Failure("MERCHANT_INACTIVE", "فروشگاه فعال نیست.", 403);

        var employeeResult = await FindEmployeeAsync(request.NationalCode.Trim(), request.OrganizationCode, cancellationToken);
        if (!employeeResult.IsSuccess)
            return AppResult<PurchaseRequestOtpResponse>.Failure(employeeResult.Error!.Code, employeeResult.Error.Message, employeeResult.Error.StatusCode);

        var employee = employeeResult.Value!;
        var now = DateTimeOffset.UtcNow;

        // Idempotency check
        var existingOrder = await _db.InstallmentOrders
            .Include(o => o.OtpChallenges)
            .FirstOrDefaultAsync(o => o.MerchantId == merchantId && o.IdempotencyKey == idempotencyKey, cancellationToken);

        if (existingOrder is not null)
        {
            if (existingOrder.EmployeeId != employee.Id ||
                existingOrder.InvoiceReference != request.InvoiceReference.Trim() ||
                existingOrder.PrincipalAmount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero) ||
                existingOrder.InstallmentCount != request.InstallmentCount)
            {
                return AppResult<PurchaseRequestOtpResponse>.Failure(
                    "IDEMPOTENCY_CONFLICT",
                    "کلید یکتا قبلاً برای سفارش متفاوتی استفاده شده است.",
                    409);
            }

            if (existingOrder.Status == InstallmentOrderStatus.Approved)
            {
                var verifiedChallenge = existingOrder.OtpChallenges.OrderByDescending(c => c.SentAtUtc).First();
                return AppResult<PurchaseRequestOtpResponse>.Success(new PurchaseRequestOtpResponse(
                    existingOrder.Id,
                    existingOrder.OrderNumber,
                    verifiedChallenge.Id,
                    verifiedChallenge.ExpiresAtUtc,
                    MaskMobile(employee.MobileNumber),
                    existingOrder.PrincipalAmount,
                    existingOrder.InstallmentCount,
                    existingOrder.Currency,
                    true));
            }

            if (existingOrder.Status != InstallmentOrderStatus.AwaitingOtp)
            {
                return AppResult<PurchaseRequestOtpResponse>.Failure(
                    "ORDER_NOT_RETRYABLE",
                    $"سفارش با این کلید یکتا در وضعیت {existingOrder.Status} بسته شده است.",
                    409);
            }

            // Resend rate-limit check
            var latestChallenge = existingOrder.OtpChallenges.OrderByDescending(c => c.SentAtUtc).FirstOrDefault();
            if (latestChallenge is not null &&
                latestChallenge.SentAtUtc.AddSeconds(_otpOptions.ResendCooldownSeconds) > now)
            {
                return AppResult<PurchaseRequestOtpResponse>.Failure(
                    "OTP_RESEND_COOLDOWN",
                    "ارسال مجدد کد تأیید هنوز مجاز نیست. لطفاً چند ثانیه صبر کنید.",
                    429);
            }
        }

        // Eligibility & credit check before sending OTP
        if (!employee.Organization.IsActive || employee.Status != EmployeeStatus.Active)
            return AppResult<PurchaseRequestOtpResponse>.Failure("EMPLOYEE_NOT_ELIGIBLE", "کارمند یا سازمان فعال نیست.", 400);

        var summary = InstallmentCalculator.ComputeCreditSummary(employee.CreditLimit, employee.Currency, employee.Orders, now);
        if (summary.HasOverdueInstallments)
            return AppResult<PurchaseRequestOtpResponse>.Failure("HAS_OVERDUE_INSTALLMENTS", "کارمند دارای قسط معوق است.", 400);

        if (summary.AvailableCredit < request.Amount)
            return AppResult<PurchaseRequestOtpResponse>.Failure("INSUFFICIENT_CREDIT", "اعتبار آزاد کارمند کافی نیست.", 400);

        // Execute creation + SMS dispatch in transaction; roll back if SMS fails!
        await using var tx = await _db.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        var order = existingOrder;
        if (order is null)
        {
            var orderNumber = $"HG-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            order = new InstallmentOrder(
                orderNumber,
                idempotencyKey,
                employee.OrganizationId,
                employee.Id,
                merchantId,
                request.InvoiceReference,
                request.Amount,
                request.InstallmentCount,
                _policy.Currency);
            _db.InstallmentOrders.Add(order);
        }
        else
        {
            foreach (var c in order.OtpChallenges.Where(c => c.Status == OtpChallengeStatus.Pending))
            {
                c.Supersede(now);
            }
        }

        var otpCode = _crypto.GenerateNumericOtp(_otpOptions.CodeLength);
        var challengeId = Guid.NewGuid();
        var ttlSeconds = Math.Clamp(_otpOptions.TtlSeconds, 30, 600);
        var expiresAt = now.AddSeconds(ttlSeconds);
        var codeHash = _crypto.HashOtp(otpCode, challengeId);

        var challenge = new OtpChallenge(
            order.Id,
            employee.Id,
            employee.MobileNumber,
            codeHash,
            Math.Clamp(_otpOptions.MaxAttempts, 1, 10),
            now,
            expiresAt,
            _current.CorrelationId,
            explicitId: challengeId);

        _db.OtpChallenges.Add(challenge);

        await _db.SaveChangesAsync(cancellationToken);

        var smsResult = await _smsService.SendPurchaseOtpAsync(
            new SmsSendOtpRequest(
                employee.MobileNumber,
                new Dictionary<string, string>
                {
                    ["code"] = otpCode,
                    ["amount"] = request.Amount.ToString("N0"),
                    ["merchant"] = merchant.Name
                },
                _current.CorrelationId),
            cancellationToken);

        if (!smsResult.IsSuccess)
        {
            await tx.RollbackAsync(cancellationToken);
            await _audit.WriteAsync(
                "PurchaseRequestOtp",
                "Failure",
                organizationId: employee.OrganizationId,
                merchantId: merchantId,
                entityType: "InstallmentOrder",
                safeDetails: new { reason = smsResult.ErrorCode, providerStatusCode = smsResult.ProviderStatusCode },
                cancellationToken: cancellationToken);

            return AppResult<PurchaseRequestOtpResponse>.Failure(
                smsResult.ErrorCode ?? "SMS_DELIVERY_FAILED",
                smsResult.ErrorMessage ?? "ارسال پیامک تأیید ناموفق بود.",
                502);
        }

        await tx.CommitAsync(cancellationToken);

        await _audit.WriteAsync(
            "PurchaseRequestOtp",
            "Success",
            organizationId: employee.OrganizationId,
            merchantId: merchantId,
            entityType: "InstallmentOrder",
            entityId: order.Id.ToString(),
            safeDetails: new { orderNumber = order.OrderNumber, amount = order.PrincipalAmount, installments = order.InstallmentCount },
            cancellationToken: cancellationToken);

        return AppResult<PurchaseRequestOtpResponse>.Success(new PurchaseRequestOtpResponse(
            order.Id,
            order.OrderNumber,
            challenge.Id,
            challenge.ExpiresAtUtc,
            MaskMobile(employee.MobileNumber),
            order.PrincipalAmount,
            order.InstallmentCount,
            order.Currency,
            false));
    }

    public async Task<AppResult<PurchaseConfirmResponse>> ConfirmPurchaseAsync(
        PurchaseConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsApiKeyAuthenticated || _current.ApiOwnerType != ApiKeyOwnerType.Merchant || !_current.ApiOwnerId.HasValue)
            return AppResult<PurchaseConfirmResponse>.Failure("FORBIDDEN", "این عملیات فقط برای کلید API فروشگاه مجاز است.", 403);

        if (string.IsNullOrWhiteSpace(request.OtpCode))
            return AppResult<PurchaseConfirmResponse>.Failure("OTP_REQUIRED", "کد تأیید الزامی است.", 400);

        var merchantId = _current.ApiOwnerId.Value;
        var now = DateTimeOffset.UtcNow;

        var isolationLevel = _db.IsSqlServer ? IsolationLevel.Serializable : IsolationLevel.ReadCommitted;
        await using var tx = await _db.BeginTransactionAsync(isolationLevel, cancellationToken);

        var order = await _db.InstallmentOrders
            .Include(o => o.Schedules)
            .Include(o => o.OtpChallenges)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.MerchantId == merchantId, cancellationToken);

        if (order is null)
            return AppResult<PurchaseConfirmResponse>.Failure("ORDER_NOT_FOUND", "سفارش یافت نشد.", 404);

        if (order.InvoiceReference != request.InvoiceReference.Trim() ||
            order.PrincipalAmount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
        {
            return AppResult<PurchaseConfirmResponse>.Failure("ORDER_MISMATCH", "مشخصات فاکتور یا مبلغ با سفارش مطابقت ندارد.", 400);
        }

        // Idempotent confirm if already approved
        if (order.Status == InstallmentOrderStatus.Approved)
        {
            await tx.CommitAsync(cancellationToken);
            return AppResult<PurchaseConfirmResponse>.Success(MapConfirmResponse(order));
        }

        if (order.Status != InstallmentOrderStatus.AwaitingOtp)
            return AppResult<PurchaseConfirmResponse>.Failure("ORDER_INVALID_STATE", $"سفارش در وضعیت {order.Status} قابل تأیید نیست.", 409);

        var challenge = order.OtpChallenges.FirstOrDefault(c => c.Id == request.ChallengeId);
        if (challenge is null)
            return AppResult<PurchaseConfirmResponse>.Failure("OTP_CHALLENGE_NOT_FOUND", "رکورد کد تأیید یافت نشد.", 404);

        if (challenge.Status == OtpChallengeStatus.LockedOut || challenge.AttemptCount >= challenge.MaxAttempts)
            return AppResult<PurchaseConfirmResponse>.Failure("OTP_LOCKED_OUT", "تعداد تلاش‌های مجاز کد تأیید به پایان رسیده است.", 429);

        if (challenge.Status == OtpChallengeStatus.Expired || challenge.IsExpiredAt(now))
        {
            challenge.MarkExpired(now);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return AppResult<PurchaseConfirmResponse>.Failure("OTP_EXPIRED", "کد تأیید منقضی شده است.", 400);
        }

        if (challenge.Status != OtpChallengeStatus.Pending)
            return AppResult<PurchaseConfirmResponse>.Failure("OTP_NOT_ACTIVE", "این کد تأیید دیگر معتبر نیست.", 400);

        if (!_crypto.VerifyOtp(request.OtpCode, challenge.Id, challenge.CodeHash))
        {
            challenge.RegisterFailedAttempt(now);
            if (challenge.Status == OtpChallengeStatus.LockedOut)
            {
                order.Reject("تعداد خطای کد تأیید بیش از حد مجاز", now);
            }

            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            await _audit.WriteAsync(
                "PurchaseConfirm",
                "Failure",
                organizationId: order.OrganizationId,
                merchantId: merchantId,
                entityType: "InstallmentOrder",
                entityId: order.Id.ToString(),
                safeDetails: new { reason = "OTP_INVALID", attempt = challenge.AttemptCount },
                cancellationToken: cancellationToken);

            var remaining = Math.Max(0, challenge.MaxAttempts - challenge.AttemptCount);
            return AppResult<PurchaseConfirmResponse>.Failure(
                challenge.Status == OtpChallengeStatus.LockedOut ? "OTP_LOCKED_OUT" : "OTP_INVALID",
                challenge.Status == OtpChallengeStatus.LockedOut
                    ? "تعداد تلاش‌های مجاز به پایان رسید و سفارش رد شد."
                    : $"کد تأیید نادرست است. تلاش باقی‌مانده: {remaining}",
                challenge.Status == OtpChallengeStatus.LockedOut ? 429 : 400);
        }

        // Re-verify employee & credit atomically inside transaction
        var employee = await _db.Employees
            .Include(e => e.Organization)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Schedules)
            .FirstOrDefaultAsync(e => e.Id == order.EmployeeId, cancellationToken);

        if (employee is null || !employee.Organization.IsActive || employee.Status != EmployeeStatus.Active)
        {
            order.Reject("کارمند یا سازمان غیرفعال است", now);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return AppResult<PurchaseConfirmResponse>.Failure("EMPLOYEE_NOT_ELIGIBLE", "کارمند یا سازمان فعال نیست.", 400);
        }

        var summary = InstallmentCalculator.ComputeCreditSummary(employee.CreditLimit, employee.Currency, employee.Orders, now);
        if (summary.HasOverdueInstallments || summary.AvailableCredit < order.PrincipalAmount)
        {
            order.Reject("عدم کفایت اعتبار یا وجود قسط معوق هنگام تأیید نهایی", now);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return AppResult<PurchaseConfirmResponse>.Failure("INSUFFICIENT_CREDIT", "اعتبار آزاد کارمند در لحظه تأیید کافی نیست.", 409);
        }

        var planEntries = InstallmentCalculator.GenerateSchedule(
            order.PrincipalAmount,
            order.InstallmentCount,
            now,
            _policy.RoundingUnit,
            _policy.RemainderMode,
            _policy.DueDayOfMonth);

        var schedules = planEntries
            .Select(e => new InstallmentSchedule(order.Id, e.InstallmentNumber, e.DueDateUtc, e.Amount, order.Currency))
            .ToList();

        challenge.MarkVerified(now);
        order.Approve(schedules, now);
        _db.InstallmentSchedules.AddRange(schedules);
        employee.TouchConcurrencyVersion(now); // Enforces RowVersion concurrency protection per employee

        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await _audit.WriteAsync(
            "PurchaseConfirm",
            "Success",
            organizationId: order.OrganizationId,
            merchantId: merchantId,
            entityType: "InstallmentOrder",
            entityId: order.Id.ToString(),
            safeDetails: new { orderNumber = order.OrderNumber, amount = order.PrincipalAmount },
            cancellationToken: cancellationToken);

        return AppResult<PurchaseConfirmResponse>.Success(MapConfirmResponse(order));
    }

    private async Task<AppResult<Employee>> FindEmployeeAsync(
        string nationalCode,
        string? organizationCode,
        CancellationToken cancellationToken)
    {
        var query = _db.Employees
            .Include(e => e.Organization)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Schedules)
            .Where(e => e.NationalCode == nationalCode);

        // If API key is owned by an organization, strictly enforce tenant isolation
        if (_current.ApiOwnerType == ApiKeyOwnerType.Organization && _current.ApiOwnerId.HasValue)
        {
            query = query.Where(e => e.OrganizationId == _current.ApiOwnerId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(organizationCode))
        {
            var normOrg = organizationCode.Trim().ToUpperInvariant();
            query = query.Where(e => e.Organization.Code == normOrg);
        }

        var matches = await query.Take(2).ToListAsync(cancellationToken);
        if (matches.Count == 0)
            return AppResult<Employee>.Failure("EMPLOYEE_NOT_FOUND", "کارمندی با این مشخصات یافت نشد.", 404);
        if (matches.Count > 1)
            return AppResult<Employee>.Failure("AMBIGUOUS_ORGANIZATION", "کارمند در بیش از یک سازمان ثبت شده است؛ کد سازمان را ارسال کنید.", 400);

        return AppResult<Employee>.Success(matches[0]);
    }

    private static string MaskMobile(string mobile)
        => mobile.Length >= 11 ? $"{mobile[..4]}***{mobile[^4..]}" : "***";

    private static PurchaseConfirmResponse MapConfirmResponse(InstallmentOrder order) => new(
        order.Id,
        order.OrderNumber,
        order.Status,
        order.PrincipalAmount,
        order.Currency,
        order.InstallmentCount,
        order.ApprovedAtUtc ?? order.UpdatedAtUtc ?? order.CreatedAtUtc,
        order.Schedules.OrderBy(s => s.InstallmentNumber).Select(s => new InstallmentScheduleDto(
            s.Id,
            s.InstallmentNumber,
            s.DueDateUtc,
            s.Amount,
            s.PaidAmount,
            s.Currency,
            s.Status)).ToList());
}
