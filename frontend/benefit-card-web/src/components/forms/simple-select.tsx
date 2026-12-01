"use client";

import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { cn } from "@/lib/utils";

const ALL = "__all__";

/** Select over a small static option list. `allLabel` adds a "no filter" option mapped to null. */
export function SimpleSelect<T extends string>({
  id, value, onChange, options, placeholder, allLabel, className, invalid, disabled,
}: {
  id?: string;
  value: T | null | undefined;
  onChange: (v: T | null) => void;
  options: { value: T; label: string }[];
  placeholder?: string;
  allLabel?: string;
  className?: string;
  invalid?: boolean;
  disabled?: boolean;
}) {
  return (
    <Select value={value ?? (allLabel ? ALL : "")} onValueChange={(v) => onChange(v === ALL ? null : (v as T))} disabled={disabled}>
      <SelectTrigger id={id} className={cn("h-9 w-full min-w-36", className)} aria-invalid={invalid || undefined}>
        <SelectValue placeholder={placeholder} />
      </SelectTrigger>
      <SelectContent>
        {allLabel && <SelectItem value={ALL}>{allLabel}</SelectItem>}
        {options.map((o) => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}
      </SelectContent>
    </Select>
  );
}
