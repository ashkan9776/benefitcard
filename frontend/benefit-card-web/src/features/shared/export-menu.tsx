"use client";

import { Download, FileSpreadsheet, FileText, Loader2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { errorMessage } from "@/lib/api/errors";

export function ExportMenu({ onExport, label = "خروجی" }: { onExport: (format: "xlsx" | "pdf") => Promise<unknown>; label?: string }) {
  const [busy, setBusy] = useState(false);
  async function run(f: "xlsx" | "pdf") {
    setBusy(true);
    try {
      await onExport(f);
      toast.success("فایل آماده شد.");
    } catch (e) {
      toast.error(errorMessage(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" size="sm" disabled={busy}>{busy ? <Loader2 className="animate-spin" /> : <Download />} {label}</Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={() => run("xlsx")}><FileSpreadsheet /> اکسل (xlsx)</DropdownMenuItem>
        <DropdownMenuItem onSelect={() => run("pdf")}><FileText /> PDF</DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
