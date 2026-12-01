/** Iranian identifier helpers — mirror backend Domain/ValueObjects (MobileNumber, IranianIds). */

export function toLatinDigits(input: string): string {
  return input
    .replace(/[۰-۹]/g, (d) => String("۰۱۲۳۴۵۶۷۸۹".indexOf(d)))
    .replace(/[٠-٩]/g, (d) => String("٠١٢٣٤٥٦٧٨٩".indexOf(d)));
}

/** Canonical form 09XXXXXXXXX; accepts +98 / 0098 / 98 / 9xxxxxxxxx, Persian digits, spaces and dashes. */
export function normalizeMobile(input: string | null | undefined): string | null {
  if (!input) return null;
  const trimmed = toLatinDigits(input.trim());
  if (!/^\+?[\d\s\-()‌]+$/.test(trimmed)) return null;
  let s = trimmed.replace(/[^\d]/g, "");
  if (s.startsWith("0098")) s = "0" + s.slice(4);
  else if (s.startsWith("98") && s.length === 12) s = "0" + s.slice(2);
  else if (s.startsWith("9") && s.length === 10) s = "0" + s;
  return s.length === 11 && s.startsWith("09") ? s : null;
}

export function isValidNationalCode(value: string | null | undefined): boolean {
  if (!value) return false;
  const v = toLatinDigits(value.trim());
  if (!/^\d{10}$/.test(v) || new Set(v).size === 1) return false;
  let sum = 0;
  for (let i = 0; i < 9; i++) sum += Number(v[i]) * (10 - i);
  const r = sum % 11;
  const check = Number(v[9]);
  return r < 2 ? check === r : check === 11 - r;
}

export function isValidLegalNationalId(value: string | null | undefined): boolean {
  if (!value) return false;
  const v = toLatinDigits(value.trim());
  if (!/^\d{11}$/.test(v) || new Set(v).size === 1) return false;
  const coefficients = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
  const d = Number(v[9]) + 2;
  let sum = 0;
  for (let i = 0; i < 10; i++) sum += (Number(v[i]) + d) * coefficients[i];
  let r = sum % 11;
  if (r === 10) r = 0;
  return r === Number(v[10]);
}
