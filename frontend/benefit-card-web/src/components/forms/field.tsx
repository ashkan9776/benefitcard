import type { ReactNode } from "react";
import { Label } from "@/components/ui/label";
import { cn } from "@/lib/utils";

/** Label + control + error/description, wired for accessibility (aria-describedby/invalid are set by callers via id). */
export function FormField({
  id, label, error, description, required, children, className,
}: { id: string; label: string; error?: string; description?: string; required?: boolean; children: ReactNode; className?: string }) {
  return (
    <div className={cn("space-y-1.5", className)}>
      <Label htmlFor={id} className="text-sm">
        {label}
        {required && <span className="text-danger" aria-hidden> *</span>}
      </Label>
      {children}
      {error ? (
        <p id={`${id}-error`} role="alert" className="text-xs text-danger">{error}</p>
      ) : description ? (
        <p id={`${id}-desc`} className="text-xs text-muted-foreground">{description}</p>
      ) : null}
    </div>
  );
}
