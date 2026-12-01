"use client";

import { useQuery } from "@tanstack/react-query";
import { Check, ChevronsUpDown, Loader2, X } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { useDebounced } from "@/hooks/use-debounced";
import { api } from "@/lib/api/client";
import { cn } from "@/lib/utils";
import type { LookupItem } from "@/types/api";

/** Async searchable select backed by an /admin/lookups/* endpoint. */
export function LookupSelect({
  id, endpoint, extraQuery, value, onChange, placeholder = "انتخاب کنید", selectedLabel, disabled, className, invalid,
}: {
  id?: string;
  endpoint: "/admin/lookups/companies" | "/admin/lookups/users";
  extraQuery?: Record<string, string | undefined>;
  value: string | null | undefined;
  onChange: (id: string | null, item?: LookupItem) => void;
  placeholder?: string;
  selectedLabel?: string | null;
  disabled?: boolean;
  className?: string;
  invalid?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState("");
  const [picked, setPicked] = useState<LookupItem | null>(null);
  const q = useDebounced(search, 300);
  const { data, isFetching, isError } = useQuery({
    queryKey: ["lookup", endpoint, q, extraQuery],
    queryFn: ({ signal }) => api.get<LookupItem[]>(endpoint, { search: q, ...extraQuery }, signal),
    enabled: open,
    staleTime: 60_000,
  });
  const known = value ? (picked?.id === value ? picked.label : selectedLabel ?? data?.find((d) => d.id === value)?.label) : null;
  // A value restored from the URL or a parent has no label yet: resolve it by id (one small request, cached).
  const resolved = useQuery({
    queryKey: ["lookup", endpoint, "id", value],
    queryFn: ({ signal }) => api.get<LookupItem[]>(endpoint, { id: value! }, signal),
    enabled: !!value && !known,
    staleTime: 5 * 60_000,
  });
  const label = value ? (known ?? resolved.data?.[0]?.label ?? (resolved.isFetching ? "…" : "انتخاب‌شده")) : null;

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button id={id} type="button" variant="outline" disabled={disabled} aria-invalid={invalid || undefined}
          className={cn("h-9 w-full justify-between font-normal", !label && "text-muted-foreground", className)}>
          <span className="truncate">{label ?? placeholder}</span>
          <span className="flex items-center gap-1">
            {value && (
              <span role="button" tabIndex={0} aria-label="حذف انتخاب" className="rounded p-0.5 hover:bg-muted"
                onClick={(e) => { e.stopPropagation(); onChange(null); setPicked(null); }}
                onKeyDown={(e) => { if (e.key === "Enter") { e.stopPropagation(); onChange(null); setPicked(null); } }}>
                <X className="size-3.5" />
              </span>
            )}
            <ChevronsUpDown className="size-4 opacity-50" />
          </span>
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-(--radix-popover-trigger-width) min-w-64 p-2" align="start">
        <Input autoFocus placeholder="جستجو…" value={search} onChange={(e) => setSearch(e.target.value)} className="mb-2 h-8" />
        <div className="max-h-64 overflow-y-auto" role="listbox">
          {isFetching && <div className="flex items-center gap-2 p-2 text-sm text-muted-foreground"><Loader2 className="size-4 animate-spin" /> در حال جستجو…</div>}
          {isError && <div className="p-2 text-sm text-danger">خطا در دریافت فهرست</div>}
          {!isFetching && data?.length === 0 && <div className="p-2 text-sm text-muted-foreground">موردی یافت نشد</div>}
          {data?.map((item) => (
            <button key={item.id} type="button" role="option" aria-selected={item.id === value}
              onClick={() => { setPicked(item); onChange(item.id, item); setOpen(false); }}
              className="flex w-full items-center justify-between gap-2 rounded-md px-2 py-1.5 text-start text-sm hover:bg-accent">
              <span className="min-w-0">
                <span className="block truncate">{item.label}</span>
                {item.hint && <span dir="ltr" className="ltr-num block text-end text-xs text-muted-foreground">{item.hint}</span>}
              </span>
              {item.id === value && <Check className="size-4 text-primary" />}
            </button>
          ))}
        </div>
      </PopoverContent>
    </Popover>
  );
}
