# همیارقسط (HamyarGhasst)

سامانهٔ چندسازمانی خرید اقساطی کارکنان با معماری لایه‌ای (.NET 10 + EF Core 10 + SQL Server) و رابط کاربری فارسی راست‌چین (Next.js App Router + React + TypeScript + Tailwind CSS).

---

## ۱. معماری پروژه

### Backend (`backend/`)
- `HamyarGhasst.Domain`: موجودیت‌ها، Value/Validatorهای ایرانی (کد ملی ۱۰ رقمی، موبایل `09...`، شناسه ملی ۱۱ رقمی شرکت، شبا)، ماشین وضعیت سفارش اقساطی و منطق محاسبهٔ اعتبار و جدول اقساط.
- `HamyarGhasst.Application`: سرویس‌های کاربردی، Use Caseهای استعلام، خرید اتمیک با OTP و Idempotency، مدیریت سازمان/کارکنان، کسر از حقوق، گزارش‌های خارجی و خروجی CSV.
- `HamyarGhasst.Infrastructure`: `HamyarGhasstDbContext` (Code First روی SQL Server)، Migrationها، `DemoDataSeeder`، رمزنگاری PBKDF2 / HMAC-SHA256 / Constant-time comparison، `BatabJamSmsService` و `FakeSmsService`، و ثبت لاگ ممیزی (`AuditLogService`).
- `HamyarGhasst.Api`: کنترلرهای REST نسخه‌بندی‌شده (`/api/v1/*`)، احراز هویت دوگانه (`Bearer JWT` برای پنل وب و `X-Client-Id` + `X-Api-Key` برای Open API)، IP Allowlist، Rate Limiter، Swagger/OpenAPI، Security Headers و Health Check (`/health`).
- `HamyarGhasst.UnitTests` و `HamyarGhasst.IntegrationTests`: آزمون‌های واحد و یکپارچه سرتاسری (`WebApplicationFactory`).

### Frontend (`frontend/`)
- Next.js App Router با RTL فارسی (`dir="rtl"` و `lang="fa"`)، طراحی mobile-first و واکنش‌گرا (تبدیل جدول‌های عریض به کارت در موبایل).
- نمایش تاریخ‌های استاندارد UTC به‌صورت شمسی (`fa-IR-u-ca-persian`) در لایهٔ UI.
- نمایش صریح واحد پول (`ریال - IRR` یا `تومان - IRT`) در تمام مبالغ.

---

## ۲. پیش‌نیازها

- **.NET SDK 10.0+** (یا .NET 11 SDK با Runtime نسخهٔ `.NET 10` برای هدف `net10.0`)
- **SQL Server 2022 / 2025** یا **Docker Desktop**
- **Node.js 20+ / 22 LTS** و **npm** (برای اجرای `frontend/`)
- **Git** (برای مدیریت نسخه)

---

## ۳. راه‌اندازی پایگاه داده (SQL Server)

### روش الف: استفاده از Docker Compose
```powershell
copy .env.example .env
# در فایل .env رمز SA_PASSWORD را تغییر دهید
docker compose up -d
```

### روش ب: اتصال به SQL Server نصب‌شده روی ویندوز (بدون Docker)
اگر Docker نصب نیست و SQL Server محلی (مثلاً نمونهٔ `.\MILAD`) روی ویندوز در حال اجراست، رشتهٔ اتصال زیر را در **User Secrets** یا `appsettings.Development.json` قرار دهید:
```powershell
cd backend\src\HamyarGhasst.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\MILAD;Database=HamyarGhasstDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
dotnet user-secrets set "Jwt:SigningKey" "REPLACE_WITH_SECURE_RANDOM_KEY_AT_LEAST_32_CHARS"
dotnet user-secrets set "Otp:Pepper" "REPLACE_WITH_SECURE_RANDOM_PEPPER"
```

### اعمال Migrationها
```powershell
.\scripts\migrate.ps1
```
یا مستقیماً در پوشهٔ `backend/`:
```powershell
dotnet dotnet-ef database update --project src\HamyarGhasst.Infrastructure\HamyarGhasst.Infrastructure.csproj --startup-project src\HamyarGhasst.Infrastructure\HamyarGhasst.Infrastructure.csproj
```

---

### راه‌اندازی گرافیکی در اجرای اول (`/setup`)
در اجرای اولیه روی یک سیستم جدید (وقتی دیتابیس هنوز تنظیم یا راه‌اندازی نشده و کاربر `SystemAdmin` ساخته نشده است)، باز کردن آدرس `http://localhost:3000` به‌صورت خودکار صفحهٔ گرافیکی **`/setup`** را باز می‌کند. در این صفحه می‌توانید:
- اینستنس SQL Server، نام دیتابیس و **مسیر دلخواه فایل‌های `MDF/LDF`** را تنظیم و با دکمهٔ «تست اتصال SQL Server» آزمایش کنید؛
- IP و پورت سرویس Backend و Frontend را تعیین کنید؛
- کاربر مدیر اصلی سامانه (`SystemAdmin`) و در صورت نیاز داده‌های آزمایشی را ایجاد کنید.

پس از راه‌اندازی اولیه نیز از صفحهٔ `/login` یا منوی مدیر سامانه به `/setup` دسترسی دارید و با احراز هویت مستقیم مدیر اصلی می‌توانید تنظیمات را ویرایش کنید.

---

## ۴. اجرای پروژه در ویندوز

### ۱) اجرای Backend API
از فایل نمونه `backend\src\HamyarGhasst.Api\appsettings.Development.example.json` یک کپی با نام `appsettings.Development.json` بسازید (این فایل در `.gitignore` است) یا از User Secrets استفاده کنید، سپس اجرا کنید:
```powershell
.\scripts\run-api.ps1
```
- Swagger UI: `http://localhost:5145/swagger`
- Health Check: `http://localhost:5145/health`

> **داده‌های آزمایشی غیرواقعی (Seed):** در محیط `Development` اگر `Seed:EnableDemoData = true` باشد، داده‌های نمونه به‌صورت خودکار ایجاد می‌شوند. حساب‌های نمونه (فقط محیط توسعه، رمز پیش‌فرض: `Demo@123456`):
> - مدیر سامانه: `sysadmin`
> - نماینده سازمان پارس: `orgadmin1`
> - امور مالی سازمان پارس: `finance1`
> - امور مالی گروه سپهر: `finance2`
> - فروشنده (آوا دیجیتال): `merchant1`
> - کارمند (سارا محمدی): `emp1`

### ۲) اجرای Frontend (Next.js)
```powershell
copy frontend\.env.example frontend\.env.local
.\scripts\run-frontend.ps1
```
سپس در مرورگر آدرس `http://localhost:3000` را باز کنید.

### ۳) اجرای Build و تست‌ها
```powershell
.\scripts\build.ps1
.\scripts\run-tests.ps1
```

---

## ۵. تنظیمات سرویس پیامک باتاب‌جم (`BatabJamSmsService`)

سرویس ارسال OTP از طریق واسط `ISmsService` پیاده‌سازی شده است:
- مسیر فراخوانی مطابق مستند موجود: `POST SendOtp/Messages`
- بدنهٔ JSON ارسالی:
  ```json
  {
    "otpId": "<PurchaseOtpTemplateId>",
    "parameters": { "code": "...", "amount": "...", "merchant": "..." },
    "senderNumber": "<SenderNumber>",
    "recipientNumbers": ["09123456789"]
  }
  ```
- معیار موفقیت کسب‌وکاری: پاسخ HTTP موفق **و** `statusCode == 32` در بدنهٔ JSON پاسخ. صرف دریافت HTTP 200 بدون `statusCode == 32` موفقیت تلقی نمی‌شود و در صورت شکست پیامک، تراکنش خرید برگردانده شده و هیچ اعتباری کسر نمی‌شود.

### موارد نیازمند تأیید نهایی از ارائه‌دهنده (باتاب‌جم)
اطلاعات زیر در مستندات اولیه مشخص نشده‌اند و در بخش `BatabJamSms` تنظیمات قرار گرفته‌اند تا پس از دریافت از باتاب‌جم بدون تغییر کد مقداردهی شوند:
1. `BatabJamSms:BaseUrl`: آدرس کامل پایهٔ وب‌سرویس باتاب‌جم (مثلاً `https://.../api/`)
2. `BatabJamSms:AuthHeaderName` و `BatabJamSms:AuthHeaderScheme`: نام هدر و قالب احراز هویت توکن (مثلاً `Authorization` با `Bearer` یا هدر اختصاصی مانند `X-Api-Key` بدون scheme)
3. `BatabJamSms:ApiToken`: توکن/کلید دسترسی واقعی سرویس پیامک (فقط در User Secrets یا متغیر محیطی)
4. `BatabJamSms:SenderNumber`: سرشمارهٔ اختصاصی ارسال
5. `BatabJamSms:PurchaseOtpTemplateId`: شناسهٔ قالب (`otpId`) ثبت‌شده در پنل باتاب‌جم و نام دقیق کلیدهای `parameters` مورد انتظار آن قالب (پیش‌فرض فعلی: `code`، `amount`، `merchant`).

> **محیط توسعه در برابر Production:** در محیط غیر-Production با `BatabJamSms:UseFakeProvider = true` از `FakeSmsService` استفاده می‌شود (بدون لاگ‌کردن کد OTP). در محیط `Production`، حتی اگر این مقدار `true` باشد، سرویس جعلی فعال نمی‌شود.

---

## ۶. قوانین مالی، اعتبار و ماشین وضعیت خرید

- **نوع داده و واحد پول:** تمام مبالغ در دیتابیس با `decimal(18, 2)` ذخیره می‌شوند و هیچ‌جا از `float`/`double` استفاده نشده است. واحد پول پیش‌فرض سیستم `IRR` (ریال) است که در `InstallmentPolicy:Currency` قابل تنظیم است و در پاسخ تمام APIها برگردانده می‌شود.
- **تاریخ‌ها:** تمام تاریخ‌ها در دیتابیس و API به‌صورت استاندارد `UTC` (`DateTimeOffset` / ISO-8601) ذخیره و مبادله می‌شوند و تبدیل به تقویم شمسی فقط در رابط کاربری انجام می‌شود.
- **محاسبهٔ اعتبار آزاد و تعهد اقساط:**
  - `CommittedAmount` = مجموع ماندهٔ پرداخت‌نشده (`Amount - PaidAmount`) اقساط فعال (`Pending`، `Overdue`، `PayrollDeductionFailed`) در سفارش‌های با وضعیت `Approved`.
  - سفارش‌های در وضعیت `AwaitingOtp`، `Rejected` و `Cancelled` اعتبار را قفل نمی‌کنند.
  - `AvailableCredit = max(0, CreditLimit - CommittedAmount)`.
- **چرخهٔ وضعیت سفارش (`InstallmentOrderStatus`):**
  `AwaitingOtp → Approved | Rejected | Cancelled` و `Approved → Completed | Cancelled` (لغو سفارش تأییدشده فقط در صورت نداشتن قسط پرداخت/کسرشده مجاز است).
- **تولید سررسید و گردکردن (`InstallmentPolicy`):**
  - `RoundingUnit` (پیش‌فرض `1000` ریال): مبلغ هر قسط به مضرب پایینی این واحد گرد می‌شود.
  - `RemainderMode` (`AddToLastInstallment` به‌صورت پیش‌فرض، یا `AddToFirstInstallment`): باقیماندهٔ تقسیم به قسط آخر یا اول اضافه می‌شود تا مجموع دقیق اقساط بدون هیچ اختلاف ریالی با `PrincipalAmount` برابر باشد.
  - `DueDayOfMonth` (پیش‌فرض `1`): روز سررسید ماهانه از ماه بعد از خرید.

---

## ۷. مستندات Open API خارجی (`/api/v1/external/*`)

تمام درخواست‌های خارجی نیازمند هدرهای `X-Client-Id` و `X-Api-Key` هستند.

### ۱) استعلام اعتبار کارمند
`POST /api/v1/external/inquiry`
```json
// Request
{ "nationalCode": "0013542419", "organizationCode": "ORG-TEH" }

// Response (200 OK)
{
  "eligible": true,
  "ineligibilityReason": null,
  "employeeFullName": "سارا محمدی",
  "organizationCode": "ORG-TEH",
  "organizationName": "شرکت نمونه فناوری پارس",
  "creditLimit": 120000000,
  "committedAmount": 20000000,
  "availableCredit": 100000000,
  "hasOverdueInstallments": false,
  "currency": "IRR",
  "minOrderAmount": 1000000,
  "maxOrderAmount": 2000000000,
  "minInstallments": 2,
  "maxInstallments": 24
}
```

### ۲) درخواست ارسال OTP خرید (با Idempotency)
`POST /api/v1/external/purchase/request-otp`
- هدر پیشنهادی: `Idempotency-Key: <unique-key-per-merchant-order>`
```json
// Request
{
  "nationalCode": "0013542419",
  "organizationCode": "ORG-TEH",
  "invoiceReference": "INV-9001",
  "amount": 10000000,
  "installmentCount": 4
}

// Response (200 OK)
{
  "orderId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "orderNumber": "HG-20261211-A1B2C3D4",
  "challengeId": "7d1a4b21-...",
  "expiresAtUtc": "2026-12-11T05:32:00Z",
  "maskedMobile": "0912***6789",
  "amount": 10000000,
  "installmentCount": 4,
  "currency": "IRR",
  "alreadyApproved": false
}
```

### ۳) تأیید نهایی خرید و ایجاد اقساط اتمیک
`POST /api/v1/external/purchase/confirm`
```json
// Request
{
  "orderId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "challengeId": "7d1a4b21-...",
  "otpCode": "482910",
  "invoiceReference": "INV-9001",
  "amount": 10000000
}
```

### ۴) گزارش خلاصه و جزئیات
- `GET /api/v1/external/reports/summary?fromUtc=...&toUtc=...`
- `GET /api/v1/external/reports/details?status=Approved&page=1&pageSize=20`
- داده‌ها به‌صورت خودکار فقط به فروشگاه یا سازمان مالک همان کلید API محدود می‌شوند.

---

## ۸. ساخت و چرخاندن API Key و هشدارهای امنیتی

- برای ساخت کلید جدید از پنل وب (`/api-keys`) یا `POST /api/v1/api-keys` استفاده کنید.
- کلید خام (`X-Api-Key`) فقط **یک بار** در زمان صدور یا چرخش (`/rotate`) نمایش داده می‌شود و در پایگاه داده فقط هش SHA-256 آن ذخیره می‌شود.
- برای چرخش بدون قطعی، کلید جدید صادر کرده، در کلاینت جایگزین و کلید قبلی را `/revoke` کنید (یا از `/rotate` استفاده کنید).
- **خروجی گزارش‌ها:** خروجی CSV با UTF-8 BOM و ایمن‌سازی در برابر CSV Formula Injection تولید می‌شود (بدون وابستگی شخص ثالث برای Excel/PDF).

### چک‌لیست استقرار Production
1. `Jwt:SigningKey` و `Otp:Pepper` را با کلیدهای تصادفی قوی در Secret Manager / متغیر محیطی تنظیم کنید (برنامه در Production بدون `SigningKey` معتبر بالا نمی‌آید).
2. `BatabJamSms:UseFakeProvider` را روی `false` و `Seed:EnableDemoData` را روی `false` قرار دهید.
3. برای همهٔ کلیدهای API خارجی در صورت امکان `AllowedIpCidrs` و `ExpiresAtUtc` تعریف کنید.
4. `Cors:AllowedOrigins` را فقط به دامنهٔ واقعی فرانت‌اند محدود و گواهی TLS/HTTPS را فعال کنید.
