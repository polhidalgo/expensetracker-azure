import { addDays, format, parseISO } from "date-fns";
import { api } from "../lib/api";
import { useApi } from "../lib/useApi";
import { money } from "../lib/categories";
import PageState, { EmptyState } from "../components/PageState";
import Icon from "../components/Icon";
import { Card, LargeTitle, ProgressBar, SectionTitle } from "../components/ui";

export default function HistoryPage() {
  const { data, error, reload } = useApi(api.history);
  if (!data) return <PageState error={error} onRetry={reload} />;

  const { weeks, weeklyBudget, amortizedWeekly } = data;
  const chart = weeks.slice(0, 8).reverse().map((week) => ({
    key: week.weekStart,
    name: format(parseISO(week.weekStart), "d MMM"),
    total: week.total + amortizedWeekly,
  }));
  const average = chart.length ? chart.reduce((s, w) => s + w.total, 0) / chart.length : 0;
  const scaleMax = Math.max(weeklyBudget, ...chart.map((c) => c.total)) * 1.05 || 1;

  return (
    <div className="flex animate-fade-up flex-col gap-[22px]">
      <LargeTitle eyebrow="Previous weeks" title="History" />

      {chart.length > 0 && (
        <Card className="flex flex-col gap-3.5 px-4 pb-3.5 pt-[18px]">
          <div className="flex items-end justify-between">
            <div>
              <p className="text-[13px] font-medium text-label2">Weekly average</p>
              <p className="text-[28px] font-bold tracking-[-0.02em]">
                {money(average, 0)}
                <span className="text-[15px] font-medium text-label2"> /wk</span>
              </p>
            </div>
            <p className="text-[13px] text-label2">Last {chart.length} week{chart.length !== 1 ? "s" : ""}</p>
          </div>

          <div className="relative flex h-[150px] items-end gap-2.5 border-b-[0.5px] border-sep px-0.5" role="img" aria-label="Weekly spending compared with the budget">
            {weeklyBudget > 0 && (
              <>
                <div className="absolute inset-x-0 border-t-[1.5px] border-dashed border-[#FF9500]" style={{ bottom: `${(weeklyBudget / scaleMax) * 100}%` }} />
                <span className="absolute right-0 text-[11px] font-semibold text-warn" style={{ bottom: `calc(${(weeklyBudget / scaleMax) * 100}% + 3px)` }}>
                  Budget {money(weeklyBudget, 0)}
                </span>
              </>
            )}
            {chart.map((w) => (
              <div
                key={w.key}
                title={`${w.name}: ${money(w.total)}`}
                className="relative flex-1 rounded-t-md rounded-b-sm transition-[height] duration-700"
                style={{ height: `${(w.total / scaleMax) * 100}%`, background: w.total > weeklyBudget ? "#FF3B30" : "#007AFF" }}
              />
            ))}
          </div>
          <div className="-mt-2 flex gap-2.5 px-0.5">
            {chart.map((w) => (
              <span key={w.key} className="flex-1 truncate text-center text-[10px] text-label2">{w.name}</span>
            ))}
          </div>
        </Card>
      )}

      {weeks.length === 0 ? (
        <Card>
          <EmptyState icon={<Icon name="calendar" size={30} />} title="No History Yet" text="Past weeks will appear here." />
        </Card>
      ) : (
        <section className="flex flex-col gap-2">
          <SectionTitle>Weeks</SectionTitle>
          <ul className="overflow-hidden rounded-[22px] bg-card">
            {weeks.map((week) => {
              const effectiveTotal = week.total + amortizedWeekly;
              const over = effectiveTotal > weeklyBudget;
              const pct = weeklyBudget > 0 ? (effectiveTotal / weeklyBudget) * 100 : 0;
              const weekStart = parseISO(week.weekStart);
              const end = addDays(weekStart, 6);
              const range =
                weekStart.getMonth() === end.getMonth()
                  ? `${format(weekStart, "d")} – ${format(end, "d MMM yyyy")}`
                  : `${format(weekStart, "d MMM")} – ${format(end, "d MMM yyyy")}`;

              return (
                <li key={week.weekStart} className="ios-row pl-4">
                  <div className="ios-row-body flex flex-col gap-2 py-3 pr-4">
                    <div className="flex items-center gap-2.5">
                      <div className="min-w-0 flex-1">
                        <p className="text-[13px] text-label2">{range}</p>
                        <p className={`text-xl font-bold tracking-[-0.01em] tabular-nums ${over ? "text-bad" : ""}`}>{money(effectiveTotal)}</p>
                        {amortizedWeekly > 0 && (
                          <p className="text-xs text-label2">{money(week.total)} variable + {money(amortizedWeekly)} fixed</p>
                        )}
                      </div>
                      <span className={`rounded-[10px] px-2.5 py-1 text-xs font-semibold ${over ? "bg-bad-soft text-bad" : "bg-good-soft text-good"}`}>
                        {over ? "Over" : "On budget"}
                      </span>
                    </div>
                    <ProgressBar pct={pct} color={over ? "#FF3B30" : pct > 80 ? "#FF9500" : "#34C759"} />
                    <p className="text-xs text-label2">
                      {week.count} expense{week.count !== 1 ? "s" : ""} ·{" "}
                      {over ? `${money(effectiveTotal - weeklyBudget)} over` : `${money(weeklyBudget - effectiveTotal)} left`} of {money(weeklyBudget)}
                    </p>
                  </div>
                </li>
              );
            })}
          </ul>
        </section>
      )}
    </div>
  );
}
