import { useState } from "react";
import { api } from "../lib/api";
import { useApi } from "../lib/useApi";
import { getCategoryMeta, money } from "../lib/categories";
import PageState, { EmptyState } from "../components/PageState";
import Icon, { IconTile } from "../components/Icon";
import { Card, Group, LargeTitle, ProgressBar, Row, Segmented, SectionTitle } from "../components/ui";

type Range = "3" | "6" | "12";
const RANGES: { value: Range; label: string }[] = [
  { value: "3", label: "3 Months" },
  { value: "6", label: "6 Months" },
  { value: "12", label: "1 Year" },
];

export default function StatsPage() {
  const [range, setRange] = useState<Range>("6");
  return (
    <div className="flex animate-fade-up flex-col gap-[22px]">
      <LargeTitle eyebrow={`Last ${range === "12" ? "12" : range} months`} title="Statistics" />
      <Segmented label="Range" options={RANGES} value={range} onChange={setRange} />
      {/* Remount per range so each one loads its own data */}
      <StatsBody key={range} months={Number(range)} />
    </div>
  );
}

function StatsBody({ months }: { months: number }) {
  const { data: summaries, error, reload } = useApi(() => api.stats(months));
  if (!summaries) return <PageState error={error} onRetry={reload} />;

  if (summaries.length === 0) {
    return (
      <Card>
        <EmptyState icon={<Icon name="chart" size={30} />} title="No Statistics Yet" text="Add expenses to see your statistics." />
      </Card>
    );
  }

  const latest = summaries[summaries.length - 1];
  const prev = summaries.length >= 2 ? summaries[summaries.length - 2] : null;
  const budgetPct = latest.monthlyBudget > 0 ? Math.min((latest.totalSpent / latest.monthlyBudget) * 100, 999) : 0;
  const trendPct = prev && prev.totalSpent > 0 ? ((latest.totalSpent - prev.totalSpent) / prev.totalSpent) * 100 : null;
  const monthName = latest.month.split(" ")[0];

  const scaleMax = Math.max(...summaries.map((m) => Math.max(m.totalSpent, m.monthlyBudget)), 1) * 1.05;
  const hasChartData = summaries.some((m) => m.totalSpent > 0);

  const cats = latest.byCategory.filter((c) => c.total > 0).sort((a, b) => b.total - a.total);
  const catTotal = cats.reduce((s, c) => s + c.total, 0);

  return (
    <>
      {/* Month total */}
      <Card className="flex flex-col gap-3.5 px-4 py-[18px]">
        <div>
          <p className="text-[13px] font-medium text-label2">Total spending · {latest.month}</p>
          <p className="mt-0.5 text-[34px] font-bold tracking-[-0.02em] tabular-nums">{money(latest.totalSpent)}</p>
          <div className="mt-0.5 flex flex-wrap items-center gap-x-2.5 gap-y-1 text-[13px]">
            <span className="text-label2">{budgetPct.toFixed(0)}% of budget ({money(latest.monthlyBudget, 0)}/mo)</span>
            {trendPct !== null && (
              <span className={`flex items-center gap-0.5 font-semibold ${trendPct > 0 ? "text-bad" : "text-good"}`}>
                <Icon name={trendPct > 0 ? "arrowUp" : "arrowDown"} size={13} strokeWidth={2.6} />
                {Math.abs(trendPct).toFixed(0)}% vs last month
              </span>
            )}
          </div>
        </div>
        <ProgressBar pct={budgetPct} height={8} color={budgetPct > 100 ? "#FF3B30" : budgetPct > 80 ? "#FF9500" : "#007AFF"} />
      </Card>

      <div className="grid grid-cols-3 gap-2.5">
        <SmallTile label="Variable" value={money(latest.variableTotal, 0)} sub="this month" tone="text-tint" />
        <SmallTile label="Fixed" value={money(latest.fixedTotal, 0)} sub="recurring" tone="text-purple" />
        <SmallTile
          label={latest.savings >= 0 ? "Saved" : "Over"}
          value={money(Math.abs(latest.savings), 0)}
          sub={latest.savings >= 0 ? "under budget" : "over budget"}
          tone={latest.savings >= 0 ? "text-good" : "text-bad"}
          valueClass={latest.savings >= 0 ? "text-good" : "text-bad"}
        />
      </div>

      {/* Monthly chart: stacked fixed + variable against the budget */}
      <section className="flex flex-col gap-2">
        <SectionTitle>Spending vs Budget</SectionTitle>
        <Card className="flex flex-col gap-2.5 p-4">
          {hasChartData ? (
            <>
              <div className="flex flex-wrap gap-3.5 text-xs text-label3">
                <Legend color="#007AFF" label="Variable" />
                <Legend color="#AF52DE" label="Fixed" />
                <Legend color="var(--ios-track)" label="Budget" />
              </div>
              <div className="flex h-[150px] items-end gap-2 border-b-[0.5px] border-sep" role="img" aria-label="Monthly spending compared with the budget">
                {summaries.map((m) => (
                  <div key={m.monthKey} className="flex h-full flex-1 items-end justify-center gap-[3px]" title={`${m.month}: ${money(m.totalSpent)} of ${money(m.monthlyBudget)}`}>
                    <div className="flex h-full max-w-6 flex-1 flex-col justify-end">
                      <div className="rounded-t bg-[#007AFF]" style={{ height: `${(m.variableTotal / scaleMax) * 100}%` }} />
                      <div className="rounded-b-sm bg-[#AF52DE]" style={{ height: `${(m.fixedTotal / scaleMax) * 100}%` }} />
                    </div>
                    <div className="max-w-6 flex-1 rounded-t rounded-b-sm bg-track" style={{ height: `${(m.monthlyBudget / scaleMax) * 100}%` }} />
                  </div>
                ))}
              </div>
              <div className="flex gap-2">
                {summaries.map((m) => (
                  <span key={m.monthKey} className="flex-1 truncate text-center text-[11px] text-label2">{m.month.split(" ")[0]}</span>
                ))}
              </div>
            </>
          ) : (
            <p className="py-10 text-center text-[13px] text-label2">Not enough data</p>
          )}
        </Card>
      </section>

      {/* By category */}
      {cats.length > 0 && (
        <section className="flex flex-col gap-2">
          <SectionTitle>By Category</SectionTitle>
          <p className="-mt-1 px-1 text-[13px] text-label2">{monthName}</p>
          <ul className="overflow-hidden rounded-[22px] bg-card">
            {cats.map((c) => {
              const meta = getCategoryMeta(c.category);
              const share = catTotal > 0 ? (c.total / catTotal) * 100 : 0;
              return (
                <li key={c.category} className="ios-row flex items-center gap-3 pl-4">
                  <IconTile name={meta.icon} color={meta.color} />
                  <div className="ios-row-body flex min-w-0 flex-1 flex-col gap-1.5 py-2.5 pr-4">
                    <div className="flex justify-between gap-2 text-[15px]">
                      <span className="truncate font-medium">{c.category}</span>
                      <span className="shrink-0 font-semibold tabular-nums">
                        {money(c.total, 0)} <span className="font-normal text-label2">· {share.toFixed(0)}%</span>
                      </span>
                    </div>
                    <ProgressBar pct={share} color={meta.color} />
                  </div>
                </li>
              );
            })}
          </ul>
        </section>
      )}

      {/* Monthly summary */}
      <Group header="Monthly summary">
        {[...summaries].reverse().map((m) => (
          <Row key={m.monthKey}>
            <span className="flex-1 text-[17px]">{m.month}</span>
            <div className="text-right">
              <p className="text-[15px] font-semibold tabular-nums">
                {money(m.totalSpent, 0)} <span className="font-normal text-label2">/ {money(m.monthlyBudget, 0)}</span>
              </p>
              <p className={`text-[13px] font-semibold tabular-nums ${m.savings >= 0 ? "text-good" : "text-bad"}`}>
                {m.savings >= 0 ? "+" : "−"}{money(Math.abs(m.savings), 0)}
              </p>
            </div>
          </Row>
        ))}
      </Group>
    </>
  );
}

function SmallTile({ label, value, sub, tone, valueClass = "" }: { label: string; value: string; sub: string; tone: string; valueClass?: string }) {
  return (
    <div className="flex min-w-0 flex-col gap-0.5 rounded-[18px] bg-card p-3">
      <p className={`text-xs font-semibold ${tone}`}>{label}</p>
      <p className={`truncate text-[19px] font-bold tabular-nums ${valueClass}`}>{value}</p>
      <p className="truncate text-[11px] text-label2">{sub}</p>
    </div>
  );
}

function Legend({ color, label }: { color: string; label: string }) {
  return (
    <span className="flex items-center gap-1.5">
      <span className="h-2.5 w-2.5 rounded-[3px]" style={{ background: color }} />
      {label}
    </span>
  );
}
