import { useState } from "react";
import { Link } from "react-router";
import { addDays, differenceInCalendarDays, format, isSameDay, parseISO } from "date-fns";
import { api } from "../lib/api";
import { useApi } from "../lib/useApi";
import { ENTRY_LABEL, getCategoryMeta, money } from "../lib/categories";
import PageState, { EmptyState } from "../components/PageState";
import SwipeRow from "../components/SwipeRow";
import Icon, { IconTile } from "../components/Icon";
import { Card, LargeTitle, Ring, SectionTitle, Tile } from "../components/ui";

export default function DashboardPage() {
  const { data, error, reload } = useApi(api.dashboard);
  const [deleting, setDeleting] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);

  if (!data) return <PageState error={error} onRetry={reload} />;

  async function remove(id: string) {
    setDeleting(id);
    try {
      await api.deleteExpense(id);
      await reload();
    } finally {
      setDeleting(null);
    }
  }

  const { weeklyBudget, amortizedWeekly, expenses } = data;
  const total = expenses.reduce((sum, e) => sum + e.price, 0);
  const effectiveTotal = total + amortizedWeekly;
  const rawPct = weeklyBudget > 0 ? (effectiveTotal / weeklyBudget) * 100 : 0;
  const percentage = Math.min(rawPct, 100);
  const overBudget = effectiveTotal > weeklyBudget;
  const remaining = weeklyBudget - effectiveTotal;

  const weekStartDate = parseISO(data.weekStart);
  const today = parseISO(data.today);
  const weekLabel = `Week of ${format(weekStartDate, "d")} – ${format(addDays(weekStartDate, 6), "d MMM")}`;
  const daysElapsed = Math.max(1, differenceInCalendarDays(today, weekStartDate) + 1);
  const dailyAvg = total / daysElapsed;

  const catTotals: Record<string, number> = {};
  for (const exp of expenses) catTotals[exp.category] = (catTotals[exp.category] || 0) + exp.price;
  const byCategory = Object.entries(catTotals)
    .map(([name, value]) => ({ name, value, color: getCategoryMeta(name).color }))
    .sort((a, b) => b.value - a.value);

  const ringColor = overBudget ? "#FF3B30" : rawPct > 80 ? "#FF9500" : "#007AFF";

  const dayLabel = (d: string) => {
    const date = parseISO(d);
    return isSameDay(date, today) ? "Today" : format(date, "EEE d MMM");
  };

  return (
    <div className="flex animate-fade-up flex-col gap-[22px]">
      <LargeTitle eyebrow={weekLabel} title="Summary" />

      {/* Budget hero */}
      <Card className="flex items-center gap-5 p-5">
        <Ring pct={percentage} color={ringColor} label={`${Math.round(rawPct)}%`} sub="used" />
        <div className="flex min-w-0 flex-col gap-2.5">
          <div>
            <p className="text-[13px] font-medium text-label2">Spent</p>
            <p className={`text-[30px] font-bold leading-[34px] tracking-[-0.02em] ${overBudget ? "text-bad" : ""}`}>
              {money(effectiveTotal)}
            </p>
            {amortizedWeekly > 0 && (
              <p className="mt-0.5 text-xs text-label2">
                {money(total)} variable + {money(amortizedWeekly)} fixed
              </p>
            )}
          </div>
          <div className="flex flex-wrap gap-x-[18px] gap-y-1">
            <div>
              <p className="text-xs text-label2">Budget</p>
              <p className="text-base font-semibold">{money(weeklyBudget)}</p>
            </div>
            <div>
              <p className="text-xs text-label2">{overBudget ? "Over by" : "Remaining"}</p>
              <p className={`text-base font-semibold ${overBudget ? "text-bad" : "text-good"}`}>{money(Math.abs(remaining))}</p>
            </div>
          </div>
        </div>
      </Card>

      {/* Stats */}
      <div className="grid grid-cols-2 gap-3">
        <Tile label="Variable" value={money(total, 0)} sub={`of ${money(weeklyBudget, 0)}`} />
        <Tile label="Daily avg" value={money(dailyAvg, 0)} sub={`${daysElapsed} day${daysElapsed !== 1 ? "s" : ""}`} tone="text-warn" />
        {amortizedWeekly > 0 && <Tile label="Fixed / wk" value={money(amortizedWeekly, 0)} sub="amortized" tone="text-purple" />}
        <Tile label="Expenses" value={String(expenses.length)} sub="this week" tone="text-good" />
      </div>

      {/* By category */}
      {byCategory.length > 0 && (
        <section className="flex flex-col gap-2">
          <SectionTitle>By Category</SectionTitle>
          <Card className="flex flex-col gap-3.5 px-4 py-[18px]">
            <div className="flex h-2.5 gap-0.5 overflow-hidden rounded-full" role="img" aria-label="Spending split by category">
              {byCategory.map((c) => (
                <div key={c.name} style={{ width: `${(c.value / total) * 100}%`, background: c.color }} />
              ))}
            </div>
            <div className="grid grid-cols-1 gap-x-4 gap-y-2 text-[13px] min-[360px]:grid-cols-2">
              {byCategory.map((c) => (
                <div key={c.name} className="flex min-w-0 items-center gap-2">
                  <span className="h-2 w-2 shrink-0 rounded-full" style={{ background: c.color }} />
                  <span className="flex-1 truncate">{c.name}</span>
                  <span className="text-label2">{money(c.value, 0)}</span>
                </div>
              ))}
            </div>
          </Card>
        </section>
      )}

      {/* Expenses */}
      <section className="flex flex-col gap-2">
        <SectionTitle
          action={
            expenses.length > 0 ? (
              <button type="button" onClick={() => setEditing((v) => !v)} className="text-[17px] text-tint">
                {editing ? "Done" : "Edit"}
              </button>
            ) : (
              <Link to="/history" className="text-[15px] text-tint">History</Link>
            )
          }
        >
          This Week
        </SectionTitle>

        {expenses.length === 0 ? (
          <Card>
            <EmptyState icon={<Icon name="tag" size={30} />} title="No Expenses This Week" text="Start by logging your first expense.">
              <Link to="/add" className="pressable flex h-11 items-center rounded-full bg-tint px-6 text-[17px] font-semibold text-white">
                Add Expense
              </Link>
            </EmptyState>
          </Card>
        ) : (
          <>
            <ul className="overflow-hidden rounded-[22px] bg-card">
              {expenses.map((exp) => {
                const cat = getCategoryMeta(exp.category);
                return (
                  <SwipeRow
                    key={exp.id}
                    label={`${exp.category} ${money(exp.price)}`}
                    onDelete={() => remove(exp.id)}
                    disabled={deleting !== null}
                    editing={editing}
                  >
                    <div className="flex items-center gap-3 pl-4" style={{ opacity: deleting === exp.id ? 0.4 : 1 }}>
                      <IconTile name={cat.icon} color={cat.color} size={36} />
                      <div className="ios-row-body flex min-h-16 min-w-0 flex-1 items-center gap-2.5 py-2.5 pr-4">
                        <div className="min-w-0 flex-1">
                          <p className="truncate text-base font-medium">{exp.category}</p>
                          <p className="truncate text-[13px] text-label2">
                            {exp.description ? `${exp.description} · ${dayLabel(exp.date)}` : dayLabel(exp.date)}
                          </p>
                        </div>
                        <div className="shrink-0 text-right">
                          <p className="text-base font-semibold tabular-nums">{money(exp.price)}</p>
                          <p className="text-xs text-label2">{ENTRY_LABEL[exp.entryType] ?? exp.entryType}</p>
                        </div>
                      </div>
                    </div>
                  </SwipeRow>
                );
              })}
            </ul>
            <p className="px-4 text-[13px] text-label2">Swipe left on an expense to delete it.</p>
          </>
        )}
      </section>
    </div>
  );
}
