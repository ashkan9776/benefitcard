import { describe, expect, it } from "vitest";
import { isLeapJalaliYear, isoToJalali, jalaliMonthLength, jalaliToIso, parseJalaliInput, toGregorian, toJalali } from "./jalali";

describe("jalali", () => {
  it("converts known dates", () => {
    expect(toJalali(2026, 11, 29)).toEqual({ jy: 1405, jm: 9, jd: 8 });
    expect(toJalali(2026, 3, 21)).toEqual({ jy: 1405, jm: 1, jd: 1 });
    expect(toGregorian(1403, 1, 1)).toEqual({ gy: 2024, gm: 3, gd: 20 });
    expect(isoToJalali("2025-03-21")).toEqual({ jy: 1404, jm: 1, jd: 1 });
  });
  it("round-trips every day of a year", () => {
    for (let m = 1; m <= 12; m++) for (let d = 1; d <= jalaliMonthLength(1405, m); d++) {
      expect(isoToJalali(jalaliToIso(1405, m, d))).toEqual({ jy: 1405, jm: m, jd: d });
    }
  });
  it("knows leap years and month lengths", () => {
    expect(isLeapJalaliYear(1403)).toBe(true);
    expect(jalaliMonthLength(1403, 12)).toBe(30);
    expect(jalaliMonthLength(1404, 12)).toBe(29);
    expect(jalaliMonthLength(1404, 7)).toBe(30);
  });
  it("parses user input with Persian digits and rejects invalid dates", () => {
    expect(parseJalaliInput("۱۴۰۵/۰۹/۰۸")).toBe("2026-11-29");
    expect(parseJalaliInput("1404-12-30")).toBeNull();
    expect(parseJalaliInput("hello")).toBeNull();
  });
});
