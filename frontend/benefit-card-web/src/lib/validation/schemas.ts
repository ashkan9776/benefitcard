import { z } from "zod";
import { isValidLegalNationalId, isValidNationalCode, normalizeMobile, toLatinDigits } from "./iran";

/** Accepts any common format and outputs the canonical 09XXXXXXXXX. */
export const mobileSchema = z
  .string({ error: "شماره موبایل الزامی است." })
  .trim()
  .min(1, "شماره موبایل الزامی است.")
  .transform((v, ctx) => {
    const n = normalizeMobile(v);
    if (!n) {
      ctx.addIssue({ code: "custom", message: "شماره موبایل معتبر نیست (مثال: ۰۹۱۲۳۴۵۶۷۸۹)." });
      return z.NEVER;
    }
    return n;
  });

export const otpCodeSchema = z
  .string()
  .transform((v) => toLatinDigits(v).replace(/\s/g, ""))
  .pipe(z.string().regex(/^\d{6}$/, "کد تأیید ۶ رقمی را وارد کنید."));

export const personNameSchema = z.string().trim().min(2, "نام خیلی کوتاه است.").max(150, "نام خیلی طولانی است.");

export const optionalNationalCode = z
  .string()
  .trim()
  .transform((v) => toLatinDigits(v))
  .refine((v) => v === "" || isValidNationalCode(v), "کد ملی معتبر نیست.")
  .optional();

export const optionalEmail = z
  .string()
  .trim()
  .refine((v) => v === "" || z.email().safeParse(v).success, "ایمیل معتبر نیست.")
  .optional();

export const loginSchema = z.object({ mobile: mobileSchema });
export const verifySchema = z.object({ code: otpCodeSchema });

export const companyInfoSchema = z
  .object({
    companyType: z.enum(["Individual", "Legal"]),
    name: z.string().trim().min(2, "نام شرکت الزامی است.").max(200),
    nationalId: z.string().trim().transform(toLatinDigits),
    registrationNumber: z.string().trim().max(30).optional(),
    mobile: mobileSchema,
    address: z.string().trim().max(500).optional(),
  })
  .superRefine((v, ctx) => {
    if (v.companyType === "Individual" && !isValidNationalCode(v.nationalId))
      ctx.addIssue({ code: "custom", path: ["nationalId"], message: "کد ملی ۱۰ رقمی معتبر نیست." });
    if (v.companyType === "Legal" && !isValidLegalNationalId(v.nationalId))
      ctx.addIssue({ code: "custom", path: ["nationalId"], message: "شناسه ملی ۱۱ رقمی شخص حقوقی معتبر نیست." });
    if (v.companyType === "Legal" && !v.registrationNumber)
      ctx.addIssue({ code: "custom", path: ["registrationNumber"], message: "شماره ثبت برای شخص حقوقی الزامی است." });
  });

export const ownerSchema = z.object({
  mobile: mobileSchema,
  fullName: personNameSchema,
  nationalCode: optionalNationalCode,
});

export const userSchema = z.object({
  mobile: mobileSchema,
  fullName: personNameSchema,
  nationalCode: optionalNationalCode,
  email: optionalEmail,
});

export const profileSchema = z.object({
  fullName: personNameSchema,
  email: optionalEmail,
});

export type CompanyInfoInput = z.input<typeof companyInfoSchema>;
export type CompanyInfoOutput = z.output<typeof companyInfoSchema>;
export type OwnerInput = z.input<typeof ownerSchema>;
export type UserInput = z.input<typeof userSchema>;
