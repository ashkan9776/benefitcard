"use client";

import { Cell, Pie, PieChart, ResponsiveContainer, Tooltip } from "recharts";
import { cardStatusLabel } from "@/lib/utils/labels";
import { formatNumber } from "@/lib/utils/format";
import type { StatusCount } from "@/types/api";

const COLORS: Record<string, string> = { Created: "#60a5fa", Active: "#10b981", Suspended: "#f59e0b", Expired: "#94a3b8", Cancelled: "#ef4444" };

export function StatusDonut({ data }: { data: StatusCount[] }) {
  const items = data.filter((d) => d.count > 0);
  const total = items.reduce((s, d) => s + d.count, 0);
  return (
    <div className="flex flex-col items-center gap-4 sm:flex-row">
      <div className="relative size-40 shrink-0" role="img" aria-label="توزیع وضعیت کارت‌ها">
        <ResponsiveContainer>
          <PieChart>
            <Pie data={items} dataKey="count" nameKey="status" innerRadius={48} outerRadius={72} paddingAngle={2} stroke="none">
              {items.map((d) => <Cell key={d.status} fill={COLORS[d.status]} />)}
            </Pie>
            <Tooltip formatter={(v, n) => [formatNumber(Number(v)), cardStatusLabel[n as keyof typeof cardStatusLabel]]}
              contentStyle={{ direction: "rtl", fontFamily: "var(--font-sans)", borderRadius: 10, fontSize: 12 }} />
          </PieChart>
        </ResponsiveContainer>
        <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center">
          <span className="text-xl font-bold tabular">{formatNumber(total)}</span>
          <span className="text-[11px] text-muted-foreground">کارت</span>
        </div>
      </div>
      <ul className="w-full space-y-2 text-sm">
        {data.map((d) => (
          <li key={d.status} className="flex items-center gap-2">
            <span className="size-2.5 rounded-full" style={{ background: COLORS[d.status] }} />
            <span className="flex-1">{cardStatusLabel[d.status]}</span>
            <span className="tabular font-medium">{formatNumber(d.count)}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}
