import type {
  EmployeeStatus,
  InstallmentOrderStatus,
  InstallmentStatus,
  UserRole,
} from "./types";

const persianDateFormatter = new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

const persianNumberFormatter = new Intl.NumberFormat("fa-IR");

export function formatJalaliDate(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const d = new Date(isoDate);
  if (Number.isNaN(d.getTime())) return "—";
  return persianDateFormatter.format(d);
}

export function formatCurrency(amount: number, currency = "IRR"): string {
  const unitLabel = currency.toUpperCase() === "IRT" ? "تومان" : "ریال";
  return `${persianNumberFormatter.format(Math.round(amount))} ${unitLabel}`;
}

export function formatNumber(val: number): string {
  return persianNumberFormatter.format(val);
}

export const ROLE_LABELS: Record<UserRole, string> = {
  SystemAdmin: "مدیر سامانه",
  OrganizationAdmin: "نماینده سازمان",
  OrganizationFinance: "امور مالی سازمان",
  Merchant: "فروشنده",
  Employee: "کارمند",
};

export const EMPLOYEE_STATUS_LABELS: Record<EmployeeStatus, string> = {
  Active: "فعال",
  Suspended: "معلق",
  Terminated: "قطع همکاری",
};

export const ORDER_STATUS_LABELS: Record<InstallmentOrderStatus, string> = {
  AwaitingOtp: "در انتظار تأیید پیامکی",
  Approved: "تأیید شده / فعال",
  Rejected: "رد شده",
  Completed: "تسویه کامل",
  Cancelled: "لغو شده",
};

export const INSTALLMENT_STATUS_LABELS: Record<InstallmentStatus, string> = {
  Pending: "در انتظار سررسید",
  DeductedFromPayroll: "کسر از حقوق",
  PayrollDeductionFailed: "عدم کسر از حقوق",
  Paid: "پرداخت‌شده",
  Overdue: "معوق",
  Cancelled: "لغو شده",
};

export function isValidIranianNationalCode(input: string): boolean {
  const code = input.trim();
  if (!/^\d{10}$/.test(code)) return false;
  if (new Set(code).size === 1) return false;
  const check = Number(code[9]);
  let sum = 0;
  for (let i = 0; i < 9; i++) {
    sum += Number(code[i]) * (10 - i);
  }
  const rem = sum % 11;
  return rem < 2 ? check === rem : check === 11 - rem;
}

export function isValidIranianMobile(input: string): boolean {
  const cleaned = input.trim().replace(/[\s-]/g, "");
  return /^(09\d{9}|\+989\d{9}|00989\d{9})$/.test(cleaned);
}

export function isValidCompanyNationalId(input: string): boolean {
  const code = input.trim();
  if (!/^\d{11}$/.test(code)) return false;
  if (new Set(code).size === 1) return false;
  const weights = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
  const controlOffset = Number(code[9]) + 2;
  let sum = 0;
  for (let i = 0; i < 10; i++) {
    sum += (Number(code[i]) + controlOffset) * weights[i];
  }
  let rem = sum % 11;
  if (rem === 10) rem = 0;
  return rem === Number(code[10]);
}
