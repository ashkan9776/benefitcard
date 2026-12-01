"use client";

import { Area, AreaChart, Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatCompactMoney, formatMoney, formatNumber, formatPeriod, formatShortPeriod } from "@/lib/utils/format";
import type { PeriodPoint } from "@/types/api";

/**
 * Monthly series on Jalali periods. RTL: the X axis is reversed so time flows right→left,
 * and the value axis sits on the right (start) edge.
 */
export function PeriodChart({
  data, metric, kind = "bar", color = "var(--chart-1)", height = 240, ariaLabel,
}: { data: PeriodPoint[]; metric: "count" | "volume"; kind?: "bar" | "area"; color?: string; height?: number; ariaLabel: string }) {
  const fmtAxis = (v: number) => (metric === "volume" ? formatCompactMoney(v) : formatNumber(v));
  const tooltip = (
    <Tooltip
      cursor={{ fill: "rgb(148 163 184 / 0.12)" }}
      contentStyle={{ direction: "rtl", fontFamily: "var(--font-sans)", borderRadius: 10, border: "1px solid var(--border)", fontSize: 12 }}
      labelFormatter={(l) => formatPeriod(String(l))}
      formatter={(v) => [metric === "volume" ? formatMoney(Number(v)) : formatNumber(Number(v)), metric === "volume" ? "مبلغ" : "تعداد"]}
    />
  );
  const axes = (
    <>
      <CartesianGrid vertical={false} stroke="var(--border)" strokeDasharray="3 3" />
      <XAxis dataKey="period" reversed tickFormatter={formatShortPeriod} tick={{ fontSize: 11, fill: "var(--muted-foreground)" }} axisLine={false} tickLine={false} interval="preserveStartEnd" />
      <YAxis orientation="right" width={metric === "volume" ? 72 : 40} tickFormatter={fmtAxis} tick={{ fontSize: 11, fill: "var(--muted-foreground)" }} axisLine={false} tickLine={false} allowDecimals={false} />
    </>
  );
  return (
    <div role="img" aria-label={ariaLabel} style={{ height }} dir="ltr">
      <ResponsiveContainer width="100%" height="100%">
        {kind === "bar" ? (
          <BarChart data={data} margin={{ top: 8, right: 4, left: 4, bottom: 0 }}>
            {axes}
            {tooltip}
            <Bar dataKey={metric} fill={color} radius={[6, 6, 0, 0]} maxBarSize={28} />
          </BarChart>
        ) : (
          <AreaChart data={data} margin={{ top: 8, right: 4, left: 4, bottom: 0 }}>
            <defs>
              <linearGradient id={`g-${metric}`} x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor={color} stopOpacity={0.22} />
                <stop offset="100%" stopColor={color} stopOpacity={0} />
              </linearGradient>
            </defs>
            {axes}
            {tooltip}
            <Area type="monotone" dataKey={metric} stroke={color} strokeWidth={2} fill={`url(#g-${metric})`} />
          </AreaChart>
        )}
      </ResponsiveContainer>
    </div>
  );
}
