import { JALALI_MONTHS } from "./jalali";

const numberFmt = new Intl.NumberFormat("fa-IR");
const dateFmt = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { year: "numeric", month: "2-digit", day: "2-digit", timeZone: "Asia/Tehran" });
const dateTimeFmt = new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
  year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hour12: false, timeZone: "Asia/Tehran",
});
const longDateFmt = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { year: "numeric", month: "long", day: "numeric", timeZone: "Asia/Tehran" });

export function formatNumber(n: number | null | undefined): string {
  return n === null || n === undefined || Number.isNaN(n) ? "—" : numberFmt.format(n);
}

/** Amounts are stored in Rial. */
export function formatMoney(n: number | null | undefined, unit = "ریال"): string {
  return n === null || n === undefined ? "—" : `${numberFmt.format(Math.round(n))} ${unit}`;
}

/** Compact for chart axes: ۱٫۲ میلیارد / ۳۴۰ میلیون */
export function formatCompactMoney(n: number): string {
  const abs = Math.abs(n);
  if (abs >= 1e9) return `${new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 1 }).format(n / 1e9)} میلیارد`;
  if (abs >= 1e6) return `${new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 1 }).format(n / 1e6)} میلیون`;
  if (abs >= 1e3) return `${new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 0 }).format(n / 1e3)} هزار`;
  return numberFmt.format(n);
}

/** DateOnly "yyyy-MM-dd" is a calendar date: parse at local noon to avoid TZ shifts. */
function parse(value: string): Date {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(`${value}T12:00:00`) : new Date(value);
}

export function formatDate(value: string | null | undefined): string {
  if (!value) return "—";
  const d = parse(value);
  return Number.isNaN(d.getTime()) ? "—" : dateFmt.format(d);
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) return "—";
  const d = parse(value);
  return Number.isNaN(d.getTime()) ? "—" : dateTimeFmt.format(d);
}

export function formatLongDate(value: string | Date): string {
  return longDateFmt.format(typeof value === "string" ? parse(value) : value);
}

/** Backend Jalali period label "1405/09" → "آذر ۱۴۰۵" */
export function formatPeriod(period: string): string {
  const [y, m] = period.split("/").map(Number);
  if (!y || !m) return period;
  return `${JALALI_MONTHS[m - 1]} ${numberFmt.format(y).replace(/٬/g, "")}`;
}

export function formatShortPeriod(period: string): string {
  const [, m] = period.split("/").map(Number);
  return m ? JALALI_MONTHS[m - 1] : period;
}

export function toPersianDigits(s: string | number): string {
  return String(s).replace(/\d/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[Number(d)]);
}

/** "1234567812345678" → "1234 5678 1234 5678" */
export function formatSerial(serial: string): string {
  return serial.replace(/(\d{4})(?=\d)/g, "$1 ");
}

export function relativeDays(dateOnly: string): number {
  const target = parse(dateOnly).getTime();
  return Math.round((target - Date.now()) / 86_400_000);
}
