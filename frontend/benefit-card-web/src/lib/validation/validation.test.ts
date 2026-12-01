import { describe, expect, it } from "vitest";
import { isValidLegalNationalId, isValidNationalCode, normalizeMobile } from "./iran";
import { companyInfoSchema, loginSchema, otpCodeSchema } from "./schemas";

describe("normalizeMobile", () => {
  it.each([
    ["09123456789", "09123456789"],
    ["9123456789", "09123456789"],
    ["+989123456789", "09123456789"],
    ["00989123456789", "09123456789"],
    ["989123456789", "09123456789"],
    ["۰۹۱۲۳۴۵۶۷۸۹", "09123456789"],
    ["0912 345-6789", "09123456789"],
  ])("%s → %s", (input, expected) => expect(normalizeMobile(input)).toBe(expected));

  it.each(["", "0812345678", "0912345678", "091234567890", "abc", "09a23456789"])("rejects %s", (input) => expect(normalizeMobile(input)).toBeNull());
});

describe("Iranian identifiers", () => {
  it("validates national codes", () => {
    expect(isValidNationalCode("0499370899")).toBe(true);
    expect(isValidNationalCode("0499370898")).toBe(false);
    expect(isValidNationalCode("1111111111")).toBe(false);
    expect(isValidNationalCode("۰۴۹۹۳۷۰۸۹۹")).toBe(true);
  });
  it("validates legal national ids", () => {
    // ids accepted by the backend validator (demo seed)
    expect(isValidLegalNationalId("10320000017")).toBe(true);
    expect(isValidLegalNationalId("10320000021")).toBe(true);
    expect(isValidLegalNationalId("10320000018")).toBe(false);
    expect(isValidLegalNationalId("123")).toBe(false);
  });
});

describe("schemas", () => {
  it("login schema normalizes the mobile", () => {
    expect(loginSchema.parse({ mobile: "+98 912 345 6789" })).toEqual({ mobile: "09123456789" });
    expect(loginSchema.safeParse({ mobile: "123" }).success).toBe(false);
  });
  it("otp schema accepts Persian digits", () => {
    expect(otpCodeSchema.parse("۱۲۳۴۵۶")).toBe("123456");
    expect(otpCodeSchema.safeParse("12345").success).toBe(false);
  });
  it("company schema applies type-specific rules", () => {
    const base = { name: "شرکت آزمایشی", mobile: "09123456789", address: "" };
    const legalNoReg = companyInfoSchema.safeParse({ ...base, companyType: "Legal", nationalId: "10320000017", registrationNumber: "" });
    expect(legalNoReg.success).toBe(false);
    expect(legalNoReg.error?.issues.map((i) => i.path.join("."))).toContain("registrationNumber");
    expect(companyInfoSchema.safeParse({ ...base, companyType: "Legal", nationalId: "10320000017", registrationNumber: "1234" }).success).toBe(true);
    expect(companyInfoSchema.safeParse({ ...base, companyType: "Individual", nationalId: "10320000017" }).success).toBe(false);
    expect(companyInfoSchema.safeParse({ ...base, companyType: "Individual", nationalId: "0499370899" }).success).toBe(true);
  });
});
