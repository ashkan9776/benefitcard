"use client";

import { CalendarDays, ChevronLeft, ChevronRight, X } from "lucide-react";
import { useMemo, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { cn } from "@/lib/utils";
import { toPersianDigits } from "@/lib/utils/format";
import {
  JALALI_MONTHS, JALALI_WEEKDAYS, formatJalaliParts, isoToJalali, jalaliMonthLength, jalaliToIso, parseJalaliInput, todayIso, toGregorian,
} from "@/lib/utils/jalali";

/**
 * Jalali date input. Value in/out is a Gregorian ISO date "yyyy-MM-dd" (what the API expects);
 * the user sees and types Jalali "1405/09/08" (Persian or Latin digits) or picks from the calendar.
 */
export function JalaliDateInput({
  id, value, onChange, placeholder = "۱۴۰۵/۰۱/۰۱", className, invalid, clearable = true, min, max,
}: {
  id?: string;
  value: string | null | undefined;
  onChange: (iso: string | null) => void;
  placeholder?: string;
  className?: string;
  invalid?: boolean;
  clearable?: boolean;
  min?: string;
  max?: string;
}) {
  const parts = value ? isoToJalali(value) : null;
  const [text, setText] = useState<string | null>(null); // null = mirror value
  const [open, setOpen] = useState(false);
  const shown = text ?? (parts ? toPersianDigits(formatJalaliParts(parts)) : "");
  const today = isoToJalali(todayIso())!;
  const [view, setView] = useState<{ jy: number; jm: number }>(() => (parts ? { jy: parts.jy, jm: parts.jm } : { jy: today.jy, jm: today.jm }));

  const grid = useMemo(() => {
    const g = toGregorian(view.jy, view.jm, 1);
    // JS getDay: 0=Sun..6=Sat; Persian week starts Saturday.
    const firstDow = (new Date(g.gy, g.gm - 1, g.gd).getDay() + 1) % 7;
    const len = jalaliMonthLength(view.jy, view.jm);
    return { firstDow, len };
  }, [view]);

  function commitText(t: string) {
    if (t.trim() === "") { onChange(null); setText(null); return; }
    const iso = parseJalaliInput(t);
    if (iso) { onChange(iso); setText(null); }
  }

  function step(delta: number) {
    setView((v) => {
      let m = v.jm + delta, y = v.jy;
      if (m < 1) { m = 12; y--; } else if (m > 12) { m = 1; y++; }
      return { jy: y, jm: m };
    });
  }

  const outOfRange = (iso: string) => (min && iso < min) || (max && iso > max);

  return (
    <div className={cn("relative", className)}>
      <Input
        id={id}
        inputMode="numeric"
        dir="ltr"
        className="pe-16 text-end"
        placeholder={placeholder}
        aria-invalid={invalid || (text !== null && text !== "" && !parseJalaliInput(text)) || undefined}
        value={shown}
        onChange={(e) => setText(e.target.value)}
        onBlur={(e) => commitText(e.target.value)}
        onKeyDown={(e) => e.key === "Enter" && commitText((e.target as HTMLInputElement).value)}
      />
      <div className="absolute inset-y-0 end-1 flex items-center gap-0.5">
        {clearable && value && (
          <Button type="button" variant="ghost" size="icon-xs" aria-label="پاک کردن تاریخ" onClick={() => { onChange(null); setText(null); }}>
            <X />
          </Button>
        )}
        <Popover open={open} onOpenChange={(o) => { setOpen(o); if (o && parts) setView({ jy: parts.jy, jm: parts.jm }); }}>
          <PopoverTrigger asChild>
            <Button type="button" variant="ghost" size="icon-xs" aria-label="انتخاب از تقویم"><CalendarDays /></Button>
          </PopoverTrigger>
          <PopoverContent align="end" className="w-72 p-3">
            <div className="mb-2 flex items-center justify-between">
              <Button type="button" variant="ghost" size="icon-sm" aria-label="ماه قبل" onClick={() => step(-1)}><ChevronRight /></Button>
              <div className="text-sm font-semibold">{JALALI_MONTHS[view.jm - 1]} {toPersianDigits(view.jy)}</div>
              <Button type="button" variant="ghost" size="icon-sm" aria-label="ماه بعد" onClick={() => step(1)}><ChevronLeft /></Button>
            </div>
            <div className="grid grid-cols-7 gap-1 text-center text-xs text-muted-foreground">
              {JALALI_WEEKDAYS.map((d) => <div key={d} className="py-1">{d}</div>)}
            </div>
            <div className="grid grid-cols-7 gap-1 text-center text-sm" role="grid">
              {Array.from({ length: grid.firstDow }).map((_, i) => <div key={`e${i}`} />)}
              {Array.from({ length: grid.len }).map((_, i) => {
                const d = i + 1;
                const iso = jalaliToIso(view.jy, view.jm, d);
                const selected = value === iso;
                const isToday = today.jy === view.jy && today.jm === view.jm && today.jd === d;
                const disabled = !!outOfRange(iso);
                return (
                  <button
                    key={d}
                    type="button"
                    disabled={disabled}
                    onClick={() => { onChange(iso); setText(null); setOpen(false); }}
                    className={cn(
                      "rounded-md py-1.5 tabular transition-colors hover:bg-accent disabled:pointer-events-none disabled:opacity-30",
                      selected && "bg-primary text-primary-foreground hover:bg-primary",
                      !selected && isToday && "ring-1 ring-primary/50",
                    )}
                  >
                    {toPersianDigits(d)}
                  </button>
                );
              })}
            </div>
            <div className="mt-2 flex justify-between">
              <Button type="button" variant="link" size="sm" onClick={() => { onChange(todayIso()); setText(null); setOpen(false); }}>امروز</Button>
            </div>
          </PopoverContent>
        </Popover>
      </div>
    </div>
  );
}
