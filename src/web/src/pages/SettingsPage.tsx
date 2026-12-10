import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { api } from "../lib/api";
import { useApi } from "../lib/useApi";
import { CATEGORIES, getCategoryMeta, money } from "../lib/categories";
import type { Frequency } from "../lib/types";
import PageState from "../components/PageState";
import SwipeRow from "../components/SwipeRow";
import Icon, { IconTile } from "../components/Icon";
import { Banner, Group, LargeTitle, Row, Segmented, Spinner } from "../components/ui";

const FREQ_LABELS: Record<Frequency, string> = { biweekly: "Biweekly", monthly: "Monthly", weekly: "Weekly" };
const FREQ_WEEKLY: Record<Frequency, (a: number) => number> = {
  biweekly: (a) => a / 2,
  monthly: (a) => (a * 12) / 52,
  weekly: (a) => a,
};
const FREQ_OPTIONS: { value: Frequency; label: string }[] = [
  { value: "biweekly", label: "Biweekly" },
  { value: "monthly", label: "Monthly" },
  { value: "weekly", label: "Weekly" },
];

export default function SettingsPage() {
  const navigate = useNavigate();
  const { data, error, reload } = useApi(async () => {
    const [settings, recurring] = await Promise.all([api.settings(), api.recurring()]);
    return { weeklyBudget: settings.weeklyBudget, recurring };
  });

  // Budget form
  const [budget, setBudget] = useState("");
  const [saved, setSaved] = useState(false);
  const [budgetError, setBudgetError] = useState("");
  const [savingBudget, setSavingBudget] = useState(false);

  // Recurring form
  const [recName, setRecName] = useState("");
  const [recAmount, setRecAmount] = useState("");
  const [recFreq, setRecFreq] = useState<Frequency>("monthly");
  const [recCategory, setRecCategory] = useState("Utilities");
  const [recMatch, setRecMatch] = useState("");
  const [recError, setRecError] = useState("");
  const [savingRec, setSavingRec] = useState(false);
  const [deleting, setDeleting] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);

  useEffect(() => {
    if (data && budget === "") setBudget(String(data.weeklyBudget));
  }, [data, budget]);

  if (!data) return <PageState error={error} onRetry={reload} />;

  async function handleBudgetSubmit(e: React.FormEvent) {
    e.preventDefault();
    const value = parseFloat(budget);
    if (isNaN(value) || value <= 0) { setBudgetError("Please enter a valid budget"); return; }
    setBudgetError("");
    setSavingBudget(true);
    try {
      await api.updateBudget(value);
      setSaved(true);
      setTimeout(() => navigate("/"), 1500);
    } catch (err) {
      setBudgetError(err instanceof Error ? err.message : "Failed to save");
      setSavingBudget(false);
    }
  }

  async function handleAddRecurring(e: React.FormEvent) {
    e.preventDefault();
    const amount = parseFloat(recAmount);
    if (!recName || isNaN(amount) || amount <= 0) { setRecError("Name and amount are required"); return; }
    setRecError("");
    setSavingRec(true);
    try {
      await api.createRecurring({ name: recName, amount, frequency: recFreq, category: recCategory, matchText: recMatch.trim() || undefined });
      setRecName(""); setRecAmount(""); setRecFreq("monthly"); setRecCategory("Utilities"); setRecMatch("");
      await reload();
    } catch (err) {
      setRecError(err instanceof Error ? err.message : "Failed to save");
    } finally {
      setSavingRec(false);
    }
  }

  async function handleDelete(id: string) {
    setDeleting(id);
    try {
      await api.deleteRecurring(id);
      await reload();
    } finally {
      setDeleting(null);
    }
  }

  const recMeta = getCategoryMeta(recCategory);

  return (
    <div className="flex animate-fade-up flex-col gap-[26px]">
      <LargeTitle title="Settings" />

      {/* Weekly budget */}
      <form onSubmit={handleBudgetSubmit} className="flex flex-col gap-3">
        <Group header="Weekly budget" footer="Runs Monday to Sunday and resets automatically each week.">
          <Row icon={<IconTile name="dollar" color="#34C759" />}>
            <label htmlFor="budget" className="flex-1 text-[17px]">Amount</label>
            <span className="-mr-2.5 text-[17px] font-semibold">$</span>
            <input
              id="budget"
              type="number"
              inputMode="decimal"
              value={budget}
              onChange={(e) => { setBudget(e.target.value); setSaved(false); }}
              step="0.01"
              min="0"
              required
              style={{ width: `${Math.max(budget.length, 2) + 1}ch` }}
              className="bg-transparent text-right text-[17px] font-semibold tabular-nums outline-none"
            />
          </Row>
          <Row>
            <button type="submit" disabled={savingBudget} className="flex flex-1 items-center justify-center gap-2 text-[17px] text-tint disabled:opacity-40">
              {savingBudget && !saved ? <><Spinner className="h-4 w-4" /> Saving…</> : "Save Budget"}
            </button>
          </Row>
        </Group>
        {budgetError && <Banner tone="bad">{budgetError}</Banner>}
        {saved && (
          <Banner tone="good">
            <span className="flex items-center gap-2 font-semibold"><Icon name="check" size={18} strokeWidth={2.6} /> Saved</span>
          </Banner>
        )}
      </form>

      {/* Fixed expenses */}
      <section className="flex flex-col gap-[7px]">
        <div className="flex items-baseline justify-between px-4">
          <h2 className="text-[13px] uppercase tracking-[0.02em] text-label2">Fixed expenses</h2>
          {data.recurring.length > 0 && (
            <button type="button" onClick={() => setEditing((v) => !v)} className="text-[15px] text-tint">
              {editing ? "Done" : "Edit"}
            </button>
          )}
        </div>
        <ul className="overflow-hidden rounded-[22px] bg-card">
          {data.recurring.map((r) => {
            const meta = getCategoryMeta(r.category);
            return (
              <SwipeRow key={r.id} label={r.name} onDelete={() => handleDelete(r.id)} disabled={deleting !== null} editing={editing}>
                <div className="flex items-center gap-3 pl-4" style={{ opacity: deleting === r.id ? 0.4 : 1 }}>
                  <IconTile name={meta.icon} color={meta.color} />
                  <div className="ios-row-body flex min-h-[60px] min-w-0 flex-1 items-center gap-2.5 py-2.5 pr-4">
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-[17px]">{r.name}</p>
                      <p className="truncate text-[13px] text-label2">
                        ~{money(FREQ_WEEKLY[r.frequency](r.amount))}/week · {r.category}{r.matchText && ` · “${r.matchText}”`}
                      </p>
                    </div>
                    <div className="shrink-0 text-right">
                      <p className="text-[17px] font-semibold tabular-nums">{money(r.amount)}</p>
                      <p className="text-xs text-label2">{FREQ_LABELS[r.frequency]}</p>
                    </div>
                  </div>
                </div>
              </SwipeRow>
            );
          })}
          <li className="ios-row pl-4">
            <a href="#new-fixed" className="ios-row-body flex min-h-12 items-center gap-3 pr-4 text-[17px] text-tint">
              <span className="flex h-[22px] w-[22px] items-center justify-center rounded-full bg-tint text-white">
                <Icon name="plus" size={14} strokeWidth={2.8} />
              </span>
              Add Fixed Expense
            </a>
          </li>
        </ul>
        <p className="px-4 text-[13px] leading-[18px] text-label2">
          Fixed expenses are spread across each week of your budget. Bank charges with the same amount and bank text aren't added again.{data.recurring.length > 0 && " Swipe left to delete."}
        </p>
      </section>

      {/* New fixed expense */}
      <form id="new-fixed" onSubmit={handleAddRecurring} className="flex scroll-mt-6 flex-col gap-3">
        <Group header="New fixed expense">
          <Row>
            <label htmlFor="rec-name" className="text-[17px]">Name</label>
            <input
              id="rec-name"
              type="text"
              value={recName}
              onChange={(e) => setRecName(e.target.value)}
              placeholder="e.g. Rent"
              className="min-w-0 flex-1 bg-transparent text-right text-[17px] outline-none"
            />
          </Row>
          <Row>
            <label htmlFor="rec-amount" className="text-[17px]">Amount</label>
            <input
              id="rec-amount"
              type="number"
              inputMode="decimal"
              value={recAmount}
              onChange={(e) => setRecAmount(e.target.value)}
              placeholder="$0.00"
              step="0.01"
              min="0"
              className="min-w-0 flex-1 bg-transparent text-right text-[17px] tabular-nums outline-none"
            />
          </Row>
          <Row>
            <span className="flex-1 text-[17px]">Frequency</span>
            <Segmented small label="Frequency" options={FREQ_OPTIONS} value={recFreq} onChange={setRecFreq} className="w-[180px]" />
          </Row>
          <Row>
            <label htmlFor="rec-cat" className="flex-1 text-[17px]">Category</label>
            <div className="relative flex items-center gap-1.5 text-label2">
              <IconTile name={recMeta.icon} color={recMeta.color} size={22} />
              <select
                id="rec-cat"
                value={recCategory}
                onChange={(e) => setRecCategory(e.target.value)}
                className="appearance-none bg-transparent pr-5 text-right text-[17px] text-label2 outline-none"
              >
                {CATEGORIES.map((c) => <option key={c.label} value={c.label}>{c.label}</option>)}
              </select>
              <Icon name="updown" size={14} className="pointer-events-none absolute right-0" />
            </div>
          </Row>
          <Row>
            <label htmlFor="rec-match" className="text-[17px]">Bank text</label>
            <input
              id="rec-match"
              type="text"
              value={recMatch}
              onChange={(e) => setRecMatch(e.target.value)}
              placeholder="e.g. Superloop"
              className="min-w-0 flex-1 bg-transparent text-right text-[17px] outline-none"
            />
          </Row>
          <Row>
            <button type="submit" disabled={savingRec} className="flex flex-1 items-center justify-center gap-2 text-[17px] font-semibold text-tint disabled:opacity-40">
              {savingRec ? <><Spinner className="h-4 w-4" /> Saving…</> : "Add Fixed Expense"}
            </button>
          </Row>
        </Group>
        {recError && <Banner tone="bad">{recError}</Banner>}
      </form>

      {/* About */}
      <Group>
        <Row icon={<IconTile name="calendar" color="#FF3B30" />}>
          <p className="text-[15px] text-label3">Budget runs Monday to Sunday</p>
        </Row>
        <Row icon={<IconTile name="repeat" color="#007AFF" />}>
          <p className="text-[15px] text-label3">Resets automatically each week</p>
        </Row>
        <Row icon={<IconTile name="sparkles" color="#5856D6" />}>
          <p className="text-[15px] text-label3">Images are analyzed by AI and not stored</p>
        </Row>
      </Group>

      {/* App Service Authentication endpoint (only exists in Azure) */}
      <a
        href="/.auth/logout?post_logout_redirect_uri=/"
        className="pressable flex min-h-12 items-center justify-center rounded-[22px] bg-card text-[17px] text-bad"
      >
        Sign Out
      </a>
    </div>
  );
}