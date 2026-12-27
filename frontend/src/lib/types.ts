export type UserRole =
  | "SystemAdmin"
  | "OrganizationAdmin"
  | "OrganizationFinance"
  | "Merchant"
  | "Employee";

export type EmployeeStatus = "Active" | "Suspended" | "Terminated";
export type InstallmentOrderStatus = "AwaitingOtp" | "Approved" | "Rejected" | "Completed" | "Cancelled";
export type InstallmentStatus =
  | "Pending"
  | "DeductedFromPayroll"
  | "PayrollDeductionFailed"
  | "Paid"
  | "Overdue"
  | "Cancelled";
export type PayrollDeductionResult = "Succeeded" | "Failed" | "Partial";
export type ApiKeyOwnerType = "Merchant" | "Organization";
export type ApiKeyStatus = "Active" | "Revoked" | "Expired";

export interface UserProfile {
  id: string;
  username: string;
  email: string;
  fullName: string;
  mobileNumber: string;
  role: UserRole;
  organizationId?: string | null;
  organizationName?: string | null;
  merchantId?: string | null;
  merchantName?: string | null;
  employeeId?: string | null;
}

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: UserProfile;
}

export interface OverviewStats {
  scopeRole: string;
  currency: string;
  organizationsCount: number;
  merchantsCount: number;
  employeesCount: number;
  activeOrdersCount: number;
  pendingInstallmentsCount: number;
  overdueInstallmentsCount: number;
  totalPrincipalVolume: number;
  totalCollectedVolume: number;
  totalOutstandingVolume: number;
}

export interface OrganizationDto {
  id: string;
  code: string;
  name: string;
  nationalId: string;
  contactPhone?: string | null;
  address?: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface OrganizationUnitDto {
  id: string;
  organizationId: string;
  code: string;
  name: string;
  parentUnitId?: string | null;
  isActive: boolean;
}

export interface JobPositionDto {
  id: string;
  organizationId: string;
  code: string;
  title: string;
  defaultCreditLimit: number;
  currency: string;
  isActive: boolean;
}

export interface EmployeeDto {
  id: string;
  organizationId: string;
  organizationName: string;
  organizationUnitId: string;
  unitName: string;
  jobPositionId: string;
  jobPositionTitle: string;
  employeeCode: string;
  fullName: string;
  nationalCode: string;
  mobileNumber: string;
  creditLimit: number;
  committedAmount: number;
  availableCredit: number;
  currency: string;
  status: EmployeeStatus;
}

export interface MerchantDto {
  id: string;
  code: string;
  name: string;
  tradeName?: string | null;
  nationalId: string;
  category?: string | null;
  settlementIban?: string | null;
  contactPhone?: string | null;
  isActive: boolean;
}

export interface OrderListItemDto {
  id: string;
  orderNumber: string;
  invoiceReference: string;
  organizationId: string;
  organizationName: string;
  merchantId: string;
  merchantName: string;
  employeeId: string;
  employeeCode: string;
  employeeFullName: string;
  principalAmount: number;
  paidAmount: number;
  remainingAmount: number;
  installmentCount: number;
  currency: string;
  status: InstallmentOrderStatus;
  createdAtUtc: string;
  approvedAtUtc?: string | null;
}

export interface InstallmentReportItemDto {
  scheduleId: string;
  orderId: string;
  orderNumber: string;
  organizationId: string;
  organizationName: string;
  organizationUnitId: string;
  unitName: string;
  jobPositionId: string;
  jobPositionTitle: string;
  employeeId: string;
  employeeCode: string;
  employeeFullName: string;
  merchantName: string;
  installmentNumber: number;
  totalInstallments: number;
  dueDateUtc: string;
  amount: number;
  paidAmount: number;
  remainingAmount: number;
  currency: string;
  status: InstallmentStatus;
  payrollBatchRef?: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface EmployeeDashboardDto {
  employeeId: string;
  employeeCode: string;
  fullName: string;
  organizationName: string;
  unitName: string;
  jobPositionTitle: string;
  status: EmployeeStatus;
  creditLimit: number;
  committedAmount: number;
  availableCredit: number;
  hasOverdueInstallments: boolean;
  currency: string;
  orders: OrderListItemDto[];
  upcomingInstallments: InstallmentReportItemDto[];
}

export interface ApiKeySummaryDto {
  id: string;
  name: string;
  clientId: string;
  keyPrefix: string;
  ownerType: ApiKeyOwnerType;
  ownerId: string;
  allowedIpCidrs?: string | null;
  rateLimitPerMinute: number;
  expiresAtUtc?: string | null;
  status: ApiKeyStatus;
  lastUsedAtUtc?: string | null;
  createdAtUtc: string;
}

export interface ApiKeyCreatedDto {
  key: ApiKeySummaryDto;
  rawApiKey: string;
}

export interface SetupStatusDto {
  isDatabaseConfigured: boolean;
  canConnectDatabase: boolean;
  isInitialized: boolean;
  currentServer?: string | null;
  currentDatabase?: string | null;
  currentBackendUrl: string;
  corsOrigins: string[];
  databaseError?: string | null;
}

export interface TestDatabaseConnectionResponse {
  success: boolean;
  message: string;
  serverVersion?: string | null;
  databaseExists: boolean;
}

export interface ApplySetupResponse {
  success: boolean;
  message: string;
  backendUrl: string;
  frontendUrl: string;
  connectionSummary: string;
  adminCreated: boolean;
  demoDataSeeded: boolean;
  requiresBackendRestart: boolean;
}

export interface UserListItemDto {
  id: string;
  username: string;
  email: string;
  fullName: string;
  mobileNumber: string;
  role: UserRole;
  organizationId?: string | null;
  organizationName?: string | null;
  merchantId?: string | null;
  merchantName?: string | null;
  employeeId?: string | null;
  employeeCode?: string | null;
  isActive: boolean;
  lastLoginAtUtc?: string | null;
  createdAtUtc: string;
}

export interface MerchantOrganizationBalanceDto {
  merchantId: string;
  merchantName: string;
  organizationId: string;
  organizationCode: string;
  organizationName: string;
  ordersCount: number;
  totalSalesAmount: number;
  settledAmount: number;
  remainingBalance: number;
  overdueAmount: number;
  currency: string;
}
