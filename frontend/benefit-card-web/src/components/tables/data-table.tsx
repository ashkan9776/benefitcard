"use client";

import {
  columnVisibilityFeature, tableFeatures, useTable,
  type CellData, type ColumnDef, type ColumnVisibilityState, type RowData, type TableFeatures,
} from "@tanstack/react-table";
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronLeft, ChevronRight, Columns3, Search } from "lucide-react";
import { useEffect, useMemo, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
  DropdownMenu, DropdownMenuCheckboxItem, DropdownMenuContent, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { EmptyState, ErrorState } from "@/components/common/states";
import { SimpleSelect } from "@/components/forms/simple-select";
import { useDebounced } from "@/hooks/use-debounced";
import { cn } from "@/lib/utils";
import { formatNumber } from "@/lib/utils/format";

declare module "@tanstack/react-table" {
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  interface ColumnMeta<in out TFeatures extends TableFeatures, in out TData extends RowData, TValue extends CellData = CellData> {
    /** Server-side sort key (whitelisted by the API). */
    sortKey?: string;
    className?: string;
    /** Label used in the column-visibility menu when header is not a string. */
    label?: string;
  }
}

export const tableFeats = tableFeatures({ columnVisibilityFeature });
export type TableFeats = typeof tableFeats;
export type Column<T extends RowData> = ColumnDef<TableFeats, T>;

const EMPTY: never[] = [];
const PAGE_SIZES = ["10", "20", "50", "100"] as const;

export interface DataTableProps<T extends RowData> {
  columns: Column<T>[];
  data: T[] | undefined;
  getRowId: (row: T) => string;
  total?: number;
  page?: number;
  pageSize?: number;
  onPageChange?: (page: number) => void;
  onPageSizeChange?: (size: number) => void;
  sort?: string;
  order?: "asc" | "desc";
  onSortChange?: (sort: string, order: "asc" | "desc") => void;
  isLoading?: boolean;
  isFetching?: boolean;
  error?: unknown;
  onRetry?: () => void;
  search?: { value: string; onChange: (v: string) => void; placeholder?: string };
  toolbar?: ReactNode;
  selectable?: boolean;
  selection?: string[];
  onSelectionChange?: (ids: string[]) => void;
  bulkActions?: (ids: string[]) => ReactNode;
  emptyTitle?: string;
  emptyDescription?: string;
  /** Mobile (<md) row renderer; when omitted the table scrolls horizontally. */
  mobileRow?: (row: T) => ReactNode;
  onRowClick?: (row: T) => void;
  /** Persist column visibility in localStorage under this key. */
  storageKey?: string;
  className?: string;
}

export function DataTable<T extends RowData>(props: DataTableProps<T>) {
  const {
    columns, data, getRowId, total = 0, page = 1, pageSize = 20, onPageChange, onPageSizeChange, sort, order, onSortChange,
    isLoading, isFetching, error, onRetry, search, toolbar, selectable, selection = [], onSelectionChange, bulkActions,
    emptyTitle = "موردی یافت نشد", emptyDescription, mobileRow, onRowClick, storageKey, className,
  } = props;

  const [visibility, setVisibility] = useState<ColumnVisibilityState>(() => {
    if (!storageKey || typeof window === "undefined") return {};
    try { return JSON.parse(localStorage.getItem(`cols:${storageKey}`) ?? "{}"); } catch { return {}; }
  });
  useEffect(() => {
    if (storageKey) localStorage.setItem(`cols:${storageKey}`, JSON.stringify(visibility));
  }, [storageKey, visibility]);

  const rows = data ?? (EMPTY as T[]);
  const table = useTable({
    features: tableFeats,
    columns,
    data: rows,
    getRowId: (r: T) => getRowId(r),
    state: { columnVisibility: visibility },
    onColumnVisibilityChange: setVisibility,
  });

  const pageIds = useMemo(() => rows.map(getRowId), [rows, getRowId]);
  const allSelected = pageIds.length > 0 && pageIds.every((id) => selection.includes(id));
  const someSelected = pageIds.some((id) => selection.includes(id));
  const toggleAll = () =>
    onSelectionChange?.(allSelected ? selection.filter((id) => !pageIds.includes(id)) : Array.from(new Set([...selection, ...pageIds])));
  const toggleOne = (id: string) => onSelectionChange?.(selection.includes(id) ? selection.filter((x) => x !== id) : [...selection, id]);

  const totalPages = Math.max(1, Math.ceil(total / pageSize));
  const visibleColumns = table.getAllLeafColumns().filter((c) => c.getIsVisible());
  const colCount = visibleColumns.length + (selectable ? 1 : 0);

  return (
    <div className={cn("rounded-xl border bg-card shadow-card", className)}>
      {(search || toolbar) && (
        <div className="no-print flex flex-col gap-3 border-b p-3 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex flex-1 flex-wrap items-center gap-2">
            {search && <SearchBox {...search} />}
            {toolbar}
          </div>
          <ColumnMenu table={table} />
        </div>
      )}

      {selectable && selection.length > 0 && (
        <div className="no-print flex flex-wrap items-center gap-2 border-b bg-accent/60 px-4 py-2 text-sm">
          <span className="font-medium text-accent-foreground">{formatNumber(selection.length)} مورد انتخاب شده</span>
          <Button variant="ghost" size="xs" onClick={() => onSelectionChange?.([])}>لغو انتخاب</Button>
          <div className="ms-auto flex flex-wrap gap-2">{bulkActions?.(selection)}</div>
        </div>
      )}

      {error ? (
        <ErrorState error={error} onRetry={onRetry} />
      ) : (
        <>
          {/* Desktop / tablet */}
          <div className={cn("relative overflow-x-auto", mobileRow && "hidden md:block")}>
            {isFetching && !isLoading && <div className="absolute inset-x-0 top-0 h-0.5 animate-pulse bg-primary/60" aria-hidden />}
            <Table>
              <TableHeader>
                {table.getHeaderGroups().map((group) => (
                  <TableRow key={group.id} className="bg-muted/40 hover:bg-muted/40">
                    {selectable && (
                      <TableHead className="w-10">
                        <Checkbox aria-label="انتخاب همه" checked={allSelected ? true : someSelected ? "indeterminate" : false} onCheckedChange={toggleAll} />
                      </TableHead>
                    )}
                    {group.headers.map((header) => {
                      const meta = header.column.columnDef.meta;
                      const sortKey = meta?.sortKey;
                      const active = sortKey && sort === sortKey;
                      return (
                        <TableHead key={header.id} className={cn("text-xs font-semibold text-muted-foreground", meta?.className)}
                          aria-sort={active ? (order === "asc" ? "ascending" : "descending") : undefined}>
                          {header.isPlaceholder ? null : sortKey && onSortChange ? (
                            <button type="button" className="inline-flex items-center gap-1 hover:text-foreground"
                              onClick={() => onSortChange(sortKey, active && order === "desc" ? "asc" : "desc")}>
                              <table.FlexRender header={header} />
                              {active ? (order === "asc" ? <ArrowUp className="size-3.5" /> : <ArrowDown className="size-3.5" />) : <ArrowUpDown className="size-3.5 opacity-40" />}
                            </button>
                          ) : (
                            <table.FlexRender header={header} />
                          )}
                        </TableHead>
                      );
                    })}
                  </TableRow>
                ))}
              </TableHeader>
              <TableBody>
                {isLoading ? (
                  Array.from({ length: Math.min(pageSize, 8) }).map((_, i) => (
                    <TableRow key={`s${i}`} data-testid="skeleton-row">
                      {Array.from({ length: colCount }).map((__, j) => <TableCell key={j}><Skeleton className="h-4 w-full max-w-32" /></TableCell>)}
                    </TableRow>
                  ))
                ) : rows.length === 0 ? (
                  <TableRow className="hover:bg-transparent">
                    <TableCell colSpan={colCount}><EmptyState title={emptyTitle} description={emptyDescription} /></TableCell>
                  </TableRow>
                ) : (
                  table.getRowModel().rows.map((row) => (
                    <TableRow key={row.id} data-state={selection.includes(row.id) ? "selected" : undefined}
                      className={cn(onRowClick && "cursor-pointer")} onClick={onRowClick ? () => onRowClick(row.original) : undefined}>
                      {selectable && (
                        <TableCell onClick={(e) => e.stopPropagation()}>
                          <Checkbox aria-label="انتخاب ردیف" checked={selection.includes(row.id)} onCheckedChange={() => toggleOne(row.id)} />
                        </TableCell>
                      )}
                      {row.getVisibleCells().map((cell) => (
                        <TableCell key={cell.id} className={cn("text-sm", cell.column.columnDef.meta?.className)}>
                          <table.FlexRender cell={cell} />
                        </TableCell>
                      ))}
                    </TableRow>
                  ))
                )}
              </TableBody>
            </Table>
          </div>

          {/* Mobile */}
          {mobileRow && (
            <div className="divide-y md:hidden">
              {isLoading ? (
                Array.from({ length: 4 }).map((_, i) => <div key={i} className="p-4" data-testid="skeleton-row"><Skeleton className="h-14 w-full" /></div>)
              ) : rows.length === 0 ? (
                <EmptyState title={emptyTitle} description={emptyDescription} />
              ) : (
                rows.map((r) => {
                  const id = getRowId(r);
                  return (
                    <div key={id} className={cn("flex gap-3 p-4", onRowClick && "cursor-pointer active:bg-muted/50")} onClick={onRowClick ? () => onRowClick(r) : undefined}>
                      {selectable && (
                        <div onClick={(e) => e.stopPropagation()} className="pt-1">
                          <Checkbox aria-label="انتخاب ردیف" checked={selection.includes(id)} onCheckedChange={() => toggleOne(id)} />
                        </div>
                      )}
                      <div className="min-w-0 flex-1">{mobileRow(r)}</div>
                    </div>
                  );
                })
              )}
            </div>
          )}
        </>
      )}

      {onPageChange && !error && (
        <div className="no-print flex flex-col gap-3 border-t px-4 py-3 text-sm sm:flex-row sm:items-center sm:justify-between">
          <div className="text-muted-foreground">
            {total > 0
              ? `نمایش ${formatNumber((page - 1) * pageSize + 1)} تا ${formatNumber(Math.min(page * pageSize, total))} از ${formatNumber(total)}`
              : "بدون نتیجه"}
          </div>
          <div className="flex items-center gap-2">
            {onPageSizeChange && (
              <SimpleSelect className="h-8 min-w-20" value={String(pageSize) as (typeof PAGE_SIZES)[number]}
                onChange={(v) => v && onPageSizeChange(Number(v))}
                options={PAGE_SIZES.map((s) => ({ value: s, label: `${formatNumber(Number(s))} ردیف` }))} />
            )}
            {/* RTL: "previous" points right */}
            <Button variant="outline" size="icon-sm" aria-label="صفحه قبل" disabled={page <= 1} onClick={() => onPageChange(page - 1)}><ChevronRight /></Button>
            <span className="tabular min-w-16 text-center">{formatNumber(page)} / {formatNumber(totalPages)}</span>
            <Button variant="outline" size="icon-sm" aria-label="صفحه بعد" disabled={page >= totalPages} onClick={() => onPageChange(page + 1)}><ChevronLeft /></Button>
          </div>
        </div>
      )}
    </div>
  );
}

function SearchBox({ value, onChange, placeholder = "جستجو…" }: { value: string; onChange: (v: string) => void; placeholder?: string }) {
  const [local, setLocal] = useState(value);
  const debounced = useDebounced(local, 300);
  useEffect(() => {
    if (debounced !== value) onChange(debounced);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debounced]);
  return (
    <div className="relative w-full sm:w-72">
      <Search className="pointer-events-none absolute start-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
      <Input type="search" aria-label={placeholder} placeholder={placeholder} value={local} onChange={(e) => setLocal(e.target.value)} className="h-9 ps-8" />
    </div>
  );
}

function ColumnMenu<T extends RowData>({ table }: { table: { getAllLeafColumns: () => { id: string; getCanHide: () => boolean; getIsVisible: () => boolean; toggleVisibility: (v?: boolean) => void; columnDef: Column<T> }[] } }) {
  const hideable = table.getAllLeafColumns().filter((c) => c.getCanHide() && c.id !== "actions");
  if (hideable.length < 3) return null;
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" size="sm" className="shrink-0"><Columns3 /> ستون‌ها</Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-48">
        <DropdownMenuLabel>نمایش ستون‌ها</DropdownMenuLabel>
        <DropdownMenuSeparator />
        {hideable.map((c) => (
          <DropdownMenuCheckboxItem key={c.id} checked={c.getIsVisible()} onCheckedChange={(v) => c.toggleVisibility(!!v)} onSelect={(e) => e.preventDefault()}>
            {c.columnDef.meta?.label ?? (typeof c.columnDef.header === "string" ? c.columnDef.header : c.id)}
          </DropdownMenuCheckboxItem>
        ))}
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
