import type {
  AssignmentAction, AuditResult, CardStatus, CompanyType, ImportJobStatus, ImportRowStatus,
  SmsCategory, SmsStatus, TransactionStatus, TransactionType,
} from "@/types/api";

export type Tone = "neutral" | "info" | "success" | "warning" | "danger" | "violet";

export const cardStatusLabel: Record<CardStatus, string> = {
  Created: "صادرشده", Active: "فعال", Suspended: "مسدود موقت", Expired: "منقضی", Cancelled: "باطل‌شده",
};
export const cardStatusTone: Record<CardStatus, Tone> = {
  Created: "info", Active: "success", Suspended: "warning", Expired: "neutral", Cancelled: "danger",
};
/** Verb for the action that moves a card INTO the status. */
export const cardStatusAction: Record<CardStatus, string> = {
  Created: "بازگشت", Active: "فعال‌سازی", Suspended: "مسدودسازی", Expired: "اعلام انقضا", Cancelled: "ابطال",
};
export const CARD_STATUSES: CardStatus[] = ["Created", "Active", "Suspended", "Expired", "Cancelled"];

export const companyTypeLabel: Record<CompanyType, string> = { Individual: "حقیقی", Legal: "حقوقی" };

export const txTypeLabel: Record<TransactionType, string> = { Purchase: "خرید", Refund: "استرداد", Charge: "شارژ", Adjustment: "اصلاحیه" };
export const TX_TYPES: TransactionType[] = ["Purchase", "Refund", "Charge", "Adjustment"];
export const txStatusLabel: Record<TransactionStatus, string> = { Pending: "در انتظار", Completed: "موفق", Failed: "ناموفق", Reversed: "برگشت‌خورده" };
export const txStatusTone: Record<TransactionStatus, Tone> = { Pending: "warning", Completed: "success", Failed: "danger", Reversed: "neutral" };
export const TX_STATUSES: TransactionStatus[] = ["Pending", "Completed", "Failed", "Reversed"];

export const smsStatusLabel: Record<SmsStatus, string> = { Queued: "در صف", Sent: "ارسال‌شده", Delivered: "تحویل‌شده", Failed: "ناموفق", Undeliverable: "غیرقابل تحویل" };
export const smsStatusTone: Record<SmsStatus, Tone> = { Queued: "warning", Sent: "info", Delivered: "success", Failed: "danger", Undeliverable: "danger" };
export const SMS_STATUSES: SmsStatus[] = ["Queued", "Sent", "Delivered", "Failed", "Undeliverable"];
export const smsCategoryLabel: Record<SmsCategory, string> = {
  Otp: "کد ورود", CardAssignment: "تخصیص کارت", CardActivation: "فعال‌سازی", CardInfo: "اطلاعات کارت", Expiration: "انقضا",
  Transaction: "تراکنش", Balance: "مانده", Manual: "دستی", Bulk: "گروهی",
};
export const SMS_CATEGORIES = Object.keys(smsCategoryLabel) as SmsCategory[];

export const importStatusLabel: Record<ImportJobStatus, string> = {
  Validated: "اعتبارسنجی‌شده", Queued: "در صف", Processing: "در حال پردازش", Completed: "تکمیل‌شده", Failed: "ناموفق", Cancelled: "لغوشده",
};
export const importStatusTone: Record<ImportJobStatus, Tone> = {
  Validated: "info", Queued: "warning", Processing: "warning", Completed: "success", Failed: "danger", Cancelled: "neutral",
};
export const importRowLabel: Record<ImportRowStatus, string> = { Valid: "معتبر", Invalid: "نامعتبر", Imported: "واردشده", Skipped: "ردشده", Failed: "ناموفق" };
export const importRowTone: Record<ImportRowStatus, Tone> = { Valid: "success", Invalid: "danger", Imported: "success", Skipped: "neutral", Failed: "danger" };

export const assignmentLabel: Record<AssignmentAction, string> = {
  AssignedToCompany: "تخصیص به شرکت", AssignedToUser: "تخصیص به کاربر", UnassignedFromUser: "آزادسازی از کاربر", UnassignedFromCompany: "آزادسازی از شرکت",
};
export const auditResultLabel: Record<AuditResult, string> = { Success: "موفق", Failure: "ناموفق", Denied: "رد دسترسی" };
export const auditResultTone: Record<AuditResult, Tone> = { Success: "success", Failure: "warning", Denied: "danger" };

export const roleLabel: Record<string, string> = {
  SYSTEM_ADMIN: "مدیر سیستم", COMPANY_OWNER: "مالک شرکت", COMPANY_MANAGER: "مدیر شرکت", EMPLOYEE: "کارمند",
};
